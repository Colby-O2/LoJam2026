using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchTooltipUI : MonoBehaviour
    {
        [SerializeField] private WatchTooltipCatalogSO _catalog;
        private WatchTooltipCatalogSO _runtimeCatalog;

        private bool _visible;
        private string _title;
        private string _subtitle;
        private string _description;
        private string _statusLine;
        private Color _statusColor = Color.white;
        private string _hintLine;
        private Vector2 _screenAnchor;

        private Texture2D _bgTex;
        private Texture2D _borderTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _hintStyle;
        private bool _stylesBuilt;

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
        }

        public void Hide() => _visible = false;

        public void ShowPart(
            WatchPart part,
            WatchControl attachedControl,
            WatchToolType activeTool,
            WatchToolCatalogSO toolCatalog,
            bool magnifierActive,
            Vector2 screenPos
        )
        {
            if (part == null) { _visible = false; return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            cat.ResolvePartText(part.PartName, part.Spec, out string displayName, out string desc);
            bool showBrokenBadge = part.IsBroken && (
                magnifierActive
                || part.DamageKind == PartDamageKind.MissingTeeth
                || part.DamageKind == PartDamageKind.LooseMechanism
            );
            
            _visible = true;
            _screenAnchor = screenPos;
            _title = displayName;
            _subtitle = FormatSpecLabel(part.Spec);
            _description = magnifierActive ? AppendMagnifierInspection(desc, part) : desc;

            if (part.IsOnTray)
            {
                if (part.IsHeld)
                {
                    _statusLine = cat.StatusSelected;
                    _statusColor = new Color(0.42f, 0.88f, 1.0f, 1.0f);
                    _hintLine = cat.HintSelected;
                }
                else
                {
                    _statusLine = cat.StatusOnTray;
                    _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                    _hintLine = cat.HintOnTray;
                }
            }
            else if (part.CurrentSlot != null)
            {
                if (activeTool == WatchToolType.Oiler)
                {
                    RotationalBody body = part.CurrentSlot.LinkedBody;
                    if (body == null)
                    {
                        _statusLine = "No lubrication point";
                        _statusColor = new Color(0.70f, 0.74f, 0.80f, 1.0f);
                        _hintLine = "Use on gears, escapement, or balance wheel";
                    }
                    else if (body.Lubrication >= 0.995f)
                    {
                        _statusLine = "Lubrication: 100% (Freshly Oiled)";
                        _statusColor = new Color(0.45f, 0.90f, 1.0f, 1.0f);
                        _hintLine = "No more oil needed";
                    }
                    else
                    {
                        _statusLine = $"Lubrication: {body.Lubrication * 100.0f:F0}%";
                        _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                        _hintLine = "Left-click: Apply oil drop";
                    }
                }
                else if (part.CurrentSlot.CanRemove(activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> blockers, out WatchToolType reqTool))
                {
                    _statusLine = cat.StatusInstalledReady;
                    _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                    if (attachedControl != null
                        && cat.TryGetControl(attachedControl.ControlId, out WatchTooltipCatalogSO.ControlEntry ctrlEntry)
                        && !string.IsNullOrEmpty(ctrlEntry.ControlHint))
                    {
                        _hintLine = string.Format(cat.HintInstalledWithControlFormat, ctrlEntry.ControlHint);
                    }
                    else
                    {
                        _hintLine = cat.HintInstalledReady;
                    }
                }
                else if (failure == SlotActionFailure.WrongTool && toolCatalog != null)
                {
                    WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(reqTool);
                    _statusLine = string.Format(cat.StatusWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                    _statusColor = new Color(1.0f, 0.72f, 0.28f, 1.0f);
                    _hintLine = string.Format(cat.HintWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                }
                else if (failure == SlotActionFailure.BlockedByDebris)
                {
                    _statusLine = "Jammed by Debris";
                    _statusColor = new Color(1.0f, 0.45f, 0.45f, 1.0f);
                    _hintLine = "Use Brass Tweezers [3] to pull debris out first";
                }
                else
                {
                    string names = blockers != null && blockers.Count > 0 ? FormatSlotList(blockers) : "another part";
                    _statusLine = string.Format(cat.StatusBlockedFormat, names);
                    _statusColor = new Color(1.0f, 0.45f, 0.45f, 1.0f);
                    _hintLine = cat.HintBlocked;
                }
            }
        }

        public void ShowDebris(WatchDebrisItem debris, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (debris == null) { _visible = false; return; }

            _visible = true;
            _screenAnchor = screenPos;
            _title = "Debris Shard";
            _subtitle = "Foreign Obstruction";
            _description = "Lodged inside the movement and jamming nearby gears.";

            if (activeTool == WatchToolType.Tweezers)
            {
                _statusLine = "Ready to Extract";
                _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                _hintLine = "Hold Left-click & drag out past the watch rim";
            }
            else
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog != null
                    ? toolCatalog.GetToolDefinition(WatchToolType.Tweezers)
                    : default;
                _statusLine = $"Requires: {def.DisplayName} [{def.HotkeyLabel}]";
                _statusColor = new Color(1.0f, 0.72f, 0.28f, 1.0f);
                _hintLine = $"Pick up {def.DisplayName} from the rack or press [{def.HotkeyLabel}]";
            }
        }

        private static string AppendMagnifierInspection(string baseDesc, WatchPart part)
        {
            string condition = part.IsBroken
                ? $"FAULT: {PartDamageUtil.GetDisplayLabel(part.DamageKind)}"
                : "Good";
            string faultDetail = part.IsBroken ? $"\n{PartDamageUtil.GetSummaryHint(part.DamageKind)}" : string.Empty;

            RotationalBody body = part.CurrentSlot?.LinkedBody;
            if (body != null)
            {
                float oilPct = body.Lubrication * 100.0f;
                return $"{baseDesc}\n[Loupe] {condition}  •  Oil: {oilPct:F0}%  •  {body.AverageRpm:F1} RPM{faultDetail}";
            }

            return $"{baseDesc}\n[Loupe] {condition}{faultDetail}";
        }

        public void ShowSlot(WatchSlot slot, WatchPart heldPart, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (slot == null || heldPart == null) { _visible = false; return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            cat.ResolvePartText(slot.SlotName, slot.Spec, out string slotDisplay, out string desc);
            cat.ResolvePartText(heldPart.PartName, heldPart.Spec, out string heldDisplay, out _);

            _visible = true;
            _screenAnchor = screenPos;
            _title = string.Format(cat.SlotTitleFormat, slotDisplay);
            _subtitle = FormatSpecLabel(slot.Spec);
            _description = desc;

            if (slot.CanInstall(heldPart, activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> missing, out WatchToolType reqTool))
            {
                _statusLine = string.Format(cat.SlotCompatibleFormat, heldDisplay);
                _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                _hintLine = cat.HintSlotInstall;
            }
            else if (failure == SlotActionFailure.WrongTool && toolCatalog != null)
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(reqTool);
                _statusLine = string.Format(cat.StatusWrongToolFormat, def.DisplayName, def.HotkeyLabel);
                _statusColor = new Color(1.0f, 0.72f, 0.28f, 1.0f);
                _hintLine = string.Format(cat.HintWrongToolFormat, def.DisplayName, def.HotkeyLabel);
            }
            else
            {
                string names = missing != null && missing.Count > 0 ? FormatSlotList(missing) : "supporting parts";
                _statusLine = string.Format(cat.SlotInstallFirstFormat, names);
                _statusColor = new Color(1.0f, 0.45f, 0.45f, 1.0f);
                _hintLine = cat.HintSlotBlocked;
            }
        }

        public void ShowTool(WatchToolObject tool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (tool == null || toolCatalog == null) { _visible = false; return; }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            WatchToolCatalogSO.ToolDefinition def = toolCatalog.GetToolDefinition(tool.ToolType);

            _visible = true;
            _screenAnchor = screenPos;
            _title = def.DisplayName;
            _subtitle = cat.ToolSubtitle;
            _description = def.Description;
            _statusLine = cat.ToolStatusResting;
            _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
            _hintLine = string.Format(cat.ToolHintRestingFormat, def.HotkeyLabel);
        }

        public void ShowControl(WatchControl control, Vector2 screenPos)
        {
            if (control == null)
            {
                _visible = false;
                return;
            }

            WatchTooltipCatalogSO cat = ActiveCatalog;
            bool found = cat.TryGetControl(control.ControlId, out WatchTooltipCatalogSO.ControlEntry entry);

            _visible = true;
            _screenAnchor = screenPos;
            _title = found && !string.IsNullOrEmpty(entry.DisplayName)
                ? entry.DisplayName
                : WatchTooltipCatalogSO.FormatRawName(control.gameObject.name);
            _subtitle = cat.ControlSubtitle;
            _description = found && !string.IsNullOrEmpty(entry.Description)
                ? entry.Description
                : cat.FallbackControlDescription;

            bool ready = control.CanInteract();
            _statusLine = ready ? cat.ControlStatusReady : cat.ControlStatusUnavailable;
            _statusColor = ready ? new Color(0.55f, 0.95f, 0.62f, 1.0f) : new Color(1.0f, 0.45f, 0.45f, 1.0f);
            _hintLine = found ? entry.ControlHint : string.Empty;
        }

        public void ShowSupply(WatchRepairSupply supply, WatchToolType activeTool, WatchToolCatalogSO toolCatalog, Vector2 screenPos)
        {
            if (supply == null) { _visible = false; return; }

            _visible = true;
            _screenAnchor = screenPos;
            _title = supply.DisplayName;
            _subtitle = "Bench Supply";
            _description = supply.Description;

            if (activeTool == WatchToolType.Tweezers)
            {
                _statusLine = "Ready to Use";
                _statusColor = new Color(0.55f, 0.95f, 0.62f, 1.0f);
                _hintLine = "Hold Left-click & drag onto a damaged part (installed or on tray)";
            }
            else
            {
                WatchToolCatalogSO.ToolDefinition def = toolCatalog != null
                    ? toolCatalog.GetToolDefinition(WatchToolType.Tweezers)
                    : default;
                _statusLine = $"Requires: {def.DisplayName} [{def.HotkeyLabel}]";
                _statusColor = new Color(1.0f, 0.72f, 0.28f, 1.0f);
                _hintLine = $"Pick up {def.DisplayName} from the rack or press [{def.HotkeyLabel}]";
            }
        }

        private void OnDestroy()
        {
            if (_bgTex != null) Destroy(_bgTex);
            if (_borderTex != null) Destroy(_borderTex);
            if (_runtimeCatalog != null) Destroy(_runtimeCatalog);
        }

        private void OnGUI()
        {
            if (!_visible) return;
            EnsureStyles();

            const float width = 280.0f;
            const float pad = 10.0f;
            float innerW = width - pad * 2.0f;

            float titleH = _titleStyle.CalcHeight(new GUIContent(_title), innerW);
            float subH = !string.IsNullOrEmpty(_subtitle) ? _subtitleStyle.CalcHeight(new GUIContent(_subtitle), innerW) : 0.0f;
            float descH = !string.IsNullOrEmpty(_description) ? _bodyStyle.CalcHeight(new GUIContent(_description), innerW) : 0.0f;
            float statusH = !string.IsNullOrEmpty(_statusLine) ? _statusStyle.CalcHeight(new GUIContent(_statusLine), innerW) : 0.0f;
            float hintH = !string.IsNullOrEmpty(_hintLine) ? _hintStyle.CalcHeight(new GUIContent(_hintLine), innerW) : 0.0f;

            float totalH = pad * 2.0f + titleH + subH + descH + statusH + hintH + 14.0f;

            float guiX = _screenAnchor.x + 18.0f;
            float guiY = (Screen.height - _screenAnchor.y) + 18.0f;

            if (guiX + width > Screen.width - 10.0f) guiX = _screenAnchor.x - width - 18.0f;
            guiX = Mathf.Clamp(guiX, 10.0f, Mathf.Max(10.0f, Screen.width - width - 10.0f));
            guiY = Mathf.Clamp(guiY, 10.0f, Mathf.Max(10.0f, Screen.height - totalH - 10.0f));

            GUI.DrawTexture(new Rect(guiX - 1.0f, guiY - 1.0f, width + 2.0f, totalH + 2.0f), _borderTex);
            GUI.DrawTexture(new Rect(guiX, guiY, width, totalH), _bgTex);

            float y = guiY + pad;
            GUI.Label(new Rect(guiX + pad, y, innerW, titleH), _title, _titleStyle);
            y += titleH + 2.0f;

            if (subH > 0.0f)
            {
                GUI.Label(new Rect(guiX + pad, y, innerW, subH), _subtitle, _subtitleStyle);
                y += subH + 5.0f;
            }

            if (descH > 0.0f)
            {
                GUI.Label(new Rect(guiX + pad, y, innerW, descH), _description, _bodyStyle);
                y += descH + 6.0f;
            }

            if (statusH > 0.0f)
            {
                _statusStyle.normal.textColor = _statusColor;
                GUI.Label(new Rect(guiX + pad, y, innerW, statusH), _statusLine, _statusStyle);
                y += statusH + 3.0f;
            }

            if (hintH > 0.0f)
            {
                GUI.Label(new Rect(guiX + pad, y, innerW, hintH), _hintLine, _hintStyle);
            }
        }

        private static string FormatSpecLabel(PartSpec spec)
        {
            string kindLabel = WatchTooltipCatalogSO.FormatRawName(spec.Kind.ToString());
            if (spec.TeethA > 0 && spec.TeethB > 0)
                return $"{kindLabel}  •  Compound ({spec.TeethA}T / {spec.TeethB}T)";
            if (spec.TeethA > 0)
                return $"{kindLabel}  •  {spec.TeethA} Teeth";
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

        private void EnsureStyles()
        {
            if (_stylesBuilt) return;
            _stylesBuilt = true;

            _bgTex = MakeSolidTex(new Color(0.08f, 0.09f, 0.12f, 0.93f));
            _borderTex = MakeSolidTex(new Color(0.42f, 0.46f, 0.54f, 0.85f));

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
            _titleStyle.normal.textColor = new Color(0.96f, 0.97f, 0.99f, 1.0f);

            _subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Italic, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
            _subtitleStyle.normal.textColor = new Color(0.68f, 0.74f, 0.82f, 1.0f);

            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
            _bodyStyle.normal.textColor = new Color(0.86f, 0.88f, 0.92f, 1.0f);

            _statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };

            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
            _hintStyle.normal.textColor = new Color(0.62f, 0.66f, 0.74f, 1.0f);
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }
    }
}