using UnityEngine;

namespace Horology
{
    [System.Serializable]
    public class WorkbenchSurface
    {
        [SerializeField] private Transform _surfaceQuad;
        [SerializeField] private float _cameraFallbackDistance = 9.5f;

        public bool HasQuad => _surfaceQuad != null;
        public Transform SurfaceQuad => _surfaceQuad;
        public float CameraFallbackDistance => _cameraFallbackDistance;

        public Vector3 GetSurfaceForward(Transform workbenchRoot, Camera cam = null)
        {
            if (_surfaceQuad != null) return _surfaceQuad.forward;
            if (cam != null) return cam.transform.forward;
            return workbenchRoot.forward;
        }

        public Quaternion GetSurfaceRotation(Transform workbenchRoot, Camera cam = null)
        {
            if (_surfaceQuad != null) return _surfaceQuad.rotation;
            if (cam != null) return cam.transform.rotation;
            return workbenchRoot.rotation;
        }

        public Vector3 ViewportToWorld(
            Transform workbenchRoot,
            Camera cam,
            float u,
            float v,
            float heightOffSurface = 0.0f)
        {
            if (_surfaceQuad != null)
            {
                Vector3 quadLocal = new Vector3(u - 0.5f, v - 0.5f, 0.0f);
                Vector3 onSurface = _surfaceQuad.TransformPoint(quadLocal);
                return onSurface - _surfaceQuad.forward * heightOffSurface;
            }

            if (cam != null)
            {
                float depth = Mathf.Max(cam.nearClipPlane + 1.0f, _cameraFallbackDistance - heightOffSurface);
                return cam.ViewportToWorldPoint(new Vector3(u, v, depth));
            }

            return workbenchRoot.position - workbenchRoot.forward * heightOffSurface;
        }

        public Vector3 ViewportToLocal(
            Transform workbenchRoot,
            Camera cam,
            float u,
            float v,
            float heightOffSurface = 0.0f)
        {
            return workbenchRoot.InverseTransformPoint(ViewportToWorld(workbenchRoot, cam, u, v, heightOffSurface));
        }

        public Rect GetRegionLocalRect(
            Transform workbenchRoot,
            Camera cam,
            float uMin,
            float uMax,
            float vMin,
            float vMax,
            out float localZ)
        {
            Vector3 bl = ViewportToLocal(workbenchRoot, cam, uMin, vMin);
            Vector3 tr = ViewportToLocal(workbenchRoot, cam, uMax, vMax);
            localZ = 0.5f * (bl.z + tr.z);

            float xMin = Mathf.Min(bl.x, tr.x);
            float yMin = Mathf.Min(bl.y, tr.y);
            float width = Mathf.Max(0.001f, Mathf.Abs(tr.x - bl.x));
            float height = Mathf.Max(0.001f, Mathf.Abs(tr.y - bl.y));
            return new Rect(xMin, yMin, width, height);
        }

        public void GetWatchMountPose(
            Transform workbenchRoot,
            Camera cam,
            Vector2 watchViewportCenter,
            float mountLift,
            out Vector3 worldPos,
            out Quaternion worldRot)
        {
            worldPos = ViewportToWorld(workbenchRoot, cam, watchViewportCenter.x, watchViewportCenter.y, mountLift);
            worldRot = GetSurfaceRotation(workbenchRoot, cam);
        }
    }
}