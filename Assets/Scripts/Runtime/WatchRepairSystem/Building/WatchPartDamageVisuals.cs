using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchPartVisualSnapshot : MonoBehaviour
    {
        public struct ChildState
        {
            public Transform Target;
            public Vector3 LocalPos;
            public Quaternion LocalRot;
            public Vector3 LocalScale;
            public MeshRenderer Renderer;
            public Material OriginalMaterial;
        }

        private readonly List<ChildState> _states = new List<ChildState>();
        private bool _captured;

        public void CaptureIfNeeded()
        {
            if (_captured) return;
            _captured = true;
            _states.Clear();

            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (t == transform) continue;

                MeshRenderer mr = t.GetComponent<MeshRenderer>();
                _states.Add(new ChildState
                {
                    Target = t,
                    LocalPos = t.localPosition,
                    LocalRot = t.localRotation,
                    LocalScale = t.localScale,
                    Renderer = mr,
                    OriginalMaterial = mr != null ? mr.sharedMaterial : null
                });
            }
        }

        public void Restore()
        {
            if (!_captured) return;

            for (int i = 0; i < _states.Count; i++)
            {
                ChildState s = _states[i];
                if (s.Target == null) continue;

                s.Target.localPosition = s.LocalPos;
                s.Target.localRotation = s.LocalRot;
                s.Target.localScale = s.LocalScale;

                if (s.Renderer != null && s.OriginalMaterial != null)
                {
                    s.Renderer.sharedMaterial = s.OriginalMaterial;
                }
            }
        }
    }

    public static class WatchPartDamageVisuals
    {
        private static readonly Color DryResidueColor = new Color(0.28f, 0.22f, 0.16f, 1.0f);
        private static readonly Color FracturedMetal = new Color(0.14f, 0.13f, 0.15f, 1.0f);
        private static readonly Color ScorchedHub = new Color(0.24f, 0.20f, 0.18f, 1.0f);

        public static void ApplyVisualDamage(WatchPart part)
        {
            if (part == null || !part.IsBroken) return;

            WatchPartVisualSnapshot snapshot = part.GetComponent<WatchPartVisualSnapshot>()
                ?? part.gameObject.AddComponent<WatchPartVisualSnapshot>();
            snapshot.CaptureIfNeeded();

            switch (part.DamageKind)
            {
                case PartDamageKind.MissingTeeth:
                    ApplyMissingTeeth(part);
                    break;

                case PartDamageKind.DryBearing:
                    ApplyDryBearing(part.transform);
                    break;

                case PartDamageKind.BentPivot:
                    ApplyBentPivot(part);
                    break;

                case PartDamageKind.SnappedSpring:
                    ApplySnappedSpring(part.transform);
                    break;
                case PartDamageKind.LooseMechanism:
                    ApplyLooseMechanism(part.transform);
                    break;
            }

            part.RefreshRenderers();
        }

        public static void ClearVisualDamage(WatchPart part)
        {
            if (part == null) return;

            Transform root = part.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                string n = child.name;
                if (n == "DryBearingResidue" || n == "SpringFractureLine" || n == "LooseScrewHead")
                {
                    Object.Destroy(child.gameObject);
                }
            }

            WatchPartVisualSnapshot snapshot = part.GetComponent<WatchPartVisualSnapshot>();
            snapshot?.Restore();

            part.RefreshRenderers();
        }

        private static void ApplyDryBearing(Transform root)
        {
            if (root.Find("DryBearingResidue") != null) return;

            WatchParts.CreatePrimitive(
                root, PrimitiveType.Cylinder,
                new Vector3(0.0f, 0.0f, -0.020f),
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.22f, 0.012f, 0.22f),
                DryResidueColor, "DryBearingResidue",
                keepCollider: false
            );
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

        private static void ApplyBentPivot(WatchPart part)
        {
            Transform root = part.transform;
            Quaternion wobbleTilt = Quaternion.Euler(11.0f, -7.5f, 0.0f);

            Vector3 runoutOffset = new Vector3(
                Mathf.Cos(part.MissingToothAngle),
                Mathf.Sin(part.MissingToothAngle),
                0.0f
            ) * 0.045f;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                Vector3 planeCenter = new Vector3(0.0f, 0.0f, child.localPosition.z);
                Vector3 inPlane = child.localPosition - planeCenter;

                child.localPosition = planeCenter + (wobbleTilt * inPlane) + runoutOffset;
                child.localRotation = wobbleTilt * child.localRotation;
            }

            TintAllRenderers(root, ScorchedHub, 0.30f);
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

        private static void ApplyLooseMechanism(Transform root)
        {
            Quaternion cockedRot = Quaternion.Euler(0.0f, 0.0f, 8.5f);
            Vector3 liftOffset = new Vector3(0.0f, 0.0f, -0.016f);

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                child.localPosition = (cockedRot * child.localPosition) + liftOffset;
                child.localRotation = cockedRot * child.localRotation;
            }

            if (root.Find("LooseScrewHead") == null)
            {
                Color screwSteel = new Color(0.76f, 0.78f, 0.84f, 1.0f);
                Color slotDark = new Color(0.14f, 0.14f, 0.16f, 1.0f);

                GameObject screw = WatchParts.CreatePrimitive(
                    root, PrimitiveType.Cylinder,
                    new Vector3(0.0f, 0.0f, -0.032f),
                    Quaternion.Euler(90.0f, 0.0f, 0.0f),
                    new Vector3(0.11f, 0.018f, 0.11f),
                    screwSteel, "LooseScrewHead",
                    keepCollider: false
                );

                WatchParts.CreatePrimitive(
                    screw.transform, PrimitiveType.Cube,
                    new Vector3(0.0f, -0.95f, 0.0f),
                    Quaternion.Euler(0.0f, 28.0f, 0.0f),
                    new Vector3(0.95f, 0.28f, 0.16f),
                    slotDark, "LooseScrewSlot",
                    keepCollider: false
                );
            }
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