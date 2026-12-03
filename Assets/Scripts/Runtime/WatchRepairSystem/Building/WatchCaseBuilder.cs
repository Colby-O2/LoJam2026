using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public struct WatchExteriorHardware
    {
        public Transform CrownTf;
        public WatchSlot CrownSlot;
        public Vector3 CrownPushedPos;
        public Vector3 CrownSpinAxis;

        public Transform StartStopPusherTf;
        public Vector3 StartStopRestPos;
        public Vector3 StartStopPressDir;

        public Transform ResetPusherTf;
        public Vector3 ResetRestPos;
        public Vector3 ResetPressDir;

        public Transform AlarmHammerPivotTf;
        public Transform SnoozeButtonTf;
        public Vector3 SnoozeRestPos;
        public Vector3 SnoozePressDir;
        public Transform AlarmSetKnobTf;
        public WatchSlot AlarmSetKnobSlot;
    }

    public static class WatchCaseBuilder
    {
        public static WatchSlot BuildDialPanel(WatchBuildContext ctx, bool startRemoved)
        {
            GameObject dialObj = new GameObject("Dial");
            dialObj.transform.SetParent(ctx.Root, false);

            float dialRadius = ctx.CaseRadius * 0.90f;
            Color markerColor = ctx.Config.Type == WatchType.Stopwatch
                ? new Color(0.92f, 0.92f, 0.94f, 1.0f)
                : new Color(0.12f, 0.12f, 0.14f, 1.0f);

            WatchParts.CreatePrimitive(
                dialObj.transform, PrimitiveType.Cylinder,
                Vector3.zero, Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(dialRadius * 2.0f, 0.008f, dialRadius * 2.0f),
                ctx.Config.DialColor, "DialFace"
            );

            for (int i = 0; i < 12; i++)
            {
                float angle = (90.0f - i * 30.0f) * Mathf.Deg2Rad;
                bool isQuarter = i % 3 == 0;
                float len = isQuarter ? dialRadius * 0.18f : dialRadius * 0.10f;
                float width = isQuarter ? 0.09f : 0.05f;

                WatchParts.CreatePrimitive(
                    dialObj.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * (dialRadius - len * 0.7f), Mathf.Sin(angle) * (dialRadius - len * 0.7f), -0.013f),
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(len, width, 0.015f),
                    markerColor, "HourMarker", keepCollider: false
                );
            }

            float dialDiameter = dialRadius * 2.0f;
            return ctx.CreateSlotWithPart(
                dialObj, "Dial", PartSpec.Simple(WatchPartKind.Dial),
                new Vector3(0.0f, 0.0f, ctx.ZDial), Quaternion.identity,
                ctx.RightTray, dialDiameter, dialDiameter,
                markerRadius: 0.42f, startRemoved: startRemoved
            );
        }

        public static WatchSlot BuildSectorPlate(
            WatchBuildContext ctx,
            string plateName,
            float startAngle,
            float endAngle,
            float innerR,
            float outerR,
            float zPos,
            Color color,
            bool startRemoved,
            Vector2 sectorCenter,
            Vector2 sectorSize,
            List<WatchSlot> outScrews)
        {
            float arc = endAngle - startAngle;
            float layerSpacing = ctx.LayerSpacing;
            Vector3 installedPos = new Vector3(0.0f, 0.0f, zPos);

            GameObject panelObj = new GameObject(plateName);
            panelObj.transform.SetParent(ctx.Root, false);

            float bodyThick = layerSpacing * 0.18f;
            float halfThick = bodyThick * 0.5f;
            float bevelZ = -layerSpacing * 0.06f;
            float bevelThick = layerSpacing * 0.12f;
            float screwZ = -layerSpacing * 0.12f;

            ctx.PlateRegions.Add(new PlateRegion(startAngle, endAngle, innerR, outerR, zPos, halfThick));

            const int radialBands = 3;
            int steps = Mathf.Clamp((int)(arc / (9.0f * Mathf.Deg2Rad)), 4, 22);
            float dTheta = arc / steps;
            float totalRadial = outerR - innerR;
            float bandStep = totalRadial / radialBands;

            for (int b = 0; b < radialBands; b++)
            {
                float r0 = innerR + bandStep * b;
                float r1 = innerR + bandStep * (b + 1);
                float rMid = 0.5f * (r0 + r1);
                float bandDepth = (r1 - r0) + 0.025f;
                float chordWidth = 2.0f * r1 * Mathf.Sin(dTheta * 0.5f) * 1.06f;

                for (int i = 0; i < steps; i++)
                {
                    float a = startAngle + (i + 0.5f) * dTheta;
                    float zMicro = ((i + b) % 2 == 0) ? 0.0f : -0.0008f;
                    WatchParts.CreatePrimitive(
                        panelObj.transform, PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(a) * rMid, Mathf.Sin(a) * rMid, zMicro),
                        Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg),
                        new Vector3(bandDepth, chordWidth, bodyThick),
                        color, "SectorBody"
                    );
                }
            }

            Color bevelColor = WatchUtil.ScaleRGB(color, 1.16f);
            float outerChord = 2.0f * outerR * Mathf.Sin(dTheta * 0.5f) * 1.08f;
            float innerChord = 2.0f * innerR * Mathf.Sin(dTheta * 0.5f) * 1.10f;

            for (int i = 0; i < steps; i++)
            {
                float a = startAngle + (i + 0.5f) * dTheta;
                WatchParts.CreatePrimitive(
                    panelObj.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * (outerR - 0.04f), Mathf.Sin(a) * (outerR - 0.04f), bevelZ),
                    Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg),
                    new Vector3(0.10f, outerChord, bevelThick),
                    bevelColor, "SectorOuterRim", keepCollider: false
                );
                WatchParts.CreatePrimitive(
                    panelObj.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * (innerR + 0.025f), Mathf.Sin(a) * (innerR + 0.025f), bevelZ),
                    Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg),
                    new Vector3(0.06f, innerChord, bevelThick),
                    bevelColor, "SectorInnerRim", keepCollider: false
                );
            }

            float rMidTotal = 0.5f * (innerR + outerR);
            float[] borderAngles = { startAngle, endAngle };
            for (int e = 0; e < 2; e++)
            {
                float a = borderAngles[e];
                WatchParts.CreatePrimitive(
                    panelObj.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * rMidTotal, Mathf.Sin(a) * rMidTotal, bevelZ),
                    Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg),
                    new Vector3(totalRadial + 0.02f, 0.06f, bevelThick),
                    bevelColor, "SectorSeam", keepCollider: false
                );
            }

            Vector3 centerOffset3D = new Vector3(sectorCenter.x, sectorCenter.y, 0.0f);
            WatchSlot panelSlot = ctx.CreateSlotWithPart(
                panelObj, plateName, PartSpec.Unique(WatchPartKind.SectorPlate, plateName),
                installedPos, Quaternion.identity,
                ctx.RightTray, sectorSize.x, sectorSize.y, centerOffset3D,
                markerRadius: 0.34f, markerLocalOffset: centerOffset3D,
                startRemoved: startRemoved
            );

            float screwR = outerR - 0.22f;
            float screwOffset = Mathf.Min(arc * 0.24f, 0.30f);
            float[] screwAngles = { startAngle + screwOffset, endAngle - screwOffset };

            for (int s = 0; s < 2; s++)
            {
                float a = screwAngles[s];
                Vector3 screwInstalled = new Vector3(Mathf.Cos(a) * screwR, Mathf.Sin(a) * screwR, zPos + screwZ);
                string screwName = $"{plateName}_Screw_{s}";

                GameObject screwObj = WatchParts.AddScrew(ctx.Root, screwInstalled, layerSpacing, screwName);
                WatchSlot screwSlot = ctx.CreateSlotWithPart(
                    screwObj, screwName, PartSpec.Simple(WatchPartKind.Screw),
                    screwInstalled, Quaternion.identity,
                    ctx.LeftTray, 0.26f, 0.26f,
                    markerRadius: 0.12f,
                    startRemoved: startRemoved,
                    spinWhileRemoving: true,
                    spinDegrees: 720.0f
                );

                panelSlot.AddBlocker(screwSlot);
                outScrews.Add(screwSlot);
            }

            return panelSlot;
        }

        public static WatchExteriorHardware BuildCaseAndExterior(WatchBuildContext ctx)
        {
            WatchExteriorHardware hw = new WatchExteriorHardware();
            WatchConfigSO cfg = ctx.Config;

            GameObject casingObj = new GameObject("Casing");
            casingObj.transform.SetParent(ctx.Root, false);

            GameObject crownObj = new GameObject("Crown");
            crownObj.transform.SetParent(ctx.Root, false);
            hw.CrownTf = crownObj.transform;

            float backHalfH = cfg.BackplateThickness * 0.5f;
            float wallBackZ = ctx.ZMainplate + cfg.BackplateThickness;
            float wallFrontZ = ctx.ZHandCap - 0.025f;
            float wallZCenter = (wallBackZ + wallFrontZ) * 0.5f;
            float wallDepth = Mathf.Abs(wallBackZ - wallFrontZ);

            WatchParts.CreatePrimitive(
                casingObj.transform, PrimitiveType.Cylinder,
                new Vector3(0.0f, 0.0f, ctx.ZMainplate + backHalfH),
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(ctx.CaseRadius * 2.0f, backHalfH, ctx.CaseRadius * 2.0f),
                cfg.PlateColor, "Backplate"
            );

            const int caseSegments = 48;
            float caseSegLen = (2.0f * Mathf.PI * ctx.CaseRadius / caseSegments) * 1.15f;
            for (int i = 0; i < caseSegments; i++)
            {
                float angle = ((float)i / caseSegments) * Mathf.PI * 2.0f;
                WatchParts.CreatePrimitive(
                    casingObj.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * ctx.CaseRadius, Mathf.Sin(angle) * ctx.CaseRadius, wallZCenter),
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(0.22f, caseSegLen, wallDepth),
                    cfg.CaseColor, "CaseWall"
                );
            }

            float ringZCenter = (ctx.ZMainplate + ctx.ZTopPlateMax) * 0.5f;
            float ringDepth = Mathf.Abs(ctx.ZMainplate - ctx.ZTopPlateMax);
            BuildMovementRing(casingObj.transform, ctx.CaseRadius, ringZCenter, ringDepth, WatchUtil.ScaleRGB(cfg.PlateColor, 1.55f));

            BuildExteriorAttachments(ctx, casingObj.transform, crownObj.transform, wallZCenter, wallDepth, ref hw);
            AddWindingStem(crownObj.transform, hw.CrownPushedPos, hw.CrownSpinAxis, ctx.InnerLimit);

            if (cfg.AllowCrownRemoval)
            {
                hw.CrownSlot = ctx.CreateSlotWithPart(
                    crownObj, "Crown", PartSpec.Unique(WatchPartKind.Crown, "MainCrown"),
                    hw.CrownPushedPos, Quaternion.identity,
                    ctx.LeftTray, 0.65f, 0.65f,
                    markerRadius: 0.24f
                );
            }

            return hw;
        }

        private static void AddWindingStem(Transform crownTf, Vector3 crownPushedPos, Vector3 spinAxis, float innerLimit)
        {
            bool alongX = Mathf.Abs(spinAxis.x) > 0.5f;
            float crownDist = alongX ? Mathf.Abs(crownPushedPos.x) : Mathf.Abs(crownPushedPos.y);
            float stemLen = Mathf.Max(0.35f, crownDist - (innerLimit - 0.34f));

            Quaternion rodRot = alongX ? Quaternion.Euler(0.0f, 0.0f, 90.0f) : Quaternion.identity;
            Vector3 inward = -spinAxis.normalized;

            WatchParts.CreatePrimitive(
                crownTf, PrimitiveType.Cylinder,
                inward * (stemLen * 0.5f), rodRot,
                new Vector3(0.065f, stemLen * 0.5f, 0.065f),
                new Color(0.72f, 0.75f, 0.80f, 1.0f), "WindingStem", keepCollider: false
            );

            Vector3 pinionPos = inward * (stemLen - 0.09f);
            WatchParts.CreatePrimitive(
                crownTf, PrimitiveType.Cylinder,
                pinionPos, rodRot,
                new Vector3(0.16f, 0.065f, 0.16f),
                new Color(0.58f, 0.61f, 0.68f, 1.0f), "WindingPinion", keepCollider: false
            );

            const int flutes = 6;
            for (int i = 0; i < flutes; i++)
            {
                float a = ((float)i / flutes) * Mathf.PI * 2.0f;
                Vector3 offset = alongX
                    ? new Vector3(0.0f, Mathf.Cos(a) * 0.085f, Mathf.Sin(a) * 0.085f)
                    : new Vector3(Mathf.Cos(a) * 0.085f, 0.0f, Mathf.Sin(a) * 0.085f);
                Quaternion rot = alongX
                    ? Quaternion.Euler(a * Mathf.Rad2Deg, 0.0f, 0.0f)
                    : Quaternion.Euler(0.0f, -a * Mathf.Rad2Deg, 0.0f);
                Vector3 scale = alongX
                    ? new Vector3(0.11f, 0.022f, 0.026f)
                    : new Vector3(0.026f, 0.11f, 0.022f);

                WatchParts.CreatePrimitive(
                    crownTf, PrimitiveType.Cube,
                    pinionPos + offset, rot, scale,
                    new Color(0.38f, 0.40f, 0.46f, 1.0f), "PinionTooth", keepCollider: false
                );
            }
        }

        private static void AddCrownKnurling(Transform crownTf, float radius, float length, bool alongX, Color color)
        {
            Color ridgeColor = WatchUtil.ScaleRGB(color, 0.72f);
            const int ridges = 8;

            for (int i = 0; i < ridges; i++)
            {
                float a = ((float)i / ridges) * Mathf.PI * 2.0f;
                Vector3 pos = alongX
                    ? new Vector3(0.0f, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius)
                    : new Vector3(Mathf.Cos(a) * radius, 0.0f, Mathf.Sin(a) * radius);
                Quaternion rot = alongX
                    ? Quaternion.Euler(a * Mathf.Rad2Deg, 0.0f, 0.0f)
                    : Quaternion.Euler(0.0f, -a * Mathf.Rad2Deg, 0.0f);
                Vector3 scale = alongX
                    ? new Vector3(length, 0.025f, 0.032f)
                    : new Vector3(0.032f, length, 0.025f);

                WatchParts.CreatePrimitive(crownTf, PrimitiveType.Cube, pos, rot, scale, ridgeColor, "CrownKnurl", keepCollider: false);
            }
        }

        private static Transform CreateStopwatchPusher(
            Transform parent, string name, float angleRad, float caseRadius, float wallZCenter,
            Color capColor, out Vector3 restPos, out Vector3 pressDir)
        {
            Vector3 dir = new Vector3(Mathf.Cos(angleRad), Mathf.Sin(angleRad), 0.0f);
            Quaternion rot = Quaternion.Euler(0.0f, 0.0f, angleRad * Mathf.Rad2Deg - 90.0f);

            GameObject pusherObj = new GameObject(name);
            pusherObj.transform.SetParent(parent, false);
            restPos = dir * (caseRadius + 0.24f) + new Vector3(0.0f, 0.0f, wallZCenter);
            pressDir = -dir;
            pusherObj.transform.localPosition = restPos;
            pusherObj.transform.localRotation = rot;

            WatchParts.CreatePrimitive(pusherObj.transform, PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.22f, 0.22f, 0.22f), new Color(0.65f, 0.67f, 0.72f, 1.0f), "PusherStem");
            WatchParts.CreatePrimitive(pusherObj.transform, PrimitiveType.Cylinder, new Vector3(0.0f, 0.18f, 0.0f), Quaternion.identity, new Vector3(0.34f, 0.07f, 0.34f), capColor, "PusherCap");

            return pusherObj.transform;
        }

        private static void BuildMovementRing(Transform parent, float caseRadius, float zCenter, float ringDepth, Color ringColor)
        {
            const int segments = 36;
            float innerR = caseRadius - 0.19f;
            float segLen = (2.0f * Mathf.PI * innerR / segments) * 1.12f;

            for (int i = 0; i < segments; i++)
            {
                float angle = ((float)i / segments) * Mathf.PI * 2.0f;
                WatchParts.CreatePrimitive(
                    parent, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * innerR, Mathf.Sin(angle) * innerR, zCenter),
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(0.24f, segLen, ringDepth),
                    ringColor, "MovementRing"
                );
            }

            for (int i = 0; i < 6; i++)
            {
                float angle = (i / 6.0f) * Mathf.PI * 2.0f + 0.25f;
                float tabR = caseRadius - 0.30f;
                WatchParts.CreatePrimitive(
                    parent, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * tabR, Mathf.Sin(angle) * tabR, zCenter - ringDepth * 0.35f),
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(0.22f, 0.32f, 0.032f),
                    WatchUtil.ScaleRGB(ringColor, 1.15f), "CaseClampTab", keepCollider: false
                );
            }
        }

        private static void BuildWristwatchStrap(Transform casingTf, WatchConfigSO cfg, float caseRadius, float lugX, float wallZCenter)
        {
            float strapWidth = lugX * 1.72f;
            const float strapThick = 0.14f;
            float startY = caseRadius + 0.56f;
            Color stitchColor = WatchUtil.ScaleRGB(cfg.StrapColor, 1.45f);
            Color holeColor = new Color(0.06f, 0.05f, 0.05f, 1.0f);

            const int topSegs = 6;
            const int botSegs = 8;
            const float segLen = 0.56f;

            float curY = startY;
            float curZ = wallZCenter + 0.05f;
            for (int i = 0; i < topSegs; i++)
            {
                float t = (float)i / topSegs;
                float tiltX = -0.10f * i;
                float width = strapWidth * (1.0f - 0.14f * t);

                float midY = curY + Mathf.Cos(tiltX) * (segLen * 0.5f);
                float midZ = curZ - Mathf.Sin(tiltX) * (segLen * 0.5f);
                Quaternion segRot = Quaternion.Euler(-tiltX * Mathf.Rad2Deg, 0.0f, 0.0f);

                WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(0.0f, midY, midZ), segRot, new Vector3(width, segLen + 0.05f, strapThick), cfg.StrapColor, "TopStrapSeg", false);

                if (i == 1 || i == 3)
                {
                    WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(0.0f, midY, midZ), segRot, new Vector3(width + 0.10f, 0.24f, strapThick + 0.09f), stitchColor, "StrapKeeper", false);
                }

                curY += Mathf.Cos(tiltX) * segLen;
                curZ -= Mathf.Sin(tiltX) * segLen;
            }

            float buckleW = strapWidth * 0.90f;
            Quaternion buckleRot = Quaternion.Euler((0.10f * topSegs) * Mathf.Rad2Deg, 0.0f, 0.0f);
            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(-buckleW * 0.48f, curY + 0.22f, curZ + 0.12f), buckleRot, new Vector3(0.12f, 0.56f, 0.10f), cfg.CaseColor, "BuckleSideL", false);
            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(buckleW * 0.48f, curY + 0.22f, curZ + 0.12f), buckleRot, new Vector3(0.12f, 0.56f, 0.10f), cfg.CaseColor, "BuckleSideR", false);
            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(0.0f, curY + 0.46f, curZ + 0.25f), buckleRot, new Vector3(buckleW + 0.08f, 0.12f, 0.10f), cfg.CaseColor, "BuckleTopBar", false);
            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(0.0f, curY + 0.22f, curZ + 0.12f), buckleRot, new Vector3(0.08f, 0.52f, 0.07f), cfg.AccentColor, "BuckleTang", false);

            curY = -startY;
            curZ = wallZCenter + 0.05f;
            for (int i = 0; i < botSegs; i++)
            {
                float t = (float)i / botSegs;
                float tiltX = 0.10f * i;
                float width = strapWidth * (1.0f - 0.18f * t);

                float midY = curY - Mathf.Cos(tiltX) * (segLen * 0.5f);
                float midZ = curZ + Mathf.Sin(tiltX) * (segLen * 0.5f);
                Quaternion segRot = Quaternion.Euler(-tiltX * Mathf.Rad2Deg, 0.0f, 0.0f);

                WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, new Vector3(0.0f, midY, midZ), segRot, new Vector3(width, segLen + 0.05f, strapThick), cfg.StrapColor, "BotStrapSeg", false);

                if (i >= 2 && i <= 6)
                {
                    WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cylinder, new Vector3(0.0f, midY, midZ - 0.01f), Quaternion.Euler(90.0f - tiltX * Mathf.Rad2Deg, 0.0f, 0.0f), new Vector3(0.12f, strapThick * 0.55f, 0.12f), holeColor, "StrapHole", false);
                }

                curY -= Mathf.Cos(tiltX) * segLen;
                curZ += Mathf.Sin(tiltX) * segLen;
            }
        }

        private static void BuildExteriorAttachments(
            WatchBuildContext ctx,
            Transform casingTf,
            Transform crownTf,
            float wallZCenter,
            float wallDepth,
            ref WatchExteriorHardware hw)
        {
            WatchConfigSO cfg = ctx.Config;
            float caseRadius = ctx.CaseRadius;

            switch (cfg.Type)
            {
                case WatchType.Wristwatch:
                    {
                        float lugX = caseRadius * 0.56f;
                        float lugY = caseRadius + 0.32f;
                        float[] signs = { -1.0f, 1.0f };

                        for (int sy = 0; sy < 2; sy++)
                        {
                            for (int sx = 0; sx < 2; sx++)
                            {
                                WatchParts.CreatePrimitive(
                                    casingTf, PrimitiveType.Cube,
                                    new Vector3(signs[sx] * lugX, signs[sy] * lugY, wallZCenter),
                                    Quaternion.Euler(0.0f, 0.0f, (-signs[sx] * signs[sy] * 0.14f) * Mathf.Rad2Deg),
                                    new Vector3(0.26f, 0.85f, wallDepth * 0.72f),
                                    cfg.CaseColor, "StrapLug", false
                                );
                            }
                            WatchParts.CreatePrimitive(
                                casingTf, PrimitiveType.Cylinder,
                                new Vector3(0.0f, signs[sy] * (caseRadius + 0.56f), wallZCenter),
                                Quaternion.Euler(0.0f, 0.0f, 90.0f),
                                new Vector3(0.08f, lugX * 0.95f, 0.08f),
                                new Color(0.65f, 0.67f, 0.70f, 1.0f), "SpringBar", false
                            );
                        }

                        BuildWristwatchStrap(casingTf, cfg, caseRadius, lugX, wallZCenter);

                        hw.CrownPushedPos = new Vector3(caseRadius + 0.24f, 0.0f, wallZCenter);
                        hw.CrownSpinAxis = Vector3.right;
                        crownTf.localPosition = hw.CrownPushedPos;
                        WatchParts.CreatePrimitive(crownTf, PrimitiveType.Cylinder, Vector3.zero, Quaternion.Euler(0.0f, 0.0f, 90.0f), new Vector3(0.38f, 0.15f, 0.38f), cfg.AccentColor, "CrownBody");
                        AddCrownKnurling(crownTf, 0.19f, 0.26f, alongX: true, cfg.AccentColor);
                        break;
                    }

                case WatchType.PocketWatch:
                    {
                        WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cylinder, new Vector3(0.0f, caseRadius + 0.26f, wallZCenter), Quaternion.identity, new Vector3(0.44f, 0.24f, 0.44f), cfg.CaseColor, "PendantNeck", false);
                        hw.CrownPushedPos = new Vector3(0.0f, caseRadius + 0.58f, wallZCenter);
                        hw.CrownSpinAxis = Vector3.up;
                        crownTf.localPosition = hw.CrownPushedPos;
                        WatchParts.CreatePrimitive(crownTf, PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.58f, 0.14f, 0.58f), cfg.AccentColor, "PocketCrown");
                        AddCrownKnurling(crownTf, 0.29f, 0.24f, alongX: false, cfg.AccentColor);

                        const float bowR = 0.68f;
                        Vector3 bowCenter = new Vector3(0.0f, caseRadius + 1.05f, wallZCenter);
                        const int bowSegs = 20;
                        float segLen = (2.0f * Mathf.PI * bowR / bowSegs) * 1.15f;
                        for (int i = 0; i < bowSegs; i++)
                        {
                            float a = ((float)i / bowSegs) * Mathf.PI * 2.0f;
                            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cube, bowCenter + new Vector3(Mathf.Cos(a) * bowR, Mathf.Sin(a) * bowR, 0.0f), Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg), new Vector3(0.11f, segLen, 0.11f), cfg.AccentColor, "PocketBow", false);
                        }
                        break;
                    }

                case WatchType.AlarmClock:
                    {
                        float[] bellAngles = { 52.0f * Mathf.Deg2Rad, 128.0f * Mathf.Deg2Rad };
                        for (int b = 0; b < 2; b++)
                        {
                            float a = bellAngles[b];
                            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.0f);
                            Quaternion rot = Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg - 90.0f);

                            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cylinder, dir * (caseRadius + 0.22f) + new Vector3(0.0f, 0.0f, wallZCenter), rot, new Vector3(0.16f, 0.28f, 0.16f), cfg.AccentColor, "BellPost", false);
                            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Sphere, dir * (caseRadius + 0.64f) + new Vector3(0.0f, 0.0f, wallZCenter), rot, new Vector3(1.25f, 0.65f, 1.10f), cfg.AccentColor, "AlarmBell", false);
                        }

                        GameObject hammerPivot = new GameObject("AlarmHammerPivot");
                        hammerPivot.transform.SetParent(casingTf, false);
                        hammerPivot.transform.localPosition = new Vector3(0.0f, caseRadius + 0.04f, wallZCenter + 0.05f);
                        WatchParts.CreatePrimitive(hammerPivot.transform, PrimitiveType.Cylinder, new Vector3(0.0f, 0.34f, 0.0f), Quaternion.identity, new Vector3(0.09f, 0.34f, 0.09f), new Color(0.72f, 0.74f, 0.78f, 1.0f), "HammerStem", false);
                        WatchParts.CreatePrimitive(hammerPivot.transform, PrimitiveType.Sphere, new Vector3(0.0f, 0.72f, 0.0f), Quaternion.identity, new Vector3(0.26f, 0.26f, 0.26f), cfg.AccentColor, "HammerHead", false);
                        hw.AlarmHammerPivotTf = hammerPivot.transform;

                        GameObject snoozeObj = new GameObject("SnoozeButton");
                        snoozeObj.transform.SetParent(casingTf, false);
                        hw.SnoozeRestPos = new Vector3(0.0f, caseRadius + 0.24f, wallZCenter - wallDepth * 0.36f);
                        hw.SnoozePressDir = Vector3.down;
                        snoozeObj.transform.localPosition = hw.SnoozeRestPos;
                        WatchParts.CreatePrimitive(snoozeObj.transform, PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.46f, 0.10f, 0.24f), new Color(0.84f, 0.24f, 0.22f, 1.0f), "SnoozeCap");
                        WatchParts.CreatePrimitive(snoozeObj.transform, PrimitiveType.Cylinder, new Vector3(0.0f, -0.10f, 0.0f), Quaternion.identity, new Vector3(0.18f, 0.10f, 0.14f), new Color(0.70f, 0.72f, 0.76f, 1.0f), "SnoozeStem");
                        hw.SnoozeButtonTf = snoozeObj.transform;

                        GameObject alarmKnobObj = new GameObject("AlarmSetCrown");
                        alarmKnobObj.transform.SetParent(ctx.Root, false);
                        Vector3 alarmKnobPos = new Vector3(-(caseRadius + 0.24f), 0.0f, wallZCenter);
                        alarmKnobObj.transform.localPosition = alarmKnobPos;
                        Color alarmKnobColor = new Color(0.86f, 0.45f, 0.18f, 1.0f);
                        WatchParts.CreatePrimitive(alarmKnobObj.transform, PrimitiveType.Cylinder, Vector3.zero, Quaternion.Euler(0.0f, 0.0f, 90.0f), new Vector3(0.36f, 0.15f, 0.36f), alarmKnobColor, "AlarmKnobBody");
                        AddCrownKnurling(alarmKnobObj.transform, 0.18f, 0.24f, alongX: true, alarmKnobColor);
                        AddWindingStem(alarmKnobObj.transform, alarmKnobPos, Vector3.left, ctx.InnerLimit);
                        hw.AlarmSetKnobTf = alarmKnobObj.transform;

                        if (cfg.AllowCrownRemoval)
                        {
                            hw.AlarmSetKnobSlot = ctx.CreateSlotWithPart(
                                alarmKnobObj, "AlarmSetCrown", PartSpec.Unique(WatchPartKind.Crown, "AlarmCrown"),
                                alarmKnobPos, Quaternion.identity,
                                ctx.LeftTray, 0.65f, 0.65f,
                                markerRadius: 0.22f
                            );
                        }

                        float[] footAngles = { -58.0f * Mathf.Deg2Rad, -122.0f * Mathf.Deg2Rad };
                        for (int f = 0; f < 2; f++)
                        {
                            float a = footAngles[f];
                            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.0f);
                            WatchParts.CreatePrimitive(casingTf, PrimitiveType.Cylinder, dir * (caseRadius + 0.34f) + new Vector3(0.0f, 0.0f, wallZCenter), Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg - 90.0f), new Vector3(0.32f, 0.36f, 0.32f), cfg.AccentColor, "ClockFoot", false);
                        }

                        hw.CrownPushedPos = new Vector3(caseRadius + 0.26f, 0.0f, wallZCenter);
                        hw.CrownSpinAxis = Vector3.right;
                        crownTf.localPosition = hw.CrownPushedPos;
                        WatchParts.CreatePrimitive(crownTf, PrimitiveType.Cylinder, Vector3.zero, Quaternion.Euler(0.0f, 0.0f, 90.0f), new Vector3(0.44f, 0.18f, 0.44f), cfg.AccentColor, "AlarmCrown");
                        AddCrownKnurling(crownTf, 0.22f, 0.30f, alongX: true, cfg.AccentColor);
                        break;
                    }

                case WatchType.Stopwatch:
                    {
                        hw.CrownPushedPos = new Vector3(0.0f, caseRadius + 0.34f, wallZCenter);
                        hw.CrownSpinAxis = Vector3.up;
                        crownTf.localPosition = hw.CrownPushedPos;
                        WatchParts.CreatePrimitive(crownTf, PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.44f, 0.20f, 0.44f), cfg.AccentColor, "StopwatchCrown");
                        AddCrownKnurling(crownTf, 0.22f, 0.32f, alongX: false, cfg.AccentColor);

                        hw.StartStopPusherTf = CreateStopwatchPusher(
                            casingTf, "StartStopPusher", 58.0f * Mathf.Deg2Rad, caseRadius, wallZCenter,
                            new Color(0.26f, 0.72f, 0.36f, 1.0f),
                            out hw.StartStopRestPos, out hw.StartStopPressDir
                        );
                        hw.ResetPusherTf = CreateStopwatchPusher(
                            casingTf, "ResetPusher", 122.0f * Mathf.Deg2Rad, caseRadius, wallZCenter,
                            cfg.AccentColor,
                            out hw.ResetRestPos, out hw.ResetPressDir
                        );
                        break;
                    }
            }
        }
    }
}