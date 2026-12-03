using UnityEngine;

namespace Horology
{
    public struct WatchToolBuildRefs
    {
        public Transform SpinNode;
        public Transform ProngLeft;
        public Transform ProngRight;
        public MeshRenderer LensRenderer;
        public Transform LensTransform;
        public float LensRadius;
        public Transform OilDropNode;
    }

    public static class WatchToolBuilder
    {
        public static GameObject BuildTool(
            Transform parent,
            WatchToolType toolType,
            Color accentColor,
            out WatchToolBuildRefs refs)
        {
            refs = default;

            GameObject root = new GameObject($"Tool_{toolType}");
            root.transform.SetParent(parent, false);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            Color steel = new Color(0.76f, 0.79f, 0.84f, 1.0f);
            Color darkSteel = new Color(0.45f, 0.48f, 0.54f, 1.0f);
            Color brass = new Color(0.84f, 0.68f, 0.30f, 1.0f);

            switch (toolType)
            {
                case WatchToolType.Screwdriver:
                    {
                        refs.SpinNode = visual.transform;

                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(0.0f, 0.06f, 0.0f), Quaternion.identity,
                            new Vector3(0.065f, 0.12f, 0.020f), darkSteel, "BladeTip", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.34f, 0.0f), Quaternion.identity,
                            new Vector3(0.055f, 0.24f, 0.055f), steel, "Shaft", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.60f, 0.0f), Quaternion.identity,
                            new Vector3(0.11f, 0.05f, 0.11f), brass, "Collar", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 1.02f, 0.0f), Quaternion.identity,
                            new Vector3(0.15f, 0.38f, 0.15f), accentColor, "Handle", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 1.44f, 0.0f), Quaternion.identity,
                            new Vector3(0.19f, 0.04f, 0.19f), brass, "SwivelCap", keepCollider: false);

                        BoxCollider col = root.AddComponent<BoxCollider>();
                        col.center = new Vector3(0.0f, 0.74f, 0.0f);
                        col.size = new Vector3(0.28f, 1.52f, 0.24f);
                        break;
                    }

                case WatchToolType.Tweezers:
                    {
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(0.0f, 1.32f, 0.0f), Quaternion.identity,
                            new Vector3(0.14f, 0.18f, 0.045f), accentColor, "TweezerBridge", keepCollider: false);

                        GameObject pL = new GameObject("ProngLeft");
                        pL.transform.SetParent(visual.transform, false);
                        pL.transform.localPosition = new Vector3(-0.045f, 1.24f, 0.0f);
                        WatchParts.CreatePrimitive(pL.transform, PrimitiveType.Cube,
                            new Vector3(0.01f, -0.62f, 0.0f), Quaternion.Euler(0.0f, 0.0f, 2.2f),
                            new Vector3(0.036f, 1.24f, 0.042f), accentColor, "ProngMeshL", keepCollider: false);
                        refs.ProngLeft = pL.transform;

                        GameObject pR = new GameObject("ProngRight");
                        pR.transform.SetParent(visual.transform, false);
                        pR.transform.localPosition = new Vector3(0.045f, 1.24f, 0.0f);
                        WatchParts.CreatePrimitive(pR.transform, PrimitiveType.Cube,
                            new Vector3(-0.01f, -0.62f, 0.0f), Quaternion.Euler(0.0f, 0.0f, -2.2f),
                            new Vector3(0.036f, 1.24f, 0.042f), accentColor, "ProngMeshR", keepCollider: false);
                        refs.ProngRight = pR.transform;

                        BoxCollider col = root.AddComponent<BoxCollider>();
                        col.center = new Vector3(0.0f, 0.72f, 0.0f);
                        col.size = new Vector3(0.28f, 1.48f, 0.22f);
                        break;
                    }

                case WatchToolType.HandPuller:
                    {
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(-0.06f, 0.14f, 0.0f), Quaternion.Euler(0.0f, 0.0f, -10.0f),
                            new Vector3(0.035f, 0.28f, 0.045f), steel, "JawLeft", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(0.06f, 0.14f, 0.0f), Quaternion.Euler(0.0f, 0.0f, 10.0f),
                            new Vector3(0.035f, 0.28f, 0.045f), steel, "JawRight", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.45f, 0.0f), Quaternion.identity,
                            new Vector3(0.042f, 0.36f, 0.042f), darkSteel, "CenterPin", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.72f, 0.0f), Quaternion.identity,
                            new Vector3(0.18f, 0.34f, 0.18f), accentColor, "PullerBody", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(0.0f, 1.18f, 0.0f), Quaternion.identity,
                            new Vector3(0.42f, 0.08f, 0.12f), brass, "PlungerBar", keepCollider: false);

                        BoxCollider col = root.AddComponent<BoxCollider>();
                        col.center = new Vector3(0.0f, 0.62f, 0.0f);
                        col.size = new Vector3(0.46f, 1.28f, 0.24f);
                        break;
                    }

                case WatchToolType.MagnifyingGlass:
                    {
                        const float lensR = 0.40f;
                        const int rimSegs = 28;
                        float segLen = (2.0f * Mathf.PI * lensR / rimSegs) * 1.18f;

                        for (int i = 0; i < rimSegs; i++)
                        {
                            float a = ((float)i / rimSegs) * Mathf.PI * 2.0f;
                            WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                                new Vector3(Mathf.Cos(a) * lensR, Mathf.Sin(a) * lensR, 0.0f),
                                Quaternion.Euler(0.0f, 0.0f, a * Mathf.Rad2Deg),
                                new Vector3(0.075f, segLen, 0.09f),
                                accentColor, "LensRim", keepCollider: false);
                        }

                        GameObject lensObj = new GameObject("MagnifierLens");
                        lensObj.transform.SetParent(visual.transform, false);
                        MeshFilter mf = lensObj.AddComponent<MeshFilter>();
                        mf.sharedMesh = CreateCircleDiskMesh(lensR - 0.025f, 32);
                        MeshRenderer mr = lensObj.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = WatchParts.GetOrCreateMaterial(new Color(0.72f, 0.88f, 0.96f, 0.38f));

                        refs.LensRenderer = mr;
                        refs.LensTransform = lensObj.transform;
                        refs.LensRadius = lensR - 0.025f;

                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, lensR + 0.08f, 0.0f), Quaternion.identity,
                            new Vector3(0.11f, 0.08f, 0.11f), brass, "LensFerrule", keepCollider: false);
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, lensR + 0.56f, 0.0f), Quaternion.identity,
                            new Vector3(0.13f, 0.42f, 0.13f), new Color(0.24f, 0.15f, 0.10f, 1.0f), "LensHandle", keepCollider: false);

                        BoxCollider col = root.AddComponent<BoxCollider>();
                        col.center = new Vector3(0.0f, 0.32f, 0.0f);
                        col.size = new Vector3(lensR * 2.1f, lensR * 2.0f + 0.95f, 0.22f);
                        break;
                    }

                case WatchToolType.Oiler:
                    {
                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.18f, 0.0f), Quaternion.identity,
                            new Vector3(0.018f, 0.18f, 0.018f), steel, "OilerNeedle", keepCollider: false);

                        GameObject dropObj = WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Sphere,
                            new Vector3(0.0f, 0.02f, 0.0f), Quaternion.identity,
                            new Vector3(0.048f, 0.056f, 0.048f),
                            new Color(0.95f, 0.72f, 0.18f, 0.90f), "OilDroplet", keepCollider: false);
                        refs.OilDropNode = dropObj.transform;

                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.42f, 0.0f), Quaternion.identity,
                            new Vector3(0.075f, 0.08f, 0.075f), brass, "OilerCollar", keepCollider: false);

                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cylinder,
                            new Vector3(0.0f, 0.94f, 0.0f), Quaternion.identity,
                            new Vector3(0.105f, 0.46f, 0.105f), accentColor, "OilerHandle", keepCollider: false);

                        WatchParts.CreatePrimitive(visual.transform, PrimitiveType.Cube,
                            new Vector3(0.0f, 1.42f, 0.0f), Quaternion.Euler(0.0f, 45.0f, 0.0f),
                            new Vector3(0.13f, 0.06f, 0.13f), darkSteel, "OilerCap", keepCollider: false);

                        BoxCollider col = root.AddComponent<BoxCollider>();
                        col.center = new Vector3(0.0f, 0.72f, 0.0f);
                        col.size = new Vector3(0.24f, 1.48f, 0.22f);
                        break;
                    }
            }

            return root;
        }

        private static Mesh CreateCircleDiskMesh(float radius, int segments)
        {
            Mesh mesh = new Mesh { name = "MagnifierLensMesh" };
            Vector3[] verts = new Vector3[segments + 1];
            Vector3[] normals = new Vector3[segments + 1];
            Vector2[] uvs = new Vector2[segments + 1];
            int[] tris = new int[segments * 3];

            verts[0] = Vector3.zero;
            normals[0] = Vector3.back;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float a = ((float)i / segments) * Mathf.PI * 2.0f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i + 1] = new Vector3(c * radius, s * radius, 0.0f);
                normals[i + 1] = Vector3.back;
                uvs[i + 1] = new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f);

                int next = (i + 1) % segments;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}