using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Horology
{
    [CreateAssetMenu(fileName = "WatchTooltipCatalog", menuName = "Watch Sim/Watch Tooltip Catalog")]
    public class WatchTooltipCatalogSO : ScriptableObject
    {
        [Serializable]
        public struct NamedPartEntry
        {
            public string NameContains;
            public string DisplayNameOverride;
            [TextArea(2, 4)] public string Description;
        }

        [Serializable]
        public struct PartKindEntry
        {
            public WatchPartKind Kind;
            [TextArea(2, 4)] public string Description;
        }

        [Serializable]
        public struct ControlEntry
        {
            public string ControlId;
            public string DisplayName;
            [TextArea(2, 4)] public string Description;
            public string ControlHint;
        }

        [Header("Status")]
        [SerializeField] private string _brokenBadge = " BROKEN";
        [SerializeField] private string _statusSelected = "Dragging to watch";
        [SerializeField] private string _hintSelected = "Drop on a green slot\nRight click or Esc: Cancel";
        [SerializeField] private string _statusOnTray = "On Workbench";
        [SerializeField] private string _hintOnTray = "Hold Left click and drag onto watch";
        [SerializeField] private string _statusInstalledReady = "Ready to remove";
        [SerializeField] private string _hintInstalledReady = "Left click: Remove";
        [SerializeField] private string _hintInstalledWithControlFormat = "Left click: Remove\n{0}";
        [SerializeField] private string _statusBlockedFormat = "Blocked by: {0}";
        [SerializeField] private string _hintBlocked = "Remove blocking parts first";

        [Header("Tool Templates")]
        [SerializeField] private string _statusWrongToolFormat = "Requires: {0} [{1}]";
        [SerializeField] private string _hintWrongToolFormat = "Pick up {0} or press [{1}]";
        [SerializeField] private string _toolSubtitle = "Watchmaker Tool";
        [SerializeField] private string _toolStatusResting = "On Workstation";
        [SerializeField] private string _toolHintRestingFormat = "Left click or press [{0}] to equip";

        [Header("Empty Slot Templates")]
        [SerializeField] private string _slotTitleFormat = "Empty Slot: {0}";
        [SerializeField] private string _slotCompatibleFormat = "Ready to install";
        [SerializeField] private string _hintSlotInstall = "Release to install";
        [SerializeField] private string _slotInstallFirstFormat = "Install first: {0}";
        [SerializeField] private string _hintSlotBlocked = "Install missing parts first";

        [Header("External Control Templates")]
        [SerializeField] private string _controlSubtitle = "External Control";
        [SerializeField] private string _controlStatusReady = "Ready";
        [SerializeField] private string _controlStatusUnavailable = "Disconnected";

        [Header("Fallbacks")]
        [SerializeField, TextArea(2, 3)] private string _fallbackPartDescription = "Mechanical watch component.";
        [SerializeField, TextArea(2, 3)] private string _fallbackControlDescription = "External watch control.";

        [Header("Named Part Overrides")]
        [SerializeField] private List<NamedPartEntry> _namedParts = new List<NamedPartEntry>();

        [Header("Part Kind Fallbacks")]
        [SerializeField] private List<PartKindEntry> _partKinds = new List<PartKindEntry>();

        [Header("External Controls")]
        [SerializeField] private List<ControlEntry> _controls = new List<ControlEntry>();

        public string BrokenBadge => _brokenBadge;
        public string StatusSelected => _statusSelected;
        public string HintSelected => _hintSelected;
        public string StatusOnTray => _statusOnTray;
        public string HintOnTray => _hintOnTray;
        public string StatusInstalledReady => _statusInstalledReady;
        public string HintInstalledReady => _hintInstalledReady;
        public string HintInstalledWithControlFormat => _hintInstalledWithControlFormat;
        public string StatusBlockedFormat => _statusBlockedFormat;
        public string HintBlocked => _hintBlocked;
        public string SlotTitleFormat => _slotTitleFormat;
        public string SlotCompatibleFormat => _slotCompatibleFormat;
        public string HintSlotInstall => _hintSlotInstall;
        public string SlotInstallFirstFormat => _slotInstallFirstFormat;
        public string HintSlotBlocked => _hintSlotBlocked;
        public string ControlSubtitle => _controlSubtitle;
        public string ControlStatusReady => _controlStatusReady;
        public string ControlStatusUnavailable => _controlStatusUnavailable;
        public string FallbackControlDescription => _fallbackControlDescription;
        public string StatusWrongToolFormat => _statusWrongToolFormat;
        public string HintWrongToolFormat => _hintWrongToolFormat;
        public string ToolSubtitle => _toolSubtitle;
        public string ToolStatusResting => _toolStatusResting;
        public string ToolHintRestingFormat => _toolHintRestingFormat;

        public void ResolvePartText(string rawName, PartSpec spec, out string displayName, out string description)
        {
            displayName = FormatPartName(rawName, spec.Kind);

            if (!string.IsNullOrEmpty(rawName))
            {
                for (int i = 0; i < _namedParts.Count; i++)
                {
                    NamedPartEntry entry = _namedParts[i];
                    if (string.IsNullOrEmpty(entry.NameContains)) continue;
                    if (rawName.IndexOf(entry.NameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!string.IsNullOrEmpty(entry.DisplayNameOverride))
                            displayName = entry.DisplayNameOverride;
                        description = !string.IsNullOrEmpty(entry.Description)
                            ? entry.Description
                            : _fallbackPartDescription;
                        return;
                    }
                }
            }

            for (int i = 0; i < _partKinds.Count; i++)
            {
                if (_partKinds[i].Kind == spec.Kind)
                {
                    description = !string.IsNullOrEmpty(_partKinds[i].Description)
                        ? _partKinds[i].Description
                        : _fallbackPartDescription;
                    return;
                }
            }

            description = _fallbackPartDescription;
        }

        public static string FormatPartName(string rawName, WatchPartKind kind)
        {
            if (kind == WatchPartKind.Screw) return "Screw";
            return FormatRawName(rawName);
        }

        public static string FormatRawName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Part";

            StringBuilder sb = new StringBuilder(raw.Length + 8);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];

                if (c == '_')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                        sb.Append(' ');
                    continue;
                }

                if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                {
                    char prev = raw[i - 1];
                    bool splitUpper = char.IsUpper(c) && (
                        char.IsLower(prev) ||
                        char.IsDigit(prev) ||
                        (char.IsUpper(prev) && i + 1 < raw.Length && char.IsLower(raw[i + 1]))
                    );
                    bool splitDigit = char.IsDigit(c) && char.IsLetter(prev);

                    if (splitUpper || splitDigit)
                        sb.Append(' ');
                }

                sb.Append(c);
            }

            return sb.ToString().Trim();
        }

        public bool TryGetControl(string controlId, out ControlEntry entry)
        {
            if (!string.IsNullOrEmpty(controlId))
            {
                for (int i = 0; i < _controls.Count; i++)
                {
                    if (string.Equals(_controls[i].ControlId, controlId, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = _controls[i];
                        return true;
                    }
                }
            }

            entry = default;
            return false;
        }

        public static WatchTooltipCatalogSO CreateRuntimeDefault()
        {
            WatchTooltipCatalogSO so = CreateInstance<WatchTooltipCatalogSO>();
            so.PopulateDefaults();
            return so;
        }

        private void Reset()
        {
            PopulateDefaults();
        }

        [ContextMenu("Populate Default Entries")]
        public void PopulateDefaults()
        {
            _brokenBadge = " BROKEN";
            _statusSelected = "Dragging to watch";
            _hintSelected = "Drop on a green slot\nRight click or Esc: Cancel";
            _statusOnTray = "On Workbench";
            _hintOnTray = "Hold Left click and drag onto watch";
            _statusInstalledReady = "Ready to remove";
            _hintInstalledReady = "Left click: Remove";
            _hintInstalledWithControlFormat = "Left click: Remove\n{0}";
            _statusBlockedFormat = "Blocked by: {0}";
            _hintBlocked = "Remove blocking parts first";

            _statusWrongToolFormat = "Requires: {0} [{1}]";
            _hintWrongToolFormat = "Pick up {0} or press [{1}]";
            _toolSubtitle = "Watchmaker Tool";
            _toolStatusResting = "On Workstation";
            _toolHintRestingFormat = "Left click or press [{0}] to equip";

            _slotTitleFormat = "Empty Slot: {0}";
            _slotCompatibleFormat = "Ready to install";
            _hintSlotInstall = "Release to install";
            _slotInstallFirstFormat = "Install first: {0}";
            _hintSlotBlocked = "Install missing parts first";

            _controlSubtitle = "External Control";
            _controlStatusReady = "Ready";
            _controlStatusUnavailable = "Disconnected";

            _fallbackPartDescription = "Mechanical watch component.";
            _fallbackControlDescription = "External watch control.";

            _namedParts = new List<NamedPartEntry>
            {
                new NamedPartEntry { NameContains = "MainspringBarrel", Description = "Stores wound energy and drives the going train." },
                new NamedPartEntry { NameContains = "CenterWheel", Description = "Receives torque directly from the mainspring barrel." },
                new NamedPartEntry { NameContains = "EscapeWheel", Description = "Pulses energy to the pallet fork and second hand." },
                new NamedPartEntry { NameContains = "SecondWheel", Description = "Drives the second hand and minute reduction train." },
                new NamedPartEntry { NameContains = "MinuteReduction", Description = "Reduces speed from the second wheel to the minute wheel." },
                new NamedPartEntry { NameContains = "MinuteWheel", Description = "Drives the minute hand and couples to the setting gear train." },
                new NamedPartEntry { NameContains = "HourReduction", Description = "Reduces speed from the minute wheel to the hour wheel." },
                new NamedPartEntry { NameContains = "HourWheel", Description = "Drives the hour hand." },
                new NamedPartEntry { NameContains = "CrownWheel", Description = "Transfers winding rotation from the stem into the keyless works. Also used for setting the watch's time." },
                new NamedPartEntry { NameContains = "RatchetWheel", Description = "Winds the mainspring and locks against the click." },
                new NamedPartEntry { NameContains = "ColumnWheel", Description = "Indexes the chronograph start and stop state." },
                new NamedPartEntry { NameContains = "BrakeLever", Description = "Stops the balance wheel when the stopwatch is paused." },
                new NamedPartEntry { NameContains = "ResetHammer", Description = "Strikes the heart cam to reset stopwatch hands to 12:00." },
                new NamedPartEntry { NameContains = "AlarmWheel", Description = "Holds the alarm cam notch and drives the alarm hand." },
                new NamedPartEntry { NameContains = "AlarmReleaseLever", Description = "Drops into the alarm cam notch to release the bell hammer." },
                new NamedPartEntry { NameContains = "SnoozeLinkage", Description = "Links the snooze button to the alarm release lever." },
                new NamedPartEntry { NameContains = "StartStopLinkage", Description = "Links the Start / Stop pusher to the column wheel." },
                new NamedPartEntry { NameContains = "ResetLinkage", Description = "Links the Reset pusher to the reset hammer." }
            };

            _partKinds = new List<PartKindEntry>
            {
                new PartKindEntry { Kind = WatchPartKind.Screw, Description = "Fastens movement bridges and sector plates." },
                new PartKindEntry { Kind = WatchPartKind.HandCap, Description = "Threaded center cap securing the hands." },
                new PartKindEntry { Kind = WatchPartKind.Hand, Description = "Time telling hand mounted on the center arbor." },
                new PartKindEntry { Kind = WatchPartKind.AlarmHand, Description = "Indicates the target hour for the alarm." },
                new PartKindEntry { Kind = WatchPartKind.Dial, Description = "Watch face protecting the internal components." },
                new PartKindEntry { Kind = WatchPartKind.SectorPlate, Description = "Structural bridge plate shielding the gears beneath." },
                new PartKindEntry { Kind = WatchPartKind.PalletFork, Description = "Oscillating lever that locks and unlocks the escape wheel." },
                new PartKindEntry { Kind = WatchPartKind.BalanceWheel, Description = "Regulates beat rate with the hairspring." },
                new PartKindEntry { Kind = WatchPartKind.Crown, Description = "External winding and setting knob with stem." },
                new PartKindEntry { Kind = WatchPartKind.WindingGear, Description = "Carries winding torque to the mainspring barrel." },
                new PartKindEntry { Kind = WatchPartKind.SettingGear, Description = "Meshes with the minute wheel to set the time." },
                new PartKindEntry { Kind = WatchPartKind.AlarmGear, Description = "Transfers rotation from the alarm knob to the alarm wheel." },
                new PartKindEntry { Kind = WatchPartKind.Gear, Description = "Going train gear transmitting torque toward the escapement." }
            };

            _controls = new List<ControlEntry>
            {
                new ControlEntry
                {
                    ControlId = "CrownTimeSet",
                    DisplayName = "Crown",
                    Description = "Winds the mainspring and sets the time.",
                    ControlHint = "Scroll: Wind or set time\nRight click: Pull or push crown"
                },
                new ControlEntry
                {
                    ControlId = "CrownWindOnly",
                    DisplayName = "Crown",
                    Description = "Winds the mainspring.",
                    ControlHint = "Scroll or Right click: Wind mainspring"
                },
                new ControlEntry
                {
                    ControlId = "StartStopPusher",
                    DisplayName = "Start / Stop Pusher",
                    Description = "Engages or releases the balance wheel brake.",
                    ControlHint = "Left click: Start or pause"
                },
                new ControlEntry
                {
                    ControlId = "ResetPusher",
                    DisplayName = "Reset Pusher",
                    Description = "Snaps the stopwatch hands back to zero.",
                    ControlHint = "Left click while paused: Reset"
                },
                new ControlEntry
                {
                    ControlId = "SnoozeButton",
                    DisplayName = "Snooze / Arm Button",
                    Description = "Arms, disarms, or snoozes the alarm.",
                    ControlHint = "Left click: Snooze or arm\nRight click: Disarm"
                },
                new ControlEntry
                {
                    ControlId = "AlarmSetKnob",
                    DisplayName = "Alarm Setting Knob",
                    Description = "Rotates the alarm wheel and alarm hand.",
                    ControlHint = "Scroll or Right click: Set alarm"
                }
            };
        }
    }
}