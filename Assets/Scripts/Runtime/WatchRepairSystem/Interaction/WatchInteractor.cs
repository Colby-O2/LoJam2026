using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class WatchInteractor : MonoBehaviour
    {
        [SerializeField] private float _maxInteractDistance = 50.0f;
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

        private WatchPart _heldPart;
        private WatchPart _hoveredPart;
        private WatchDebrisItem _hoveredDebris;
        private WatchDebrisItem _grabbedDebrisItem;
        private WatchSlot _hoveredSlot;
        private WatchControl _hoveredControl;
        private WatchToolObject _hoveredTool;
        private DebrisBody _grabbedDebris;
        private MaterialPropertyBlock _hoverPropBlock;

        private readonly List<WatchPart> _trayBuffer = new List<WatchPart>();

        private WatchToolType ActiveTool => _tools != null ? _tools.ActiveTool : WatchToolType.Hand;
        private bool IsMagnifierActive => _tools != null && _tools.IsMagnifierActive;
        private WatchToolCatalogSO ToolCatalog => _tools != null ? _tools.Catalog : null;

        public void BindWatch(WatchController ctrl, WatchToolController tools, WatchTooltipUI tooltip)
        {
            _ctrl = ctrl;
            _debris = ctrl != null ? ctrl.GetComponent<WatchDebrisSystem>() : null;
            _tools = tools;
            _tooltip = tooltip;
        }

        private void Awake()
        {
            _hoverPropBlock = new MaterialPropertyBlock();
            _tools = GetComponent<WatchToolController>();
            _tooltip = GetComponent<WatchTooltipUI>();
        }

        private void Update()
        {
            HandleKeyboardInput();
            HandleMouseInteraction();
        }

        private void HandleKeyboardInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_debris != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) _debris.SpawnDebris();
                if (kb.rKey.wasPressedThisFrame) _debris.RemoveLastDebris();
                if (kb.tKey.wasPressedThisFrame) _debris.ClearAllDebris();
            }

            if (_tools != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Hand); RefreshSlotMarkers(_hoveredSlot); }
                if (kb.digit2Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Screwdriver); RefreshSlotMarkers(_hoveredSlot); }
                if (kb.digit3Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Tweezers); RefreshSlotMarkers(_hoveredSlot); }
                if (kb.digit4Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.HandPuller); RefreshSlotMarkers(_hoveredSlot); }
                if (kb.digit5Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.MagnifyingGlass); RefreshSlotMarkers(_hoveredSlot); }
                if (kb.digit6Key.wasPressedThisFrame) { _tools.EquipTool(WatchToolType.Oiler); RefreshSlotMarkers(_hoveredSlot); }
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_heldPart != null) ReleaseHeldPart();
                else _tools?.PutDownCurrentTool();
            }

            if (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                CycleTraySelection(1);
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                CycleTraySelection(-1);
        }

        private void CycleTraySelection(int step)
        {
            if (_ctrl == null) return;

            _trayBuffer.Clear();
            IReadOnlyList<WatchPart> parts = _ctrl.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] != null && parts[i].IsOnTray) _trayBuffer.Add(parts[i]);
            }
            if (_trayBuffer.Count == 0) return;

            _trayBuffer.Sort((a, b) =>
            {
                int sideA = a.TrayPos.x < 0.0f ? 0 : 1;
                int sideB = b.TrayPos.x < 0.0f ? 0 : 1;
                if (sideA != sideB) return sideA.CompareTo(sideB);
                if (Mathf.Abs(a.TrayPos.y - b.TrayPos.y) > 0.28f) return b.TrayPos.y.CompareTo(a.TrayPos.y);
                return a.TrayPos.x.CompareTo(b.TrayPos.x);
            });

            int nextIdx = _heldPart == null
                ? (step > 0 ? 0 : _trayBuffer.Count - 1)
                : (_trayBuffer.IndexOf(_heldPart) < 0 ? 0 : (_trayBuffer.IndexOf(_heldPart) + step + _trayBuffer.Count) % _trayBuffer.Count);

            PickUpPart(_trayBuffer[nextIdx]);
        }

        private void HandleMouseInteraction()
        {
            Mouse mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            Vector2 mousePos = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(mousePos);

            WatchToolObject hitTool = null;
            WatchDebrisItem hitDebris = null;
            WatchPart hitPart = null;
            WatchSlot hitSlot = null;
            WatchControl hitControl = null;

            Transform watchTf = _ctrl != null ? _ctrl.transform : null;

            bool hasHit = Physics.Raycast(ray, out RaycastHit hit, _maxInteractDistance);
            if (hasHit)
            {
                WatchToolObject tool = hit.collider.GetComponentInParent<WatchToolObject>();
                if (tool != null && !tool.IsHeld && tool.transform.IsChildOf(transform))
                {
                    hitTool = tool;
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
            if (HandleDebrisGrab(mouse, ray)) return;

            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_heldPart != null)
                {
                    ReleaseHeldPart();
                    return;
                }
                if (hitControl == null && _tools != null && (_tools.HeldTool != null || _tools.IsMagnifierActive))
                {
                    _tools.PutDownCurrentTool();
                    RefreshSlotMarkers(_hoveredSlot);
                    return;
                }
            }

            UpdateHoverHighlight(hitTool, hitPart, hitSlot, hitControl != null && hitControl.BlocksPartToggle ? hitControl : null, hitDebris);
            UpdateTooltip(hitTool, hitPart, hitSlot, hitControl, hitDebris, mousePos);

            bool controlActive = _heldPart == null && hitControl != null && hitControl.IsActive();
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
                RefreshSlotMarkers(_hoveredSlot);
                return;
            }

            if (hitDebris != null && _heldPart == null)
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

            if (_heldPart != null)
            {
                if (hitSlot != null)
                {
                    if (hitSlot.TryInstall(_heldPart, ActiveTool, ToolCatalog))
                    {
                        _tools?.TriggerActiveToolAnimation();
                        ClearPartTint(_heldPart);
                        _heldPart = null;
                        RefreshSlotMarkers(null);
                    }
                    return;
                }

                if (hitPart != null && hitPart.IsOnTray && hitPart != _heldPart)
                {
                    PickUpPart(hitPart);
                    return;
                }

                ReleaseHeldPart();
                return;
            }

            if (hitControl != null && hitControl.BlocksPartToggle)
            {
                if (controlActive) hitControl.OnLeftClick?.Invoke();
            }
            else if (hitPart != null)
            {
                if (hitPart.IsOnTray)
                {
                    PickUpPart(hitPart);
                }
                else if (ActiveTool == WatchToolType.Oiler)
                {
                    RotationalBody body = hitPart.CurrentSlot?.LinkedBody;
                    if (body != null && body.ApplyOil(0.35f))
                    {
                        _tools?.TriggerActiveToolAnimation();
                        _ctrl?.Audio?.PlayTimeSetClick();

                        if (hitPart.DamageKind == PartDamageKind.DryBearing && body.Lubrication >= 0.995f)
                        {
                            hitPart.ClearDamage();
                            Debug.Log($"Fixed Dry Bearing on {hitPart.PartName} — Lubrication: 100%");
                        }
                        else
                        {
                            Debug.Log($"Oiled {hitPart.PartName} — Lubrication: {body.Lubrication * 100.0f:F0}%");
                        }
                    }
                    else
                    {
                        _ctrl?.Audio?.PlayPartBlocked();
                    }
                }
                else if (hitPart.CurrentSlot != null && hitPart.CurrentSlot.TryRemove(ActiveTool, ToolCatalog) != null)
                {
                    _tools?.TriggerActiveToolAnimation();
                }
            }
            else if (controlActive)
            {
                hitControl.OnLeftClick?.Invoke();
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
                Vector3 toolPos = ClampAwayFromCamera(localPos, cam, 1.15f);
                _tools.HeldTool.UpdateHeldTarget(toolPos);
                _tools.HeldTool.SetPinching(_grabbedDebris != null || _heldPart != null);
            }

            if (_tools.HeldMagnifier != null)
            {
                Vector3 magPos = ClampAwayFromCamera(localPos + new Vector3(0.0f, 0.0f, -0.34f), cam, 0.65f);
                _tools.HeldMagnifier.UpdateHeldTarget(magPos);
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
                _tools?.HeldMagnifier?.UpdateHeldTarget(debrisLocal + new Vector3(0.0f, 0.0f, -0.34f));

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
            WatchPart hitPart,
            WatchSlot hitSlot,
            WatchControl hitControl,
            WatchDebrisItem hitDebris,
            Vector2 mousePos)
        {
            if (_tooltip == null) return;

            if (hitTool != null)
                _tooltip.ShowTool(hitTool, ToolCatalog, mousePos);
            else if (hitSlot != null && _heldPart != null)
                _tooltip.ShowSlot(hitSlot, _heldPart, ActiveTool, ToolCatalog, mousePos);
            else if (hitDebris != null)
                _tooltip.ShowDebris(hitDebris, ActiveTool, ToolCatalog, mousePos);
            else if (hitPart != null)
                _tooltip.ShowPart(hitPart, hitControl, ActiveTool, ToolCatalog, IsMagnifierActive, mousePos);
            else if (hitControl != null)
                _tooltip.ShowControl(hitControl, mousePos);
            else
                _tooltip.Hide();
        }

        private void PickUpPart(WatchPart part)
        {
            if (_heldPart != null)
            {
                _heldPart.SetHeld(false);
                ClearPartTint(_heldPart);
            }

            _heldPart = part;
            _heldPart.SetHeld(true);
            ApplyRenderersTint(_heldPart.Renderers, _heldPartTint);
            RefreshSlotMarkers(null);
        }

        private void ReleaseHeldPart()
        {
            if (_heldPart != null)
            {
                _heldPart.SetHeld(false);
                ClearPartTint(_heldPart);
                _heldPart = null;
            }
            RefreshSlotMarkers(null);
        }

        private void RefreshSlotMarkers(WatchSlot hoveredSlot)
        {
            if (_ctrl == null) return;
            IReadOnlyList<WatchSlot> slots = _ctrl.Slots;

            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (_heldPart == null || slot.IsOccupied || !slot.AcceptsSpec(_heldPart.Spec))
                {
                    slot.SetHighlightState(SlotHighlightState.Hidden);
                    continue;
                }

                bool canInstall = slot.CanInstall(_heldPart, ActiveTool, ToolCatalog, out _, out _, out _);
                bool isHovered = slot == hoveredSlot;

                slot.SetHighlightState(canInstall
                    ? (isHovered ? SlotHighlightState.HoveredAvailable : SlotHighlightState.Available)
                    : (isHovered ? SlotHighlightState.HoveredBlocked : SlotHighlightState.Blocked));
            }
        }

        private void UpdateHoverHighlight(
            WatchToolObject nextTool,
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

            if (_hoveredDebris != nextDebris)
            {
                if (_hoveredDebris != null && _hoveredDebris.Renderer != null)
                {
                    _hoveredDebris.Renderer.SetPropertyBlock(null);
                }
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
                if (_heldPart != null) RefreshSlotMarkers(_hoveredSlot);
            }

            if (_hoveredPart != nextPart)
            {
                if (_hoveredPart != null)
                {
                    _hoveredPart.SetHovered(false);
                    if (_hoveredPart != _heldPart) ClearPartTint(_hoveredPart);
                }
                _hoveredPart = nextPart;
                if (_hoveredPart != null) _hoveredPart.SetHovered(true);
            }

            if (_hoveredPart != null && _hoveredPart != _heldPart)
            {
                Color tint = _hoverAvailableTint;
                if (!_hoveredPart.IsOnTray && _hoveredPart.CurrentSlot != null)
                {
                    if (ActiveTool == WatchToolType.Oiler)
                    {
                        RotationalBody body = _hoveredPart.CurrentSlot.LinkedBody;
                        tint = body == null
                            ? _hoverBlockedTint
                            : (body.Lubrication >= 0.995f ? _heldPartTint : _hoverAvailableTint);
                    }
                    else if (!_hoveredPart.CurrentSlot.CanRemove(ActiveTool, ToolCatalog, out SlotActionFailure failure, out _, out _))
                    {
                        tint = failure == SlotActionFailure.WrongTool ? _hoverWrongToolTint : _hoverBlockedTint;
                    }
                }
                ApplyRenderersTint(_hoveredPart.Renderers, tint);
            }

            if (_heldPart != null)
            {
                ApplyRenderersTint(_heldPart.Renderers, _heldPartTint);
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