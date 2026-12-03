using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class WatchLayoutSolver
    {
        private static readonly float[] StandardPinionRadii = { 0.60f, 0.66f };
        private static readonly float[] StandardWheelRadii = { 1.28f, 1.44f };

        public static bool IsInsideCase(float x, float y, float r, float maxR)
        {
            return Mathf.Sqrt(x * x + y * y) + r <= maxR;
        }

        public static bool IsPointInPlate(PlateRegion p, float x, float y, float marginR = 0.05f, float marginAng = 0.05f)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r < p.InnerR - marginR || r > p.OuterR + marginR) return false;

            float a = Mathf.Atan2(y, x);
            float rel = WatchUtil.WrapAnglePos(a - (p.StartAngle - marginAng));
            float span = (p.EndAngle - p.StartAngle) + 2.0f * marginAng;
            return rel <= span;
        }

        public static float FindRoofFromBase(
            List<PlateRegion> plates,
            float x, float y,
            float zMainplate,
            float fallbackCeilZ)
        {
            bool found = false;
            float nearestRoofZ = fallbackCeilZ;

            for (int i = 0; i < plates.Count; i++)
            {
                PlateRegion p = plates[i];
                if (!IsPointInPlate(p, x, y, 0.04f, 0.04f)) continue;
                if (p.ZPos >= zMainplate) continue;

                float underside = p.ZPos + p.HalfThick;
                if (!found || underside > nearestRoofZ)
                {
                    nearestRoofZ = underside;
                    found = true;
                }
            }

            return found ? nearestRoofZ : fallbackCeilZ;
        }

        public static bool OverlapsSamePlane(
            List<PlacedDisk> disks,
            float x, float y, float z, float r,
            float zTolerance,
            float padding = 0.03f,
            int ignoreId = -1)
        {
            for (int i = 0; i < disks.Count; i++)
            {
                PlacedDisk d = disks[i];
                if (ignoreId >= 0 && d.Id == ignoreId) continue;
                if (Mathf.Abs(d.Z - z) > zTolerance) continue;

                float dx = x - d.X;
                float dy = y - d.Y;
                float minDist = r + d.Radius + padding;
                if (dx * dx + dy * dy < minDist * minDist) return true;
            }
            return false;
        }

        public static WatchLayoutPlan Solve(
            WatchRng rng,
            WatchConfigSO cfg,
            float rCenterPinion,
            float rCenterWheel,
            float rEscape,
            float rEscSecPinion,
            float rBalance)
        {
            float vs = cfg.VisualScale;
            float caseRadius = cfg.CaseRadiusUnits * vs;
            float innerLimit = caseRadius - 0.30f;
            const float toothMargin = 1.12f;
            float zStep = -cfg.LayerSpacing;
            float zTol = cfg.LayerSpacing * 0.45f;

            const int maxPoolPlanes = 5;
            const float zPlane0 = 0.00f;
            float zPlane1 = zStep;

            float forkDist = 1.25f * vs;
            float balDist = 1.95f * vs;

            for (int layoutTry = 0; layoutTry < 500; layoutTry++)
            {
                WatchLayoutPlan plan = new WatchLayoutPlan();
                int nextId = 0;
                int maxPlaneUsed = 1;

                int centerId = nextId++;
                plan.PlacedDisks.Add(new PlacedDisk(0.0f, 0.0f, zPlane0, rCenterPinion * vs * toothMargin, centerId));
                plan.PlacedDisks.Add(new PlacedDisk(0.0f, 0.0f, zPlane1, rCenterWheel * vs * toothMargin, centerId));

                int barrelId = nextId++;
                plan.RBarrel = rng.Range(2.20f, 2.50f);
                float barrelAngle = rng.Range(0.0f, 2.0f * Mathf.PI);
                float barrelDist = (plan.RBarrel + rCenterPinion) * vs;
                plan.BarrelPos = new Vector3(Mathf.Cos(barrelAngle) * barrelDist, Mathf.Sin(barrelAngle) * barrelDist, zPlane0);

                if (!IsInsideCase(plan.BarrelPos.x, plan.BarrelPos.y, plan.RBarrel * vs * toothMargin, innerLimit))
                {
                    continue;
                }

                plan.PlacedDisks.Add(new PlacedDisk(plan.BarrelPos.x, plan.BarrelPos.y, zPlane0, plan.RBarrel * vs * toothMargin, barrelId));
                plan.MeshPairs.Add(new MeshPairInfo(plan.BarrelPos.x, plan.BarrelPos.y, plan.RBarrel * vs, 0.0f, 0.0f, rCenterPinion * vs, zPlane0));

                Vector3 prevPos = Vector3.zero;
                float prevWheelR = rCenterWheel;
                int currentPlane = 1;
                int prevId = centerId;
                bool allStagesOk = true;

                for (int stage = 0; stage < cfg.IntermediateWheels; stage++)
                {
                    float rPinion = StandardPinionRadii[rng.NextUInt() % (uint)StandardPinionRadii.Length];
                    float rWheel = StandardWheelRadii[rng.NextUInt() % (uint)StandardWheelRadii.Length];
                    float meshDist = (prevWheelR + rPinion) * vs;
                    float currentZ = currentPlane * zStep;

                    bool stageOk = false;
                    for (int attempt = 0; attempt < 56; attempt++)
                    {
                        float ang = rng.Range(0.0f, 2.0f * Mathf.PI);
                        float cx = prevPos.x + Mathf.Cos(ang) * meshDist;
                        float cy = prevPos.y + Mathf.Sin(ang) * meshDist;

                        if (!IsInsideCase(cx, cy, rWheel * vs * toothMargin, innerLimit)) continue;
                        if (OverlapsSamePlane(plan.PlacedDisks, cx, cy, currentZ, rPinion * vs * toothMargin, zTol, 0.02f, prevId)) continue;

                        if (stage == 0)
                        {
                            float dbx = cx - plan.BarrelPos.x;
                            float dby = cy - plan.BarrelPos.y;
                            if (Mathf.Sqrt(dbx * dbx + dby * dby) < (rWheel + plan.RBarrel) * vs * 0.62f) continue;
                        }

                        int chosenPlane = -1;
                        for (int pIdx = 0; pIdx < maxPoolPlanes; pIdx++)
                        {
                            if (pIdx == currentPlane) continue;
                            float candZ = pIdx * zStep;
                            if (!OverlapsSamePlane(plan.PlacedDisks, cx, cy, candZ, rWheel * vs * toothMargin, zTol, 0.03f))
                            {
                                chosenPlane = pIdx;
                                break;
                            }
                        }
                        if (chosenPlane < 0) continue;

                        float chosenZ = chosenPlane * zStep;
                        int stageId = nextId++;
                        plan.Stages.Add(new TrainStagePlan(new Vector3(cx, cy, 0.0f), rPinion, rWheel, currentPlane, chosenPlane, currentZ, chosenZ));
                        plan.PlacedDisks.Add(new PlacedDisk(cx, cy, currentZ, rPinion * vs * toothMargin, stageId));
                        plan.PlacedDisks.Add(new PlacedDisk(cx, cy, chosenZ, rWheel * vs * toothMargin, stageId));
                        plan.MeshPairs.Add(new MeshPairInfo(prevPos.x, prevPos.y, prevWheelR * vs, cx, cy, rPinion * vs, currentZ));

                        if (chosenPlane > maxPlaneUsed) maxPlaneUsed = chosenPlane;

                        prevPos = new Vector3(cx, cy, 0.0f);
                        prevWheelR = rWheel;
                        currentPlane = chosenPlane;
                        prevId = stageId;
                        stageOk = true;
                        break;
                    }

                    if (!stageOk)
                    {
                        allStagesOk = false;
                        break;
                    }
                }

                if (!allStagesOk) continue;

                float escapeDist = (prevWheelR + rEscape) * vs;
                float currentEscZ = currentPlane * zStep;

                for (int attempt = 0; attempt < 72; attempt++)
                {
                    float escAng = rng.Range(0.0f, 2.0f * Mathf.PI);
                    float ex = prevPos.x + Mathf.Cos(escAng) * escapeDist;
                    float ey = prevPos.y + Mathf.Sin(escAng) * escapeDist;

                    if (!IsInsideCase(ex, ey, rEscape * vs * toothMargin, innerLimit)) continue;
                    if (OverlapsSamePlane(plan.PlacedDisks, ex, ey, currentEscZ, rEscape * vs * toothMargin, zTol, 0.02f, prevId)) continue;

                    float escOriginDistUnits = Mathf.Sqrt(ex * ex + ey * ey) / vs;
                    float rSecWheel = escOriginDistUnits - rEscSecPinion;
                    if (rSecWheel < 0.95f || rSecWheel > 2.85f) continue;

                    float inwardAng = Mathf.Atan2(-ey, -ex) + rng.Range(-1.35f, 1.35f);
                    float fx = ex + Mathf.Cos(inwardAng) * forkDist;
                    float fy = ey + Mathf.Sin(inwardAng) * forkDist;
                    float bx = fx + Mathf.Cos(inwardAng) * balDist;
                    float by = fy + Mathf.Sin(inwardAng) * balDist;

                    if (!IsInsideCase(bx, by, rBalance * vs * 1.05f, innerLimit)) continue;

                    float balOriginDist = Mathf.Sqrt(bx * bx + by * by);
                    if (balOriginDist < (rBalance + 0.45f) * vs) continue;

                    float dbx = bx - plan.BarrelPos.x;
                    float dby = by - plan.BarrelPos.y;
                    if (Mathf.Sqrt(dbx * dbx + dby * dby) < (rBalance + plan.RBarrel) * vs * 0.65f) continue;

                    int escapeId = nextId++;
                    plan.MaxTrainPlaneIdx = Mathf.Max(maxPlaneUsed, currentPlane);
                    plan.BalancePlaneIdx = plan.MaxTrainPlaneIdx + 1;
                    plan.ZEscape = currentEscZ;
                    plan.ZBalance = plan.BalancePlaneIdx * zStep;
                    plan.EscapePos = new Vector3(ex, ey, plan.ZEscape);
                    plan.ForkPos = new Vector3(fx, fy, plan.ZEscape - cfg.LayerSpacing * 0.14f);
                    plan.BalancePos = new Vector3(bx, by, plan.ZBalance);
                    plan.EscapementLineAngle = inwardAng;
                    plan.RSecondWheel = rSecWheel;

                    float balAng = Mathf.Atan2(by, bx);
                    plan.MinRedAngle = barrelAngle + Mathf.PI * 0.65f;
                    plan.HourRedAngle = balAng + Mathf.PI * 0.75f;

                    plan.PlacedDisks.Add(new PlacedDisk(ex, ey, plan.ZEscape, rEscape * vs * toothMargin, escapeId));
                    plan.MeshPairs.Add(new MeshPairInfo(prevPos.x, prevPos.y, prevWheelR * vs, ex, ey, rEscape * vs, currentEscZ));
                    plan.Valid = true;
                    return plan;
                }
            }

            return new WatchLayoutPlan();
        }
    }
}