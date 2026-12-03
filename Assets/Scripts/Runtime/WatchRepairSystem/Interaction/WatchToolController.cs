using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchToolController : MonoBehaviour
    {
        private WatchController _ctrl;
        private WatchToolCatalogSO _catalog;
        private WatchToolCatalogSO _runtimeCatalog;

        private readonly List<WatchToolObject> _tools = new List<WatchToolObject>();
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

        public void Initialize(WatchController ctrl, WatchBuildContext ctx, WatchToolCatalogSO catalog)
        {
            _ctrl = ctrl;
            _catalog = catalog;

            if (!_rackBuilt)
            {
                BuildToolRack(ctx);
                _rackBuilt = true;
            }
        }

        public void SetActiveWatch(WatchController ctrl) => _ctrl = ctrl;

        public void PickUpTool(WatchToolObject tool)
        {
            if (tool == null) return;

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

        public void PutDownMagnifier()
        {
            if (_heldMagnifier == null) return;
            _heldMagnifier.SetHeld(false);
            _heldMagnifier = null;
            _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Gear);
        }

        public void PutDownCurrentTool()
        {
            if (_heldTool != null) PutDownPrimaryTool();
            else if (_heldMagnifier != null) PutDownMagnifier();
        }

        public void TriggerActiveToolAnimation() => _heldTool?.TriggerUseAnimation();

        private void BuildToolRack(WatchBuildContext ctx)
        {
            Transform wbRoot = ctx.WorkbenchRoot;
            Rect rack = ctx.ToolRackBounds;
            float matSurfaceZ = ctx.DeskZ;
            BenchSurfaceZ = matSurfaceZ;
            const float matThick = 0.08f;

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

            WatchToolType[] physicalTools =
                        {
                WatchToolType.Screwdriver,
                WatchToolType.Tweezers,
                WatchToolType.HandPuller,
                WatchToolType.MagnifyingGlass,
                WatchToolType.Oiler
            };

            float slotSpacing = Mathf.Min(rack.width / (physicalTools.Length + 0.35f), 1.95f);
            float rackScale = Mathf.Clamp(slotSpacing / 1.75f, 0.58f, 0.92f);
            float startX = rack.center.x - slotSpacing * (physicalTools.Length - 1) * 0.5f;

            for (int i = 0; i < physicalTools.Length; i++)
            {
                WatchToolType type = physicalTools[i];
                WatchToolCatalogSO.ToolDefinition def = Catalog.GetToolDefinition(type);

                GameObject toolObj = WatchToolBuilder.BuildTool(wbRoot, type, def.AccentColor, out WatchToolBuildRefs refs);

                float centerOffset = type == WatchToolType.MagnifyingGlass ? 0.32f : 0.65f;
                Vector3 restPos = new Vector3(startX + i * slotSpacing - centerOffset * rackScale, rack.center.y, matSurfaceZ - 0.10f);
                Quaternion restRot = Quaternion.Euler(0.0f, 0.0f, -90.0f);

                WatchToolObject toolComp = toolObj.AddComponent<WatchToolObject>();
                toolComp.Initialize(type, wbRoot, restPos, restRot, rackScale, def.HoldEulerOffset, refs);
                _tools.Add(toolComp);
            }
        }

        private void OnDestroy()
        {
            if (_runtimeCatalog != null) Destroy(_runtimeCatalog);
        }
    }
}