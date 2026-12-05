using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class WatchInteractor : MonoBehaviour
    {
        [SerializeField] private bool _enableInput = false;
        [SerializeField] private float _maxInteractDistance = 50.0f;
        [SerializeField] private float _dragSnapRadius = 0.38f;
        [SerializeField] private Color _hoverAvailableTint = new Color(0.45f, 1.0f, 0.55f, 1.0f);
        [SerializeField] private Color _hoverBlockedTint = new Color(1.0f, 0.35f, 0.35f, 1.0f);
        [SerializeField] private Color _hoverWrongToolTint = new Color(1.0f, 0.72f, 0.25f, 1.0f);
        [SerializeField] private Color _heldPartTint = new Color(0.35f, 0.85f, 1.0f, 1.0f);
        [SerializeField] private float _hoverTintStrength = 0.45f;

        private static readonly int _baseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int _colorId = Shader.PropertyToID("_Color");

        private WatchController _ctrl;
        private WatchDebrisSystem _debris;
        private WatchTooltipUI _tooltip;
        private WatchToolController _tools;
        private WorkbenchSurface _surface;

        private WatchPart _draggedPart;
        private WatchSlot _dragSnapSlot;

        private WatchRepairSupply _hoveredSupply;
        private WatchRepairSupply _draggedSupply;
        private GameObject _draggedSupplyVisual;
        private WatchPart _supplyTargetPart;

        private WatchPart _hoveredPart;
        private WatchDebrisItem _hoveredDebris;
        private WatchDebrisItem _grabbedDebrisItem;
        private WatchSlot _hoveredSlot;
        private WatchControl _hoveredControl;
        private WatchToolObject _hoveredTool;
        private DebrisBody _grabbedDebris;
        private MaterialPropertyBlock _hoverPropBlock;

        private WatchToolType ActiveTool => _tools != null ? _tools.ActiveTool : WatchToolType.Hand;
        private bool IsMagnifierActive => _tools != null && _tools.IsMagnifierActive;
        private WatchToolCatalogSO ToolCatalog => _tools != null ? _tools.Catalog : null;

        public bool EnableInput
        {
            get => _enableInput;
            set
            {
                if (_enableInput == value) return;
                _enableInput = value;

                if (!_enableInput)
                {
                    _tools?.SnapAllToolsToRack();
                    _tooltip?.Hide();

                    CancelPartDrag();
                    CancelSupplyDrag();

                    if (_grabbedDebris != null)
                    {
                        _grabbedDebris.IsGrabbed = false;
                        _grabbedDebris = null;
                        _grabbedDebrisItem = null;
                    }

                    UpdateHoverHighlight(null, null, null, null, null, null);
                    RefreshSlotOutlines(null);
                }
            }
        }

        public void BindWatch(WatchController ctrl, WatchToolController tools, WatchTooltipUI tooltip, WorkbenchSurface surface = null)
        {
            CancelPartDrag();
            CancelSupplyDrag();

            if (_grabbedDebris != null)
            {
                _grabbedDebris.IsGrabbed = false;
                _grabbedDebris = null;
                _grabbedDebrisItem = null;
            }

            ClearPartTint(_hoveredPart);
            ClearTransformTint(_hoveredControl != null ? _hoveredControl.transform : null);
            if (_hoveredDebris != null && _hoveredDebris.Renderer != null)
                _hoveredDebris.Renderer.SetPropertyBlock(null);

            _hoveredPart = null;
            _hoveredSlot = null;
            _hoveredControl = null;
            _hoveredDebris = null;
            _tooltip?.Hide();

            _ctrl = ctrl;
            _debris = ctrl != null ? ctrl.GetComponent<WatchDebrisSystem>() : null;
            _tools = tools;
            _tooltip = tooltip;
            if (surface != null) _surface = surface;

            RefreshSlotOutlines(null);
        }

        public void RefreshVisuals()
        {
            RefreshSlotOutlines(_hoveredSlot);
        }

        private void Awake()
        {
            _hoverPropBlock = new MaterialPropertyBlock();
            _tools = GetComponent<WatchToolController>();
            _tooltip = GetComponent<WatchTooltipUI>();
        }

        private void Update()
        {
            if (!_enableInput) return;
            HandleKeyboardInput();
            HandleMouseInteraction();
        }

        private void HandleKeyboardInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_tools != null && _draggedPart == null && _draggedSupply == null)
            {
                if (kb.digit1Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Hand); RefreshSlotOutlines(_hoveredSlot); }
                if (kb.digit2Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Screwdriver); RefreshSlotOutlines(_hoveredSlot); }
                if (kb.digit3Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Tweezers); RefreshSlotOutlines(_hoveredSlot); }
                if (kb.digit4Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Oiler); RefreshSlotOutlines(_hoveredSlot); }
                if (kb.digit5Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.MagnifyingGlass); RefreshSlotOutlines(_hoveredSlot); }
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_draggedSupply != null) CancelSupplyDrag();
                else if (_draggedPart != null) CancelPartDrag();
                else
                {
                    _tools?.PutDownCurrentTool();
                    RefreshSlotOutlines(_hoveredSlot);
                }
            }
        }

        private void HandleMouseInteraction()
        {
            Mouse mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            Vector2 mousePos = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(mousePos);

            if (HandleDebrisGrab(mouse, ray)) return;
            if (HandleSupplyDrag(mouse, ray, cam)) return;
            if (HandlePartDrag(mouse, ray, mousePos, cam)) return;

            WatchToolObject hitTool = null;
            WatchRepairSupply hitSupply = null;
            WatchDebrisItem hitDebris = null;
            WatchPart hitPart = null;
            WatchSlot hitSlot = null;
            WatchControl hitControl = null;

            Transform watchTf = _ctrl != null ? _ctrl.transform : null;

            bool hasHit = Physics.Raycast(ray, out RaycastHit hit, _maxInteractDistance);
            if (hasHit)
            {
                WatchToolObject tool = hit.collider.GetComponentInParent<WatchToolObject>();
                WatchRepairSupply supply = hit.collider.GetComponentInParent<WatchRepairSupply>();

                if (tool != null && !tool.IsHeld && tool.transform.IsChildOf(transform))
                {
                    hitTool = tool;
                }
                else if (supply != null && supply.transform.IsChildOf(transform))
                {
                    hitSupply = supply;
                }
                else
                {
                    WatchSlot slot = hit.collider.GetComponentInParent<WatchSlot>();
                    if (slot != null && !slot.IsOccupied && watchTf != null && slot.transform.IsChildOf(watchTf))
                        hitSlot = slot;

                    WatchControl directCtrl = hit.collider.GetComponentInParent<WatchControl>();
                    if (directCtrl != null && watchTf != null && directCtrl.transform.IsChildOf(watchTf))
                        hitControl = directCtrl;

                    WatchDebrisItem debrisItem = hit.collider.GetComponentInParent<WatchDebrisItem>();
                    if (debrisItem != null && watchTf != null && debrisItem.transform.IsChildOf(watchTf))
                        hitDebris = debrisItem;

                    if (hitSlot == null && hitDebris == null && (hitControl == null || !hitControl.BlocksPartToggle))
                    {
                        WatchPart part = hit.collider.GetComponentInParent<WatchPart>();
                        bool belongsToSession = part != null && (part.transform.IsChildOf(transform) || (watchTf != null && part.transform.IsChildOf(watchTf)));
                        if (belongsToSession)
                        {
                            hitPart = part;
                            if (hitControl == null && part.CurrentSlot != null)
                                hitControl = part.CurrentSlot.GetComponent<WatchControl>();
                        }
                    }
                }
            }

            UpdateHeldToolPosition(ray, hasHit, hit, cam);

            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (ActiveTool == WatchToolType.Tweezers && hitPart != null && hitPart.DamageKind == PartDamageKind.BentPivot)
                {
                    hitPart.ClearDamage();
                    _tools?.TriggerActiveToolAnimation();
                    _ctrl?.Audio?.PlayTimeSetClick();
                    Debug.Log($"Straightened Bent Pivot on {hitPart.PartName} with Tweezers!");
                    return;
                }

                if (ActiveTool == WatchToolType.Screwdriver && hitPart != null && hitPart.DamageKind == PartDamageKind.LooseMechanism)
                {
                    hitPart.ClearDamage();
                    _tools?.TriggerActiveToolAnimation();
                    _ctrl?.Audio?.PlayPartInstalled(WatchPartKind.Screw);
                    Debug.Log($"Tightened Loose Mechanism on {hitPart.PartName} with Screwdriver!");
                    return;
                }

                if (hitControl == null && _tools != null && (_tools.HeldTool != null || _tools.IsMagnifierActive))
                {
                    _tools.PutDownCurrentTool();
                    RefreshSlotOutlines(_hoveredSlot);
                    return;
                }
            }

            UpdateHoverHighlight(hitTool, hitSupply, hitPart, hitSlot, hitControl != null && hitControl.BlocksPartToggle ? hitControl : null, hitDebris);
            UpdateTooltip(hitTool, hitSupply, hitPart, hitSlot, hitControl, hitDebris, mousePos);

            bool controlActive = hitControl != null && hitControl.IsActive();
            if (controlActive)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    float signedNotches = Mathf.Sign(scrollY) * Mathf.Clamp(Mathf.Abs(scrollY) / 120.0f, 0.25f, 2.0f);
                    hitControl.OnScroll?.Invoke(signedNotches);
                }

                if (mouse.rightButton.wasPressedThisFrame)
                {
                    hitControl.OnRightClick?.Invoke();
                    if (hitControl.BlocksPartToggle) return;
                }
            }

            if (!mouse.leftButton.wasPressedThisFrame) return;

            if (hitTool != null && _tools != null)
            {
                _tools.PickUpTool(hitTool);
                RefreshSlotOutlines(_hoveredSlot);
                return;
            }

            if (hitSupply != null)
            {
                TryStartSupplyDrag(hitSupply, ray);
                return;
            }

            if (hitDebris != null)
            {
                if (ActiveTool == WatchToolType.Tweezers && hitDebris.Body != null)
                {
                    _grabbedDebrisItem = hitDebris;
                    _grabbedDebris = hitDebris.Body;
                    _grabbedDebris.IsGrabbed = true;
                    _tools?.HeldTool?.SetPinching(true);
                }
                else
                {
                    _ctrl?.Audio?.PlayPartBlocked();
                }
                return;
            }

            if (hitControl != null && hitControl.BlocksPartToggle)
            {
                if (controlActive) hitControl.OnLeftClick?.Invoke();
            }
            else if (hitPart != null)
            {
                if (ActiveTool == WatchToolType.Oiler)
                {
                    bool wasDry = hitPart.DamageKind == PartDamageKind.DryBearing;
                    if (hitPart.ApplyOil(0.35f))
                    {
                        _tools?.TriggerActiveToolAnimation();
                        _ctrl?.Audio?.PlayTimeSetClick();

                        if (wasDry && hitPart.DamageKind == PartDamageKind.None)
                        {
                            Debug.Log($"Fixed Dry Bearing on {hitPart.PartName} — Lubrication: 100%");
                        }
                        else
                        {
                            Debug.Log($"Oiled {hitPart.PartName} — Lubrication: {hitPart.Lubrication * 100.0f:F0}%");
                        }
                    }
                    else
                    {
                        _ctrl?.Audio?.PlayPartBlocked();
                    }
                }
                else if (hitPart.IsOnTray)
                {
                    TryStartPartDrag(hitPart, ray);
                }
                else if (hitPart.CurrentSlot != null && hitPart.CurrentSlot.TryRemove(ActiveTool, ToolCatalog) != null)
                {
                    _tools?.TriggerActiveToolAnimation();
                    RefreshSlotOutlines(null);
                }
            }
            else if (controlActive)
            {
                hitControl.OnLeftClick?.Invoke();
            }
        }

        private void TryStartSupplyDrag(WatchRepairSupply supply, Ray ray)
        {
            if (ActiveTool != WatchToolType.Tweezers)
            {
                _ctrl?.Audio?.PlayPartBlocked();
                return;
            }

            _draggedSupply = supply;
            _supplyTargetPart = null;
            _draggedSupplyVisual = supply.CreateDraggedVisual(transform);
            _draggedSupplyVisual.transform.position = GetDragWorldPoint(ray, supply.transform.position);
            _tools?.HeldTool?.SetPinching(true);
        }

        private bool HandleSupplyDrag(Mouse mouse, Ray ray, Camera cam)
        {
            if (_draggedSupply == null) return false;

            if (mouse.rightButton.wasPressedThisFrame || ActiveTool != WatchToolType.Tweezers)
            {
                CancelSupplyDrag();
                return true;
            }

            Vector3 cursorWorld = GetDragWorldPoint(ray, _draggedSupplyVisual != null ? _draggedSupplyVisual.transform.position : Vector3.zero);
            if (_draggedSupplyVisual != null)
            {
                _draggedSupplyVisual.transform.position = cursorWorld;
            }

            Vector3 toolLocal = transform.InverseTransformPoint(cursorWorld);
            if (_tools?.HeldTool != null)
            {
                float toolMargin = 1.15f * Mathf.Clamp(_tools.HeldTool.HeldScale, 0.15f, 1.0f);
                _tools.HeldTool.UpdateHeldTarget(ClampAwayFromCamera(toolLocal, cam, toolMargin));
                _tools.HeldTool.SetPinching(true);
            }
            if (_tools?.HeldMagnifier != null)
            {
                UpdateHeldMagnifier(toolLocal, cam);
            }

            WatchPart nextTarget = null;
            Transform watchTf = _ctrl != null ? _ctrl.transform : null;
            if (Physics.Raycast(ray, out RaycastHit hit, _maxInteractDistance))
            {
                WatchPart p = hit.collider.GetComponentInParent<WatchPart>();
                if (p != null && (p.transform.IsChildOf(transform) || (watchTf != null && p.transform.IsChildOf(watchTf))))
                {
                    nextTarget = p;
                }
            }

            if (_supplyTargetPart != nextTarget)
            {
                if (_supplyTargetPart != null) ClearPartTint(_supplyTargetPart);
                _supplyTargetPart = nextTarget;
            }

            if (_supplyTargetPart != null)
            {
                Color tint = _draggedSupply.CanRepair(_supplyTargetPart) ? _hoverAvailableTint : _hoverBlockedTint;
                ApplyRenderersTint(_supplyTargetPart.Renderers, tint);
            }

            _tooltip?.Hide();

            if (!mouse.leftButton.isPressed)
            {
                WatchRepairSupply supply = _draggedSupply;
                WatchPart target = _supplyTargetPart;

                CancelSupplyDrag();

                if (target != null && supply.CanRepair(target))
                {
                    target.ClearDamage();
                    _tools?.TriggerActiveToolAnimation();
                    _ctrl?.Audio?.PlayPartInstalled(target.Kind);
                    Debug.Log($"Repaired {PartDamageUtil.GetDisplayLabel(supply.RepairsDamage)} on {target.PartName} using {supply.DisplayName}!");
                }
                else if (target != null)
                {
                    _ctrl?.Audio?.PlayPartBlocked();
                }

                return true;
            }

            return true;
        }

        private void CancelSupplyDrag()
        {
            if (_supplyTargetPart != null)
            {
                ClearPartTint(_supplyTargetPart);
                _supplyTargetPart = null;
            }
            if (_draggedSupplyVisual != null)
            {
                Destroy(_draggedSupplyVisual);
                _draggedSupplyVisual = null;
            }
            _draggedSupply = null;
            _tools?.HeldTool?.SetPinching(false);
        }

        private void TryStartPartDrag(WatchPart part, Ray ray)
        {
            SlotActionFailure status = EvaluateTrayPartStatus(part);
            if (status != SlotActionFailure.None)
            {
                _ctrl?.Audio?.PlayPartBlocked();
                return;
            }

            _draggedPart = part;
            _dragSnapSlot = null;

            Vector3 startWorld = GetDragWorldPoint(ray, part.GetWorldBoundsCenter());
            _draggedPart.BeginDrag(startWorld);
            ApplyRenderersTint(_draggedPart.Renderers, _heldPartTint);
            _tools?.HeldTool?.SetPinching(true);
            RefreshSlotOutlines(null);
        }

        private bool HandlePartDrag(Mouse mouse, Ray ray, Vector2 mousePos, Camera cam)
        {
            if (_draggedPart == null) return false;

            if (mouse.rightButton.wasPressedThisFrame)
            {
                CancelPartDrag();
                return true;
            }

            Vector3 cursorWorld = GetDragWorldPoint(ray, _draggedPart.GetWorldBoundsCenter());
            WatchSlot targetSlot = FindBestSnapSlot(_draggedPart, ray, cursorWorld);

            if (_dragSnapSlot != targetSlot)
            {
                _dragSnapSlot = targetSlot;
                RefreshSlotOutlines(_dragSnapSlot);
            }

            Vector3 displayWorld = cursorWorld;
            if (_dragSnapSlot != null && _ctrl != null)
            {
                Vector3 installedCenterLocal = _dragSnapSlot.InstalledPos + (_dragSnapSlot.InstalledRot * _draggedPart.LocalBoundsCenter);
                Vector3 slotCenterWorld = _ctrl.transform.TransformPoint(installedCenterLocal);
                displayWorld = Vector3.Lerp(cursorWorld, slotCenterWorld, 0.72f);
            }

            _draggedPart.UpdateDragWorldPosition(displayWorld);

            Vector3 toolLocal = transform.InverseTransformPoint(displayWorld);
            if (_tools?.HeldTool != null)
            {
                float toolMargin = 1.15f * Mathf.Clamp(_tools.HeldTool.HeldScale, 0.15f, 1.0f);
                _tools.HeldTool.UpdateHeldTarget(ClampAwayFromCamera(toolLocal, cam, toolMargin));
                _tools.HeldTool.SetPinching(true);
            }
            if (_tools?.HeldMagnifier != null)
            {
                UpdateHeldMagnifier(toolLocal, cam);
            }

            if (_tooltip != null)
            {
                if (_dragSnapSlot != null)
                    _tooltip.ShowSlot(_dragSnapSlot, _draggedPart, ActiveTool, ToolCatalog, mousePos);
                else
                    _tooltip.Hide();
            }

            if (!mouse.leftButton.isPressed)
            {
                WatchPart part = _draggedPart;
                WatchSlot dropSlot = _dragSnapSlot;

                _draggedPart = null;
                _dragSnapSlot = null;
                part.EndDrag();
                ClearPartTint(part);
                _tools?.HeldTool?.SetPinching(false);

                if (dropSlot != null && dropSlot.TryInstall(part, ActiveTool, ToolCatalog))
                {
                    _tools?.TriggerActiveToolAnimation();
                }

                RefreshSlotOutlines(null);
                return true;
            }

            return true;
        }

        private void CancelPartDrag()
        {
            if (_draggedPart == null) return;

            _draggedPart.EndDrag();
            ClearPartTint(_draggedPart);
            _draggedPart = null;
            _dragSnapSlot = null;
            _tools?.HeldTool?.SetPinching(false);
            RefreshSlotOutlines(null);
        }

        private Vector3 GetDragWorldPoint(Ray ray, Vector3 fallbackWorld)
        {
            if (_ctrl != null)
            {
                float hoverZ = _ctrl.Sim.DialZ - 0.14f;
                Transform refTf = _ctrl.transform;
                Plane dragPlane = new Plane(refTf.forward, refTf.TransformPoint(new Vector3(0.0f, 0.0f, hoverZ)));
                return dragPlane.Raycast(ray, out float enter) && enter > 0.0f ? ray.GetPoint(enter) : fallbackWorld;
            }

            Vector3 normal = _surface != null ? _surface.GetSurfaceForward(transform) : transform.forward;
            float benchZ = _tools != null ? _tools.BenchSurfaceZ - 0.10f : -0.55f;
            Plane fallbackPlane = new Plane(normal, transform.TransformPoint(new Vector3(0.0f, 0.0f, benchZ)));
            return fallbackPlane.Raycast(ray, out float fallbackEnter) && fallbackEnter > 0.0f
                ? ray.GetPoint(fallbackEnter)
                : fallbackWorld;
        }

        private WatchSlot FindBestSnapSlot(WatchPart part, Ray ray, Vector3 cursorWorld)
        {
            if (_ctrl == null || part == null) return null;

            Transform watchTf = _ctrl.transform;

            if (Physics.Raycast(ray, out RaycastHit hit, _maxInteractDistance))
            {
                WatchSlot direct = hit.collider.GetComponentInParent<WatchSlot>();
                if (direct != null && !direct.IsOccupied && direct.transform.IsChildOf(watchTf)
                    && direct.AcceptsSpec(part.Spec)
                    && direct.CanInstall(part, ActiveTool, ToolCatalog, out _, out _, out _))
                {
                    return direct;
                }
            }

            Vector3 localCursor = watchTf.InverseTransformPoint(cursorWorld);
            IReadOnlyList<WatchSlot> slots = _ctrl.Slots;
            WatchSlot best = null;
            float bestDistSq = _dragSnapRadius * _dragSnapRadius;

            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (slot == null || slot.IsOccupied || !slot.AcceptsSpec(part.Spec)) continue;
                if (!slot.CanInstall(part, ActiveTool, ToolCatalog, out _, out _, out _)) continue;

                Vector3 slotCenter = slot.InstalledPos + (slot.InstalledRot * part.LocalBoundsCenter);
                float dx = localCursor.x - slotCenter.x;
                float dy = localCursor.y - slotCenter.y;
                float distSq = dx * dx + dy * dy;

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = slot;
                }
            }

            return best;
        }

        private SlotActionFailure EvaluateTrayPartStatus(WatchPart part)
        {
            if (_ctrl == null || part == null) return SlotActionFailure.IncompatibleSpec;

            IReadOnlyList<WatchSlot> slots = _ctrl.Slots;
            bool sawWrongTool = false;
            bool sawCompatible = false;

            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (slot == null || slot.IsOccupied || !slot.AcceptsSpec(part.Spec)) continue;

                sawCompatible = true;
                if (slot.CanInstall(part, ActiveTool, ToolCatalog, out SlotActionFailure failure, out _, out _))
                {
                    return SlotActionFailure.None;
                }

                if (failure == SlotActionFailure.WrongTool)
                {
                    sawWrongTool = true;
                }
            }

            if (sawWrongTool) return SlotActionFailure.WrongTool;
            return sawCompatible ? SlotActionFailure.BlockedByParts : SlotActionFailure.IncompatibleSpec;
        }

        private WatchPart FindMatchingTrayPart(WatchSlot slot)
        {
            if (_ctrl == null || slot == null) return null;
            IReadOnlyList<WatchPart> parts = _ctrl.Parts;

            for (int i = 0; i < parts.Count; i++)
            {
                WatchPart p = parts[i];
                if (p != null && p.IsOnTray && slot.AcceptsSpec(p.Spec))
                    return p;
            }
            return null;
        }

        private void RefreshSlotOutlines(WatchSlot hoveredSlot)
        {
            if (_ctrl == null) return;
            IReadOnlyList<WatchSlot> slots = _ctrl.Slots;

            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (slot == null || slot.IsOccupied)
                {
                    slot?.SetOutlineVisual(SlotHighlightState.Hidden);
                    continue;
                }

                if (_draggedPart != null)
                {
                    if (!slot.AcceptsSpec(_draggedPart.Spec))
                    {
                        slot.SetOutlineVisual(SlotHighlightState.Hidden);
                        continue;
                    }

                    bool canInstall = slot.CanInstall(_draggedPart, ActiveTool, ToolCatalog, out _, out _, out _);
                    bool isHovered = slot == hoveredSlot;

                    slot.SetOutlineVisual(canInstall
                        ? (isHovered ? SlotHighlightState.HoveredAvailable : SlotHighlightState.Available)
                        : (isHovered ? SlotHighlightState.HoveredBlocked : SlotHighlightState.Blocked));
                    continue;
                }

                WatchPart trayMatch = FindMatchingTrayPart(slot);
                if (trayMatch == null)
                {
                    slot.SetOutlineVisual(SlotHighlightState.Hidden);
                    continue;
                }

                bool readyWithTool = slot.CanInstall(trayMatch, ActiveTool, ToolCatalog, out SlotActionFailure failure, out _, out _);
                if (readyWithTool)
                {
                    slot.SetOutlineVisual(slot == hoveredSlot ? SlotHighlightState.HoveredAvailable : SlotHighlightState.Available);
                }
                else if (failure == SlotActionFailure.WrongTool)
                {
                    slot.SetOutlineVisual(SlotHighlightState.Available, wrongToolHint: true);
                }
                else
                {
                    slot.SetOutlineVisual(SlotHighlightState.Hidden);
                }
            }
        }

        private void UpdateHeldToolPosition(Ray ray, bool hasHit, RaycastHit hit, Camera cam)
        {
            if (_tools == null) return;
            if (_tools.HeldTool == null && _tools.HeldMagnifier == null) return;

            Transform watchTf = _ctrl != null ? _ctrl.transform : null;
            bool hitBelongsToSession = hasHit && (
                hit.collider.transform.IsChildOf(transform) ||
                (watchTf != null && hit.collider.transform.IsChildOf(watchTf))
            );

            Vector3 localPos;
            if (hitBelongsToSession)
            {
                localPos = transform.InverseTransformPoint(hit.point) + new Vector3(0.0f, 0.0f, -0.04f);
            }
            else
            {
                float hoverZ = _tools.BenchSurfaceZ - 0.06f;
                Plane plane = new Plane(transform.forward, transform.TransformPoint(new Vector3(0.0f, 0.0f, hoverZ)));
                if (!plane.Raycast(ray, out float enter) || enter <= 0.0f) return;
                localPos = transform.InverseTransformPoint(ray.GetPoint(enter));
            }

            if (_tools.HeldTool != null)
            {
                float toolMargin = 1.15f * Mathf.Clamp(_tools.HeldTool.HeldScale, 0.15f, 1.0f);
                _tools.HeldTool.UpdateHeldTarget(ClampAwayFromCamera(localPos, cam, toolMargin));
                _tools.HeldTool.SetPinching(_grabbedDebris != null || _draggedPart != null || _draggedSupply != null);
            }

            if (_tools.HeldMagnifier != null)
            {
                UpdateHeldMagnifier(localPos, cam);
            }
        }

        private Vector3 ClampAwayFromCamera(Vector3 localPos, Camera cam, float extraMargin)
        {
            if (cam == null) return localPos;

            Vector3 worldPt = transform.TransformPoint(localPos);
            float minCamDist = cam.nearClipPlane + extraMargin;
            float distAlongCam = Vector3.Dot(worldPt - cam.transform.position, cam.transform.forward);
            if (distAlongCam < minCamDist)
            {
                worldPt += cam.transform.forward * (minCamDist - distAlongCam);
                return transform.InverseTransformPoint(worldPt);
            }
            return localPos;
        }

        private bool HandleDebrisGrab(Mouse mouse, Ray ray)
        {
            if (_grabbedDebris == null) return false;

            if (!mouse.leftButton.isPressed || ActiveTool != WatchToolType.Tweezers || _ctrl == null)
            {
                _grabbedDebris.IsGrabbed = false;
                _grabbedDebris = null;
                _grabbedDebrisItem = null;
                _tools?.HeldTool?.SetPinching(false);
                return false;
            }

            Transform watchTf = _ctrl.transform;
            float pullZ = _ctrl.Sim.DialZ - 0.12f;
            Plane plane = new Plane(watchTf.forward, watchTf.TransformPoint(new Vector3(0.0f, 0.0f, pullZ)));
            if (plane.Raycast(ray, out float enter) && enter > 0.0f)
            {
                Vector3 lp = watchTf.InverseTransformPoint(ray.GetPoint(enter));
                _grabbedDebris.TargetX = lp.x;
                _grabbedDebris.TargetY = lp.y;
                _grabbedDebris.TargetZ = pullZ;

                Vector3 debrisWorld = watchTf.TransformPoint(new Vector3(_grabbedDebris.X, _grabbedDebris.Y, _grabbedDebris.Z - 0.02f));
                Vector3 debrisLocal = transform.InverseTransformPoint(debrisWorld);
                _tools?.HeldTool?.UpdateHeldTarget(debrisLocal);
                UpdateHeldMagnifier(debrisLocal, Camera.main);

                if (new Vector2(_grabbedDebris.X, _grabbedDebris.Y).magnitude > _ctrl.Sim.CaseInnerRadius + 0.35f)
                {
                    if (_hoveredDebris == _grabbedDebrisItem) _hoveredDebris = null;

                    if (_debris != null) _debris.RemoveDebris(_grabbedDebris);
                    else _ctrl.Sim.Debris.Remove(_grabbedDebris);

                    _grabbedDebris = null;
                    _grabbedDebrisItem = null;
                    _tools?.HeldTool?.SetPinching(false);
                    _ctrl.Audio?.PlayPartRemoved(WatchPartKind.Gear);
                    Debug.Log("Extracted debris shard with tweezers!");
                }
            }

            _tooltip?.Hide();
            return true;
        }

        private void UpdateTooltip(
            WatchToolObject hitTool,
            WatchRepairSupply hitSupply,
            WatchPart hitPart,
            WatchSlot hitSlot,
            WatchControl hitControl,
            WatchDebrisItem hitDebris,
            Vector2 mousePos)
        {
            if (_tooltip == null) return;

            if (hitTool != null)
                _tooltip.ShowTool(hitTool, ToolCatalog, mousePos);
            else if (hitSupply != null)
                _tooltip.ShowSupply(hitSupply, ActiveTool, ToolCatalog, mousePos);
            else if (hitDebris != null)
                _tooltip.ShowDebris(hitDebris, ActiveTool, ToolCatalog, mousePos);
            else if (hitPart != null)
                _tooltip.ShowPart(hitPart, hitControl, ActiveTool, ToolCatalog, IsMagnifierActive, mousePos);
            else if (hitSlot != null)
            {
                WatchPart match = FindMatchingTrayPart(hitSlot);
                if (match != null) _tooltip.ShowSlot(hitSlot, match, ActiveTool, ToolCatalog, mousePos);
                else _tooltip.Hide();
            }
            else if (hitControl != null)
                _tooltip.ShowControl(hitControl, mousePos);
            else
                _tooltip.Hide();
        }

        private void UpdateHoverHighlight(
            WatchToolObject nextTool,
            WatchRepairSupply nextSupply,
            WatchPart nextPart,
            WatchSlot nextSlot,
            WatchControl nextBlockingControl,
            WatchDebrisItem nextDebris)
        {
            if (_hoveredTool != nextTool)
            {
                if (_hoveredTool != null)
                {
                    _hoveredTool.SetHovered(false);
                    ClearRenderersTint(_hoveredTool.Renderers);
                }
                _hoveredTool = nextTool;
                if (_hoveredTool != null)
                {
                    _hoveredTool.SetHovered(true);
                    ApplyRenderersTint(_hoveredTool.Renderers, _hoverAvailableTint);
                }
            }

            if (_hoveredSupply != nextSupply)
            {
                if (_hoveredSupply != null) ClearRenderersTint(_hoveredSupply.Renderers);
                _hoveredSupply = nextSupply;
            }

            if (_hoveredSupply != null)
            {
                Color supplyTint = ActiveTool == WatchToolType.Tweezers ? _hoverAvailableTint : _hoverWrongToolTint;
                ApplyRenderersTint(_hoveredSupply.Renderers, supplyTint);
            }

            if (_hoveredDebris != nextDebris)
            {
                if (_hoveredDebris != null && _hoveredDebris.Renderer != null)
                    _hoveredDebris.Renderer.SetPropertyBlock(null);
                _hoveredDebris = nextDebris;
            }

            if (_hoveredDebris != null && _hoveredDebris.Renderer != null)
            {
                Color debrisTint = ActiveTool == WatchToolType.Tweezers ? _hoverAvailableTint : _hoverWrongToolTint;
                ApplyRendererTint(_hoveredDebris.Renderer, debrisTint);
            }

            if (_hoveredSlot != nextSlot)
            {
                _hoveredSlot = nextSlot;
                RefreshSlotOutlines(_hoveredSlot);
            }

            if (_hoveredPart != nextPart)
            {
                if (_hoveredPart != null)
                {
                    _hoveredPart.SetHovered(false);
                    ClearPartTint(_hoveredPart);
                }
                _hoveredPart = nextPart;
                if (_hoveredPart != null) _hoveredPart.SetHovered(true);
            }

            if (_hoveredPart != null)
            {
                Color tint = _hoverAvailableTint;
                bool canRightClickRepair =
                    (ActiveTool == WatchToolType.Tweezers && _hoveredPart.DamageKind == PartDamageKind.BentPivot)
                    || (ActiveTool == WatchToolType.Screwdriver && _hoveredPart.DamageKind == PartDamageKind.LooseMechanism);

                if (canRightClickRepair)
                {
                    tint = _hoverAvailableTint;
                }
                else if (ActiveTool == WatchToolType.Oiler)
                {
                    tint = !_hoveredPart.HasBearing
                        ? _hoverBlockedTint
                        : (_hoveredPart.Lubrication >= 0.995f ? _heldPartTint : _hoverAvailableTint);
                }
                else if (_hoveredPart.IsOnTray)
                {
                    SlotActionFailure status = EvaluateTrayPartStatus(_hoveredPart);
                    tint = status switch
                    {
                        SlotActionFailure.None => _hoverAvailableTint,
                        SlotActionFailure.WrongTool => _hoverWrongToolTint,
                        _ => _hoverBlockedTint
                    };
                }
                else if (_hoveredPart.CurrentSlot != null)
                {
                    if (!_hoveredPart.CurrentSlot.CanRemove(ActiveTool, ToolCatalog, out SlotActionFailure failure, out _, out _))
                    {
                        tint = failure == SlotActionFailure.WrongTool ? _hoverWrongToolTint : _hoverBlockedTint;
                    }
                }
                ApplyRenderersTint(_hoveredPart.Renderers, tint);
            }

            if (_hoveredControl != nextBlockingControl)
            {
                ClearTransformTint(_hoveredControl != null ? _hoveredControl.transform : null);
                _hoveredControl = nextBlockingControl;
            }

            if (_hoveredControl != null)
            {
                Color tint = _hoveredControl.CanInteract() ? _hoverAvailableTint : _hoverBlockedTint;
                ApplyRenderersTint(_hoveredControl.GetComponentsInChildren<MeshRenderer>(), tint);
            }
        }

        private void ClearPartTint(WatchPart part)
        {
            if (part != null) ClearRenderersTint(part.Renderers);
        }

        private void ClearRenderersTint(IReadOnlyList<MeshRenderer> renderers)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null) renderers[i].SetPropertyBlock(null);
            }
        }

        private void ClearTransformTint(Transform target)
        {
            if (target == null) return;
            ClearRenderersTint(target.GetComponentsInChildren<MeshRenderer>());
        }

        private void ApplyRenderersTint(IReadOnlyList<MeshRenderer> renderers, Color tint)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                ApplyRendererTint(renderers[i], tint);
            }
        }

        private float GetMagnifierSafeZ(float magLift)
        {
            float safeZ = _tools != null ? _tools.BenchSurfaceZ - magLift : -magLift;
            if (_ctrl != null)
            {
                Vector3 watchFrontWorld = _ctrl.transform.TransformPoint(new Vector3(0.0f, 0.0f, _ctrl.Sim.DialZ - 0.15f));
                float watchFrontLocalZ = transform.InverseTransformPoint(watchFrontWorld).z - magLift;
                safeZ = Mathf.Min(safeZ, watchFrontLocalZ);
            }
            return safeZ;
        }

        private void UpdateHeldMagnifier(Vector3 localPos, Camera cam)
        {
            if (_tools?.HeldMagnifier == null) return;

            float scaleRatio = Mathf.Clamp(_tools.HeldMagnifier.HeldScale / 1.85f, 0.15f, 1.0f);
            float magLift = 0.34f * scaleRatio;
            float magZ = Mathf.Min(localPos.z - magLift, GetMagnifierSafeZ(magLift));
            Vector3 magPos = ClampAwayFromCamera(new Vector3(localPos.x, localPos.y, magZ), cam, 0.65f * scaleRatio);
            _tools.HeldMagnifier.UpdateHeldTarget(magPos);
        }

        private void ApplyRendererTint(MeshRenderer r, Color tint)
        {
            if (r == null || r.sharedMaterial == null) return;

            Color baseColor = r.sharedMaterial.HasProperty(_baseColorId)
                ? r.sharedMaterial.GetColor(_baseColorId)
                : r.sharedMaterial.color;

            Color blended = Color.Lerp(baseColor, tint, _hoverTintStrength);
            blended.a = baseColor.a;

            r.GetPropertyBlock(_hoverPropBlock);
            _hoverPropBlock.SetColor(_baseColorId, blended);
            _hoverPropBlock.SetColor(_colorId, blended);
            r.SetPropertyBlock(_hoverPropBlock);
        }
    }
}