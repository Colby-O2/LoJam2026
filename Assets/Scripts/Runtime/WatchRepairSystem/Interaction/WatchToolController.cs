using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchToolController : MonoBehaviour
    {
        [Header("Available Tools")]
        [SerializeField] private bool _enableScrewdriver = true;
        [SerializeField] private bool _enableTweezers = true;
        [SerializeField] private bool _enableMagnifyingGlass = true;
        [SerializeField] private bool _enableOiler = true;

        [Header("Rack Region")]
        [SerializeField] private float _rackUMin = 0.10f;
        [SerializeField] private float _rackUMax = 0.88f;
        [SerializeField] private float _rackVMin = 0.03f;
        [SerializeField] private float _rackVMax = 0.19f;
        [SerializeField, Range(0.18f, 0.38f)] private float _supplyZoneFraction = 0.27f;

        public Rect SupplyZoneLocalRect { get; private set; }

        private WatchController _ctrl;
        private WatchToolCatalogSO _catalog;
        private WatchToolCatalogSO _runtimeCatalog;

        private readonly List<WatchToolObject> _tools = new List<WatchToolObject>();
        private readonly HashSet<WatchToolType> _disabledTools = new HashSet<WatchToolType>();
        private WatchToolObject _heldTool;
        private WatchToolObject _heldMagnifier;
        private bool _rackBuilt;

        public WatchToolCatalogSO Catalog
        {
            get
            {
                if (_catalog != null) return _catalog;
                if (_runtimeCatalog == null) _runtimeCatalog = WatchToolCatalogSO.CreateRuntimeDefault();
                return _runtimeCatalog;
            }
        }

        public WatchToolType ActiveTool => _heldTool != null ? _heldTool.ToolType : WatchToolType.Hand;
        public WatchToolObject HeldTool => _heldTool;
        public WatchToolObject HeldMagnifier => _heldMagnifier;
        public bool IsMagnifierActive => _heldMagnifier != null;
        public float BenchSurfaceZ { get; private set; }

        public float RackVMax => _rackVMax;

        public void Initialize(WorkbenchSurface surface, WatchToolCatalogSO catalog, Camera cam = null)
        {
            _catalog = catalog;
            SyncDisabledSetFromInspector();

            if (!_rackBuilt)
            {
                BuildToolRack(surface, cam != null ? cam : Camera.main);
                _rackBuilt = true;
            }

            ApplyToolAvailabilityToRack();
        }

        public void SetActiveWatch(WatchController ctrl) => _ctrl = ctrl;

        public bool IsToolEnabled(WatchToolType toolType)
        {
            if (toolType == WatchToolType.Hand) return true;
            return !_disabledTools.Contains(toolType);
        }

        public void SetToolEnabled(WatchToolType toolType, bool enabled)
        {
            if (toolType == WatchToolType.Hand) return;

            if (enabled) _disabledTools.Remove(toolType);
            else _disabledTools.Add(toolType);

            SyncInspectorFromDisabledSet(toolType, enabled);

            if (!enabled)
            {
                if (_heldTool != null && _heldTool.ToolType == toolType) PutDownPrimaryTool();
                if (_heldMagnifier != null && _heldMagnifier.ToolType == toolType) PutDownMagnifier();
            }

            ApplyToolAvailabilityToRack();
        }

        public void SetEnabledTools(params WatchToolType[] enabledTools)
        {
            _disabledTools.Clear();
            _disabledTools.Add(WatchToolType.Screwdriver);
            _disabledTools.Add(WatchToolType.Tweezers);
            _disabledTools.Add(WatchToolType.MagnifyingGlass);
            _disabledTools.Add(WatchToolType.Oiler);

            if (enabledTools != null)
            {
                for (int i = 0; i < enabledTools.Length; i++)
                {
                    _disabledTools.Remove(enabledTools[i]);
                }
            }

            _enableScrewdriver = IsToolEnabled(WatchToolType.Screwdriver);
            _enableTweezers = IsToolEnabled(WatchToolType.Tweezers);
            _enableMagnifyingGlass = IsToolEnabled(WatchToolType.MagnifyingGlass);
            _enableOiler = IsToolEnabled(WatchToolType.Oiler);

            if (_heldTool != null && !IsToolEnabled(_heldTool.ToolType)) PutDownPrimaryTool();
            if (_heldMagnifier != null && !IsToolEnabled(_heldMagnifier.ToolType)) PutDownMagnifier();

            ApplyToolAvailabilityToRack();
        }

        public void PickUpTool(WatchToolObject tool)
        {
            if (tool == null || !IsToolEnabled(tool.ToolType)) return;

            if (tool.ToolType == WatchToolType.MagnifyingGlass)
            {
                ToggleMagnifier(tool);
                return;
            }

            if (_heldTool == tool)
            {
                PutDownPrimaryTool();
                return;
            }

            if (_heldTool != null) _heldTool.SetHeld(false);

            _heldTool = tool;
            _heldTool.SetHeld(true);
            _ctrl?.Audio?.PlayPartRemoved(WatchPartKind.Gear);
        }

        public void EquipTool(WatchToolType toolType)
        {
            if (toolType == WatchToolType.Hand)
            {
                PutDownPrimaryTool();
                return;
            }

            if (!IsToolEnabled(toolType)) return;

            for (int i = 0; i < _tools.Count; i++)
            {
                if (_tools[i].ToolType == toolType)
                {
                    PickUpTool(_tools[i]);
                    return;
                }
            }
        }

        public void ToggleMagnifier(WatchToolObject magnifier = null)
        {
            if (_heldMagnifier != null)
            {
                PutDownMagnifier();
                return;
            }

            if (!IsToolEnabled(WatchToolType.MagnifyingGlass)) return;

            if (magnifier == null)
            {
                for (int i = 0; i < _tools.Count; i++)
                {
                    if (_tools[i].ToolType == WatchToolType.MagnifyingGlass)
                    {
                        magnifier = _tools[i];
                        break;
                    }
                }
            }

            if (magnifier == null) return;
            _heldMagnifier = magnifier;
            _heldMagnifier.SetHeld(true);
            _ctrl?.Audio?.PlayPartRemoved(WatchPartKind.Gear);
        }

        public void PutDownPrimaryTool()
        {
            if (_heldTool == null) return;
            _heldTool.SetHeld(false);
            _heldTool = null;
            _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void SnapPrimaryTool()
        {
            if (_heldTool == null) return;
            _heldTool.SnapToRack();
            _heldTool = null;
            _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void PutDownMagnifier()
        {
            if (_heldMagnifier == null) return;
            _heldMagnifier.SetHeld(false);
            _heldMagnifier = null;
            _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void SnapMagnifier()
        {
            if (_heldMagnifier == null) return;
            _heldMagnifier.SnapToRack();
            _heldMagnifier = null;
            _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void PutDownCurrentTool()
        {
            if (_heldTool != null) PutDownPrimaryTool();
            else if (_heldMagnifier != null) PutDownMagnifier();
        }

        public void PutDownAllTools()
        {
            PutDownPrimaryTool();
            PutDownMagnifier();
        }

        public void SnapAllToolsToRack()
        {
            bool hadTool = _heldTool != null || _heldMagnifier != null;
            _heldTool = null;
            _heldMagnifier = null;

            for (int i = 0; i < _tools.Count; i++)
            {
                if (_tools[i] != null) _tools[i].SnapToRack();
            }

            if (hadTool) _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void TriggerActiveToolAnimation() => _heldTool?.TriggerUseAnimation();

        private void SyncDisabledSetFromInspector()
        {
            _disabledTools.Clear();
            if (!_enableScrewdriver) _disabledTools.Add(WatchToolType.Screwdriver);
            if (!_enableTweezers) _disabledTools.Add(WatchToolType.Tweezers);
            if (!_enableMagnifyingGlass) _disabledTools.Add(WatchToolType.MagnifyingGlass);
            if (!_enableOiler) _disabledTools.Add(WatchToolType.Oiler);
        }

        private void SyncInspectorFromDisabledSet(WatchToolType type, bool enabled)
        {
            switch (type)
            {
                case WatchToolType.Screwdriver: _enableScrewdriver = enabled; break;
                case WatchToolType.Tweezers: _enableTweezers = enabled; break;
                case WatchToolType.MagnifyingGlass: _enableMagnifyingGlass = enabled; break;
                case WatchToolType.Oiler: _enableOiler = enabled; break;
            }
        }

        private void ApplyToolAvailabilityToRack()
        {
            for (int i = 0; i < _tools.Count; i++)
            {
                WatchToolObject t = _tools[i];
                if (t == null) continue;
                t.gameObject.SetActive(IsToolEnabled(t.ToolType));
            }
        }

        private void BuildToolRack(WorkbenchSurface surface, Camera cam)
        {
            Transform wbRoot = transform;
            Rect rack = surface.GetRegionLocalRect(wbRoot, cam, _rackUMin, _rackUMax, _rackVMin, _rackVMax, out float matSurfaceZ);
            BenchSurfaceZ = matSurfaceZ;
            float matThick = Mathf.Clamp(rack.height * 0.05f, 0.006f, 0.08f);

            GameObject matObj = WatchParts.CreatePrimitive(
                wbRoot, PrimitiveType.Cube,
                new Vector3(rack.center.x, rack.center.y, matSurfaceZ + matThick * 0.5f),
                Quaternion.identity,
                new Vector3(rack.width, rack.height, matThick),
                new Color(0.11f, 0.12f, 0.15f, 1.0f),
                "WorkstationToolMat",
                keepCollider: true
            );

            WatchParts.CreatePrimitive(
                matObj.transform, PrimitiveType.Cube,
                new Vector3(0.0f, 0.48f, -0.52f),
                Quaternion.identity,
                new Vector3(1.0f, 0.04f, 0.12f),
                new Color(0.32f, 0.35f, 0.42f, 1.0f),
                "ToolMatTrim",
                keepCollider: false
            );

            float supplyWidth = rack.width * _supplyZoneFraction;
            SupplyZoneLocalRect = new Rect(rack.xMin, rack.yMin, supplyWidth, rack.height);
            Rect toolRect = new Rect(rack.xMin + supplyWidth, rack.yMin, rack.width - supplyWidth, rack.height);

            float dividerNormX = _supplyZoneFraction - 0.5f;
            WatchParts.CreatePrimitive(
                matObj.transform, PrimitiveType.Cube,
                new Vector3(dividerNormX, -0.02f, -0.52f),
                Quaternion.identity,
                new Vector3(0.004f, 0.78f, 0.10f),
                new Color(0.28f, 0.31f, 0.37f, 1.0f),
                "ToolMatDivider",
                keepCollider: false
            );

            WatchToolType[] physicalTools =
            {
                WatchToolType.Screwdriver,
                WatchToolType.Tweezers,
                WatchToolType.Oiler,
                WatchToolType.MagnifyingGlass
            };

            float slotSpacing = toolRect.width / (physicalTools.Length + 0.35f);
            float scaleByWidth = (slotSpacing * 0.88f) / 1.50f;
            float scaleByHeight = (toolRect.height * 0.82f) / 0.85f;
            float rackScale = Mathf.Clamp(Mathf.Min(scaleByWidth, scaleByHeight), 0.02f, 0.95f);
            float startX = toolRect.center.x - slotSpacing * (physicalTools.Length - 1) * 0.5f;
            float toolLiftZ = 0.11f * rackScale;

            for (int i = 0; i < physicalTools.Length; i++)
            {
                WatchToolType type = physicalTools[i];
                WatchToolCatalogSO.ToolDefinition def = Catalog.GetToolDefinition(type);

                GameObject toolObj = WatchToolBuilder.BuildTool(wbRoot, type, def.AccentColor, out WatchToolBuildRefs refs);

                float centerOffset = type == WatchToolType.MagnifyingGlass ? 0.32f : 0.65f;
                Vector3 restPos = new Vector3(startX + i * slotSpacing - centerOffset * rackScale, toolRect.center.y, matSurfaceZ - toolLiftZ);
                Quaternion restRot = Quaternion.Euler(0.0f, 0.0f, -90.0f);

                WatchToolObject toolComp = toolObj.AddComponent<WatchToolObject>();
                toolComp.Initialize(type, wbRoot, restPos, restRot, rackScale, def.HoldEulerOffset, refs);
                _tools.Add(toolComp);
            }
        }

        private void OnValidate()
        {
            if (!_rackBuilt) return;
            SyncDisabledSetFromInspector();
            if (_heldTool != null && !IsToolEnabled(_heldTool.ToolType)) PutDownPrimaryTool();
            if (_heldMagnifier != null && !IsToolEnabled(_heldMagnifier.ToolType)) PutDownMagnifier();
            ApplyToolAvailabilityToRack();
        }

        private void OnDestroy()
        {
            if (_runtimeCatalog != null) Destroy(_runtimeCatalog);
        }
    }
}