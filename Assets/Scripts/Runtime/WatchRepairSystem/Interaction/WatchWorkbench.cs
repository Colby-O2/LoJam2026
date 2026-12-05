using UnityEngine;

namespace Horology
{
    public class WatchWorkbench : MonoBehaviour
    {
        [Header("Workbench Alignment")]
        [SerializeField] private WorkbenchSurface _surface = new WorkbenchSurface();
        [SerializeField] private Camera _alignmentCamera;

        [Header("Watch Working Area")]
        [SerializeField] private float _workAreaUMin = 0.20f;
        [SerializeField] private float _workAreaUMax = 0.80f;
        [SerializeField, Range(0.4f, 1.0f)] private float _watchFillFraction = 0.88f;

        [Header("Catalogs")]
        [SerializeField] private WatchTooltipCatalogSO _tooltipCatalog;
        [SerializeField] private WatchToolCatalogSO _toolCatalog;

        [Header("Tray Regions")]
        [SerializeField] private float _trayOuterMarginU = 0.025f;
        [SerializeField] private float _trayTopV = 0.96f;
        [SerializeField] private float _trayToolbarGapV = 0.04f;
        [SerializeField] private float _trayWatchGap = 0.28f;

        private WatchToolController _tools;
        private WatchTooltipUI _tooltip;
        private WatchInteractor _interactor;
        private WatchController _activeWatch;
        private WatchTicketPaper _ticketPaper;
        private bool _initialized;

        public WorkbenchSurface Surface => _surface;
        public WatchController ActiveWatch => _activeWatch;
        public WatchToolController Tools => _tools;
        public WatchTooltipUI Tooltip => _tooltip;
        public WatchInteractor Interactor => _interactor;
        public WatchTicketPaper TicketPaper => _ticketPaper;

        private Camera ResolvedCamera => _alignmentCamera != null ? _alignmentCamera : Camera.main;

        private void Start()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            Camera cam = ResolvedCamera;

            if (_surface.HasQuad)
            {
                transform.position = _surface.SurfaceQuad.position;
                transform.rotation = _surface.SurfaceQuad.rotation;

                if (_surface.SurfaceQuad.TryGetComponent(out Collider quadCol))
                {
                    quadCol.enabled = false;
                }
            }
            else if (cam != null)
            {
                transform.position = _surface.ViewportToWorld(transform, cam, 0.5f, 0.5f, 0.0f);
                transform.rotation = cam.transform.rotation;
            }

            _tools = GetComponent<WatchToolController>() ?? gameObject.AddComponent<WatchToolController>();
            _ticketPaper = GetComponent<WatchTicketPaper>() ?? gameObject.AddComponent<WatchTicketPaper>();
            _tooltip = GetComponent<WatchTooltipUI>() ?? gameObject.AddComponent<WatchTooltipUI>();
            _interactor = GetComponent<WatchInteractor>() ?? gameObject.AddComponent<WatchInteractor>();

            _tooltip.Initialize(_tooltipCatalog);
            _tools.Initialize(_surface, _toolCatalog, cam);
            _ticketPaper.Initialize(_surface, cam);
            WatchRepairSupply.EnsureWorkbenchSupplies(transform, _tools.SupplyZoneLocalRect, _tools.BenchSurfaceZ);
            _interactor.BindWatch(_activeWatch, _tools, _tooltip, _surface);
        }

        public void EnableInput()
        {
            _ticketPaper.EnableInput = true;
            _interactor.EnableInput = true;
        }

        public void DisableInput()
        {
            _ticketPaper.EnableInput = false;
            _interactor.EnableInput = false;
        }

        public void MountWatch(WatchController watch, bool alignToSurface = true)
        {
            EnsureInitialized();

            if (_activeWatch == watch) return;
            if (_activeWatch != null) UnmountWatch(destroyWatch: false);

            _activeWatch = watch;

            if (_activeWatch != null)
            {
                _activeWatch.gameObject.SetActive(true);
                _activeWatch.transform.SetParent(transform, false);

                if (alignToSurface)
                {
                    FitWatchToWorkingArea(_activeWatch);
                }

                RepackWatchTrays(_activeWatch);
            }

            _tools.SetActiveWatch(_activeWatch);
            _interactor.BindWatch(_activeWatch, _tools, _tooltip, _surface);
        }

        public void SetActiveTicket(WatchTicketSO ticket, WatchDiagnosticReport report)
        {
            EnsureInitialized();
            _ticketPaper.SetTicket(ticket, _activeWatch, report);
        }

        public WatchController UnmountWatch(bool destroyWatch = false)
        {
            EnsureInitialized();

            WatchController previous = _activeWatch;
            _activeWatch = null;

            _tools.SetActiveWatch(null);
            _ticketPaper?.ClearTicket();
            _interactor.BindWatch(null, _tools, _tooltip, _surface);

            if (previous != null)
            {
                if (destroyWatch)
                {
                    Destroy(previous.gameObject);
                    return null;
                }

                previous.transform.SetParent(null, true);
                previous.gameObject.SetActive(false);
            }

            return previous;
        }

        public void SwapWatch(WatchController newWatch, bool destroyPrevious = true, bool alignToSurface = true)
        {
            UnmountWatch(destroyPrevious);
            MountWatch(newWatch, alignToSurface);
        }

        public WatchController SpawnAndMountWatch(
            WatchConfigSO cfg,
            WatchAudioProfileSO audioProfile = null,
            bool destroyPrevious = true)
        {
            EnsureInitialized();
            UnmountWatch(destroyPrevious);

            GameObject watchObj = WatchBuilder.BuildWatch(cfg, transform, audioProfile);
            WatchController ctrl = watchObj != null ? watchObj.GetComponent<WatchController>() : null;
            MountWatch(ctrl, alignToSurface: true);
            return ctrl;
        }

        public bool IsToolEnabled(WatchToolType toolType)
        {
            EnsureInitialized();
            return _tools.IsToolEnabled(toolType);
        }

        public void SetToolEnabled(WatchToolType toolType, bool enabled)
        {
            EnsureInitialized();
            _tools.SetToolEnabled(toolType, enabled);
            _interactor.RefreshVisuals();
        }

        public void SetEnabledTools(params WatchToolType[] enabledTools)
        {
            EnsureInitialized();
            _tools.SetEnabledTools(enabledTools);
            _interactor.RefreshVisuals();
        }

        private void FitWatchToWorkingArea(WatchController watch)
        {
            Transform watchTf = watch.transform;
            watchTf.localRotation = Quaternion.identity;
            watchTf.localScale = Vector3.one;
            watchTf.localPosition = Vector3.zero;

            Rect workRect = _surface.GetRegionLocalRect(
                transform, ResolvedCamera,
                _workAreaUMin, _workAreaUMax,
                watch.WorkAreaVMin, watch.WorkAreaVMax,
                out float surfaceZ
            );

            if (!TryGetWatchLocalBounds(watch, out Bounds localBounds))
            {
                watchTf.localPosition = new Vector3(workRect.center.x, workRect.center.y, surfaceZ);
                return;
            }

            float width = Mathf.Max(0.01f, localBounds.size.x);
            float height = Mathf.Max(0.01f, localBounds.size.y);

            float scaleX = (workRect.width * _watchFillFraction) / width;
            float scaleY = (workRect.height * _watchFillFraction) / height;
            float fitScale = Mathf.Min(scaleX, scaleY);
            if (watch.MaxWatchScale > 0.0f) fitScale = Mathf.Min(fitScale, watch.MaxWatchScale);

            watchTf.localScale = Vector3.one * fitScale;

            Vector3 scaledCenter = localBounds.center * fitScale;
            float posX = workRect.center.x - scaledCenter.x;
            float posY = workRect.center.y - scaledCenter.y;
            float posZ = surfaceZ + (watch.WatchBehindToolbarOffset * fitScale) - (localBounds.min.z * fitScale);

            watchTf.localPosition = new Vector3(posX, posY, posZ);
        }

        private void RepackWatchTrays(WatchController watch)
        {
            if (watch == null) return;

            Transform watchTf = watch.transform;
            Camera cam = ResolvedCamera;

            _surface.GetRegionLocalRect(transform, cam, 0.0f, 1.0f, 0.0f, 1.0f, out float surfaceZ);

            Vector3 dialWorld = watchTf.TransformPoint(new Vector3(0.0f, 0.0f, watch.Sim.DialZ));
            float dialLocalZ = transform.InverseTransformPoint(dialWorld).z;
            float trayHeightOffSurface = surfaceZ - dialLocalZ;

            float rackTopV = _tools != null ? _tools.RackVMax : 0.19f;
            float vMin = Mathf.Clamp(rackTopV + _trayToolbarGapV, 0.05f, _trayTopV - 0.15f);
            float vMax = _trayTopV;

            Vector3 blWb = _surface.ViewportToLocal(transform, cam, _trayOuterMarginU, vMin, trayHeightOffSurface);
            Vector3 trWb = _surface.ViewportToLocal(transform, cam, 1.0f - _trayOuterMarginU, vMax, trayHeightOffSurface);

            float benchMinX = Mathf.Min(blWb.x, trWb.x);
            float benchMaxX = Mathf.Max(blWb.x, trWb.x);
            float benchMinY = Mathf.Min(blWb.y, trWb.y);
            float benchMaxY = Mathf.Max(blWb.y, trWb.y);

            float watchScale = Mathf.Max(0.001f, watchTf.localScale.x);
            float watchHalfW = (watch.CaseRadius > 0.0f ? watch.CaseRadius : 1.5f) * watchScale + (_trayWatchGap * watchScale);
            float watchCenterX = watchTf.localPosition.x;

            float leftMaxX = watchCenterX - watchHalfW;
            float rightMinX = watchCenterX + watchHalfW;

            float benchWidth = Mathf.Max(0.01f, benchMaxX - benchMinX);
            float minTrayWidth = benchWidth * 0.12f;
            if (leftMaxX - benchMinX < minTrayWidth) benchMinX = leftMaxX - minTrayWidth;
            if (benchMaxX - rightMinX < minTrayWidth) benchMaxX = rightMinX + minTrayWidth;

            Rect leftWatchLocal = WorkbenchRectToWatchLocal(
                watchTf, Rect.MinMaxRect(benchMinX, benchMinY, leftMaxX, benchMaxY), dialLocalZ
            );
            Rect rightWatchLocal = WorkbenchRectToWatchLocal(
                watchTf, Rect.MinMaxRect(rightMinX, benchMinY, benchMaxX, benchMaxY), dialLocalZ
            );

            watch.RepackTrays(leftWatchLocal, rightWatchLocal);
        }

        private Rect WorkbenchRectToWatchLocal(Transform watchTf, Rect wbRect, float wbLocalZ)
        {
            Vector3 bl = watchTf.InverseTransformPoint(transform.TransformPoint(new Vector3(wbRect.xMin, wbRect.yMin, wbLocalZ)));
            Vector3 tr = watchTf.InverseTransformPoint(transform.TransformPoint(new Vector3(wbRect.xMax, wbRect.yMax, wbLocalZ)));
            return Rect.MinMaxRect(
                Mathf.Min(bl.x, tr.x),
                Mathf.Min(bl.y, tr.y),
                Mathf.Max(bl.x, tr.x),
                Mathf.Max(bl.y, tr.y)
            );
        }

        private static bool TryGetWatchLocalBounds(WatchController watch, out Bounds localBounds)
        {
            localBounds = default;
            if (watch == null) return false;

            Transform root = watch.transform;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.enabled) continue;

                WatchPart part = mr.GetComponentInParent<WatchPart>();
                if (part != null && part.IsOnTray) continue;
                if (mr.gameObject.name.StartsWith("Ghost_")) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Matrix4x4 toWatch = root.worldToLocalMatrix * mr.transform.localToWorldMatrix;

                Vector3 c = meshBounds.center;
                Vector3 e = meshBounds.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = toWatch.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(corner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(corner);
                            }
                        }
            }

            return hasBounds;
        }
    }
}