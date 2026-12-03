using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class WatchComplicationBuilder
    {
        public static KeylessWorksMechanism BuildKeylessWorks(
                    WatchBuildContext ctx,
                    RotationalBody minuteBody,
                    GearCollider minWheelCol,
                    float rMinWheelWorld)
        {
            KeylessWorksMechanism keyless = ctx.Controller.AddMechanism<KeylessWorksMechanism>();
            keyless.ConfigureCrown(
                ctx.Exterior.CrownTf,
                ctx.Exterior.CrownSlot,
                ctx.Exterior.CrownPushedPos,
                ctx.Exterior.CrownSpinAxis,
                supportsTimeSetting: ctx.Config.Type != WatchType.Stopwatch
            );

            float zWinding = -ctx.LayerSpacing * 0.32f;
            float gearL = ctx.LayerSpacing * 0.55f;
            float windingHalfThick = ctx.GearHalfThick * 0.72f;

            Vector2 outDir2D = new Vector2(ctx.Exterior.CrownSpinAxis.x, ctx.Exterior.CrownSpinAxis.y).normalized;
            Vector2 crownWheel2D = outDir2D * (ctx.InnerLimit - 0.34f);
            Vector2 ratchet2D = new Vector2(ctx.Plan.BarrelPos.x, ctx.Plan.BarrelPos.y);

            float rRatchet = ctx.Plan.RBarrel * 0.56f * ctx.VisualScale;
            float dist = Vector2.Distance(crownWheel2D, ratchet2D);

            float rCrownWheel = Mathf.Clamp(dist - rRatchet, 0.14f, 0.24f);
            if (dist < rRatchet + rCrownWheel)
            {
                Vector2 away = dist > 0.001f ? (crownWheel2D - ratchet2D) / dist : outDir2D;
                crownWheel2D = ratchet2D + away * (rRatchet + rCrownWheel);
                dist = rRatchet + rCrownWheel;
            }

            Color steelColor = new Color(0.66f, 0.69f, 0.75f, 1.0f);
            Color transColor = new Color(0.56f, 0.60f, 0.68f, 1.0f);
            Color ratchetColor = new Color(0.76f, 0.78f, 0.83f, 1.0f);

            List<WatchSlot> windingSlots = new List<WatchSlot>();

            WatchSlot AddPhysicsWindingGear(
                string name, Vector2 pos2D, float radius, int teeth, Color color,
                float inertia, out RotationalBody body, out GearCollider col)
            {
                body = ctx.Controller.AddBody(name, inertia, 0.004f, 0.0006f);
                col = ctx.Controller.AddCollider(new GearCollider(
                    body, pos2D.x, pos2D.y, zWinding,
                    radius * 0.88f, radius * 1.12f, windingHalfThick
                ));

                GameObject gearObj = new GameObject(name);
                gearObj.transform.SetParent(ctx.Root, false);
                WatchParts.AddGear(gearObj.transform, Vector3.zero, radius, teeth, color, gearL);

                WatchSlot slot = ctx.RegisterMovementSlot(
                    gearObj, name, PartSpec.SingleGear(WatchPartKind.WindingGear, radius, teeth), body,
                    new Vector3(pos2D.x, pos2D.y, zWinding), Quaternion.identity, 0.0f,
                    new SpatialDisk(pos2D.x, pos2D.y, radius, zWinding)
                );
                ctx.Controller.BindSlotToBody(body, slot);
                windingSlots.Add(slot);
                return slot;
            }

            AddPhysicsWindingGear("CrownWheel", crownWheel2D, rCrownWheel, 12, steelColor, 0.0020f, out RotationalBody crownBody, out GearCollider crownCol);
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, crownWheel2D.x, crownWheel2D.y, ctx.ZMainplate, zWinding, ctx.LayerSpacing, 0.055f);

            RotationalBody prevBody = crownBody;
            GearCollider prevCol = crownCol;
            float prevR = rCrownWheel;
            float prevRatio = 1.0f;
            float gap = dist - rCrownWheel - rRatchet;

            if (gap > 0.04f)
            {
                int count = Mathf.Clamp(Mathf.CeilToInt(gap / 0.48f), 1, 4);
                float rTrans = gap / (2.0f * count);
                Vector2 dir = (ratchet2D - crownWheel2D) / dist;

                for (int k = 0; k < count; k++)
                {
                    Vector2 pos2D = crownWheel2D + dir * (rCrownWheel + rTrans * (2 * k + 1));
                    float ratio = -prevRatio * (prevR / rTrans);
                    int teeth = Mathf.Clamp(Mathf.RoundToInt(rTrans * 56.0f), 10, 22);

                    AddPhysicsWindingGear($"WindingTransmission_{k}", pos2D, rTrans, teeth, transColor, 0.0015f, out RotationalBody transBody, out GearCollider transCol);
                    WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, pos2D.x, pos2D.y, ctx.ZMainplate, zWinding, ctx.LayerSpacing, 0.050f);

                    ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
                    {
                        GearA = prevBody,
                        GearB = transBody,
                        RadiusA = prevR,
                        RadiusB = rTrans,
                        Backlash = 0.002f,
                        ColliderA = prevCol,
                        ColliderB = transCol,
                        IsWindingMesh = true,
                        IsEnabled = true
                    });

                    prevBody = transBody;
                    prevCol = transCol;
                    prevR = rTrans;
                    prevRatio = ratio;
                }
            }

            float ratchetRatio = -prevRatio * (prevR / rRatchet);
            AddPhysicsWindingGear("RatchetWheel", ratchet2D, rRatchet, 24, ratchetColor, 0.0030f, out RotationalBody ratchetBody, out GearCollider ratchetCol);

            ctx.Controller.Sim.Meshes.Add(new GearMeshConstraint
            {
                GearA = prevBody,
                GearB = ratchetBody,
                RadiusA = prevR,
                RadiusB = rRatchet,
                Backlash = 0.002f,
                ColliderA = prevCol,
                ColliderB = ratchetCol,
                IsWindingMesh = true,
                IsEnabled = true
            });

            ctx.Controller.Sim.WindingDriveBody = crownBody;
            float ratchetWindDir = ratchetRatio >= 0.0f ? 1.0f : -1.0f;
            RatchetClickCoupling coupling = new RatchetClickCoupling(ratchetBody, ctx.Controller.Mainspring, ratchetWindDir, windScale: 1.0f);
            ctx.Controller.Sim.RatchetCoupling = coupling;

            float crownRadPerRatchetRad = 1.0f / Mathf.Max(0.05f, Mathf.Abs(ratchetRatio));
            keyless.ConfigureWinding(windingSlots, crownRadPerRatchetRad, coupling);

            Vector2 toCrown = dist > 0.001f ? (crownWheel2D - ratchet2D) / dist : Vector2.right;
            Vector2 perp = new Vector2(-toCrown.y, toCrown.x);
            Vector2 pawlPos = ratchet2D + perp * (rRatchet + 0.065f);
            float pawlAngleDeg = Mathf.Atan2(toCrown.y, toCrown.x) * Mathf.Rad2Deg;

            GameObject pawlObj = new GameObject("ClickPawl");
            pawlObj.transform.SetParent(ctx.Root, false);
            pawlObj.transform.localPosition = new Vector3(pawlPos.x, pawlPos.y, zWinding);
            pawlObj.transform.localRotation = Quaternion.Euler(0.0f, 0.0f, pawlAngleDeg);

            WatchParts.CreatePrimitive(
                pawlObj.transform, PrimitiveType.Cube,
                new Vector3(0.07f, -0.02f, 0.0f), Quaternion.Euler(0.0f, 0.0f, -18.0f),
                new Vector3(0.20f, 0.045f, gearL * 0.35f),
                new Color(0.82f, 0.84f, 0.88f, 1.0f), "ClickArm", keepCollider: false
            );
            WatchParts.CreatePrimitive(
                pawlObj.transform, PrimitiveType.Cylinder,
                Vector3.zero, Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.075f, gearL * 0.25f, 0.075f),
                new Color(0.18f, 0.32f, 0.62f, 1.0f), "ClickScrew", keepCollider: false
            );
            keyless.SetClickPawl(pawlObj.transform, pawlAngleDeg);

            if (ctx.Config.Type != WatchType.Stopwatch)
            {
                List<WatchSlot> settingGears = ctx.BuildLinearGearChain(
                    "SettingGear", WatchPartKind.SettingGear, outDir2D,
                    ctx.ZMinPlane, new Color(0.42f, 0.54f, 0.72f, 1.0f), 0.002f,
                    minuteBody, minWheelCol, rMinWheelWorld,
                    isSettingMesh: true, startEnabled: false, resyncPhase: false,
                    out RotationalBody driveBody, out float drivePerMinRad
                );
                ctx.Controller.Sim.SettingDriveBody = driveBody;
                keyless.ConfigureTimeSetting(settingGears, drivePerMinRad);
            }

            return keyless;
        }

        public static StopwatchMechanism BuildStopwatch(
            WatchBuildContext ctx,
            Transform hourWheelTf,
            float rBalanceWorld)
        {
            StopwatchMechanism stopwatch = ctx.Controller.AddMechanism<StopwatchMechanism>();
            stopwatch.ConfigurePushers(
                ctx.Exterior.StartStopPusherTf, ctx.Exterior.StartStopRestPos, ctx.Exterior.StartStopPressDir,
                ctx.Exterior.ResetPusherTf, ctx.Exterior.ResetRestPos, ctx.Exterior.ResetPressDir
            );

            float leverThick = ctx.LayerSpacing * 0.28f;

            Vector2 bal2D = new Vector2(ctx.Plan.BalancePos.x, ctx.Plan.BalancePos.y);
            Vector2 toCenter = bal2D.sqrMagnitude > 0.001f ? -bal2D.normalized : Vector2.left;
            Vector2 perp = new Vector2(-toCenter.y, toCenter.x);
            Vector2 brakePivot2D = bal2D + toCenter * (rBalanceWorld + 0.16f) + perp * 0.18f;
            if (brakePivot2D.magnitude > ctx.InnerLimit - 0.12f)
            {
                brakePivot2D = brakePivot2D.normalized * (ctx.InnerLimit - 0.12f);
            }

            Vector2 toRim = (bal2D - brakePivot2D).normalized;
            Quaternion brakeBaseRot = Quaternion.Euler(0.0f, 0.0f, Mathf.Atan2(toRim.y, toRim.x) * Mathf.Rad2Deg);

            GameObject brakeObj = new GameObject("ChronographBrakeLever");
            brakeObj.transform.SetParent(ctx.Root, false);

            WatchParts.CreatePrimitive(
                brakeObj.transform, PrimitiveType.Cube,
                new Vector3(0.22f, 0.0f, 0.0f), Quaternion.identity,
                new Vector3(0.44f, 0.065f, leverThick),
                new Color(0.28f, 0.72f, 0.42f, 1.0f), "BrakeArm"
            );
            WatchParts.CreatePrimitive(
                brakeObj.transform, PrimitiveType.Cylinder,
                new Vector3(0.42f, 0.0f, 0.0f), Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.09f, leverThick * 0.65f, 0.09f),
                new Color(0.85f, 0.22f, 0.22f, 1.0f), "BrakePad", keepCollider: false
            );

            WatchSlot brakeSlot = ctx.RegisterMovementSlot(
                brakeObj, "ChronographBrakeLever", PartSpec.Unique(WatchPartKind.ChronographLever, "BrakeLever"), null,
                new Vector3(brakePivot2D.x, brakePivot2D.y, ctx.Plan.ZBalance), brakeBaseRot, 0.0f,
                new SpatialDisk(brakePivot2D.x, brakePivot2D.y, 0.24f, ctx.Plan.ZBalance)
            );
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, brakePivot2D.x, brakePivot2D.y, ctx.ZMainplate, ctx.Plan.ZBalance, ctx.LayerSpacing, 0.050f);

            float zColumnPlane = ctx.Plan.ZBalance - ctx.LayerSpacing * 0.22f;
            GameObject colWheelObj = new GameObject("ColumnWheel");
            colWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(colWheelObj.transform, Vector3.zero, 0.14f, 8, new Color(0.32f, 0.56f, 0.78f, 1.0f), ctx.LayerSpacing * 0.55f);

            WatchSlot colWheelSlot = ctx.RegisterMovementSlot(
                colWheelObj, "ColumnWheel", PartSpec.Unique(WatchPartKind.ChronographLever, "ColumnWheel"), null,
                new Vector3(brakePivot2D.x, brakePivot2D.y, zColumnPlane), Quaternion.identity, 0.0f,
                new SpatialDisk(brakePivot2D.x, brakePivot2D.y, 0.15f, zColumnPlane)
            );

            float startAng = 58.0f * Mathf.Deg2Rad;
            Vector2 startWall2D = new Vector2(Mathf.Cos(startAng), Mathf.Sin(startAng)) * ctx.InnerLimit;
            WatchSlot startLinkSlot = ctx.BuildLinkageRod(
                "StartStopLinkage", "StartStopRod", WatchPartKind.ChronographLever,
                startWall2D, brakePivot2D, 0.12f, zColumnPlane,
                0.062f, leverThick, new Color(0.56f, 0.74f, 0.62f, 1.0f), "StartStopHook",
                out Vector3 startLinkDir
            );

            float zHammer = ctx.ZHourPlane - ctx.LayerSpacing * 0.30f;
            WatchParts.CreatePrimitive(
                hourWheelTf, PrimitiveType.Cylinder,
                new Vector3(0.035f, 0.0f, -ctx.LayerSpacing * 0.30f), Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.20f, leverThick * 0.55f, 0.16f),
                new Color(0.82f, 0.76f, 0.38f, 1.0f), "HeartCam", keepCollider: false
            );

            float resetAng = 122.0f * Mathf.Deg2Rad;
            Vector2 resetWall2D = new Vector2(Mathf.Cos(resetAng), Mathf.Sin(resetAng)) * ctx.InnerLimit;
            Vector2 hammerPivot2D = new Vector2(Mathf.Cos(resetAng), Mathf.Sin(resetAng)) * 0.68f;
            Vector2 toCam = -hammerPivot2D.normalized;
            Quaternion hammerBaseRot = Quaternion.Euler(0.0f, 0.0f, Mathf.Atan2(toCam.y, toCam.x) * Mathf.Rad2Deg);

            GameObject hammerObj = new GameObject("ResetHammer");
            hammerObj.transform.SetParent(ctx.Root, false);

            WatchParts.CreatePrimitive(
                hammerObj.transform, PrimitiveType.Cube,
                new Vector3(0.28f, 0.0f, 0.0f), Quaternion.identity,
                new Vector3(0.56f, 0.075f, leverThick),
                new Color(0.76f, 0.34f, 0.30f, 1.0f), "HammerArm"
            );
            WatchParts.CreatePrimitive(
                hammerObj.transform, PrimitiveType.Cube,
                new Vector3(0.56f, 0.0f, 0.0f), Quaternion.identity,
                new Vector3(0.11f, 0.18f, leverThick * 1.1f),
                new Color(0.85f, 0.87f, 0.92f, 1.0f), "HammerFace", keepCollider: false
            );

            WatchSlot hammerSlot = ctx.RegisterMovementSlot(
                hammerObj, "ResetHammer", PartSpec.Unique(WatchPartKind.ChronographLever, "ResetHammer"), null,
                new Vector3(hammerPivot2D.x, hammerPivot2D.y, zHammer), hammerBaseRot, 0.0f,
                new SpatialDisk(hammerPivot2D.x, hammerPivot2D.y, 0.28f, zHammer)
            );
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, hammerPivot2D.x, hammerPivot2D.y, ctx.ZMainplate, zHammer, ctx.LayerSpacing, 0.050f);

            WatchSlot resetLinkSlot = ctx.BuildLinkageRod(
                "ResetLinkage", "ResetRod", WatchPartKind.ChronographLever,
                resetWall2D, hammerPivot2D, 0.06f, zHammer,
                0.062f, leverThick, new Color(0.74f, 0.52f, 0.50f, 1.0f), "ResetTip",
                out Vector3 resetLinkDir
            );

            stopwatch.ConfigureInternalSlots(
                brakeSlot,
                startLinkSlot, startLinkDir,
                colWheelSlot,
                hammerSlot,
                resetLinkSlot, resetLinkDir
            );

            if (ctx.Config.StopwatchStartsPaused)
            {
                stopwatch.SetPaused(true, silent: true);
            }

            return stopwatch;
        }

        public static AlarmClockMechanism BuildAlarmClock(
            WatchBuildContext ctx,
            Transform hourWheelTf,
            WatchSlot hourWheelSlot,
            float rHourWheelWorld)
        {
            AlarmClockMechanism alarm = ctx.Controller.AddMechanism<AlarmClockMechanism>();
            alarm.ConfigureHardware(
                ctx.Exterior.AlarmHammerPivotTf,
                ctx.Exterior.SnoozeButtonTf, ctx.Exterior.SnoozeRestPos, ctx.Exterior.SnoozePressDir,
                ctx.Exterior.AlarmSetKnobTf, ctx.Exterior.AlarmSetKnobSlot,
                ctx.Config.AlarmSnoozeMinutes, ctx.Config.AlarmArmedByDefault
            );

            float rAlarmWheelWorld = 0.96f * ctx.VisualScale;
            float gearL = ctx.LayerSpacing * 0.72f;
            float leverThick = ctx.LayerSpacing * 0.28f;

            WatchParts.CreatePrimitive(
                hourWheelTf, PrimitiveType.Cube,
                new Vector3(0.0f, rHourWheelWorld * 0.82f, -ctx.LayerSpacing * 0.22f),
                Quaternion.identity,
                new Vector3(0.065f, 0.12f, leverThick * 0.9f),
                new Color(0.95f, 0.86f, 0.30f, 1.0f), "HourAlarmLug", keepCollider: false
            );

            float initialAlarmAngle = -WatchUtil.WrapAnglePos((ctx.Config.InitialAlarmHours / 12.0f) * 2.0f * Mathf.PI);
            RotationalBody alarmWheelBody = ctx.Controller.AddBody("AlarmWheel", 0.0006f, 0.006f, 0.001f);
            alarmWheelBody.Angle = initialAlarmAngle;
            ctx.Controller.Sim.AlarmWheelBody = alarmWheelBody;

            GearCollider alarmWheelCol = ctx.Controller.AddCollider(new GearCollider(
                alarmWheelBody, 0.0f, 0.0f, ctx.ZAlarmPlane,
                rAlarmWheelWorld * 0.88f, rAlarmWheelWorld * 1.12f, ctx.GearHalfThick
            ));

            GameObject alarmWheelObj = new GameObject("AlarmWheel");
            alarmWheelObj.transform.SetParent(ctx.Root, false);
            WatchParts.AddGear(alarmWheelObj.transform, Vector3.zero, rAlarmWheelWorld, 18, new Color(0.88f, 0.54f, 0.20f, 1.0f), gearL);
            WatchParts.CreatePrimitive(
                alarmWheelObj.transform, PrimitiveType.Cube,
                new Vector3(0.0f, rAlarmWheelWorld * 0.88f, -ctx.LayerSpacing * 0.20f),
                Quaternion.identity,
                new Vector3(0.085f, 0.14f, leverThick),
                new Color(0.95f, 0.26f, 0.20f, 1.0f), "AlarmCamNotch", keepCollider: false
            );

            WatchSlot alarmWheelSlot = ctx.RegisterMovementSlot(
                alarmWheelObj, "AlarmWheel", PartSpec.Unique(WatchPartKind.AlarmGear, "AlarmWheel"), alarmWheelBody,
                new Vector3(0.0f, 0.0f, ctx.ZAlarmPlane), Quaternion.identity, 0.0f,
                new SpatialDisk(0.0f, 0.0f, rAlarmWheelWorld, ctx.ZAlarmPlane)
            );
            ctx.Controller.BindSlotToBody(alarmWheelBody, alarmWheelSlot);

            List<WatchSlot> alarmSetGears = ctx.BuildLinearGearChain(
                "AlarmSetGear", WatchPartKind.AlarmGear, Vector2.left,
                ctx.ZAlarmPlane, new Color(0.84f, 0.44f, 0.22f, 1.0f), 0.003f,
                alarmWheelBody, alarmWheelCol, rAlarmWheelWorld,
                isSettingMesh: false, startEnabled: true, resyncPhase: true,
                out RotationalBody driveBody, out float drivePerAlarmRad
            );
            ctx.Controller.Sim.AlarmSetDriveBody = driveBody;

            float zLever = ctx.ZAlarmPlane - ctx.LayerSpacing * 0.24f;
            Vector2 leverPivot2D = new Vector2(0.42f, rAlarmWheelWorld + 0.34f);
            Vector2 toCam = -leverPivot2D.normalized;
            Quaternion leverBaseRot = Quaternion.Euler(0.0f, 0.0f, Mathf.Atan2(toCam.y, toCam.x) * Mathf.Rad2Deg);

            GameObject leverObj = new GameObject("AlarmReleaseLever");
            leverObj.transform.SetParent(ctx.Root, false);

            WatchParts.CreatePrimitive(
                leverObj.transform, PrimitiveType.Cube,
                new Vector3(0.24f, 0.0f, 0.0f), Quaternion.identity,
                new Vector3(0.48f, 0.065f, leverThick),
                new Color(0.86f, 0.68f, 0.26f, 1.0f), "ReleaseFollowerArm"
            );
            WatchParts.CreatePrimitive(
                leverObj.transform, PrimitiveType.Cylinder,
                new Vector3(0.46f, 0.0f, 0.0f), Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.085f, leverThick * 0.75f, 0.085f),
                new Color(0.92f, 0.18f, 0.22f, 1.0f), "CamDropPin", keepCollider: false
            );
            WatchParts.CreatePrimitive(
                leverObj.transform, PrimitiveType.Cube,
                new Vector3(-0.18f, 0.0f, 0.0f), Quaternion.identity,
                new Vector3(0.36f, 0.055f, leverThick),
                new Color(0.74f, 0.76f, 0.80f, 1.0f), "HammerReleaseTail", keepCollider: false
            );

            WatchSlot leverSlot = ctx.RegisterMovementSlot(
                leverObj, "AlarmReleaseLever", PartSpec.Unique(WatchPartKind.AlarmMechanism, "AlarmReleaseLever"), null,
                new Vector3(leverPivot2D.x, leverPivot2D.y, zLever), leverBaseRot, 0.0f,
                new SpatialDisk(leverPivot2D.x, leverPivot2D.y, 0.28f, zLever)
            );
            WatchParts.AddArbor(ctx.StaticParts, ctx.PlateRegions, leverPivot2D.x, leverPivot2D.y, ctx.ZMainplate, zLever, ctx.LayerSpacing, 0.050f);

            WatchSlot snoozeLinkSlot = ctx.BuildLinkageRod(
                "SnoozeLinkage", "SnoozeRod", WatchPartKind.AlarmMechanism,
                new Vector2(0.0f, ctx.InnerLimit), leverPivot2D, 0.06f, zLever,
                0.058f, leverThick, new Color(0.82f, 0.36f, 0.34f, 1.0f), null,
                out Vector3 snoozeDir
            );

            alarm.ConfigureInternalSlots(
                hourWheelSlot, alarmWheelSlot, alarmSetGears, drivePerAlarmRad,
                leverSlot, snoozeLinkSlot, snoozeDir
            );

            return alarm;
        }
    }
}