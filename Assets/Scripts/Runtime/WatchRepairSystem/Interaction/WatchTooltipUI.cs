using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Horology
{
    public class WatchTooltipUI : MonoBehaviour
    {
        private enum StatusTone
        {
            Neutral,
            Ready,
            Warning,
            Blocked,
            Info
        }

        [SerializeField] private WatchTooltipCatalogSO _catalog;

        [Header("Layout")]
        [SerializeField, Range(0.12f, 0.35f)] private float _widthScreenFraction = 0.21f;
        [SerializeField] private float _distanceFromCamera = 0.35f;
        [SerializeField] private Vector2 _cursorOffset = new Vector2(0.02f, 0.02f);
        [SerializeField, Range(0.005f, 0.05f)] private float _screenEdgeMargin = 0.015f;
        [SerializeField, Range(0.0f, 0.04f)] private float _borderFraction = 0.018f;
        [SerializeField, Range(0.35f, 1.00f)] private float _headerFontScale = 0.58f;
        [SerializeField, Range(0.25f, 0.80f)] private float _loupeFontScale = 0.42f;
        [SerializeField, Range(0.30f, 0.90f)] private float _bodyFontScale = 0.50f;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset _fontAsset;
        [SerializeField] private Material _paperMaterialOverride;

        [Header("Palette")]
        [SerializeField] private Color _paperColor = new Color(0.82f, 0.74f, 0.56f, 1.0f);
        [SerializeField] private Color _borderColor = new Color(0.10f, 0.05f, 0.02f, 1.0f);
        [SerializeField] private Color _headerBandColor = new Color(0.32f, 0.07f, 0.06f, 1.0f);
        [SerializeField] private Color _headerReadyColor = new Color(0.14f, 0.28f, 0.12f, 1.0f);
        [SerializeField] private Color _headerWarningColor = new Color(0.38f, 0.21f, 0.04f, 1.0f);
        [SerializeField] private Color _headerTextColor = new Color(0.98f, 0.94f, 0.84f, 1.0f);
        [SerializeField] private Color _loupeBandColor = new Color(0.20f, 0.16f, 0.11f, 1.0f);
        [SerializeField] private Color _loupeTextColor = new Color(0.95f, 0.89f, 0.72f, 1.0f);
        [SerializeField] private Color _inkColor = new Color(0.06f, 0.03f, 0.02f, 1.0f);
        [SerializeField] private Color _mutedInkColor = new Color(0.18f, 0.12f, 0.07f, 1.0f);
        [SerializeField] private Color _statusReadyInk = new Color(0.05f, 0.26f, 0.06f, 1.0f);
        [SerializeField] private Color _statusWarningInk = new Color(0.45f, 0.18f, 0.00f, 1.0f);
        [SerializeField] private Color _statusBlockedInk = new Color(0.48f, 0.04f, 0.04f, 1.0f);
        [SerializeField] private Color _statusInfoInk = new Color(0.05f, 0.19f, 0.34f, 1.0f);

        private WatchTooltipCatalogSO _runtimeCatalog;
        private Camera _camera;

        private Transform _tooltipRoot;
        private Transform _borderBack;
        private Transform _paperBody;
        private Transform _headerBand;
        private Transform _loupeBand;
        private Material _paperMaterial;
        private Material _borderMaterial;
        private Material _headerBandMaterial;
        private Material _loupeBandMaterial;
        private TextMeshPro _headerText;
        private TextMeshPro _loupeText;
        private TextMeshPro _bodyText;

        private bool _visible;
        private bool _contentDirty;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private string _description = string.Empty;
        private string _statusLine = string.Empty;
        private string _hintLine = string.Empty;
        private string _loupeLine = string.Empty;
        private StatusTone _statusTone = StatusTone.Neutral;
        private Vector2 _screenAnchor;

        private float _lastCardW = -1.0f;
        private float _cachedCardH = 0.1f;
        private readonly StringBuilder _sb = new StringBuilder(256);

        private WatchTooltipCatalogSO ActiveCatalog
        {
            get
            {
                if (_catalog != null) return _catalog;
                if (_runtimeCatalog == null) _runtimeCatalog = WatchTooltipCatalogSO.CreateRuntimeDefault();
                return _runtimeCatalog;
            }
        }

        public void Initialize(WatchTooltipCatalogSO catalog)
        {
            _catalog = catalog;
            if (_tooltipRoot == null) BuildTooltipMesh();
            SetVisible(false);
        }

        public void Hide()
        {
            _visible = false;
            SetVisible(false);
        }

        public void ShowPart(
            WatchPart part,
            WatchControl attachedControl,
            WatchToolType activeTool,
            WatchToolCatalogSO toolCatalog,
            bool magnifierActive,
            Vector2 screenPos
        )
        {
            if (part == null) { Hide(); return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            cat.ResolvePartText(part.PartName, part.Spec, out string displayName, out string desc);

            string subtitle = FormatSpecLabel(part.Spec);
            string loupeLine = magnifierActive ? BuildLoupeLine(part) : string.Empty;
            string statusLine = string.Empty;
            string hintLine = string.Empty;
            StatusTone tone = StatusTone.Neutral;

            if (activeTool == WatchToolType.Tweezers && part.DamageKind == PartDamageKind.BentPivot)
            {
                statusLine = "Bent Pivot";
                tone = StatusTone.Ready;
                hintLine = "Right click: Straighten pivot";
            }
            else if (activeTool == WatchToolType.Screwdriver && part.DamageKind == PartDamageKind.LooseMechanism)
            {
                statusLine = "Loose Mechanism";
                tone = StatusTone.Ready;
                hintLine = "Right click: Tighten mechanism";
            }
            else if (activeTool == WatchToolType.Oiler)
            {
                if (!part.HasBearing)
                {
                    statusLine = "No lubrication point";
                    tone = StatusTone.Neutral;
                    hintLine = "Use on gears, escapement, or balance wheel";
                }
                else if (part.Lubrication >= 0.995f)
                {
                    statusLine = "Lubrication: 100% (Freshly Oiled)";
                    tone = StatusTone.Info;
                    hintLine = "No more oil needed";
                }
                else
                {
                    statusLine = $"Lubrication: {part.Lubrication * 100.0f:F0}%";
                    tone = StatusTone.Ready;
                    hintLine = "Left click: Apply oil drop";
                }
            }
            else if (part.IsOnTray)
            {
                if (part.IsHeld)
                {
                    statusLine = cat.StatusSelected;
                    tone = StatusTone.Info;
                    hintLine = cat.HintSelected;
                }
                else
                {
                    WatchToolType reqTool = toolCatalog != null
                        ? toolCatalog.GetInstallTool(part.Kind)
                        : WatchToolType.Hand;

                    if (activeTool != reqTool && toolCatalog != null)
                    {
                        WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(reqTool);
                        statusLine = string.Format(cat.StatusWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                        tone = StatusTone.Warning;
                        hintLine = $"Equip {def.DisplayName} [{def.HotkeyLabel}], then hold Left click and drag onto watch";
                    }
                    else
                    {
                        statusLine = cat.StatusOnTray;
                        tone = StatusTone.Ready;
                        hintLine = cat.HintOnTray;
                    }
                }
            }
            else if (part.CurrentSlot != null)
            {
                if (part.CurrentSlot.CanRemove(activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> blockers, out WatchToolType reqTool))
                {
                    statusLine = cat.StatusInstalledReady;
                    tone = StatusTone.Ready;
                    if (attachedControl != null
                        && cat.TryGetControl(attachedControl.ControlId, out WatchTooltipCatalogSO.ControlEntry ctrlEntry)
                        && !string.IsNullOrEmpty(ctrlEntry.ControlHint))
                    {
                        hintLine = string.Format(cat.HintInstalledWithControlFormat, ctrlEntry.ControlHint);
                    }
                    else
                    {
                        hintLine = cat.HintInstalledReady;
                    }
                }
                else if (failure == SlotActionFailure.WrongTool && toolCatalog != null)
                {
                    WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(reqTool);
                    statusLine = string.Format(cat.StatusWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                    tone = StatusTone.Warning;
                    hintLine = string.Format(cat.HintWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                }
                else if (failure == SlotActionFailure.BlockedByDebris)
                {
                    statusLine = "Jammed by Debris";
                    tone = StatusTone.Blocked;
                    hintLine = "Use Brass Tweezers [3] to pull debris out first";
                }
                else
                {
                    string names = blockers != null && blockers.Count > 0 ? FormatSlotList(blockers) : "another part";
                    statusLine = string.Format(cat.StatusBlockedFormat, names);
                    tone = StatusTone.Blocked;
                    hintLine = cat.HintBlocked;
                }
            }

            ApplyContent(displayName, subtitle, desc, statusLine, hintLine, tone, screenPos, loupeLine);
        }

        public void ShowDebris(WatchDebrisItem debris, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (debris == null) { Hide(); return; }

            string statusLine;
            string hintLine;
            StatusTone tone;

            if (activeTool == WatchToolType.Tweezers)
            {
                statusLine = "Ready to Extract";
                tone = StatusTone.Ready;
                hintLine = "Hold Left click and drag out past the watch rim";
            }
            else
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog != null
                    ? toolCatalog.GetToolDefinition(WatchToolType.Tweezers)
                    : default;
                statusLine = $"Requires: {def.DisplayName} [{def.HotkeyLabel}]";
                tone = StatusTone.Warning;
                hintLine = $"Pick up {def.DisplayName} or press [{def.HotkeyLabel}]";
            }

            ApplyContent(
                "Debris Shard",
                "Foreign Obstruction",
                "Lodged inside the movement and jamming nearby gears.",
                statusLine,
                hintLine,
                tone,
                screenPos
            );
        }

        public void ShowSlot(WatchSlot slot, WatchPart heldPart, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (slot == null || heldPart == null) { Hide(); return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            cat.ResolvePartText(slot.SlotName, slot.Spec, out string slotDisplay, out string desc);
            cat.ResolvePartText(heldPart.PartName, heldPart.Spec, out string heldDisplay, out _);

            string title = string.Format(cat.SlotTitleFormat, slotDisplay);
            string subtitle = FormatSpecLabel(slot.Spec);
            string statusLine;
            string hintLine;
            StatusTone tone;

            if (slot.CanInstall(heldPart, activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> missing, out WatchToolType reqTool))
            {
                statusLine = string.Format(cat.SlotCompatibleFormat, heldDisplay);
                tone = StatusTone.Ready;
                hintLine = cat.HintSlotInstall;
            }
            else if (failure == SlotActionFailure.WrongTool && toolCatalog != null)
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(reqTool);
                statusLine = string.Format(cat.StatusWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                tone = StatusTone.Warning;
                hintLine = string.Format(cat.HintWrongToolFormat, def.DisplayName, def.HotkeyLabel);
            }
            else
            {
                string names = missing != null && missing.Count > 0 ? FormatSlotList(missing) : "supporting parts";
                statusLine = string.Format(cat.SlotInstallFirstFormat, names);
                tone = StatusTone.Blocked;
                hintLine = cat.HintSlotBlocked;
            }

            ApplyContent(title, subtitle, desc, statusLine, hintLine, tone, screenPos);
        }

        public void ShowTool(WatchToolObject tool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (tool == null || toolCatalog == null) { Hide(); return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(tool.ToolType);

            ApplyContent(
                def.DisplayName,
                cat.ToolSubtitle,
                def.Description,
                cat.ToolStatusResting,
                string.Format(cat.ToolHintRestingFormat, def.HotkeyLabel),
                StatusTone.Ready,
                screenPos
            );
        }

        public void ShowControl(WatchControl control, Vector2 screenPos)
        {
            if (control == null) { Hide(); return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            bool found = cat.TryGetControl(control.ControlId, out WatchTooltipCatalogSO.ControlEntry entry);

            string title = found && !string.IsNullOrEmpty(entry.DisplayName)
                ? entry.DisplayName
                : WatchTooltipCatalogSO.FormatRawName(control.gameObject.name);
            string desc = found && !string.IsNullOrEmpty(entry.Description)
                ? entry.Description
                : cat.FallbackControlDescription;

            bool ready = control.CanInteract();
            ApplyContent(
                title,
                cat.ControlSubtitle,
                desc,
                ready ? cat.ControlStatusReady : cat.ControlStatusUnavailable,
                found ? entry.ControlHint : string.Empty,
                ready ? StatusTone.Ready : StatusTone.Blocked,
                screenPos
            );
        }

        public void ShowSupply(WatchRepairSupply supply, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (supply == null) { Hide(); return; }

            string statusLine;
            string hintLine;
            StatusTone tone;

            if (activeTool == WatchToolType.Tweezers)
            {
                statusLine = "Ready to Use";
                tone = StatusTone.Ready;
                hintLine = "Hold Left click and drag onto a damaged part";
            }
            else
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog != null
                    ? toolCatalog.GetToolDefinition(WatchToolType.Tweezers)
                    : default;
                statusLine = $"Requires: {def.DisplayName} [{def.HotkeyLabel}]";
                tone = StatusTone.Warning;
                hintLine = $"Pick up {def.DisplayName} or press [{def.HotkeyLabel}]";
            }

            ApplyContent(supply.DisplayName, "Bench Supply", supply.Description, statusLine, hintLine, tone, screenPos);
        }

        private void ApplyContent(
            string title,
            string subtitle,
            string description,
            string statusLine,
            string hintLine,
            StatusTone tone,
            Vector2 screenPos,
            string loupeLine = "")
        {
            _screenAnchor = screenPos;

            string safeLoupe = loupeLine ?? string.Empty;

            if (_title != title
                || _subtitle != subtitle
                || _description != description
                || _statusLine != statusLine
                || _hintLine != hintLine
                || _statusTone != tone
                || _loupeLine != safeLoupe)
            {
                _title = title ?? string.Empty;
                _subtitle = subtitle ?? string.Empty;
                _description = description ?? string.Empty;
                _statusLine = statusLine ?? string.Empty;
                _hintLine = hintLine ?? string.Empty;
                _statusTone = tone;
                _loupeLine = safeLoupe;
                _contentDirty = true;
            }

            if (!_visible)
            {
                _visible = true;
                if (_tooltipRoot == null) BuildTooltipMesh();
                SetVisible(true);
            }
        }

        private void OnValidate()
        {
            _contentDirty = true;
        }

        private void LateUpdate()
        {
            if (!_visible || _tooltipRoot == null) return;

            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null) return;
            }

            UpdateTooltipPose();
        }

        private void UpdateTooltipPose()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;

            float camDist = Mathf.Max(_distanceFromCamera, _camera.nearClipPlane + 0.12f);
            float frustumH = _camera.orthographic
                ? _camera.orthographicSize * 2.0f
                : 2.0f * camDist * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumW = frustumH * _camera.aspect;

            float cardW = Mathf.Max(0.04f, frustumW * _widthScreenFraction);

            if (_contentDirty || Mathf.Abs(cardW - _lastCardW) > 0.0005f)
            {
                _lastCardW = cardW;
                _contentDirty = false;
                RebuildTextAndGeometry(cardW);
            }

            float vpW = cardW / frustumW;
            float vpH = _cachedCardH / frustumH;

            float anchorU = _screenAnchor.x / Screen.width;
            float anchorV = _screenAnchor.y / Screen.height;
            float offsetU = _cursorOffset.x / Mathf.Max(0.01f, _camera.aspect);
            float offsetV = _cursorOffset.y;

            float leftU = anchorU + offsetU;
            if (leftU + vpW > 1.0f - _screenEdgeMargin)
            {
                leftU = anchorU - offsetU - vpW;
            }
            leftU = Mathf.Clamp(leftU, _screenEdgeMargin, Mathf.Max(_screenEdgeMargin, 1.0f - vpW - _screenEdgeMargin));

            float topV = anchorV - offsetV;
            if (topV - vpH < _screenEdgeMargin)
            {
                topV = anchorV + offsetV + vpH;
            }
            topV = Mathf.Clamp(topV, vpH + _screenEdgeMargin, 1.0f - _screenEdgeMargin);

            float centerU = leftU + vpW * 0.5f;
            float centerV = topV - vpH * 0.5f;

            Vector3 worldCenter = _camera.ViewportToWorldPoint(new Vector3(centerU, centerV, camDist));
            _tooltipRoot.position = worldCenter;
            _tooltipRoot.rotation = _camera.transform.rotation;
        }

        private void RebuildTextAndGeometry(float cardW)
        {
            if (_headerText == null || _bodyText == null) return;

            float headerContentW = cardW * 0.90f;
            float headerPadY = cardW * 0.045f;
            float minHeaderH = cardW * 0.13f;
            float loupePadY = cardW * 0.032f;
            float contentW = cardW * 0.88f;
            float padTop = cardW * 0.045f;
            float padBottom = cardW * 0.055f;
            float thickness = Mathf.Max(0.0015f, cardW * 0.014f);
            float frontZ = -(thickness * 0.5f) - (thickness * 0.15f);

            SetMaterialColor(_paperMaterial, _paperColor);
            SetMaterialColor(_borderMaterial, _borderColor);
            SetMaterialColor(_loupeBandMaterial, _loupeBandColor);
            UpdateHeaderColor(_statusTone);
            _headerText.color = _headerTextColor;
            if (_loupeText != null) _loupeText.color = _loupeTextColor;
            _bodyText.color = _inkColor;

            float headerMeasureH = Mathf.Max(cardW * 2.0f, 0.5f);
            string headerMarkup = _title.ToUpperInvariant();
            _headerText.rectTransform.sizeDelta = new Vector2(headerContentW, headerMeasureH);
            _headerText.fontSize = cardW * _headerFontScale;
            _headerText.text = headerMarkup;
            _headerText.ForceMeshUpdate(true, true);

            float headerTextH = (_headerText.textInfo != null && _headerText.textInfo.characterCount > 0)
                ? _headerText.textBounds.size.y
                : 0.0f;
            float headerH = Mathf.Max(minHeaderH, headerTextH + headerPadY * 2.0f);
            _headerText.rectTransform.sizeDelta = new Vector2(headerContentW, headerH);

            bool showLoupe = !string.IsNullOrEmpty(_loupeLine) && _loupeBand != null && _loupeText != null;
            float loupeH = 0.0f;
            if (_loupeBand != null) _loupeBand.gameObject.SetActive(showLoupe);
            if (_loupeText != null) _loupeText.gameObject.SetActive(showLoupe);

            if (showLoupe)
            {
                _loupeText.rectTransform.sizeDelta = new Vector2(headerContentW, headerMeasureH);
                _loupeText.fontSize = cardW * _loupeFontScale;
                _loupeText.text = _loupeLine;
                _loupeText.ForceMeshUpdate(true, true);

                float loupeTextH = (_loupeText.textInfo != null && _loupeText.textInfo.characterCount > 0)
                    ? _loupeText.textBounds.size.y
                    : 0.0f;
                loupeH = Mathf.Max(cardW * 0.09f, loupeTextH + loupePadY * 2.0f);
                _loupeText.rectTransform.sizeDelta = new Vector2(headerContentW, loupeH);
            }

            _sb.Clear();
            string mutedHex = ColorUtility.ToHtmlStringRGB(_mutedInkColor);

            if (!string.IsNullOrEmpty(_subtitle))
            {
                _sb.Append($"<color=#{mutedHex}><size=92%><i>{_subtitle}</i></size></color>\n");
            }

            if (!string.IsNullOrEmpty(_description))
            {
                _sb.Append(_description).Append('\n');
            }

            if (!string.IsNullOrEmpty(_statusLine))
            {
                string statusHex = ColorUtility.ToHtmlStringRGB(GetStatusInkColor(_statusTone));
                _sb.Append($"<color=#{statusHex}><b>{_statusLine}</b></color>\n");
            }

            if (!string.IsNullOrEmpty(_hintLine))
            {
                _sb.Append($"<color=#{mutedHex}><size=92%>{_hintLine}</size></color>");
            }

            string bodyMarkup = _sb.ToString().TrimEnd('\r', '\n');

            float bodyMeasureH = Mathf.Max(cardW * 4.0f, 1.0f);
            _bodyText.rectTransform.sizeDelta = new Vector2(contentW, bodyMeasureH);
            _bodyText.fontSize = cardW * _bodyFontScale;
            _bodyText.text = bodyMarkup;
            _bodyText.ForceMeshUpdate(true, true);

            float bodyH = 0.0f;
            if (_bodyText.textInfo != null && _bodyText.textInfo.characterCount > 0)
            {
                float topEdge = bodyMeasureH * 0.5f;
                bodyH = Mathf.Max(0.0f, topEdge - _bodyText.textBounds.min.y);
            }
            bodyH = Mathf.Max(cardW * 0.06f, bodyH);

            float cardH = headerH + loupeH + padTop + bodyH + padBottom;
            _cachedCardH = cardH;

            float borderPad = Mathf.Min(cardW, cardH) * _borderFraction;
            _borderBack.localPosition = new Vector3(0.0f, 0.0f, thickness * 0.25f);
            _borderBack.localScale = new Vector3(cardW + borderPad * 2.0f, cardH + borderPad * 2.0f, thickness);

            _paperBody.localPosition = Vector3.zero;
            _paperBody.localScale = new Vector3(cardW, cardH, thickness);

            float topY = cardH * 0.5f;
            float headerCenterY = topY - (headerH * 0.5f);
            _headerBand.localPosition = new Vector3(0.0f, headerCenterY, frontZ * 0.5f);
            _headerBand.localScale = new Vector3(cardW, headerH, thickness * 0.55f);
            _headerText.rectTransform.localPosition = new Vector3(0.0f, headerCenterY, frontZ - 0.0005f);

            if (showLoupe)
            {
                float loupeCenterY = topY - headerH - (loupeH * 0.5f);
                _loupeBand.localPosition = new Vector3(0.0f, loupeCenterY, frontZ * 0.5f);
                _loupeBand.localScale = new Vector3(cardW, loupeH, thickness * 0.55f);
                _loupeText.rectTransform.localPosition = new Vector3(0.0f, loupeCenterY, frontZ - 0.0005f);
            }

            float finalBodyRectH = bodyH + (cardW * 0.01f);
            float bodyTopY = topY - headerH - loupeH - padTop;
            _bodyText.rectTransform.localPosition = new Vector3(0.0f, bodyTopY - (finalBodyRectH * 0.5f), frontZ - 0.0005f);
            _bodyText.rectTransform.sizeDelta = new Vector2(contentW, finalBodyRectH);
        }

        private void UpdateHeaderColor(StatusTone tone)
        {
            if (_headerBandMaterial == null) return;

            Color bandColor = tone switch
            {
                StatusTone.Ready => _headerReadyColor,
                StatusTone.Warning => _headerWarningColor,
                _ => _headerBandColor
            };

            SetMaterialColor(_headerBandMaterial, bandColor);
        }

        private Color GetStatusInkColor(StatusTone tone) => tone switch
        {
            StatusTone.Ready => _statusReadyInk,
            StatusTone.Warning => _statusWarningInk,
            StatusTone.Blocked => _statusBlockedInk,
            StatusTone.Info => _statusInfoInk,
            _ => _mutedInkColor
        };

        private void BuildTooltipMesh()
        {
            GameObject rootObj = new GameObject("TooltipCardVisual");
            rootObj.transform.SetParent(transform, false);
            _tooltipRoot = rootObj.transform;

            GameObject borderObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            borderObj.name = "TooltipBorder";
            borderObj.transform.SetParent(_tooltipRoot, false);
            Destroy(borderObj.GetComponent<Collider>());
            _borderMaterial = ApplyColor(borderObj, _borderColor);
            _borderBack = borderObj.transform;

            GameObject bodyObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyObj.name = "TooltipSheet";
            bodyObj.transform.SetParent(_tooltipRoot, false);
            Destroy(bodyObj.GetComponent<Collider>());
            _paperMaterial = ApplyColor(bodyObj, _paperColor);
            _paperBody = bodyObj.transform;

            GameObject bandObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bandObj.name = "TooltipHeaderBand";
            bandObj.transform.SetParent(_tooltipRoot, false);
            Destroy(bandObj.GetComponent<Collider>());
            _headerBandMaterial = ApplyColor(bandObj, _headerBandColor);
            _headerBand = bandObj.transform;

            GameObject loupeBandObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            loupeBandObj.name = "TooltipLoupeBand";
            loupeBandObj.transform.SetParent(_tooltipRoot, false);
            Destroy(loupeBandObj.GetComponent<Collider>());
            _loupeBandMaterial = ApplyColor(loupeBandObj, _loupeBandColor);
            _loupeBand = loupeBandObj.transform;

            _headerText = CreateText("TooltipHeaderText", _tooltipRoot, TextAlignmentOptions.CenterGeoAligned, FontStyles.Bold, _headerTextColor);
            _headerText.textWrappingMode = TextWrappingModes.Normal;
            _headerText.enableAutoSizing = false;
            _headerText.margin = Vector4.zero;

            _loupeText = CreateText("TooltipLoupeText", _tooltipRoot, TextAlignmentOptions.CenterGeoAligned, FontStyles.Bold, _loupeTextColor);
            _loupeText.textWrappingMode = TextWrappingModes.Normal;
            _loupeText.enableAutoSizing = false;
            _loupeText.lineSpacing = 4.0f;
            _loupeText.margin = Vector4.zero;

            _bodyText = CreateText("TooltipBodyText", _tooltipRoot, TextAlignmentOptions.TopLeft, FontStyles.Normal, _inkColor);
            _bodyText.textWrappingMode = TextWrappingModes.Normal;
            _bodyText.paragraphSpacing = 12.0f;
            _bodyText.lineSpacing = 4.0f;
            _bodyText.margin = Vector4.zero;
        }

        private TextMeshPro CreateText(
            string name,
            Transform parent,
            TextAlignmentOptions alignment,
            FontStyles style,
            Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);

            TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
            if (_fontAsset != null) tmp.font = _fontAsset;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.richText = true;
            tmp.gameObject.layer = LayerMask.NameToLayer("Text");
            return tmp;
        }

        private Material ApplyColor(GameObject obj, Color color)
        {
            Renderer r = obj.GetComponent<Renderer>();
            if (r == null) return null;

            Material mat;
            if (_paperMaterialOverride != null)
            {
                mat = new Material(_paperMaterialOverride);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
                mat = new Material(shader);
            }

            SetMaterialColor(mat, color);
            r.sharedMaterial = mat;
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            else mat.color = color;
        }

        private void SetVisible(bool visible)
        {
            if (_tooltipRoot != null) _tooltipRoot.gameObject.SetActive(visible);
        }

        private void OnDestroy()
        {
            if (_paperMaterial != null) Destroy(_paperMaterial);
            if (_borderMaterial != null) Destroy(_borderMaterial);
            if (_headerBandMaterial != null) Destroy(_headerBandMaterial);
            if (_loupeBandMaterial != null) Destroy(_loupeBandMaterial);
            if (_runtimeCatalog != null) Destroy(_runtimeCatalog);
        }

        private static string BuildLoupeLine(WatchPart part)
        {
            string condition = part.IsBroken
                ? $"FAULT: {PartDamageUtil.GetDisplayLabel(part.DamageKind)}"
                : "Good";

            string stats;
            if (part.HasBearing)
            {
                float oilPct = part.Lubrication * 100.0f;
                RotationalBody body = part.CurrentSlot?.LinkedBody;
                string rpmSuffix = body != null ? $" | {body.AverageRpm:F1} RPM" : string.Empty;
                stats = $"{condition} | Oil: {oilPct:F0}%{rpmSuffix}";
            }
            else
            {
                stats = condition;
            }

            if (part.IsBroken)
            {
                string faultHint = PartDamageUtil.GetSummaryHint(part.DamageKind);
                if (!string.IsNullOrEmpty(faultHint))
                    return $"{stats}\n{faultHint}";
            }

            return stats;
        }

        private static string FormatSpecLabel(PartSpec spec)
        {
            string kindLabel = WatchTooltipCatalogSO.FormatRawName(spec.Kind.ToString());
            if (spec.TeethA > 0 && spec.TeethB > 0)
                return $"{kindLabel}, Compound ({spec.TeethA}T / {spec.TeethB}T)";
            if (spec.TeethA > 0)
                return $"{kindLabel}, {spec.TeethA} Teeth";
            return kindLabel;
        }

        private static string FormatSlotList(List<WatchSlot> slots)
        {
            List<string> orderedNames = new List<string>();
            Dictionary<string, int> counts = new Dictionary<string, int>();

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == null) continue;
                string name = WatchTooltipCatalogSO.FormatPartName(slots[i].SlotName, slots[i].Kind);
                if (counts.TryGetValue(name, out int count))
                {
                    counts[name] = count + 1;
                }
                else
                {
                    counts[name] = 1;
                    orderedNames.Add(name);
                }
            }

            for (int i = 0; i < orderedNames.Count; i++)
            {
                string name = orderedNames[i];
                if (counts[name] > 1)
                    orderedNames[i] = $"{name} (x{counts[name]})";
            }

            return string.Join(", ", orderedNames);
        }
    }
}