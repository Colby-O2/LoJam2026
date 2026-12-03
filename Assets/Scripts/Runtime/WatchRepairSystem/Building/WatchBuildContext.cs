using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public struct SpatialDisk
    {
        public float X;
        public float Y;
        public float Radius;
        public float Z;

        public SpatialDisk(float x, float y, float radius, float z)
        {
            X = x;
            Y = y;
            Radius = radius;
            Z = z;
        }
    }

    public class SpatialPartRecord
    {
        public WatchSlot Slot;
        public bool IsPlate;
        public PlateRegion Plate;
        public float MinZ;
        public readonly List<SpatialDisk> Disks = new List<SpatialDisk>();
    }

    public class WorkbenchTray
    {
        private struct TrayItem
        {
            public WatchPart Part;
            public float Width;
            public float Height;
            public Vector3 VisualOffset;
            public float SmallBoost;
        }

        private readonly float _dirX;
        private readonly float _trayZ;
        private readonly float _padding;
        private readonly float _minPartVisualSize;
        private readonly float _maxSmallPartBoost;
        private readonly List<TrayItem> _items = new List<TrayItem>();

        public WorkbenchTray(
            float dirX,
            float trayZ,
            float padding,
            float minPartVisualSize = 0.46f,
            float maxSmallPartBoost = 2.6f)
        {
            _dirX = dirX >= 0.0f ? 1.0f : -1.0f;
            _trayZ = trayZ;
            _padding = padding;
            _minPartVisualSize = minPartVisualSize;
            _maxSmallPartBoost = maxSmallPartBoost;
        }

        public void Add(WatchPart part, float width, float height, Vector3 visualOffset = default)
        {
            if (part == null) return;

            float w = Mathf.Max(0.10f, width);
            float h = Mathf.Max(0.10f, height);
            float naturalMax = Mathf.Max(w, h);
            float boost = naturalMax < _minPartVisualSize
                ? Mathf.Min(_maxSmallPartBoost, _minPartVisualSize / naturalMax)
                : 1.0f;

            _items.Add(new TrayItem
            {
                Part = part,
                Width = w,
                Height = h,
                VisualOffset = visualOffset,
                SmallBoost = boost
            });
        }

        public void PackIntoBounds(Rect bounds, float minScale = 0.20f)
        {
            if (_items.Count == 0) return;

            if (TryPack(bounds, 1.0f, apply: false))
            {
                TryPack(bounds, 1.0f, apply: true);
                return;
            }

            float lo = minScale;
            float hi = 1.0f;
            float best = minScale;

            for (int i = 0; i < 14; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (TryPack(bounds, mid, apply: false))
                {
                    best = mid;
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            TryPack(bounds, best, apply: true);
        }

        private bool TryPack(Rect bounds, float baseScale, bool apply)
        {
            float pad = _padding * Mathf.Max(baseScale, 0.55f);
            float rowStartX = _dirX > 0.0f ? bounds.xMin : bounds.xMax;
            float cursorX = rowStartX;
            float cursorY = bounds.yMax;
            float rowMaxH = 0.0f;

            for (int i = 0; i < _items.Count; i++)
            {
                TrayItem item = _items[i];
                float itemScale = baseScale * item.SmallBoost;
                float w = item.Width * itemScale;
                float h = item.Height * itemScale;

                if (w > bounds.width + 0.001f) return false;

                bool exceedsRow = _dirX > 0.0f
                    ? (cursorX + w > bounds.xMax + 0.001f)
                    : (cursorX - w < bounds.xMin - 0.001f);

                if (exceedsRow && rowMaxH > 0.0f)
                {
                    cursorX = rowStartX;
                    cursorY -= (rowMaxH + pad);
                    rowMaxH = 0.0f;
                }

                if (cursorY - h < bounds.yMin - 0.001f) return false;

                if (apply)
                {
                    float centerX = cursorX + _dirX * (w * 0.5f);
                    float centerY = cursorY - (h * 0.5f);
                    Vector3 slotCenter = new Vector3(centerX, centerY, _trayZ);
                    item.Part.SetTrayPlacement(slotCenter - item.VisualOffset * itemScale, itemScale);
                }

                cursorX += _dirX * (w + pad);
                if (h > rowMaxH) rowMaxH = h;
            }

            return true;
        }
    }

    public class WatchBuildContext
    {
        public WatchConfigSO Config;
        public WatchRng Rng;
        public WatchController Controller;
        public Transform Root;
        public Transform WorkbenchRoot;
        public Transform StaticParts;
        public WatchLayoutPlan Plan;
        public WatchExteriorHardware Exterior;

        public float VisualScale;
        public float LayerSpacing;
        public float ZStep;
        public float CaseRadius;
        public float InnerLimit;
        public float GearHalfThick;

        public int TopGearPlaneIdx;
        public float ZPlane0;
        public float ZPlane1;
        public float ZSecPlane;
        public float ZSecPinionPlane;
        public float ZMinPlane;
        public float ZMinPinionPlane;
        public float ZHourPlane;
        public float ZAlarmPlane;
        public float ZTopPlateMax;
        public float ZDial;
        public float ZAlarmHand;
        public float ZHourHand;
        public float ZMinuteHand;
        public float ZSecondHand;
        public float ZHandCap;
        public float ZMainplate;
        public float DeskZ;

        public WorkbenchTray LeftTray;
        public WorkbenchTray RightTray;

        public Rect ToolRackBounds { get; private set; }

        public readonly List<PlateRegion> PlateRegions = new List<PlateRegion>();
        public readonly List<SpatialPartRecord> SpatialRecords = new List<SpatialPartRecord>();

        public static Bounds ComputeLocalVisualBounds(GameObject partObj)
        {
            MeshFilter[] filters = partObj.GetComponentsInChildren<MeshFilter>(true);
            Transform rootTf = partObj.transform;
            bool hasBounds = false;
            Vector3 min = Vector3.zero;
            Vector3 max = Vector3.zero;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                Transform tf = mf.transform;

                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            Vector3 pt = rootTf.InverseTransformPoint(tf.TransformPoint(corner));

                            if (!hasBounds)
                            {
                                min = max = pt;
                                hasBounds = true;
                            }
                            else
                            {
                                min = Vector3.Min(min, pt);
                                max = Vector3.Max(max, pt);
                            }
                        }
            }

            if (!hasBounds) return new Bounds(Vector3.zero, new Vector3(0.2f, 0.2f, 0.05f));

            Bounds result = new Bounds();
            result.SetMinMax(min, max);
            return result;
        }

        public WatchSlot CreateSlotWithPart(
            GameObject partObj,
            string name,
            PartSpec spec,
            Vector3 installedPos,
            Quaternion installedRot,
            WorkbenchTray tray,
            float trayWidth,
            float trayHeight,
            Vector3 trayVisualOffset = default,
            float markerRadius = 0.16f,
            Vector3 markerLocalOffset = default,
            bool startRemoved = false,
            bool spinWhileRemoving = false,
            float spinDegrees = 720.0f,
            bool alignUprightOnTray = false,
            RotationalBody body = null)
        {
            GameObject slotObj = new GameObject($"Slot_{name}");
            slotObj.transform.SetParent(Root, false);

            WatchSlot slot = slotObj.AddComponent<WatchSlot>();
            slot.Initialize(name, spec, installedPos, installedRot, markerRadius, markerLocalOffset, spinWhileRemoving, spinDegrees);
            Controller.RegisterSlot(slot);

            WatchPart part = partObj.AddComponent<WatchPart>();
            part.Initialize(name, spec, WorkbenchRoot, alignUprightOnTray);
            Controller.RegisterPart(part);

            if (tray != null)
            {
                Bounds visualBounds = ComputeLocalVisualBounds(partObj);
                float measuredW = visualBounds.size.x + 0.04f;
                float measuredH = visualBounds.size.y + 0.04f;
                tray.Add(part, measuredW, measuredH, visualBounds.center);
            }

            if (startRemoved)
            {
                part.DetachFromSlot(slot, immediate: true);
            }
            else
            {
                slot.SeatImmediate(part);
            }

            if (body != null)
            {
                slot.BindPhysics(Controller.Sim, body);
            }

            return slot;
        }

        public WatchSlot RegisterMovementSlot(
            GameObject partObj,
            string partName,
            PartSpec spec,
            RotationalBody body,
            Vector3 installedPos,
            Quaternion installedRot,
            float visualZOffset,
            bool alignUprightOnTray = false,
            params SpatialDisk[] disks)
        {
            float maxRadius = 0.18f;
            for (int i = 0; i < disks.Length; i++)
            {
                if (disks[i].Radius > maxRadius) maxRadius = disks[i].Radius;
            }

            float diameter = maxRadius * 2.15f;
            WatchSlot slot = CreateSlotWithPart(
                partObj, partName, spec, installedPos, installedRot,
                LeftTray, diameter, diameter, new Vector3(0.0f, 0.0f, visualZOffset),
                markerRadius: Mathf.Clamp(maxRadius * 0.7f, 0.12f, 0.40f),
                alignUprightOnTray: alignUprightOnTray,
                body: body
            );

            SpatialPartRecord rec = new SpatialPartRecord
            {
                Slot = slot,
                IsPlate = false,
                MinZ = float.PositiveInfinity
            };

            for (int i = 0; i < disks.Length; i++)
            {
                rec.Disks.Add(disks[i]);
                if (disks[i].Z < rec.MinZ) rec.MinZ = disks[i].Z;
            }

            SpatialRecords.Add(rec);
            return slot;
        }

        public WatchSlot RegisterMovementSlot(
            GameObject partObj,
            string partName,
            PartSpec spec,
            RotationalBody body,
            Vector3 installedPos,
            Quaternion installedRot,
            float visualZOffset,
            params SpatialDisk[] disks)
        {
            return RegisterMovementSlot(partObj, partName, spec, body, installedPos, installedRot, visualZOffset, false, disks);
        }

        public List<WatchSlot> BuildLinearGearChain(
            string namePrefix,
            WatchPartKind kind,
            Vector2 outDir,
            float zPlane,
            Color gearColor,
            float damping,
            RotationalBody targetBody,
            GearCollider targetCol,
            float targetRadius,
            bool isSettingMesh,
            bool startEnabled,
            bool resyncPhase,
            out RotationalBody driveBody,
            out float drivePerTargetRad)
        {
            List<WatchSlot> slots = new List<WatchSlot>();
            driveBody = null;
            drivePerTargetRad = 1.0f;

            float stemEdgeDist = InnerLimit - 0.34f;
            float totalSpan = stemEdgeDist - targetRadius;
            if (totalSpan < 0.22f) return slots;

            int gearCount = Mathf.Clamp(Mathf.CeilToInt(totalSpan / 0.52f), 2, 4);
            float rGear = totalSpan / (2.0f * gearCount);
            float gearL = LayerSpacing * 0.72f;
            int teeth = Mathf.Clamp(Mathf.RoundToInt(rGear * 46.0f), 10, 18);
            PartSpec gearSpec = PartSpec.SingleGear(kind, rGear, teeth);

            RotationalBody prevBody = null;
            GearCollider prevCol = null;
            float prevRadius = 0.0f;

            for (int k = 0; k < gearCount; k++)
            {
                float distFromOrigin = stemEdgeDist - rGear * (2 * k + 1);
                Vector2 pos2D = outDir * distFromOrigin;
                string gearName = $"{namePrefix}_{k}";
                Vector3 pos3D = new Vector3(pos2D.x, pos2D.y, zPlane);

                RotationalBody body = Controller.AddBody(gearName, 0.0003f, damping, 0.0f);
                GearCollider col = Controller.AddCollider(new GearCollider(
                    body, pos2D.x, pos2D.y, zPlane,
                    rGear * 0.88f, rGear * 1.12f, GearHalfThick
                ));

                GameObject gearObj = new GameObject(gearName);
                gearObj.transform.SetParent(Root, false);
                WatchParts.AddGear(gearObj.transform, Vector3.zero, rGear, teeth, gearColor, gearL);

                WatchSlot slot = RegisterMovementSlot(
                    gearObj, gearName, gearSpec, body, pos3D, Quaternion.identity, 0.0f,
                    new SpatialDisk(pos2D.x, pos2D.y, rGear, zPlane)
                );
                Controller.BindSlotToBody(body, slot);
                slots.Add(slot);

                WatchParts.AddArbor(StaticParts, PlateRegions, pos2D.x, pos2D.y, ZMainplate, zPlane, LayerSpacing, 0.048f);

                if (k == 0)
                {
                    driveBody = body;
                    drivePerTargetRad = ((gearCount % 2 == 0) ? 1.0f : -1.0f) * (targetRadius / rGear);
                }
                else
                {
                    AddChainMesh(prevBody, body, prevRadius, rGear, prevCol, col, isSettingMesh, startEnabled, resyncPhase);
                }

                prevBody = body;
                prevCol = col;
                prevRadius = rGear;
            }

            AddChainMesh(prevBody, targetBody, prevRadius, targetRadius, prevCol, targetCol, isSettingMesh, startEnabled, resyncPhase);
            return slots;
        }

        private void AddChainMesh(
            RotationalBody a, RotationalBody b,
            float rA, float rB,
            GearCollider colA, GearCollider colB,
            bool isSettingMesh, bool startEnabled, bool resyncPhase)
        {
            GearMeshConstraint mesh = new GearMeshConstraint
            {
                GearA = a,
                GearB = b,
                RadiusA = rA,
                RadiusB = rB,
                Backlash = 0.0002f,
                ColliderA = colA,
                ColliderB = colB,
                IsSettingMesh = isSettingMesh,
                IsEnabled = startEnabled
            };
            if (resyncPhase) mesh.ResyncPhase();
            Controller.Sim.Meshes.Add(mesh);
        }

        public WatchSlot BuildLinkageRod(
            string partName,
            string rodMeshName,
            WatchPartKind kind,
            Vector2 startWall2D,
            Vector2 targetPivot2D,
            float endTrim,
            float zPlane,
            float rodWidth,
            float leverThick,
            Color rodColor,
            string tipMeshName,
            out Vector3 pushDir)
        {
            Vector2 vec = targetPivot2D - startWall2D;
            float len = Mathf.Max(0.20f, vec.magnitude - endTrim);
            Vector2 dir2D = vec.sqrMagnitude > 0.0001f ? vec.normalized : Vector2.down;
            Vector2 mid = startWall2D + dir2D * (len * 0.5f);
            Quaternion rot = Quaternion.Euler(0.0f, 0.0f, Mathf.Atan2(dir2D.y, dir2D.x) * Mathf.Rad2Deg);
            pushDir = new Vector3(dir2D.x, dir2D.y, 0.0f);

            GameObject linkObj = new GameObject(partName);
            linkObj.transform.SetParent(Root, false);

            WatchParts.CreatePrimitive(
                linkObj.transform, PrimitiveType.Cube,
                Vector3.zero, Quaternion.identity,
                new Vector3(len, rodWidth, leverThick * 0.85f),
                rodColor, rodMeshName
            );

            if (!string.IsNullOrEmpty(tipMeshName))
            {
                WatchParts.CreatePrimitive(
                    linkObj.transform, PrimitiveType.Cube,
                    new Vector3(len * 0.48f, 0.0f, 0.0f), Quaternion.identity,
                    new Vector3(0.09f, 0.11f, leverThick),
                    new Color(0.76f, 0.78f, 0.84f, 1.0f), tipMeshName, keepCollider: false
                );
            }

            WatchSlot slot = CreateSlotWithPart(
                linkObj, partName, PartSpec.Unique(kind, partName),
                new Vector3(mid.x, mid.y, zPlane), rot,
                LeftTray, Mathf.Min(len + 0.15f, 1.25f), 0.30f,
                markerRadius: 0.18f, alignUprightOnTray: true
            );

            SpatialPartRecord rec = new SpatialPartRecord { Slot = slot, IsPlate = false, MinZ = zPlane };
            rec.Disks.Add(new SpatialDisk(mid.x, mid.y, len * 0.35f, zPlane));
            SpatialRecords.Add(rec);

            return slot;
        }

        public void FinalizeTrayLayouts(Camera cam = null)
        {
            if (cam == null) cam = Camera.main;

            float clearance = CaseRadius + 0.60f;
            float clockBottomClearance = Config != null && Config.Type == WatchType.AlarmClock
                ? CaseRadius + 0.95f
                : CaseRadius + 0.55f;

            Rect leftBounds;
            Rect rightBounds;

            if (TryGetVisibleLocalRect(cam, ZDial, 0.035f, 0.055f, out Rect vis))
            {
                if (TryGetVisibleLocalRect(cam, DeskZ, 0.045f, 0.020f, out Rect deskVis))
                {
                    float desiredH = Mathf.Clamp(deskVis.height * 0.11f, 0.52f, 0.80f);
                    float maxTopY = -clockBottomClearance;
                    float rackTopY = Mathf.Min(deskVis.yMin + desiredH, maxTopY);
                    float rackBottomY = Mathf.Min(deskVis.yMin, rackTopY - 0.52f);

                    ToolRackBounds = Rect.MinMaxRect(deskVis.xMin + 0.15f, rackBottomY, deskVis.xMax - 0.15f, rackTopY);
                }
                else
                {
                    float rackTopY = -clockBottomClearance;
                    ToolRackBounds = Rect.MinMaxRect(vis.xMin + 0.15f, rackTopY - 0.65f, vis.xMax - 0.15f, rackTopY);
                }

                float trayMinY = Mathf.Max(vis.yMin, ToolRackBounds.yMax + 0.22f);
                float leftW = (-clearance) - vis.xMin;
                float rightW = vis.xMax - clearance;

                if (leftW > 0.6f && rightW > 0.6f && (vis.yMax - trayMinY) > 1.0f)
                {
                    leftBounds = Rect.MinMaxRect(vis.xMin, trayMinY, -clearance, vis.yMax);
                    rightBounds = Rect.MinMaxRect(clearance, trayMinY, vis.xMax, vis.yMax);
                }
                else
                {
                    Debug.LogWarning("WatchBuildContext: Camera is too close for side trays — falling back to default tray bounds.");
                    GetFallbackTrayBounds(clearance, out leftBounds, out rightBounds);
                }
            }
            else
            {
                GetFallbackTrayBounds(clearance, out leftBounds, out rightBounds);
                float rackTopY = -clockBottomClearance;
                ToolRackBounds = Rect.MinMaxRect(leftBounds.xMin, rackTopY - 0.68f, rightBounds.xMax, rackTopY);
            }

            LeftTray.PackIntoBounds(leftBounds);
            RightTray.PackIntoBounds(rightBounds);
        }

        private bool TryGetVisibleLocalRect(Camera cam, float localZ, float marginX, float marginY, out Rect localRect)
        {
            localRect = default;
            Transform refTf = WorkbenchRoot != null ? WorkbenchRoot : Root;
            if (cam == null || refTf == null) return false;

            Plane trayPlane = new Plane(refTf.forward, refTf.TransformPoint(new Vector3(0.0f, 0.0f, localZ)));

            Vector2[] corners =
            {
                new Vector2(marginX, marginY),
                new Vector2(1.0f - marginX, marginY),
                new Vector2(marginX, 1.0f - marginY),
                new Vector2(1.0f - marginX, 1.0f - marginY)
            };

            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;

            for (int i = 0; i < 4; i++)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(corners[i].x, corners[i].y, 0.0f));
                if (!trayPlane.Raycast(ray, out float enter) || enter <= 0.0f) return false;

                Vector3 localPt = refTf.InverseTransformPoint(ray.GetPoint(enter));
                if (localPt.x < minX) minX = localPt.x;
                if (localPt.x > maxX) maxX = localPt.x;
                if (localPt.y < minY) minY = localPt.y;
                if (localPt.y > maxY) maxY = localPt.y;
            }

            localRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return localRect.width > 0.1f && localRect.height > 0.1f;
        }

        private void GetFallbackTrayBounds(float clearance, out Rect leftBounds, out Rect rightBounds)
        {
            float halfH = CaseRadius * 1.25f;
            float trayW = CaseRadius * 1.35f;
            leftBounds = Rect.MinMaxRect(-(clearance + trayW), -halfH, -clearance, halfH);
            rightBounds = Rect.MinMaxRect(clearance, -halfH, clearance + trayW, halfH);
        }

        private bool TryGetVisibleLocalRect(Camera cam, float localZ, out Rect localRect)
        {
            localRect = default;
            if (cam == null || Root == null) return false;

            Plane trayPlane = new Plane(Root.forward, Root.TransformPoint(new Vector3(0.0f, 0.0f, localZ)));
            const float marginX = 0.035f;
            const float marginY = 0.05f;

            Vector2[] corners =
            {
                new Vector2(marginX, marginY),
                new Vector2(1.0f - marginX, marginY),
                new Vector2(marginX, 1.0f - marginY),
                new Vector2(1.0f - marginX, 1.0f - marginY)
            };

            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;

            for (int i = 0; i < 4; i++)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(corners[i].x, corners[i].y, 0.0f));
                if (!trayPlane.Raycast(ray, out float enter) || enter <= 0.0f) return false;

                Vector3 localPt = Root.InverseTransformPoint(ray.GetPoint(enter));
                if (localPt.x < minX) minX = localPt.x;
                if (localPt.x > maxX) maxX = localPt.x;
                if (localPt.y < minY) minY = localPt.y;
                if (localPt.y > maxY) maxY = localPt.y;
            }

            localRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return localRect.width > 0.1f && localRect.height > 0.1f;
        }

        public void WireSpatialBlockers()
        {
            SpatialRecords.Sort((a, b) => a.MinZ.CompareTo(b.MinZ));

            for (int i = 0; i < SpatialRecords.Count; i++)
            {
                SpatialPartRecord front = SpatialRecords[i];
                for (int j = 0; j < SpatialRecords.Count; j++)
                {
                    if (i == j) continue;
                    SpatialPartRecord back = SpatialRecords[j];
                    if (OverlapsInFront(front, back))
                    {
                        back.Slot.AddBlocker(front.Slot);
                    }
                }
            }
        }

        private static bool OverlapsInFront(SpatialPartRecord front, SpatialPartRecord back)
        {
            const float zEps = 0.002f;

            if (front.IsPlate && back.IsPlate)
            {
                return front.Plate.ZPos < back.Plate.ZPos - zEps && PlatesOverlapXY(front.Plate, back.Plate);
            }

            if (front.IsPlate && !back.IsPlate)
            {
                for (int d = 0; d < back.Disks.Count; d++)
                {
                    SpatialDisk disk = back.Disks[d];
                    if (front.Plate.ZPos < disk.Z - zEps && WatchLayoutSolver.IsPointInPlate(front.Plate, disk.X, disk.Y, disk.Radius * 0.65f, 0.04f))
                        return true;
                }
                return false;
            }

            if (!front.IsPlate && back.IsPlate)
            {
                for (int d = 0; d < front.Disks.Count; d++)
                {
                    SpatialDisk disk = front.Disks[d];
                    if (disk.Z < back.Plate.ZPos - zEps && WatchLayoutSolver.IsPointInPlate(back.Plate, disk.X, disk.Y, disk.Radius * 0.65f, 0.04f))
                        return true;
                }
                return false;
            }

            for (int a = 0; a < front.Disks.Count; a++)
            {
                SpatialDisk fd = front.Disks[a];
                for (int b = 0; b < back.Disks.Count; b++)
                {
                    SpatialDisk bd = back.Disks[b];
                    if (fd.Z >= bd.Z - zEps) continue;

                    float dx = fd.X - bd.X;
                    float dy = fd.Y - bd.Y;
                    float minDist = (fd.Radius + bd.Radius) * 0.90f;
                    if (dx * dx + dy * dy < minDist * minDist) return true;
                }
            }

            return false;
        }

        private static bool PlatesOverlapXY(PlateRegion a, PlateRegion b)
        {
            if (a.OuterR < b.InnerR || b.OuterR < a.InnerR) return false;

            const int samples = 7;
            float rMidA = 0.5f * (a.InnerR + a.OuterR);
            for (int i = 0; i < samples; i++)
            {
                float ang = Mathf.Lerp(a.StartAngle, a.EndAngle, (float)i / (samples - 1));
                if (WatchLayoutSolver.IsPointInPlate(b, Mathf.Cos(ang) * rMidA, Mathf.Sin(ang) * rMidA, 0.02f, 0.02f))
                    return true;
            }

            float rMidB = 0.5f * (b.InnerR + b.OuterR);
            for (int i = 0; i < samples; i++)
            {
                float ang = Mathf.Lerp(b.StartAngle, b.EndAngle, (float)i / (samples - 1));
                if (WatchLayoutSolver.IsPointInPlate(a, Mathf.Cos(ang) * rMidB, Mathf.Sin(ang) * rMidB, 0.02f, 0.02f))
                    return true;
            }

            return false;
        }
    }
}