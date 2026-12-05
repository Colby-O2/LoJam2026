using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class WatchBuilder
    {
        public static GameObject BuildWatch(
            WatchConfigSO cfg,
            Transform parent = null,
            WatchAudioProfileSO audioProfile = null
        )
        {
            WatchRng rng = new WatchRng(cfg.Seed);

            GameObject watchRoot = new GameObject($"Watch_{cfg.Type}");
            if (parent != null) watchRoot.transform.SetParent(parent, false);

            WatchController ctrl = watchRoot.AddComponent<WatchController>();
            ctrl.SetAudioProfile(audioProfile);
            ctrl.WatchType = cfg.Type;

            float torqueScale = 1.0f;
            for (int s = 2; s < cfg.IntermediateWheels; s++) torqueScale *= 1.55f;

            ctrl.VisualScale = cfg.VisualScale;
            ctrl.TargetHz = cfg.TargetHz;
            ctrl.MainspringStiffness = cfg.MainspringStiffness * torqueScale;
            ctrl.InitialWind = cfg.InitialWind;
            ctrl.DialAlpha = cfg.DialColor.a;

            const float rCenterPinion = 0.85f;
            const float rCenterWheel = 1.80f;
            const float rEscape = 0.90f;
            const float rEscSecPinion = 0.55f;
            const float rBalance = 1.75f;

            WatchLayoutPlan plan = WatchLayoutSolver.Solve(rng, cfg, rCenterPinion, rCenterWheel, rEscape, rEscSecPinion, rBalance);
            if (!plan.Valid)
            {
                Debug.LogWarning($"WatchBuilder: failed to find valid layout for seed {cfg.Seed}");
                return watchRoot;
            }

            WatchBuildContext ctx = CreateContext(cfg, rng, ctrl, watchRoot.transform, watchRoot.transform, plan);

            WatchDebrisSystem debris = watchRoot.AddComponent<WatchDebrisSystem>();
            debris.Initialize(ctrl, plan.EscapePos);

            bool startRemoved = !cfg.StartWithPanelsInstalled;
            WatchSlot dialSlot = BuildDialAndPlates(ctx, startRemoved, out Vector3 minRedPos, out Vector3 hourRedPos);

            BuildGoingTrain(ctx, rCenterPinion, rCenterWheel, out RotationalBody prevBody, out GearCollider prevWheelCol, out float prevWheelR);

            BuildEscapement(ctx, prevBody, prevWheelCol, prevWheelR, rEscape, rEscSecPinion, rBalance, out RotationalBody escapeBody, out GearCollider escSecPinionCol);

            BuildHandTrain(
                ctx, escapeBody, escSecPinionCol, minRedPos, hourRedPos,
                out RotationalBody minuteBody, out GearCollider minWheelCol, out float rMinWheelWorld,
                out Transform hourWheelTf, out WatchSlot hourWheelSlot, out float rHourWheelWorld
            );

            BuildArbors(ctx, minRedPos, hourRedPos);
            ctx.Exterior = WatchCaseBuilder.BuildCaseAndExterior(ctx);

            WatchComplicationBuilder.BuildKeylessWorks(ctx, minuteBody, minWheelCol, rMinWheelWorld);

            if (cfg.Type == WatchType.Stopwatch)
            {
                WatchComplicationBuilder.BuildStopwatch(ctx, hourWheelTf, rBalance * ctx.VisualScale);
            }
            else if (cfg.Type == WatchType.AlarmClock)
            {
                WatchComplicationBuilder.BuildAlarmClock(ctx, hourWheelTf, hourWheelSlot, rHourWheelWorld);
            }

            BuildHandsAndWireGraph(ctx, dialSlot, startRemoved);

            float arborCenterZ = (ctx.ZMainplate + ctx.ZHandCap) * 0.5f;
            float arborHalfLen = Mathf.Abs(ctx.ZMainplate - ctx.ZHandCap) * 0.5f;
            WatchParts.CreatePrimitive(
                ctx.StaticParts, PrimitiveType.Cylinder,
                new Vector3(0.0f, 0.0f, arborCenterZ), Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.105f, arborHalfLen, 0.105f),
                new Color(0.75f, 0.77f, 0.82f, 1.0f), "CenterArbor", keepCollider: true
            );

            SpawnStrategicPillars(ctx);
            ApplyProceduralDamage(ctx);

            ctrl.LeftTray = ctx.LeftTray;
            ctrl.RightTray = ctx.RightTray;
            ctrl.CaseRadius = ctx.CaseRadius;

            ctx.FinalizeTrayLayouts(Camera.main);

            return watchRoot;
        }

        private static WatchBuildContext CreateContext(
            WatchConfigSO cfg,
            WatchRng rng,
            WatchController ctrl,
            Transform rootTf,
            Transform workbenchTf,
            WatchLayoutPlan plan)
        {
            float vs = cfg.VisualScale;
            float L = cfg.LayerSpacing;
            float zStep = -L;
            float caseRadius = cfg.CaseRadiusUnits * vs;
            float innerLimit = caseRadius - 0.30f;

            int secPlaneIdx = plan.BalancePlaneIdx + 1;
            int secPinionPlaneIdx = secPlaneIdx + 1;
            int minPlaneIdx = secPinionPlaneIdx + 1;
            int minPinionPlaneIdx = minPlaneIdx + 1;
            int hourPlaneIdx = minPinionPlaneIdx + 1;
            int topGearPlaneIdx = cfg.Type == WatchType.AlarmClock ? hourPlaneIdx + 1 : hourPlaneIdx;

            float zTopPlateMax = (topGearPlaneIdx + 0.5f) * zStep;
            float zDial = zTopPlateMax - L * 0.85f;
            float zMainplate = L * 0.55f;
            float zHandCap = zDial - 0.104f;

            ctrl.Sim.MainplateZ = zMainplate;
            ctrl.Sim.DialZ = zDial;
            ctrl.Sim.EnforceDialZBound = false;
            ctrl.Sim.CaseInnerRadius = innerLimit;

            ctrl.WorkAreaVMin = cfg.WorkAreaVMin;
            ctrl.WorkAreaVMax = cfg.WorkAreaVMax;
            ctrl.MaxWatchScale = cfg.MaxWatchScale;
            ctrl.WatchBehindToolbarOffset = cfg.WatchBehindToolbarOffset;

            GameObject staticPartsObj = new GameObject("StaticParts");
            staticPartsObj.transform.SetParent(rootTf, false);

            return new WatchBuildContext
            {
                Config = cfg,
                Rng = rng,
                Controller = ctrl,
                Root = rootTf,
                WorkbenchRoot = workbenchTf,
                StaticParts = staticPartsObj.transform,
                Plan = plan,
                VisualScale = vs,
                LayerSpacing = L,
                ZStep = zStep,
                CaseRadius = caseRadius,
                InnerLimit = innerLimit,
                GearHalfThick = L * 0.24f,
                TopGearPlaneIdx = topGearPlaneIdx,
                ZPlane0 = 0.0f,
                ZPlane1 = zStep,
                ZSecPlane = secPlaneIdx * zStep,
                ZSecPinionPlane = secPinionPlaneIdx * zStep,
                ZMinPlane = minPlaneIdx * zStep,
                ZMinPinionPlane = minPinionPlaneIdx * zStep,
                ZHourPlane = hourPlaneIdx * zStep,
                ZAlarmPlane = topGearPlaneIdx * zStep,
                ZTopPlateMax = zTopPlateMax,
                ZDial = zDial,
                ZAlarmHand = zDial - 0.020f,
                ZHourHand = zDial - 0.040f,
                ZMinuteHand = zDial - 0.062f,
                ZSecondHand = zDial - 0.084f,
                ZHandCap = zHandCap,
                ZMainplate = zMainplate,
                DeskZ = zHandCap - 0.12f,
                LeftTray = new WorkbenchTray(dirX: -1.0f, trayZ: zDial, padding: 0.22f),
                RightTray = new WorkbenchTray(dirX: 1.0f, trayZ: zDial - 0.15f, padding: 0.24f)
            };
        }

        private static WatchSlot BuildDialAndPlates(
            WatchBuildContext ctx,
            bool startRemoved,
            out Vector3 minRedPos,
            out Vector3 hourRedPos)
        {
            WatchSlot dialSlot = WatchCaseBuilder.BuildDialPanel(ctx, startRemoved);

            float minRedDist = (0.65f + 1.30f) * ctx.VisualScale;
            minRedPos = new Vector3(Mathf.Cos(ctx.Plan.MinRedAngle) * minRedDist, Mathf.Sin(ctx.Plan.MinRedAngle) * minRedDist, 0.0f);

            float hourRedDist = (0.60f + 1.10f) * ctx.VisualScale;
            hourRedPos = new Vector3(Mathf.Cos(ctx.Plan.HourRedAngle) * hourRedDist, Mathf.Sin(ctx.Plan.HourRedAngle) * hourRedDist, 0.0f);

            List<float> halfStepZPool = new List<float>();
            for (int k = 0; k <= ctx.TopGearPlaneIdx; k++) halfStepZPool.Add((k + 0.5f) * ctx.ZStep);

            float[] anchorAngles =
            {
                Mathf.Atan2(ctx.Plan.BarrelPos.y, ctx.Plan.BarrelPos.x),
                Mathf.Atan2(ctx.Plan.EscapePos.y, ctx.Plan.EscapePos.x),
                Mathf.Atan2(ctx.Plan.BalancePos.y, ctx.Plan.BalancePos.x),
                Mathf.Atan2(minRedPos.y + hourRedPos.y, minRedPos.x + hourRedPos.x),
                ctx.Rng.Range(0.0f, 2.0f * Mathf.PI)
            };

            float plateOuterR = ctx.InnerLimit + 0.07f;
            List<WatchSlot> allScrews = new List<WatchSlot>();
            int plateTotal = Mathf.Max(0, ctx.Config.PanelCount);

            for (int p = 0; p < plateTotal; p++)
            {
                float t = plateTotal > 1 ? (float)p / (plateTotal - 1) : 1.0f;
                int zIdx = Mathf.Clamp((int)(t * (halfStepZPool.Count - 1) + 0.5f), 0, halfStepZPool.Count - 1);
                float plateZ = halfStepZPool[zIdx];

                float baseAng = p < 5 ? anchorAngles[p] : ctx.Rng.Range(0.0f, 2.0f * Mathf.PI);
                float centerAng = baseAng + ctx.Rng.Range(-0.40f, 0.40f);
                float halfArc = 0.5f * ctx.Rng.Range(58.0f, 162.0f) * Mathf.Deg2Rad;
                float startAng = centerAng - halfArc;
                float endAng = centerAng + halfArc;
                float innerR = ctx.Rng.Range(0.24f, 0.76f);

                Color plateColor = p == plateTotal / 2
                    ? ctx.Config.AccentColor
                    : WatchUtil.ScaleRGB(ctx.Config.BridgeColor, 0.84f + 0.30f * t);

                ComputeSectorBounds(startAng, endAng, innerR, plateOuterR, out Vector2 sectorCenter, out Vector2 sectorSize);

                int prevScrewCount = allScrews.Count;
                WatchSlot plateSlot = WatchCaseBuilder.BuildSectorPlate(
                    ctx, $"SectorPlate{p + 1}", startAng, endAng, innerR, plateOuterR,
                    plateZ, plateColor, startRemoved, sectorCenter, sectorSize, allScrews
                );

                PlateRegion region = ctx.PlateRegions[ctx.PlateRegions.Count - 1];
                ctx.SpatialRecords.Add(new SpatialPartRecord { Slot = plateSlot, IsPlate = true, Plate = region, MinZ = region.ZPos });

                for (int s = prevScrewCount; s < allScrews.Count; s++)
                {
                    WatchSlot screwSlot = allScrews[s];
                    Vector3 sp = screwSlot.InstalledPos;
                    SpatialPartRecord screwRec = new SpatialPartRecord { Slot = screwSlot, IsPlate = false, MinZ = sp.z };
                    screwRec.Disks.Add(new SpatialDisk(sp.x, sp.y, 0.07f, sp.z));
                    ctx.SpatialRecords.Add(screwRec);
                }
            }

            return dialSlot;
        }

        private static void BuildGoingTrain(
            WatchBuildContext ctx,
            float rCenterPinion,
            float rCenterWheel,
            out RotationalBody prevBody,
            out GearCollider prevWheelCol,
            out float prevWheelR)
        {
            float vs = ctx.VisualScale;
            float L = ctx.LayerSpacing;

            RotationalBody centerBody = ctx.Controller.AddBody("CenterWheel", 0.05f, 0.004f, 0.0004f);
            GearCollider centerPinionCol = ctx.Controller.AddCollider(new GearCollider(centerBody, 0.0f, 0.0f, ctx.ZPlane0, rCenterPinion * vs * 0.88f, rCenterPinion * vs * 1.12f, ctx.GearHalfThick));
            GearCollider centerWheelCol = ctx.Controller.AddCollider(new GearCollider(centerBody, 0.0f, 0.0f, ctx.ZPlane1, rCenterWheel * vs * 0.88f, rCenterWheel * vs * 1.12f, ctx.GearHalfThick));

            GameObject centerObj = new GameObject("CenterWheel");
            centerObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(centerObj.transform, Vector3.zero, rCenterPinion * vs, 8, new Color(0.70f, 0.70f, 0.75f, 1.0f), L);
            WatchParts.AddGear(centerObj.transform, new Vector3(0.0f, 0.0f, ctx.ZPlane1 - ctx.ZPlane0), rCenterWheel * vs, 24, new Color(0.85f, 0.68f, 0.30f, 1.0f), L);
            WatchSlot centerSlot = ctx.RegisterMovementSlot(
                centerObj, "CenterWheel", PartSpec.Unique(WatchPartKind.Gear, "CenterWheel"), centerBody,
                new Vector3(0.0f, 0.0f, ctx.ZPlane0), Quaternion.identity, ctx.ZPlane1 - ctx.ZPlane0,
                new SpatialDisk(0.0f, 0.0f, rCenterPinion * vs, ctx.ZPlane0),
                new SpatialDisk(0.0f, 0.0f, rCenterWheel * vs, ctx.ZPlane1)
            );
            ctx.Controller.BindSlotToBody(centerBody, centerSlot);

            RotationalBody barrelBody = ctx.Controller.AddBody("MainspringBarrel", 0.5f, 0.02f, 0.001f);
            ctx.Controller.BarrelBody = barrelBody;
            GearCollider barrelCol = ctx.Controller.AddCollider(new GearCollider(
                barrelBody, ctx.Plan.BarrelPos.x, ctx.Plan.BarrelPos.y, ctx.ZPlane0,
                ctx.Plan.RBarrel * vs * 0.88f, ctx.Plan.RBarrel * vs * 1.12f, ctx.GearHalfThick
            ));

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
            {
                GearA = barrelBody,
                GearB = centerBody,
                RadiusA = ctx.Plan.RBarrel,
                RadiusB = rCenterPinion,
                Backlash = 0.002f,
                ColliderA = barrelCol,
                ColliderB = centerPinionCol
            });

            float barrelDriveDir = (ctx.Plan.Stages.Count % 2 == 0) ? 1.0f : -1.0f;
            ctx.Controller.Mainspring = new Mainspring(barrelBody, ctx.Controller.MainspringStiffness, ctx.Controller.InitialWind, barrelDriveDir, ctx.Config.MaxWindAngle);
            ctx.Controller.Sim.Mainsprings.Add(ctx.Controller.Mainspring);

            GameObject barrelObj = new GameObject("MainspringBarrel");
            barrelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(barrelObj.transform, Vector3.zero, ctx.Plan.RBarrel * vs, 28, new Color(0.72f, 0.54f, 0.22f, 1.0f), L);
            WatchSlot barrelSlot = ctx.RegisterMovementSlot(
                barrelObj, "MainspringBarrel", PartSpec.Unique(WatchPartKind.Gear, "MainspringBarrel"), barrelBody,
                ctx.Plan.BarrelPos, Quaternion.identity, 0.0f,
                new SpatialDisk(ctx.Plan.BarrelPos.x, ctx.Plan.BarrelPos.y, ctx.Plan.RBarrel * vs, ctx.ZPlane0)
            );
            ctx.Controller.BindSlotToBody(barrelBody, barrelSlot);

            prevBody = centerBody;
            prevWheelCol = centerWheelCol;
            prevWheelR = rCenterWheel;

            Color[] trainColors =
            {
                new Color(0.78f, 0.62f, 0.28f, 1.0f),
                new Color(0.74f, 0.48f, 0.30f, 1.0f),
                new Color(0.65f, 0.58f, 0.35f, 1.0f)
            };

            for (int i = 0; i < ctx.Plan.Stages.Count; i++)
            {
                TrainStagePlan st = ctx.Plan.Stages[i];
                RotationalBody stageBody = ctx.Controller.AddBody($"TrainWheel_{i}", 0.02f / (i + 2), 0.0015f, 0.0001f);
                GearCollider pinionCol = ctx.Controller.AddCollider(new GearCollider(stageBody, st.Pos.x, st.Pos.y, st.ZPinion, st.RPinion * vs * 0.88f, st.RPinion * vs * 1.12f, ctx.GearHalfThick));
                GearCollider wheelCol = ctx.Controller.AddCollider(new GearCollider(stageBody, st.Pos.x, st.Pos.y, st.ZWheel, st.RWheel * vs * 0.88f, st.RWheel * vs * 1.12f, ctx.GearHalfThick));

                ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
                {
                    GearA = prevBody,
                    GearB = stageBody,
                    RadiusA = prevWheelR,
                    RadiusB = st.RPinion,
                    Backlash = 0.002f,
                    ColliderA = prevWheelCol,
                    ColliderB = pinionCol
                });

                float relWheelZ = st.ZWheel - st.ZPinion;
                GameObject stageObj = new GameObject($"TrainWheel_{i}");
                stageObj.transform.SetParent(ctx.Root, false);
                WatchParts.AddGear(stageObj.transform, Vector3.zero, st.RPinion * vs, 8, new Color(0.70f, 0.72f, 0.76f, 1.0f), L);
                WatchParts.AddGear(stageObj.transform, new Vector3(0.0f, 0.0f, relWheelZ), st.RWheel * vs, 20, trainColors[i % 3], L);

                PartSpec spec = PartSpec.CompoundGear(WatchPartKind.Gear, st.RPinion * vs, 8, st.RWheel * vs, 20, st.WheelPlaneIdx - st.PinionPlaneIdx);
                WatchSlot stageSlot = ctx.RegisterMovementSlot(
                    stageObj, $"TrainWheel_{i}", spec, stageBody,
                    new Vector3(st.Pos.x, st.Pos.y, st.ZPinion), Quaternion.identity, Mathf.Min(0.0f, relWheelZ),
                    new SpatialDisk(st.Pos.x, st.Pos.y, st.RPinion * vs, st.ZPinion),
                    new SpatialDisk(st.Pos.x, st.Pos.y, st.RWheel * vs, st.ZWheel)
                );
                ctx.Controller.BindSlotToBody(stageBody, stageSlot);

                prevBody = stageBody;
                prevWheelCol = wheelCol;
                prevWheelR = st.RWheel;
            }
        }

        private static void BuildEscapement(
            WatchBuildContext ctx,
            RotationalBody prevBody,
            GearCollider prevWheelCol,
            float prevWheelR,
            float rEscape,
            float rEscSecPinion,
            float rBalance,
            out RotationalBody escapeBody,
            out GearCollider escSecPinionCol)
        {
            float vs = ctx.VisualScale;
            float L = ctx.LayerSpacing;

            escapeBody = ctx.Controller.AddBody("EscapeWheel", 0.005f, 0.0005f, 0.0001f);
            RotationalBody forkBody = ctx.Controller.AddBody("PalletFork", 0.0008f, 0.0002f, 0.0f);

            const float balInertia = 0.01f;
            float omega = 2.0f * Mathf.PI * ctx.Controller.TargetHz;
            RotationalBody balanceBody = ctx.Controller.AddBody("BalanceWheel", balInertia, 0.002f, 0.0f);
            balanceBody.Angle = -1.2f;

            GearCollider escapeCol = ctx.Controller.AddCollider(new GearCollider(
                escapeBody, ctx.Plan.EscapePos.x, ctx.Plan.EscapePos.y, ctx.Plan.EscapePos.z,
                rEscape * vs * 0.88f, rEscape * vs * 1.12f, ctx.GearHalfThick
            ));
            ctx.Controller.AddCollider(new GearCollider(
                balanceBody, ctx.Plan.BalancePos.x, ctx.Plan.BalancePos.y, ctx.Plan.BalancePos.z,
                (rBalance - 0.10f) * vs, (rBalance + 0.15f) * vs, ctx.GearHalfThick
            ));

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
            {
                GearA = prevBody,
                GearB = escapeBody,
                RadiusA = prevWheelR,
                RadiusB = rEscape,
                Backlash = 0.002f,
                ColliderA = prevWheelCol,
                ColliderB = escapeCol
            });

            ctx.Controller.Hairspring = new Hairspring(balanceBody, balInertia * omega * omega);
            ctx.Controller.Sim.Hairsprings.Add(ctx.Controller.Hairspring);

            ctx.Controller.Escapement = new SwissLeverEscapement(escapeBody, forkBody, balanceBody)
            {
                OnTick = ctx.Controller.HandleWatchTick
            };
            ctx.Controller.Sim.Escapement = ctx.Controller.Escapement;

            escSecPinionCol = ctx.Controller.AddCollider(new GearCollider(
                escapeBody, ctx.Plan.EscapePos.x, ctx.Plan.EscapePos.y, ctx.ZSecPlane,
                rEscSecPinion * vs * 0.88f, rEscSecPinion * vs * 1.12f, ctx.GearHalfThick
            ));

            float relEscSecZ = ctx.ZSecPlane - ctx.Plan.EscapePos.z;
            GameObject escapeObj = new GameObject("EscapeWheel");
            escapeObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(escapeObj.transform, Vector3.zero, rEscape * vs, 15, new Color(0.85f, 0.35f, 0.25f, 1.0f), L);
            WatchParts.AddGear(escapeObj.transform, new Vector3(0.0f, 0.0f, relEscSecZ), rEscSecPinion * vs, 8, new Color(0.82f, 0.45f, 0.40f, 1.0f), L);
            WatchSlot escapeSlot = ctx.RegisterMovementSlot(
                escapeObj, "EscapeWheel", PartSpec.Unique(WatchPartKind.Gear, "EscapeWheel"), escapeBody,
                ctx.Plan.EscapePos, Quaternion.identity, relEscSecZ,
                new SpatialDisk(ctx.Plan.EscapePos.x, ctx.Plan.EscapePos.y, rEscape * vs, ctx.Plan.EscapePos.z),
                new SpatialDisk(ctx.Plan.EscapePos.x, ctx.Plan.EscapePos.y, rEscSecPinion * vs, ctx.ZSecPlane)
            );
            ctx.Controller.BindSlotToBody(escapeBody, escapeSlot);

            Quaternion escLineRot = Quaternion.Euler(0.0f, 0.0f, ctx.Plan.EscapementLineAngle * Mathf.Rad2Deg);

            GameObject palletForkObj = new GameObject("PalletFork");
            palletForkObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddPalletFork(palletForkObj.transform, 1.25f * vs, new Color(0.30f, 0.75f, 0.85f, 1.0f), L);
            WatchSlot forkSlot = ctx.RegisterMovementSlot(
                palletForkObj, "PalletFork", PartSpec.Simple(WatchPartKind.PalletFork), forkBody,
                ctx.Plan.ForkPos, escLineRot, 0.0f, alignUprightOnTray: true,
                new SpatialDisk(ctx.Plan.ForkPos.x, ctx.Plan.ForkPos.y, 0.65f * vs, ctx.Plan.ForkPos.z)
            );
            ctx.Controller.BindSlotToBody(forkBody, forkSlot);

            GameObject balanceWheelObj = new GameObject("BalanceWheel");
            balanceWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddBalanceWheel(balanceWheelObj.transform, rBalance * vs, new Color(0.95f, 0.85f, 0.40f, 1.0f), L);
            WatchSlot balanceSlot = ctx.RegisterMovementSlot(
                balanceWheelObj, "BalanceWheel", PartSpec.Simple(WatchPartKind.BalanceWheel), balanceBody,
                ctx.Plan.BalancePos, escLineRot, 0.0f,
                new SpatialDisk(ctx.Plan.BalancePos.x, ctx.Plan.BalancePos.y, rBalance * vs, ctx.Plan.ZBalance)
            );
            ctx.Controller.BindSlotToBody(balanceBody, balanceSlot);
        }

        private static void BuildHandTrain(
            WatchBuildContext ctx,
            RotationalBody escapeBody,
            GearCollider escSecPinionCol,
            Vector3 minRedPos,
            Vector3 hourRedPos,
            out RotationalBody minuteBody,
            out GearCollider minWheelCol,
            out float rMinWheelWorld,
            out Transform hourWheelTf,
            out WatchSlot hourWheelSlot,
            out float rHourWheelWorld)
        {
            float vs = ctx.VisualScale;
            float L = ctx.LayerSpacing;

            const float rSecPinion = 0.65f;
            const float rMinRedWheel = 1.30f;
            const float rMinRedPinion = 0.65f;
            const float rMinuteWheel = 1.30f;
            const float rMinPinion = 0.60f;
            const float rHourRedWheel = 1.10f;
            const float rHourRedPinion = 0.60f;
            const float rHourWheel = 1.10f;

            rMinWheelWorld = rMinuteWheel * vs;
            rHourWheelWorld = rHourWheel * vs;

            float timeScale = Mathf.Max(0.1f, ctx.Config.TimeScale);
            float invTimeScaleSq = 1.0f / (timeScale * timeScale);
            float secPerEscapeRad = ctx.Controller.Escapement.ToothCount / (2.0f * Mathf.PI * ctx.Controller.TargetHz);
            float escToSecRatio = (2.0f * Mathf.PI / 60.0f) * secPerEscapeRad * timeScale;

            float secondInertia = Mathf.Max(1e-9f, 0.0002f * invTimeScaleSq);
            RotationalBody secondBody = ctx.Controller.AddBody("SecondHand", secondInertia, 0.0f, 0.0f);
            ctx.Controller.Sim.SecondHandBody = secondBody;

            GearCollider secWheelCol = ctx.Controller.AddCollider(new GearCollider(secondBody, 0.0f, 0.0f, ctx.ZSecPlane, ctx.Plan.RSecondWheel * vs * 0.88f, ctx.Plan.RSecondWheel * vs * 1.12f, ctx.GearHalfThick));
            GearCollider secPinionCol = ctx.Controller.AddCollider(new GearCollider(secondBody, 0.0f, 0.0f, ctx.ZSecPinionPlane, rSecPinion * vs * 0.88f, rSecPinion * vs * 1.12f, ctx.GearHalfThick));

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
            {
                GearA = escapeBody,
                GearB = secondBody,
                RadiusA = 1.0f,
                RadiusB = 1.0f / escToSecRatio,
                Backlash = 0.0002f,
                ColliderA = escSecPinionCol,
                ColliderB = secWheelCol,
                IsChronographResetClutch = true
            });

            GameObject secondWheelObj = new GameObject("SecondWheel");
            secondWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(secondWheelObj.transform, Vector3.zero, ctx.Plan.RSecondWheel * vs, 24, new Color(0.78f, 0.35f, 0.35f, 1.0f), L);
            WatchParts.AddGear(secondWheelObj.transform, new Vector3(0.0f, 0.0f, ctx.ZSecPinionPlane - ctx.ZSecPlane), rSecPinion * vs, 8, new Color(0.72f, 0.72f, 0.76f, 1.0f), L);
            WatchSlot secondWheelSlot = ctx.RegisterMovementSlot(
                secondWheelObj, "SecondWheel", PartSpec.Unique(WatchPartKind.Gear, "SecondWheel"), secondBody,
                new Vector3(0.0f, 0.0f, ctx.ZSecPlane), Quaternion.identity, ctx.ZSecPinionPlane - ctx.ZSecPlane,
                new SpatialDisk(0.0f, 0.0f, ctx.Plan.RSecondWheel * vs, ctx.ZSecPlane),
                new SpatialDisk(0.0f, 0.0f, rSecPinion * vs, ctx.ZSecPinionPlane)
            );
            ctx.Controller.BindSlotToBody(secondBody, secondWheelSlot);

            RotationalBody minRedBody = ctx.Controller.AddBody("MinuteReduction", Mathf.Max(1e-9f, 0.0003f * invTimeScaleSq), 0.0f, 0.0f);
            ctx.Controller.Sim.MinuteReductionBody = minRedBody;
            GearCollider minRedWheelCol = ctx.Controller.AddCollider(new GearCollider(minRedBody, minRedPos.x, minRedPos.y, ctx.ZSecPinionPlane, rMinRedWheel * vs * 0.88f, rMinRedWheel * vs * 1.12f, ctx.GearHalfThick));
            GearCollider minRedPinionCol = ctx.Controller.AddCollider(new GearCollider(minRedBody, minRedPos.x, minRedPos.y, ctx.ZMinPlane, rMinRedPinion * vs * 0.88f, rMinRedPinion * vs * 1.12f, ctx.GearHalfThick));

            GameObject minRedObj = new GameObject("MinuteReduction");
            minRedObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(minRedObj.transform, Vector3.zero, rMinRedWheel * vs, 18, new Color(0.45f, 0.60f, 0.78f, 1.0f), L);
            WatchParts.AddGear(minRedObj.transform, new Vector3(0.0f, 0.0f, ctx.ZMinPlane - ctx.ZSecPinionPlane), rMinRedPinion * vs, 8, new Color(0.70f, 0.72f, 0.76f, 1.0f), L);
            WatchSlot minRedSlot = ctx.RegisterMovementSlot(
                minRedObj, "MinuteReduction", PartSpec.CompoundGear(WatchPartKind.Gear, rMinRedWheel * vs, 18, rMinRedPinion * vs, 8, 1), minRedBody,
                new Vector3(minRedPos.x, minRedPos.y, ctx.ZSecPinionPlane), Quaternion.identity, ctx.ZMinPlane - ctx.ZSecPinionPlane,
                new SpatialDisk(minRedPos.x, minRedPos.y, rMinRedWheel * vs, ctx.ZSecPinionPlane),
                new SpatialDisk(minRedPos.x, minRedPos.y, rMinRedPinion * vs, ctx.ZMinPlane)
            );
            ctx.Controller.BindSlotToBody(minRedBody, minRedSlot);

            minuteBody = ctx.Controller.AddBody("MinuteHand", Mathf.Max(1e-9f, 0.0005f * invTimeScaleSq), 0.0f, 0.0f);
            ctx.Controller.Sim.MinuteHandBody = minuteBody;

            minWheelCol = ctx.Controller.AddCollider(new GearCollider(minuteBody, 0.0f, 0.0f, ctx.ZMinPlane, rMinuteWheel * vs * 0.88f, rMinuteWheel * vs * 1.12f, ctx.GearHalfThick));
            GearCollider minPinionCol = ctx.Controller.AddCollider(new GearCollider(minuteBody, 0.0f, 0.0f, ctx.ZMinPinionPlane, rMinPinion * vs * 0.88f, rMinPinion * vs * 1.12f, ctx.GearHalfThick));

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint { GearA = secondBody, GearB = minRedBody, RadiusA = 1.0f, RadiusB = 10.0f, Backlash = 0.0002f, ColliderA = secPinionCol, ColliderB = minRedWheelCol, IsChronographResetClutch = true });
            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint { GearA = minRedBody, GearB = minuteBody, RadiusA = 1.0f, RadiusB = 6.0f, Backlash = 0.0002f, ColliderA = minRedPinionCol, ColliderB = minWheelCol, IsCannonPinionClutch = true, IsChronographResetClutch = true });

            GameObject minuteWheelObj = new GameObject("MinuteWheel");
            minuteWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(minuteWheelObj.transform, Vector3.zero, rMinuteWheel * vs, 18, new Color(0.55f, 0.70f, 0.85f, 1.0f), L);
            WatchParts.AddGear(minuteWheelObj.transform, new Vector3(0.0f, 0.0f, ctx.ZMinPinionPlane - ctx.ZMinPlane), rMinPinion * vs, 8, new Color(0.72f, 0.72f, 0.76f, 1.0f), L);
            WatchSlot minuteWheelSlot = ctx.RegisterMovementSlot(
                minuteWheelObj, "MinuteWheel", PartSpec.Unique(WatchPartKind.Gear, "MinuteWheel"), minuteBody,
                new Vector3(0.0f, 0.0f, ctx.ZMinPlane), Quaternion.identity, ctx.ZMinPinionPlane - ctx.ZMinPlane,
                new SpatialDisk(0.0f, 0.0f, rMinuteWheel * vs, ctx.ZMinPlane),
                new SpatialDisk(0.0f, 0.0f, rMinPinion * vs, ctx.ZMinPinionPlane)
            );
            ctx.Controller.BindSlotToBody(minuteBody, minuteWheelSlot);

            RotationalBody hourRedBody = ctx.Controller.AddBody("HourReduction", Mathf.Max(1e-9f, 0.0004f * invTimeScaleSq), 0.0f, 0.0f);
            ctx.Controller.Sim.HourReductionBody = hourRedBody;
            GearCollider hourRedWheelCol = ctx.Controller.AddCollider(new GearCollider(hourRedBody, hourRedPos.x, hourRedPos.y, ctx.ZMinPinionPlane, rHourRedWheel * vs * 0.88f, rHourRedWheel * vs * 1.12f, ctx.GearHalfThick));
            GearCollider hourRedPinionCol = ctx.Controller.AddCollider(new GearCollider(hourRedBody, hourRedPos.x, hourRedPos.y, ctx.ZHourPlane, rHourRedPinion * vs * 0.88f, rHourRedPinion * vs * 1.12f, ctx.GearHalfThick));

            GameObject hourRedObj = new GameObject("HourReduction");
            hourRedObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(hourRedObj.transform, Vector3.zero, rHourRedWheel * vs, 16, new Color(0.48f, 0.72f, 0.46f, 1.0f), L);
            WatchParts.AddGear(hourRedObj.transform, new Vector3(0.0f, 0.0f, ctx.ZHourPlane - ctx.ZMinPinionPlane), rHourRedPinion * vs, 8, new Color(0.70f, 0.72f, 0.76f, 1.0f), L);
            WatchSlot hourRedSlot = ctx.RegisterMovementSlot(
                hourRedObj, "HourReduction", PartSpec.CompoundGear(WatchPartKind.Gear, rHourRedWheel * vs, 16, rHourRedPinion * vs, 8, 1), hourRedBody,
                new Vector3(hourRedPos.x, hourRedPos.y, ctx.ZMinPinionPlane), Quaternion.identity, ctx.ZHourPlane - ctx.ZMinPinionPlane,
                new SpatialDisk(hourRedPos.x, hourRedPos.y, rHourRedWheel * vs, ctx.ZMinPinionPlane),
                new SpatialDisk(hourRedPos.x, hourRedPos.y, rHourRedPinion * vs, ctx.ZHourPlane)
            );
            ctx.Controller.BindSlotToBody(hourRedBody, hourRedSlot);

            RotationalBody hourBody = ctx.Controller.AddBody("HourHand", Mathf.Max(1e-9f, 0.001f * invTimeScaleSq), 0.0f, 0.0f);
            ctx.Controller.Sim.HourHandBody = hourBody;
            GearCollider hourWheelCol = ctx.Controller.AddCollider(new GearCollider(hourBody, 0.0f, 0.0f, ctx.ZHourPlane, rHourWheel * vs * 0.88f, rHourWheel * vs * 1.12f, ctx.GearHalfThick));

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint { GearA = minuteBody, GearB = hourRedBody, RadiusA = 1.0f, RadiusB = 4.0f, Backlash = 0.0002f, ColliderA = minPinionCol, ColliderB = hourRedWheelCol, IsChronographResetClutch = true });
            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint { GearA = hourRedBody, GearB = hourBody, RadiusA = 1.0f, RadiusB = 3.0f, Backlash = 0.0002f, ColliderA = hourRedPinionCol, ColliderB = hourWheelCol, IsChronographResetClutch = true });

            GameObject hourWheelObj = new GameObject("HourWheel");
            hourWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(hourWheelObj.transform, Vector3.zero, rHourWheel * vs, 16, new Color(0.60f, 0.82f, 0.55f, 1.0f), L);
            hourWheelTf = hourWheelObj.transform;
            hourWheelSlot = ctx.RegisterMovementSlot(
                hourWheelObj, "HourWheel", PartSpec.Unique(WatchPartKind.Gear, "HourWheel"), hourBody,
                new Vector3(0.0f, 0.0f, ctx.ZHourPlane), Quaternion.identity, 0.0f,
                new SpatialDisk(0.0f, 0.0f, rHourWheel * vs, ctx.ZHourPlane)
            );
            ctx.Controller.BindSlotToBody(hourBody, hourWheelSlot);
        }

        private static void BuildArbors(WatchBuildContext ctx, Vector3 minRedPos, Vector3 hourRedPos)
        {
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, ctx.Plan.BarrelPos.x, ctx.Plan.BarrelPos.y, ctx.ZMainplate, ctx.ZPlane0, ctx.LayerSpacing, 0.105f);
            for (int i = 0; i < ctx.Plan.Stages.Count; i++)
            {
                TrainStagePlan st = ctx.Plan.Stages[i];
                WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, st.Pos.x, st.Pos.y, ctx.ZMainplate, Mathf.Min(st.ZPinion, st.ZWheel), ctx.LayerSpacing, 0.080f);
            }
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, ctx.Plan.EscapePos.x, ctx.Plan.EscapePos.y, ctx.ZMainplate, ctx.ZSecPlane, ctx.LayerSpacing, 0.075f);
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, ctx.Plan.ForkPos.x, ctx.Plan.ForkPos.y, ctx.ZMainplate, ctx.Plan.ForkPos.z, ctx.LayerSpacing, 0.060f);
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, ctx.Plan.BalancePos.x, ctx.Plan.BalancePos.y, ctx.ZMainplate, ctx.Plan.ZBalance, ctx.LayerSpacing, 0.070f);
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, minRedPos.x, minRedPos.y, ctx.ZMainplate, ctx.ZMinPlane, ctx.LayerSpacing, 0.070f);
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, hourRedPos.x, hourRedPos.y, ctx.ZMainplate, ctx.ZHourPlane, ctx.LayerSpacing, 0.070f);
        }

        private static void BuildHandsAndWireGraph(WatchBuildContext ctx, WatchSlot dialSlot, bool startRemoved)
        {
            float handMaxRadius = ctx.CaseRadius * 0.84f;
            float alarmLen = handMaxRadius * 0.44f;
            float hourLen = handMaxRadius * 0.55f;
            float minLen = handMaxRadius * 0.80f;
            float secLen = handMaxRadius * 0.90f;

            Color mainHandColor = ctx.Config.Type == WatchType.Stopwatch
                ? new Color(0.92f, 0.92f, 0.95f, 1.0f)
                : new Color(0.10f, 0.10f, 0.12f, 1.0f);

            WatchSlot BuildAndBindHand(string name, WatchPartKind kind, RotationalBody body, float len, float width, float z, Color color)
            {
                Transform handTf = WatchParts.BuildHand(ctx.Root, name, len, width, z, color);
                WatchSlot slot = ctx.CreateSlotWithPart(
                    handTf.gameObject, name, PartSpec.Unique(kind, name),
                    new Vector3(0.0f, 0.0f, z), Quaternion.identity,
                    ctx.LeftTray, 0.32f, len + 0.12f, new Vector3(0.0f, len * 0.42f, 0.0f),
                    markerRadius: 0.22f, startRemoved: startRemoved, alignUprightOnTray: true
                );
                ctx.Controller.BindSlotToBody(body, slot);
                return slot;
            }

            WatchSlot alarmHandSlot = ctx.Config.Type == WatchType.AlarmClock
                ? BuildAndBindHand("AlarmHand", WatchPartKind.AlarmHand, ctx.Controller.Sim.AlarmWheelBody, alarmLen, 0.065f, ctx.ZAlarmHand, new Color(0.90f, 0.56f, 0.14f, 1.0f))
                : null;

            WatchSlot hourHandSlot = BuildAndBindHand("HourHand", WatchPartKind.Hand, ctx.Controller.Sim.HourHandBody, hourLen, 0.10f, ctx.ZHourHand, mainHandColor);
            WatchSlot minuteHandSlot = BuildAndBindHand("MinuteHand", WatchPartKind.Hand, ctx.Controller.Sim.MinuteHandBody, minLen, 0.07f, ctx.ZMinuteHand, mainHandColor);
            WatchSlot secondHandSlot = BuildAndBindHand("SecondHand", WatchPartKind.Hand, ctx.Controller.Sim.SecondHandBody, secLen, 0.03f, ctx.ZSecondHand, new Color(0.84f, 0.16f, 0.16f, 1.0f));

            GameObject handCapRoot = new GameObject("HandCap");
            handCapRoot.transform.SetParent(ctx.Root, false);

            GameObject capMesh = WatchParts.CreatePrimitive(
                handCapRoot.transform, PrimitiveType.Cylinder,
                Vector3.zero, Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.18f, 0.016f, 0.18f),
                ctx.Config.AccentColor, "HandCapMesh", keepCollider: false
            );
            capMesh.AddComponent<BoxCollider>().size = new Vector3(1.35f, 2.0f, 1.35f);

            WatchSlot handCapSlot = ctx.CreateSlotWithPart(
                handCapRoot, "HandCap", PartSpec.Simple(WatchPartKind.HandCap),
                new Vector3(0.0f, 0.0f, ctx.ZHandCap), Quaternion.identity,
                ctx.LeftTray, 0.32f, 0.32f,
                markerRadius: 0.16f, startRemoved: startRemoved,
                spinWhileRemoving: true, spinDegrees: 540.0f
            );

            secondHandSlot.AddBlocker(handCapSlot);
            minuteHandSlot.AddBlocker(secondHandSlot);
            hourHandSlot.AddBlocker(minuteHandSlot);

            if (alarmHandSlot != null)
            {
                alarmHandSlot.AddBlocker(hourHandSlot);
                dialSlot.AddBlocker(alarmHandSlot);
            }
            else
            {
                dialSlot.AddBlocker(hourHandSlot);
            }

            for (int i = 0; i < ctx.SpatialRecords.Count; i++)
            {
                ctx.SpatialRecords[i].Slot.AddBlocker(dialSlot);
            }

            ctx.WireSpatialBlockers();
        }

        private static void ComputeSectorBounds(float startAngle, float endAngle, float innerR, float outerR, out Vector2 center, out Vector2 size)
        {
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;

            const int samples = 16;
            for (int i = 0; i <= samples; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, (float)i / samples);
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);

                float x0 = cos * innerR, y0 = sin * innerR;
                float x1 = cos * outerR, y1 = sin * outerR;

                minX = Mathf.Min(minX, x0, x1);
                maxX = Mathf.Max(maxX, x0, x1);
                minY = Mathf.Min(minY, y0, y1);
                maxY = Mathf.Max(maxY, y0, y1);
            }

            center = new Vector2(0.5f * (minX + maxX), 0.5f * (minY + maxY));
            size = new Vector2((maxX - minX) + 0.12f, (maxY - minY) + 0.12f);
        }

        private static void SpawnStrategicPillars(WatchBuildContext ctx)
        {
            const float pillarRadius = 0.085f;
            List<Vector3> spawnedPositions = new List<Vector3>();
            int spawned = 0;
            int targetCount = ctx.Config.PillarCount;

            bool TryPlacePillar(float px, float py, float targetZ, float minPillarSpacing)
            {
                if (!WatchLayoutSolver.IsInsideCase(px, py, pillarRadius + 0.05f, ctx.InnerLimit)) return false;

                for (int k = 0; k < spawnedPositions.Count; k++)
                {
                    float pdx = px - spawnedPositions[k].x;
                    float pdy = py - spawnedPositions[k].y;
                    if (pdx * pdx + pdy * pdy < minPillarSpacing * minPillarSpacing) return false;
                }

                float uncoveredTop = Mathf.Max(ctx.ZTopPlateMax, targetZ - ctx.LayerSpacing * 0.45f);
                float zCeil = WatchLayoutSolver.FindRoofFromBase(ctx.PlateRegions, px, py, ctx.ZMainplate, uncoveredTop);
                float zFloor = ctx.ZMainplate;
                if (zFloor - zCeil < ctx.LayerSpacing * 0.40f) return false;

                for (int d = 0; d < ctx.Plan.PlacedDisks.Count; d++)
                {
                    PlacedDisk disk = ctx.Plan.PlacedDisks[d];
                    if (disk.Z < zCeil - ctx.LayerSpacing * 0.35f || disk.Z > zFloor + ctx.LayerSpacing * 0.35f) continue;

                    float gdx = px - disk.X;
                    float gdy = py - disk.Y;
                    float minClear = disk.Radius + pillarRadius + 0.045f;
                    if (gdx * gdx + gdy * gdy < minClear * minClear) return false;
                }

                float bdx = px - ctx.Plan.BalancePos.x;
                float bdy = py - ctx.Plan.BalancePos.y;
                if (bdx * bdx + bdy * bdy < 0.68f * 0.68f) return false;
                if (px * px + py * py < 0.42f * 0.42f) return false;

                float pillarHalfH = 0.5f * (zFloor - zCeil);
                Vector3 pillarPos = new Vector3(px, py, 0.5f * (zFloor + zCeil));

                ctx.Controller.Sim.Pillars.Add(new StaticPillar(px, py, zCeil, zFloor, pillarRadius));
                WatchParts.CreatePrimitive(
                    ctx.StaticParts, PrimitiveType.Cylinder,
                    pillarPos, Quaternion.Euler(90.0f, 0.0f, 0.0f),
                    new Vector3(pillarRadius * 2.0f, pillarHalfH, pillarRadius * 2.0f),
                    new Color(0.58f, 0.58f, 0.64f, 1.0f), "StrategicPillar", keepCollider: true
                );
                WatchParts.AddBaseBushing(ctx.StaticParts, px, py, ctx.ZMainplate, pillarRadius * 1.45f, ctx.LayerSpacing);

                spawnedPositions.Add(pillarPos);
                spawned++;
                return true;
            }

            float[] sides = { 1.0f, -1.0f };
            for (int m = 0; m < ctx.Plan.MeshPairs.Count && spawned < targetCount; m++)
            {
                MeshPairInfo mp = ctx.Plan.MeshPairs[m];
                float dx = mp.Bx - mp.Ax;
                float dy = mp.By - mp.Ay;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < 0.001f) continue;

                float ux = dx / dist, uy = dy / dist;
                float nx = -uy, ny = ux;
                float mx = mp.Ax + ux * mp.RA, my = mp.Ay + uy * mp.RA;

                for (int s = 0; s < 2 && spawned < targetCount; s++)
                {
                    for (float offset = 0.14f; offset <= 0.85f; offset += 0.04f)
                    {
                        if (TryPlacePillar(mx + nx * (sides[s] * offset), my + ny * (sides[s] * offset), mp.Z, 0.28f)) break;
                    }
                }
            }

            for (int attempt = 0; attempt < targetCount * 50 && spawned < targetCount; attempt++)
            {
                float px, py, targetZ;
                if (attempt % 2 == 0 && ctx.Plan.PlacedDisks.Count > 0)
                {
                    PlacedDisk disk = ctx.Plan.PlacedDisks[(int)(ctx.Rng.NextUInt() % (uint)ctx.Plan.PlacedDisks.Count)];
                    float ang = ctx.Rng.Range(0.0f, 2.0f * Mathf.PI);
                    float rad = disk.Radius + pillarRadius + ctx.Rng.Range(0.055f, 0.18f);
                    px = disk.X + Mathf.Cos(ang) * rad;
                    py = disk.Y + Mathf.Sin(ang) * rad;
                    targetZ = disk.Z;
                }
                else
                {
                    float ang = ctx.Rng.Range(0.0f, 2.0f * Mathf.PI);
                    float rad = ctx.Rng.Range(0.50f, ctx.InnerLimit - pillarRadius - 0.06f);
                    px = Mathf.Cos(ang) * rad;
                    py = Mathf.Sin(ang) * rad;
                    targetZ = ctx.Rng.Range(ctx.ZTopPlateMax + ctx.LayerSpacing * 0.5f, ctx.ZMainplate - ctx.LayerSpacing * 0.5f);
                }

                TryPlacePillar(px, py, targetZ, 0.24f);
            }
        }

        private static void ApplyProceduralDamage(WatchBuildContext ctx)
        {
            int targetBroken = ctx.Config.BrokenPartCount;
            if (targetBroken <= 0) return;

            List<WatchSlot> candidates = new List<WatchSlot>();
            IReadOnlyList<WatchSlot> allSlots = ctx.Controller.Slots;

            for (int i = 0; i < allSlots.Count; i++)
            {
                WatchSlot slot = allSlots[i];
                if (slot == null || slot.InstalledPart == null) continue;

                WatchPartKind k = slot.Kind;
                if (k == WatchPartKind.Screw
                    || k == WatchPartKind.HandCap
                    || k == WatchPartKind.Hand
                    || k == WatchPartKind.AlarmHand
                    || k == WatchPartKind.Dial
                    || k == WatchPartKind.SectorPlate)
                {
                    continue;
                }

                if (slot.SlotName == "HourWheel" || slot.SlotName == "HourReduction")
                {
                    continue;
                }

                candidates.Add(slot);
            }

            int count = Mathf.Min(targetBroken, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int pickIdx = (int)(ctx.Rng.NextUInt() % (uint)candidates.Count);
                WatchSlot slot = candidates[pickIdx];
                candidates.RemoveAt(pickIdx);

                PartDamageKind damage = PickDamageForSlot(slot, ctx.Rng);
                float gapAngle = ctx.Rng.Range(0.0f, 2.0f * Mathf.PI);
                float gapHalfArc = 0.58f;

                slot.InstalledPart.SetDamage(damage, gapAngle, gapHalfArc);
                Debug.Log($"[Fault] {slot.SlotName} spawned with {PartDamageUtil.GetDisplayLabel(damage)}");
            }
        }

        //private static void ApplyProceduralDamage(WatchBuildContext ctx)
        //{
        //    const string testSlotName = "Crown";
        //    const PartDamageKind testDamage = PartDamageKind.LooseMechanism;
        //    const float testGapAngle = -1.5f;
        //    const float testGapHalfArc = 0.3f;

        //    IReadOnlyList<WatchSlot> allSlots = ctx.Controller.Slots;
        //    bool found = false;

        //    for (int i = 0; i < allSlots.Count; i++)
        //    {
        //        WatchSlot slot = allSlots[i];
        //        if (slot == null || slot.InstalledPart == null) continue;

        //        if (slot.SlotName == testSlotName)
        //        {
        //            slot.InstalledPart.SetDamage(testDamage, testGapAngle, testGapHalfArc);
        //            Debug.Log($"[Test Fault] {slot.SlotName} spawned with {PartDamageUtil.GetDisplayLabel(testDamage)}");
        //            found = true;
        //            break;
        //        }
        //    }

        //    if (!found)
        //    {
        //        Debug.LogWarning($"[Test Fault] Could not find slot named '{testSlotName}'");
        //    }
        //}

        private static PartDamageKind PickDamageForSlot(WatchSlot slot, WatchRng rng)
        {
            string name = slot.SlotName;
            if (name.Contains("MainspringBarrel") || slot.Kind == WatchPartKind.BalanceWheel)
            {
                uint r = rng.NextUInt() % 3u;
                return r == 0 ? PartDamageKind.SnappedSpring : (r == 1 ? PartDamageKind.BentPivot : PartDamageKind.DryBearing);
            }

            switch (slot.Kind)
            {
                case WatchPartKind.Gear:
                case WatchPartKind.WindingGear:
                case WatchPartKind.SettingGear:
                case WatchPartKind.AlarmGear:
                    {
                        uint r = rng.NextUInt() % 3u;
                        return r == 0 ? PartDamageKind.MissingTeeth : (r == 1 ? PartDamageKind.BentPivot : PartDamageKind.DryBearing);
                    }

                case WatchPartKind.PalletFork:
                    return (rng.NextUInt() % 2u) == 0 ? PartDamageKind.BentPivot : PartDamageKind.DryBearing;

                default:
                    return PartDamageKind.LooseMechanism;
            }
        }
    }
}