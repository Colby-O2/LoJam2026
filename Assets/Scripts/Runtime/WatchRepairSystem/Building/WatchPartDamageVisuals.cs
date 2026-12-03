using UnityEngine;

namespace Horology
{
    public static class WatchPartDamageVisuals
    {
        private static readonly Color RustTint = new Color(0.36f, 0.19f, 0.10f, 1.0f);
        private static readonly Color FracturedMetal = new Color(0.14f, 0.13f, 0.15f, 1.0f);
        private static readonly Color ScorchedHub = new Color(0.24f, 0.20f, 0.18f, 1.0f);

        public static void ApplyVisualDamage(WatchPart part)
        {
            if (part == null || !part.IsBroken) return;

            switch (part.DamageKind)
            {
                case PartDamageKind.MissingTeeth:
                    ApplyMissingTeeth(part);
                    break;

                case PartDamageKind.Corroded:
                    TintAllRenderers(part.transform, RustTint, 0.58f);
                    break;

                case PartDamageKind.BentPivot:
                    ApplyBentPivot(part.transform);
                    break;

                case PartDamageKind.SnappedSpring:
                    ApplySnappedSpring(part.transform);
                    break;

                case PartDamageKind.BrokenMechanism:
                    ApplyBrokenMechanism(part.transform);
                    break;
            }

            part.RefreshRenderers();
        }

        private static void ApplyMissingTeeth(WatchPart part)
        {
            Transform root = part.transform;
            int chippedCount = 0;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name != "GearTooth") continue;

                float toothAngle = Mathf.Atan2(child.localPosition.y, child.localPosition.x);
                float delta = Mathf.Abs(Mathf.DeltaAngle(toothAngle * Mathf.Rad2Deg, part.MissingToothAngle * Mathf.Rad2Deg)) * Mathf.Deg2Rad;

                if (delta <= part.MissingToothHalfArc)
                {
                    Vector3 s = child.localScale;
                    child.localScale = new Vector3(s.x * 0.25f, s.y * 0.72f, s.z);
                    child.localPosition = new Vector3(child.localPosition.x * 0.90f, child.localPosition.y * 0.90f, child.localPosition.z);

                    MeshRenderer mr = child.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = WatchParts.GetOrCreateMaterial(FracturedMetal);
                    chippedCount++;
                }
            }

            if (chippedCount == 0)
            {
                TintAllRenderers(root, FracturedMetal, 0.35f);
            }
        }

        private static void ApplyBentPivot(Transform root)
        {
            Quaternion wobbleTilt = Quaternion.Euler(6.0f, -4.0f, 0.0f);
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                child.localPosition = wobbleTilt * child.localPosition;
                child.localRotation = wobbleTilt * child.localRotation;
            }

            TintAllRenderers(root, ScorchedHub, 0.28f);
        }

        private static void ApplySnappedSpring(Transform root)
        {
            TintAllRenderers(root, ScorchedHub, 0.32f);

            WatchParts.CreatePrimitive(
                root, PrimitiveType.Cube,
                new Vector3(0.0f, 0.0f, -0.022f),
                Quaternion.Euler(0.0f, 0.0f, 34.0f),
                new Vector3(0.42f, 0.032f, 0.018f),
                FracturedMetal, "SpringFractureLine",
                keepCollider: false
            );
        }

        private static void ApplyBrokenMechanism(Transform root)
        {
            bool bentBlade = false;
            Quaternion handBend = Quaternion.Euler(0.0f, 0.0f, 15.0f);

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == "HandBlade")
                {
                    child.localPosition = handBend * child.localPosition;
                    child.localRotation = handBend * child.localRotation;
                    bentBlade = true;
                }
            }

            if (!bentBlade)
            {
                WatchParts.CreatePrimitive(
                    root, PrimitiveType.Cube,
                    new Vector3(0.0f, 0.0f, -0.016f),
                    Quaternion.Euler(0.0f, 0.0f, -40.0f),
                    new Vector3(0.18f, 0.028f, 0.024f),
                    FracturedMetal, "MechanismCrack",
                    keepCollider: false
                );
            }

            TintAllRenderers(root, FracturedMetal, 0.35f);
        }

        private static void TintAllRenderers(Transform root, Color targetTint, float strength)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;

                Color baseCol = r.sharedMaterial.HasProperty("_BaseColor")
                    ? r.sharedMaterial.GetColor("_BaseColor")
                    : r.sharedMaterial.color;

                Color blended = Color.Lerp(baseCol, targetTint, strength);
                blended.a = baseCol.a;
                r.sharedMaterial = WatchParts.GetOrCreateMaterial(blended);
            }
        }
    }
}