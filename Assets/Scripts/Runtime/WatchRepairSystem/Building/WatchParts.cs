using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class WatchParts
    {
        private static readonly Dictionary<Color32, Material> _materialCache = new Dictionary<Color32, Material>();
        private static Shader _cachedShader;
        private static Mesh _cylinderMesh;

        public static Material GetOrCreateMaterial(Color color)
        {
            Color32 key = color;
            if (_materialCache.TryGetValue(key, out Material mat) && mat != null)
            {
                return mat;
            }

            mat = new Material(Resources.Load<Material>("Watch/WatchPartMat"));

            if (mat == null)
            {
                if (_cachedShader == null)
                {
                    _cachedShader = Shader.Find("VNTG/PSXMaster_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
                }

                mat = new Material(_cachedShader)
                {
                    enableInstancing = true
                };
            }

            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            else
                mat.color = color;

            if (color.a < 0.99f)
            {
                ConfigureTransparentMaterial(mat);
            }

            _materialCache[key] = mat;
            return mat;
        }

        private static Mesh GetCylinderMesh()
        {
            if (_cylinderMesh != null) return _cylinderMesh;
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _cylinderMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return _cylinderMesh;
        }

        private static void ConfigureTransparentMaterial(Material mat)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1.0f);
                mat.SetFloat("_Blend", 0.0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Mode", 3.0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
        }

        public static GameObject CreatePrimitive(
            Transform parent,
            PrimitiveType primType,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Color color,
            string name = "Part",
            bool keepCollider = true
        )
        {
            GameObject obj = GameObject.CreatePrimitive(primType);
            obj.name = name;

            Collider col = obj.GetComponent<Collider>();
            if (!keepCollider)
            {
                if (col != null) Object.Destroy(col);
            }
            else if (primType == PrimitiveType.Cylinder && col != null)
            {
                Object.Destroy(col);
                obj.AddComponent<MeshCollider>();
            }

            Transform tf = obj.transform;
            tf.SetParent(parent, false);
            tf.localPosition = localPos;
            tf.localRotation = localRot;
            tf.localScale = localScale;

            MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetOrCreateMaterial(color);
            }

            return obj;
        }

        public static void AddGear(
            Transform parent,
            Vector3 localOffset,
            float radius,
            int teeth,
            Color color,
            float layerSpacing)
        {
            float bodyHalfH = layerSpacing * 0.18f;
            float toothThick = layerSpacing * 0.38f;
            float markerZ = -layerSpacing * 0.22f;
            float markerThick = layerSpacing * 0.05f;

            CreatePrimitive(
                parent, PrimitiveType.Cylinder,
                localOffset,
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(radius * 1.9f, bodyHalfH, radius * 1.9f),
                color, "GearBody"
            );

            float toothLength = radius * 0.22f;
            float toothWidth = (2.0f * Mathf.PI * radius / teeth) * 0.45f;
            for (int i = 0; i < teeth; i++)
            {
                float angle = ((float)i / teeth) * Mathf.PI * 2.0f;
                Vector3 pos = localOffset + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0.0f);
                CreatePrimitive(
                    parent, PrimitiveType.Cube,
                    pos,
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(toothLength, toothWidth, toothThick),
                    color, "GearTooth"
                );
            }

            CreatePrimitive(
                parent, PrimitiveType.Cube,
                localOffset + new Vector3(radius * 0.45f, 0.0f, markerZ),
                Quaternion.identity,
                new Vector3(radius * 0.8f, 0.032f, markerThick),
                Color.black, "GearMarker",
                keepCollider: false
            );
        }

        public static void AddJewelBearing(Transform parent, Vector3 pos, float layerSpacing)
        {
            CreatePrimitive(
                parent, PrimitiveType.Cylinder,
                pos,
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(0.13f, layerSpacing * 0.11f, 0.13f),
                new Color(0.85f, 0.72f, 0.30f, 1.0f), "JewelChaton",
                keepCollider: false
            );
            CreatePrimitive(
                parent, PrimitiveType.Sphere,
                pos + new Vector3(0.0f, 0.0f, -layerSpacing * 0.08f),
                Quaternion.identity,
                new Vector3(0.075f, 0.075f, layerSpacing * 0.45f),
                new Color(0.88f, 0.12f, 0.28f, 1.0f), "RubyJewel",
                keepCollider: false
            );
        }

        public static void AddBaseBushing(Transform parent, float x, float y, float zMainplate, float diameter, float layerSpacing)
        {
            CreatePrimitive(
                parent, PrimitiveType.Cylinder,
                new Vector3(x, y, zMainplate - layerSpacing * 0.10f),
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(diameter * 1.85f, layerSpacing * 0.12f, diameter * 1.85f),
                new Color(0.78f, 0.66f, 0.30f, 1.0f), "BaseBushing",
                keepCollider: false
            );
        }

        public static void AddArbor(
            Transform staticPartsTf,
            List<PlateRegion> plates,
            float x, float y,
            float zMainplate,
            float zFrontmostGear,
            float layerSpacing,
            float diameter = 0.080f)
        {
            float zTop = zFrontmostGear - layerSpacing * 0.28f;
            for (int i = 0; i < plates.Count; i++)
            {
                PlateRegion p = plates[i];
                if (!WatchLayoutSolver.IsPointInPlate(p, x, y, 0.03f, 0.03f)) continue;
                if (p.ZPos < zFrontmostGear)
                {
                    float underside = p.ZPos + p.HalfThick;
                    if (underside > zTop)
                    {
                        zTop = underside;
                    }
                }
            }

            float zBottom = zMainplate;
            if (zBottom - zTop < 0.015f) return;

            float halfLen = 0.5f * (zBottom - zTop);
            float centerZ = 0.5f * (zBottom + zTop);

            CreatePrimitive(
                staticPartsTf, PrimitiveType.Cylinder,
                new Vector3(x, y, centerZ),
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(diameter, halfLen, diameter),
                new Color(0.72f, 0.74f, 0.79f, 1.0f), "GearArbor",
                keepCollider: false
            );

            AddBaseBushing(staticPartsTf, x, y, zMainplate, diameter, layerSpacing);
            AddJewelBearing(staticPartsTf, new Vector3(x, y, zTop), layerSpacing);
        }

        public static GameObject AddScrew(Transform parent, Vector3 localPos, float layerSpacing, string name = "Screw", float scale = 1.6f)
        {
            GameObject screw = new GameObject(name);
            screw.transform.SetParent(parent, false);
            screw.transform.localPosition = localPos;

            float headDiameter = 0.13f * scale;
            float headHalfHeight = layerSpacing * 0.06f * Mathf.Lerp(1.0f, scale, 0.5f);

            GameObject head = CreatePrimitive(
                screw.transform, PrimitiveType.Cylinder,
                Vector3.zero,
                Quaternion.Euler(90.0f, 0.0f, 0.0f),
                new Vector3(headDiameter, headHalfHeight, headDiameter),
                new Color(0.18f, 0.32f, 0.62f, 1.0f), "ScrewHead",
                keepCollider: false
            );

            BoxCollider hitBox = head.AddComponent<BoxCollider>();
            hitBox.size = new Vector3(1.35f, 2.2f, 1.35f);

            CreatePrimitive(
                screw.transform, PrimitiveType.Cube,
                new Vector3(0.0f, 0.0f, -(headHalfHeight + layerSpacing * 0.01f)),
                Quaternion.identity,
                new Vector3(headDiameter * 0.85f, 0.020f * scale, layerSpacing * 0.04f),
                new Color(0.08f, 0.09f, 0.12f, 1.0f), "ScrewSlot",
                keepCollider: false
            );

            return screw;
        }

        public static void AddPalletFork(Transform parent, float length, Color color, float layerSpacing)
        {
            float thick = layerSpacing * 0.38f;
            CreatePrimitive(
                parent, PrimitiveType.Cube,
                new Vector3(length * 0.35f, 0.0f, 0.0f),
                Quaternion.identity,
                new Vector3(length, 0.06f, thick),
                color, "ForkStem"
            );
            CreatePrimitive(
                parent, PrimitiveType.Cube,
                new Vector3(-length * 0.15f, 0.0f, 0.0f),
                Quaternion.identity,
                new Vector3(0.08f, length * 0.85f, thick),
                color, "ForkCross"
            );
        }

        public static void AddBalanceWheel(Transform parent, float radius, Color color, float layerSpacing)
        {
            const int segments = 24;
            float segLen = (2.0f * Mathf.PI * radius / segments) * 1.1f;
            float rimThick = layerSpacing * 0.38f;

            for (int i = 0; i < segments; i++)
            {
                float angle = ((float)i / segments) * Mathf.PI * 2.0f;
                CreatePrimitive(
                    parent, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0.0f),
                    Quaternion.Euler(0.0f, 0.0f, angle * Mathf.Rad2Deg),
                    new Vector3(0.07f, segLen, rimThick),
                    color, "BalanceRim"
                );
            }

            CreatePrimitive(
                parent, PrimitiveType.Cube,
                Vector3.zero,
                Quaternion.identity,
                new Vector3(radius * 2.0f, 0.055f, layerSpacing * 0.30f),
                color, "BalanceSpoke"
            );

            CreatePrimitive(
                parent, PrimitiveType.Sphere,
                new Vector3(-radius * 0.35f, 0.0f, -layerSpacing * 0.22f),
                Quaternion.identity,
                new Vector3(0.08f, 0.08f, layerSpacing * 0.70f),
                Color.red, "ImpulseJewel",
                keepCollider: false
            );

            GameObject hitDisk = new GameObject("BalanceHitArea");
            hitDisk.transform.SetParent(parent, false);
            hitDisk.transform.localPosition = Vector3.zero;
            hitDisk.transform.localRotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
            hitDisk.transform.localScale = new Vector3(radius * 2.0f, layerSpacing * 0.12f, radius * 2.0f);

            MeshCollider hitCol = hitDisk.AddComponent<MeshCollider>();
            hitCol.sharedMesh = GetCylinderMesh();
        }

        public static Transform BuildHand(
            Transform root,
            string name,
            float length,
            float width,
            float zPos,
            Color color
        )
        {
            GameObject hand = new GameObject(name);
            hand.transform.SetParent(root, false);
            hand.transform.localPosition = new Vector3(0.0f, 0.0f, zPos);

            float bladeWidth = Mathf.Max(width * 1.75f, 0.075f);
            const float bladeThickness = 0.018f;

            GameObject blade = CreatePrimitive(
                hand.transform, PrimitiveType.Cube,
                new Vector3(0.0f, length * 0.42f, 0.0f),
                Quaternion.identity,
                new Vector3(bladeWidth, length, bladeThickness),
                color, "HandBlade"
            );

            BoxCollider box = blade.GetComponent<BoxCollider>();
            const float minHitWidth = 0.12f;
            if (box != null && bladeWidth < minHitWidth)
            {
                box.size = new Vector3(minHitWidth / bladeWidth, 1.0f, 2.0f);
            }

            return hand.transform;
        }
    }
}