using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    [CreateAssetMenu(fileName = "WatchComplaintCatalog", menuName = "Watch Sim/Complaint Catalog")]
    public class WatchComplaintCatalogSO : ScriptableObject
    {
        [Serializable]
        public struct ComplaintRule
        {
            public WatchSubsystem Subsystem;
            public WatchFaultKind FaultKind;
            public string SlotNameFilter;
            public bool RestrictWatchType;
            public WatchType RequiredWatchType;
            public bool ExcludeWatchType;
            public WatchType ExcludedWatchType;

            public WatchMacroSymptom Symptom;
            public int Priority;

            [TextArea(1, 3)]
            public string[] ComplaintVariants;

            public bool Matches(WatchType watchType, WatchFaultEntry fault)
            {
                if (Subsystem != fault.Subsystem || FaultKind != fault.FaultKind)
                    return false;

                if (RestrictWatchType && watchType != RequiredWatchType)
                    return false;

                if (ExcludeWatchType && watchType == ExcludedWatchType)
                    return false;

                if (!string.IsNullOrEmpty(SlotNameFilter))
                {
                    if (string.IsNullOrEmpty(fault.SlotName) ||
                        fault.SlotName.IndexOf(SlotNameFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return false;
                    }
                }

                return true;
            }

            public string PickText(int seed)
            {
                if (ComplaintVariants == null || ComplaintVariants.Length == 0)
                    return Symptom.ToString();

                int idx = Mathf.Abs(seed) % ComplaintVariants.Length;
                return ComplaintVariants[idx];
            }
        }

        [SerializeField] private List<ComplaintRule> _rules = new List<ComplaintRule>();

        public IReadOnlyList<ComplaintRule> Rules => _rules;

        public void GetMatchingRules(WatchType watchType, WatchFaultEntry fault, List<ComplaintRule> results)
        {
            results.Clear();
            bool foundSpecific = false;

            for (int i = 0; i < _rules.Count; i++)
            {
                if (string.IsNullOrEmpty(_rules[i].SlotNameFilter)) continue;
                if (_rules[i].Matches(watchType, fault))
                {
                    results.Add(_rules[i]);
                    foundSpecific = true;
                }
            }

            for (int i = 0; i < _rules.Count; i++)
            {
                if (!string.IsNullOrEmpty(_rules[i].SlotNameFilter)) continue;
                if (foundSpecific && _rules[i].Subsystem == fault.Subsystem && _rules[i].FaultKind == fault.FaultKind)
                    continue;

                if (_rules[i].Matches(watchType, fault))
                {
                    results.Add(_rules[i]);
                }
            }
        }

        [ContextMenu("Populate Default Rules")]
        public void PopulateDefaults()
        {
            _rules.Clear();

            AddRule(WatchSubsystem.GoingTrain, WatchFaultKind.SnappedSpring, WatchMacroSymptom.StoppedCompletely, 100,
                "Won't hold a wind or run at all—the mainspring feels completely slack.");
            AddRule(WatchSubsystem.GoingTrain, WatchFaultKind.JammedByDebris, WatchMacroSymptom.StoppedCompletely, 100,
                "Movement seized up completely and stopped ticking.");
            AddRule(WatchSubsystem.GoingTrain, WatchFaultKind.MissingTeeth, WatchMacroSymptom.SkipsOrStutters, 85,
                "Stops randomly or loses power mid-run before briefly catching again.");
            AddRule(WatchSubsystem.GoingTrain, WatchFaultKind.DryBearing, WatchMacroSymptom.RunsSlowOrErratic, 75,
                "Runs sluggishly and loses time, occasionally stalling out.");
            AddRule(WatchSubsystem.GoingTrain, WatchFaultKind.BentPivot, WatchMacroSymptom.RunsSlowOrErratic, 75,
                "Runs sluggishly and loses time, occasionally stalling out.");

            AddRule(WatchSubsystem.Escapement, WatchFaultKind.SnappedSpring, WatchMacroSymptom.StoppedCompletely, 100,
                "Stopped ticking altogether, no steady beat can be heard.");
            AddRule(WatchSubsystem.Escapement, WatchFaultKind.JammedByDebris, WatchMacroSymptom.RunsSlowOrErratic, 90,
                "Ticking has grown weak and irregular, and quickly dies out.");
            AddRule(WatchSubsystem.Escapement, WatchFaultKind.BentPivot, WatchMacroSymptom.RunsSlowOrErratic, 80,
                "Keeps erratic time with an uneven tick and frequent stalls.");
            AddRule(WatchSubsystem.Escapement, WatchFaultKind.DryBearing, WatchMacroSymptom.RunsSlowOrErratic, 80,
                "Keeps erratic time with an uneven tick and frequent stalls.");

            AddRule(WatchSubsystem.HandTrain, WatchFaultKind.JammedByDebris, WatchMacroSymptom.HandsNotAdvancing, 85,
                "Movement still ticks, but the hands slip, stall, or fail to keep up.");
            AddRule(WatchSubsystem.HandTrain, WatchFaultKind.MissingTeeth, WatchMacroSymptom.HandsNotAdvancing, 85,
                "Movement still ticks, but the hands slip, stall, or fail to keep up.");
            AddRule(WatchSubsystem.HandTrain, WatchFaultKind.BentPivot, WatchMacroSymptom.RunsSlowOrErratic, 70,
                "Hands drag and fall behind the correct time.");
            AddRule(WatchSubsystem.HandTrain, WatchFaultKind.DryBearing, WatchMacroSymptom.RunsSlowOrErratic, 70,
                "Hands drag and fall behind the correct time.");

            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.LooseMechanism, WatchMacroSymptom.CannotWind, 80,
                "Crown feels loose and won't wind the watch reliably.");
            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.LooseMechanism, WatchMacroSymptom.CannotSetTime, 65,
                "Pulling out the crown feels loose when trying to set the time.",
                slotFilter: "Crown", excludeType: WatchType.Stopwatch);
            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.MissingTeeth, WatchMacroSymptom.CannotWind, 80,
                "Crown resists, slips, or fails to wind up the mainspring.");
            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.BentPivot, WatchMacroSymptom.CannotWind, 80,
                "Crown resists, slips, or fails to wind up the mainspring.");
            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.DryBearing, WatchMacroSymptom.CannotWind, 80,
                "Crown resists, slips, or fails to wind up the mainspring.");
            AddRule(WatchSubsystem.WindingWorks, WatchFaultKind.JammedByDebris, WatchMacroSymptom.CannotWind, 80,
                "Crown is jammed and won't wind up the mainspring.");

            AddRule(WatchSubsystem.TimeSetting, WatchFaultKind.MissingTeeth, WatchMacroSymptom.CannotSetTime, 70,
                "Hands slip or won't respond properly when setting the time.");
            AddRule(WatchSubsystem.TimeSetting, WatchFaultKind.BentPivot, WatchMacroSymptom.CannotSetTime, 70,
                "Hands slip or won't respond properly when setting the time.");
            AddRule(WatchSubsystem.TimeSetting, WatchFaultKind.DryBearing, WatchMacroSymptom.CannotSetTime, 70,
                "Crown feels stiff when trying to set the time.");
            AddRule(WatchSubsystem.TimeSetting, WatchFaultKind.JammedByDebris, WatchMacroSymptom.CannotSetTime, 70,
                "Hands won't move when trying to set the time.");

            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.LooseMechanism, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm dial won't set smoothly to the desired time.", slotFilter: "Set");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.LooseMechanism, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm crown feels loose and won't set the alarm.", slotFilter: "Crown");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.MissingTeeth, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm fails to ring reliably when the set time is reached.");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.BentPivot, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm fails to ring reliably when the set time is reached.");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.DryBearing, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm fails to ring reliably when the set time is reached.");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.LooseMechanism, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm fails to ring reliably when the set time is reached.");
            AddRule(WatchSubsystem.AlarmSystem, WatchFaultKind.JammedByDebris, WatchMacroSymptom.AlarmNotWorking, 70,
                "Alarm mechanism is jammed and won't trigger.");

            AddRule(WatchSubsystem.Chronograph, WatchFaultKind.LooseMechanism, WatchMacroSymptom.ChronographMalfunction, 75,
                "Stopwatch reset pusher fails to snap the hands back cleanly.", slotFilter: "Reset");
            AddRule(WatchSubsystem.Chronograph, WatchFaultKind.LooseMechanism, WatchMacroSymptom.ChronographMalfunction, 75,
                "Stopwatch reset hammer fails to snap the hands back cleanly.", slotFilter: "Hammer");
            AddRule(WatchSubsystem.Chronograph, WatchFaultKind.LooseMechanism, WatchMacroSymptom.ChronographMalfunction, 75,
                "Stopwatch start/stop pusher feels jammed or unresponsive.");
            AddRule(WatchSubsystem.Chronograph, WatchFaultKind.JammedByDebris, WatchMacroSymptom.ChronographMalfunction, 75,
                "Stopwatch mechanism is jammed and unresponsive.");

            AddRule(WatchSubsystem.General, WatchFaultKind.LooseDebris, WatchMacroSymptom.RattlingInside, 40,
                "A faint rattling sound can be heard inside the case when tilted.");
            AddRule(WatchSubsystem.General, WatchFaultKind.LooseMechanism, WatchMacroSymptom.RunsSlowOrErratic, 50,
                "External controls feel loose or inconsistent during use.");
        }

        private void AddRule(
            WatchSubsystem subsystem,
            WatchFaultKind faultKind,
            WatchMacroSymptom symptom,
            int priority,
            string text,
            string slotFilter = "",
            WatchType? excludeType = null)
        {
            _rules.Add(new ComplaintRule
            {
                Subsystem = subsystem,
                FaultKind = faultKind,
                SlotNameFilter = slotFilter,
                ExcludeWatchType = excludeType.HasValue,
                ExcludedWatchType = excludeType ?? WatchType.Wristwatch,
                Symptom = symptom,
                Priority = priority,
                ComplaintVariants = new[] { text }
            });
        }

        public static WatchComplaintCatalogSO CreateRuntimeDefault()
        {
            WatchComplaintCatalogSO catalog = CreateInstance<WatchComplaintCatalogSO>();
            catalog.PopulateDefaults();
            return catalog;
        }
    }
}