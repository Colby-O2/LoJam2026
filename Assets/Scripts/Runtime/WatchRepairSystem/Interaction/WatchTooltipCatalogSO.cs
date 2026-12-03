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

        [Header("Status & Hint Templates")]
        [SerializeField] private string _brokenBadge = "  •  BROKEN";
        [SerializeField] private string _statusSelected = "Selected — click a green slot on the watch";
        [SerializeField] private string _hintSelected = "Arrow keys: Cycle tray  •  Right-click / Esc: Release";
        [SerializeField] private string _statusOnTray = "On Workbench";
        [SerializeField] private string _hintOnTray = "Left-click: Pick up  •  Arrow keys: Cycle tray";
        [SerializeField] private string _statusInstalledReady = "Installed (Ready to remove)";
        [SerializeField] private string _hintInstalledReady = "Left-click: Remove to workbench";
        [SerializeField] private string _hintInstalledWithControlFormat = "Left-click: Remove  •  {0}";
        [SerializeField] private string _statusBlockedFormat = "Blocked by: {0}";
        [SerializeField] private string _hintBlocked = "Remove blocking parts first";

        [Header("Tool Templates")]
        [SerializeField] private string _statusWrongToolFormat = "Requires: {0} [{1}]";
        [SerializeField] private string _hintWrongToolFormat = "Pick up {0} from the rack or press [{1}]";
        [SerializeField] private string _toolSubtitle = "Watchmaker Tool";
        [SerializeField] private string _toolStatusResting = "On Workstation";
        [SerializeField] private string _toolHintRestingFormat = "Left-click or press [{0}] to pick up";

        [Header("Empty Slot Templates")]
        [SerializeField] private string _slotTitleFormat = "Empty Slot: {0}";
        [SerializeField] private string _slotCompatibleFormat = "Compatible with {0}";
        [SerializeField] private string _hintSlotInstall = "Left-click: Install part";
        [SerializeField] private string _slotInstallFirstFormat = "Install first: {0}";
        [SerializeField] private string _hintSlotBlocked = "Install underlying parts before seating this one";

        [Header("External Control Templates")]
        [SerializeField] private string _controlSubtitle = "External Control";
        [SerializeField] private string _controlStatusReady = "Ready";
        [SerializeField] private string _controlStatusUnavailable = "Mechanism Disconnected / Unavailable";

        [Header("Fallbacks")]
        [SerializeField, TextArea(2, 3)] private string _fallbackPartDescription = "Precision mechanical watch component.";
        [SerializeField, TextArea(2, 3)] private string _fallbackControlDescription = "Interactive watch hardware control.";

        [Header("Named Part Overrides (Checked First)")]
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
            _namedParts = new List<NamedPartEntry>
            {
                new NamedPartEntry { NameContains = "MainspringBarrel", Description = "Stores wound mechanical energy and drives the going train." },
                new NamedPartEntry { NameContains = "CenterWheel", Description = "Primary wheel receiving torque directly from the mainspring barrel." },
                new NamedPartEntry { NameContains = "EscapeWheel", Description = "Releases energy in discrete pulses to the pallet fork and second hand." },
                new NamedPartEntry { NameContains = "SecondWheel", Description = "Drives the sweep second hand and feeds the minute reduction train." },
                new NamedPartEntry { NameContains = "MinuteReduction", Description = "Reduces speed between the second wheel and minute wheel." },
                new NamedPartEntry { NameContains = "MinuteWheel", Description = "Drives the minute hand and couples to the time-setting train." },
                new NamedPartEntry { NameContains = "HourReduction", Description = "Steps down minute-hand rotation by 12:1 for the hour wheel." },
                new NamedPartEntry { NameContains = "HourWheel", Description = "Drives the hour hand (and alarm trigger lug on alarm clocks)." },
                new NamedPartEntry { NameContains = "CrownWheel", Description = "Transfers winding rotation from the stem pinion into the keyless works." },
                new NamedPartEntry { NameContains = "RatchetWheel", Description = "Winds the mainspring arbor and locks against the click pawl." },
                new NamedPartEntry { NameContains = "ColumnWheel", Description = "Indexes the chronograph start/stop state on each pusher press." },
                new NamedPartEntry { NameContains = "BrakeLever", Description = "Stops the balance wheel when the stopwatch is paused." },
                new NamedPartEntry { NameContains = "ResetHammer", Description = "Strikes the heart cam to snap stopwatch hands back to 12:00." },
                new NamedPartEntry { NameContains = "AlarmWheel", Description = "Holds the alarm cam notch and drives the alarm indicator hand." },
                new NamedPartEntry { NameContains = "AlarmReleaseLever", Description = "Drops into the alarm cam notch to release the bell hammer." },
                new NamedPartEntry { NameContains = "SnoozeLinkage", Description = "Links the top snooze plunger to the internal alarm release lever." },
                new NamedPartEntry { NameContains = "StartStopLinkage", Description = "Links the Start/Stop pusher to the column wheel." },
                new NamedPartEntry { NameContains = "ResetLinkage", Description = "Links the Reset pusher to the heart-cam reset hammer." }
            };

            _partKinds = new List<PartKindEntry>
            {
                new PartKindEntry { Kind = WatchPartKind.Screw, Description = "Fastens movement bridges and sector plates. Interchangeable with any screw hole." },
                new PartKindEntry { Kind = WatchPartKind.HandCap, Description = "Threaded center cap securing the watch hands on the center arbor." },
                new PartKindEntry { Kind = WatchPartKind.Hand, Description = "Time-telling hand mounted coaxially on the center arbor." },
                new PartKindEntry { Kind = WatchPartKind.AlarmHand, Description = "Indicates the target hour at which the alarm bell triggers." },
                new PartKindEntry { Kind = WatchPartKind.Dial, Description = "Watch face with hour indices protecting the movement underneath." },
                new PartKindEntry { Kind = WatchPartKind.SectorPlate, Description = "Structural bridge plate shielding gears beneath it." },
                new PartKindEntry { Kind = WatchPartKind.PalletFork, Description = "Oscillating lever that locks and unlocks the escape wheel." },
                new PartKindEntry { Kind = WatchPartKind.BalanceWheel, Description = "Regulates watch beat rate together with the hairspring." },
                new PartKindEntry { Kind = WatchPartKind.Crown, Description = "External winding and setting knob with attached stem." },
                new PartKindEntry { Kind = WatchPartKind.WindingGear, Description = "Keyless works gear carrying winding torque to the mainspring barrel." },
                new PartKindEntry { Kind = WatchPartKind.SettingGear, Description = "Meshes with the minute wheel when the crown is pulled out to set time." },
                new PartKindEntry { Kind = WatchPartKind.AlarmGear, Description = "Transfers rotation from the alarm knob to the alarm cam wheel." },
                new PartKindEntry { Kind = WatchPartKind.Gear, Description = "Going-train gear transmitting torque toward the escapement." }
            };

            _controls = new List<ControlEntry>
            {
                new ControlEntry
                {
                    ControlId = "CrownTimeSet",
                    DisplayName = "Crown",
                    Description = "Winds the mainspring and sets the time.",
                    ControlHint = "Scroll: Wind / Set time  •  Right-click: Pull/Push crown"
                },
                new ControlEntry
                {
                    ControlId = "CrownWindOnly",
                    DisplayName = "Crown",
                    Description = "Winds the mainspring via the keyless works.",
                    ControlHint = "Scroll / Right-click: Wind mainspring"
                },
                new ControlEntry
                {
                    ControlId = "StartStopPusher",
                    DisplayName = "Start / Stop Pusher",
                    Description = "Engages or releases the balance wheel brake via the column wheel.",
                    ControlHint = "Left-click: Start / Pause stopwatch"
                },
                new ControlEntry
                {
                    ControlId = "ResetPusher",
                    DisplayName = "Reset Pusher",
                    Description = "Drives the reset hammer onto the heart cam to zero the hands.",
                    ControlHint = "Left-click (while paused): Reset to 00:00:00"
                },
                new ControlEntry
                {
                    ControlId = "SnoozeButton",
                    DisplayName = "Snooze / Arm Button",
                    Description = "Arms/disarms the alarm, or snoozes it while ringing.",
                    ControlHint = "Left-click: Snooze / Toggle Arm  •  Right-click: Silence & Disarm"
                },
                new ControlEntry
                {
                    ControlId = "AlarmSetKnob",
                    DisplayName = "Alarm Setting Knob",
                    Description = "Rotates the alarm cam wheel and alarm hand.",
                    ControlHint = "Scroll / Right-click: Adjust alarm time"
                }
            };
        }
    }
}