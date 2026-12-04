using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public enum RepairSupplyKind
    {
        SpareTeeth = 0,
        SpareSprings = 1
    }

    public class WatchRepairSupply : MonoBehaviour
    {
        private RepairSupplyKind _supplyKind;
        private string _displayName;
        private string _description;
        private PartDamageKind _repairsDamage;
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();

        public RepairSupplyKind SupplyKind => _supplyKind;
        public string DisplayName => _displayName;
        public string Description => _description;
        public PartDamageKind RepairsDamage => _repairsDamage;
        public IReadOnlyList<MeshRenderer> Renderers => _renderers;

        public bool CanRepair(WatchPart part)
        {
            return part != null && part.DamageKind == _repairsDamage;
        }

        public GameObject CreateDraggedVisual(Transform parent)
        {
            GameObject visual = new GameObject($"Dragged_{_supplyKind}");
            visual.transform.SetParent(parent, false);
            visual.transform.localScale = transform.localScale;

            if (_supplyKind == RepairSupplyKind.SpareTeeth)
            {
                Color brass = new Color(0.86f, 0.70f, 0.30f, 1.0f);
                WatchParts.CreatePrimitive(
                    visual.transform, PrimitiveType.Cube,
                    new Vector3(-0.04f, 0.0f, 0.0f), Quaternion.Euler(0.0f, 0.0f, 18.0f),
                    new Vector3(0.09f, 0.045f, 0.035f), brass, "ToothA", keepCollider: false
                );
                WatchParts.CreatePrimitive(
                    visual.transform, PrimitiveType.Cube,
                    new Vector3(0.04f, 0.02f, 0.0f), Quaternion.Euler(0.0f, 0.0f, -12.0f),
                    new Vector3(0.09f, 0.045f, 0.035f), brass, "ToothB", keepCollider: false
                );
            }
            else
            {
                Color springSteel = new Color(0.28f, 0.48f, 0.78f, 1.0f);
                const int segs = 10;
                for (int i = 0; i < segs; i++)
                {
                    float t = i / (float)(segs - 1);
                    float ang = t * Mathf.PI * 2.6f;
                    float rad = Mathf.Lerp(0.035f, 0.11f, t);
                    WatchParts.CreatePrimitive(
                        visual.transform, PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad, 0.0f),
                        Quaternion.Euler(0.0f, 0.0f, ang * Mathf.Rad2Deg),
                        new Vector3(0.022f, 0.055f, 0.020f), springSteel, $"Coil_{i}", keepCollider: false
                    );
                }
            }

            return visual;
        }

        public static void EnsureWorkbenchSupplies(
            Transform workbenchRoot,
            Rect supplyZoneLocal,
            float matSurfaceZ,
            float scaleBoost = 1.45f
        )
        {
            if (workbenchRoot == null) return;
            if (workbenchRoot.Find("SupplyDish_SpareTeeth") != null) return;

            const float baseDiameter = 0.56f;
            float maxScaleByHeight = (supplyZoneLocal.height * 0.78f) / baseDiameter;
            float maxScaleByWidth = (supplyZoneLocal.width * 0.38f) / baseDiameter;
            float dishScale = Mathf.Clamp(Mathf.Min(maxScaleByHeight, maxScaleByWidth) * (scaleBoost / 1.45f), 0.02f, 1.80f);

            float tinZ = matSurfaceZ - 0.025f * dishScale;
            float centerY = supplyZoneLocal.center.y;
            Vector3 teethPos = new Vector3(Mathf.Lerp(supplyZoneLocal.xMin, supplyZoneLocal.xMax, 0.28f), centerY, tinZ);
            Vector3 springsPos = new Vector3(Mathf.Lerp(supplyZoneLocal.xMin, supplyZoneLocal.xMax, 0.72f), centerY, tinZ);

            CreateDish(
                workbenchRoot, "SupplyDish_SpareTeeth", teethPos, dishScale,
                RepairSupplyKind.SpareTeeth, "Spare Teeth Tin",
                "Replacement brass gear teeth. Drag onto a chipped gear to rebuild missing teeth.",
                PartDamageKind.MissingTeeth
            );

            CreateDish(
                workbenchRoot, "SupplyDish_SpareSprings", springsPos, dishScale,
                RepairSupplyKind.SpareSprings, "Spare Springs Tin",
                "Coiled mainsprings & hairsprings. Drag onto a barrel or balance wheel with a snapped spring.",
                PartDamageKind.SnappedSpring
            );
        }

        private static WatchRepairSupply CreateDish(
            Transform parent, string objName, Vector3 localPos, float dishScale,
            RepairSupplyKind kind, string displayName, string description, PartDamageKind repairsDamage)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localScale = Vector3.one * dishScale;

            Color tinBase = new Color(0.24f, 0.26f, 0.30f, 1.0f);
            Color tinRim = new Color(0.46f, 0.49f, 0.54f, 1.0f);

            GameObject baseObj = WatchParts.CreatePrimitive(
                root.transform, PrimitiveType.Cylinder,
                Vector3.zero, Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.56f, 0.025f, 0.56f), tinBase, "TinBase", keepCollider: false
            );
            BoxCollider col = baseObj.AddComponent<BoxCollider>();
            col.size = new Vector3(1.15f, 3.0f, 1.15f);

            const int rimSegs = 12;
            for (int i = 0; i < rimSegs; i++)
            {
                float ang = (i / (float)rimSegs) * Mathf.PI * 2.0f;
                WatchParts.CreatePrimitive(
                    root.transform, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(ang) * 0.27f, Mathf.Sin(ang) * 0.27f, -0.028f),
                    Quaternion.Euler(0.0f, 0.0f, ang * Mathf.Rad2Deg),
                    new Vector3(0.032f, 0.16f, 0.055f), tinRim, "TinRim", keepCollider: false
                );
            }

            if (kind == RepairSupplyKind.SpareTeeth)
            {
                Color brass = new Color(0.86f, 0.70f, 0.30f, 1.0f);
                Vector2[] offsets =
                {
                    new Vector2(-0.09f,  0.07f), new Vector2( 0.08f,  0.08f),
                    new Vector2(-0.11f, -0.06f), new Vector2( 0.02f, -0.02f),
                    new Vector2( 0.10f, -0.07f), new Vector2(-0.01f,  0.11f)
                };
                for (int i = 0; i < offsets.Length; i++)
                {
                    WatchParts.CreatePrimitive(
                        root.transform, PrimitiveType.Cube,
                        new Vector3(offsets[i].x, offsets[i].y, -0.032f),
                        Quaternion.Euler(0.0f, 0.0f, i * 37.0f),
                        new Vector3(0.085f, 0.042f, 0.024f), brass, $"SpareTooth_{i}", keepCollider: false
                    );
                }
            }
            else
            {
                Color springSteel = new Color(0.28f, 0.48f, 0.78f, 1.0f);
                const int segs = 14;
                for (int i = 0; i < segs; i++)
                {
                    float t = i / (float)(segs - 1);
                    float ang = t * Mathf.PI * 3.2f;
                    float rad = Mathf.Lerp(0.04f, 0.17f, t);
                    WatchParts.CreatePrimitive(
                        root.transform, PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad, -0.032f),
                        Quaternion.Euler(0.0f, 0.0f, ang * Mathf.Rad2Deg),
                        new Vector3(0.022f, 0.060f, 0.022f), springSteel, $"SpareCoil_{i}", keepCollider: false
                    );
                }
            }

            WatchRepairSupply supply = root.AddComponent<WatchRepairSupply>();
            supply._supplyKind = kind;
            supply._displayName = displayName;
            supply._description = description;
            supply._repairsDamage = repairsDamage;
            supply._renderers.AddRange(root.GetComponentsInChildren<MeshRenderer>(true));
            return supply;
        }
    }
}