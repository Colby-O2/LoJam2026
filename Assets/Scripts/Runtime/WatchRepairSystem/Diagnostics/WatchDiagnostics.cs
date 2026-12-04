using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public enum WatchFaultKind
    {
        MissingTeeth,
        SnappedSpring,
        BentPivot,
        DryBearing,
        LooseMechanism,
        JammedByDebris,
        LooseDebris
    }

    public enum WatchSubsystem
    {
        GoingTrain,
        Escapement,
        HandTrain,
        WindingWorks,
        TimeSetting,
        AlarmSystem,
        Chronograph,
        General
    }

    public enum WatchMacroSymptom
    {
        StoppedCompletely,
        RunsSlowOrErratic,
        SkipsOrStutters,
        HandsNotAdvancing,
        CannotWind,
        CannotSetTime,
        AlarmNotWorking,
        ChronographMalfunction,
        RattlingInside
    }

    public readonly struct WatchFaultEntry
    {
        public string PartName { get; }
        public string SlotName { get; }
        public WatchPartKind PartKind { get; }
        public WatchFaultKind FaultKind { get; }
        public WatchSubsystem Subsystem { get; }
        public string TechnicalSummary { get; }
        public Func<WatchController, bool> CheckFixed { get; }

        public bool IsFixed(WatchController watch) => CheckFixed != null && CheckFixed(watch);

        public WatchFaultEntry(
            string partName,
            string slotName,
            WatchPartKind partKind,
            WatchFaultKind faultKind,
            WatchSubsystem subsystem,
            string technicalSummary,
            Func<WatchController, bool> checkFixed)
        {
            PartName = partName;
            SlotName = slotName;
            PartKind = partKind;
            FaultKind = faultKind;
            Subsystem = subsystem;
            TechnicalSummary = technicalSummary;
            CheckFixed = checkFixed;
        }
    }

    public readonly struct WatchCustomerComplaint
    {
        public WatchMacroSymptom Symptom { get; }
        public int Priority { get; }
        public string Description { get; }
        public IReadOnlyList<WatchFaultEntry> SourceFaults { get; }
        public Func<WatchController, bool> CheckFixed { get; }

        public bool IsFixed(WatchController watch) => CheckFixed != null && CheckFixed(watch);

        public WatchCustomerComplaint(
            WatchMacroSymptom symptom,
            int priority,
            string description,
            List<WatchFaultEntry> sourceFaults,
            Func<WatchController, bool> checkFixed)
        {
            Symptom = symptom;
            Priority = priority;
            Description = description;
            SourceFaults = sourceFaults;
            CheckFixed = checkFixed;
        }
    }

    public class WatchDiagnosticReport
    {
        public WatchType WatchType { get; }
        public IReadOnlyList<WatchCustomerComplaint> Complaints { get; }
        public IReadOnlyList<WatchFaultEntry> Faults { get; }

        public int DamagedPartCount { get; }
        public int JammedGearCount { get; }
        public int LooseDebrisCount { get; }
        public int TotalIssueCount => Faults.Count;

        public WatchDiagnosticReport(
            WatchType watchType,
            List<WatchCustomerComplaint> complaints,
            List<WatchFaultEntry> faults,
            int damagedPartCount,
            int jammedGearCount,
            int looseDebrisCount)
        {
            WatchType = watchType;
            Complaints = complaints;
            Faults = faults;
            DamagedPartCount = damagedPartCount;
            JammedGearCount = jammedGearCount;
            LooseDebrisCount = looseDebrisCount;
        }

        public bool IsComplaintFixed(WatchController watch, WatchMacroSymptom symptom)
        {
            for (int i = 0; i < Complaints.Count; i++)
            {
                if (Complaints[i].Symptom == symptom)
                    return Complaints[i].IsFixed(watch);
            }
            return true;
        }

        public bool IsComponentFixed(WatchController watch, string slotOrPartName)
        {
            for (int i = 0; i < Faults.Count; i++)
            {
                WatchFaultEntry f = Faults[i];
                if (f.SlotName == slotOrPartName || f.PartName == slotOrPartName)
                {
                    if (!f.IsFixed(watch)) return false;
                }
            }
            return true;
        }

        public int GetRemainingFaultCount(WatchController watch)
        {
            int remaining = 0;
            for (int i = 0; i < Faults.Count; i++)
            {
                if (!Faults[i].IsFixed(watch)) remaining++;
            }
            return remaining;
        }

        public bool AreAllIssuesFixed(WatchController watch) => GetRemainingFaultCount(watch) == 0;
    }

    public static class WatchDiagnostics
    {
        private static WatchComplaintCatalogSO _runtimeFallbackCatalog;

        public static WatchDiagnosticReport Analyze(WatchController ctrl, WatchComplaintCatalogSO catalog = null)
        {
            List<WatchFaultEntry> faults = new List<WatchFaultEntry>();
            List<WatchCustomerComplaint> complaints = new List<WatchCustomerComplaint>();

            if (ctrl == null)
            {
                return new WatchDiagnosticReport(WatchType.Wristwatch, complaints, faults, 0, 0, 0);
            }

            HashSet<WatchPart> damagedParts = new HashSet<WatchPart>();
            HashSet<RotationalBody> jammedBodies = new HashSet<RotationalBody>();
            HashSet<DebrisBody> jammingDebris = new HashSet<DebrisBody>();

            IReadOnlyList<WatchPart> parts = ctrl.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                WatchPart part = parts[i];
                if (part == null || !part.IsBroken) continue;

                string slotName = part.CurrentSlot != null ? part.CurrentSlot.SlotName : part.PartName;
                string partName = part.PartName;
                WatchFaultKind faultKind = MapPartDamage(part.DamageKind);
                WatchSubsystem subsystem = ClassifySubsystem(slotName, part.Kind);

                WatchPart capturedPart = part;
                Func<WatchController, bool> checkFixed = watch => IsPartDamageFixed(watch, capturedPart, slotName, partName);

                damagedParts.Add(part);
                faults.Add(new WatchFaultEntry(
                    partName,
                    slotName,
                    part.Kind,
                    faultKind,
                    subsystem,
                    $"{partName}: {FormatFaultLabel(faultKind)}",
                    checkFixed
                ));
            }

            int looseCount = 0;
            WatchSimulation sim = ctrl.Sim;
            if (sim != null && sim.Debris.Count > 0)
            {
                IReadOnlyList<WatchSlot> slots = ctrl.Slots;
                for (int i = 0; i < slots.Count; i++)
                {
                    WatchSlot slot = slots[i];
                    if (slot == null || !slot.IsOccupied || slot.LinkedBody == null) continue;

                    if (TryFindJammingDebris(sim, slot.LinkedBody, jammingDebris))
                    {
                        jammedBodies.Add(slot.LinkedBody);
                        WatchSubsystem subsystem = ClassifySubsystem(slot.SlotName, slot.Kind);
                        string partName = slot.InstalledPart != null ? slot.InstalledPart.PartName : slot.SlotName;
                        string capturedSlotName = slot.SlotName;

                        Func<WatchController, bool> checkFixed = watch => !IsSlotJammedByDebris(watch, capturedSlotName);

                        faults.Add(new WatchFaultEntry(
                            partName,
                            capturedSlotName,
                            slot.Kind,
                            WatchFaultKind.JammedByDebris,
                            subsystem,
                            $"{partName}: Jammed by debris",
                            checkFixed
                        ));
                    }
                }

                for (int i = 0; i < sim.Debris.Count; i++)
                {
                    DebrisBody d = sim.Debris[i];
                    if (d != null && !jammingDebris.Contains(d))
                    {
                        looseCount++;
                    }
                }

                if (looseCount > 0)
                {
                    faults.Add(new WatchFaultEntry(
                        "Movement Interior",
                        "CaseInterior",
                        WatchPartKind.Gear,
                        WatchFaultKind.LooseDebris,
                        WatchSubsystem.General,
                        looseCount == 1 ? "Loose debris shard inside case" : $"{looseCount} loose debris shards inside case",
                        watch => CountLooseDebris(watch) == 0
                    ));
                }
            }

            WatchComplaintCatalogSO activeCatalog = catalog != null ? catalog : GetOrCreateFallbackCatalog();
            BuildComplaints(ctrl.WatchType, faults, activeCatalog, complaints);

            return new WatchDiagnosticReport(
                ctrl.WatchType, complaints, faults,
                damagedParts.Count, jammedBodies.Count, looseCount
            );
        }

        private static WatchComplaintCatalogSO GetOrCreateFallbackCatalog()
        {
            if (_runtimeFallbackCatalog == null)
            {
                _runtimeFallbackCatalog = WatchComplaintCatalogSO.CreateRuntimeDefault();
            }
            return _runtimeFallbackCatalog;
        }

        private static bool IsPartDamageFixed(WatchController watch, WatchPart capturedPart, string slotName, string partName)
        {
            if (watch == null) return false;

            if (capturedPart != null && capturedPart.transform.IsChildOf(watch.transform))
            {
                return !capturedPart.IsBroken;
            }

            IReadOnlyList<WatchPart> parts = watch.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                WatchPart p = parts[i];
                if (p == null) continue;
                bool match = p.PartName == partName || (p.CurrentSlot != null && p.CurrentSlot.SlotName == slotName);
                if (match) return !p.IsBroken;
            }

            return true;
        }

        private static bool IsSlotJammedByDebris(WatchController watch, string slotName)
        {
            if (watch == null || watch.Sim == null || watch.Sim.Debris.Count == 0) return false;

            IReadOnlyList<WatchSlot> slots = watch.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (slot != null && slot.SlotName == slotName)
                {
                    if (!slot.IsOccupied || slot.LinkedBody == null) return false;
                    return watch.Sim.IsBodyJammedByDebris(slot.LinkedBody);
                }
            }

            return false;
        }

        private static int CountLooseDebris(WatchController watch)
        {
            if (watch == null || watch.Sim == null || watch.Sim.Debris.Count == 0) return 0;

            HashSet<DebrisBody> jamming = new HashSet<DebrisBody>();
            IReadOnlyList<WatchSlot> slots = watch.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                WatchSlot slot = slots[i];
                if (slot != null && slot.IsOccupied && slot.LinkedBody != null)
                {
                    TryFindJammingDebris(watch.Sim, slot.LinkedBody, jamming);
                }
            }

            int loose = 0;
            List<DebrisBody> debris = watch.Sim.Debris;
            for (int i = 0; i < debris.Count; i++)
            {
                if (debris[i] != null && !jamming.Contains(debris[i]))
                {
                    loose++;
                }
            }
            return loose;
        }

        private static bool TryFindJammingDebris(
            WatchSimulation sim,
            RotationalBody body,
            HashSet<DebrisBody> outJammingDebris)
        {
            bool jammed = false;
            List<GearCollider> colliders = sim.GearColliders;
            List<DebrisBody> debris = sim.Debris;

            for (int g = 0; g < colliders.Count; g++)
            {
                GearCollider gear = colliders[g];
                if (gear == null || gear.Body != body || !gear.IsActive) continue;

                for (int i = 0; i < debris.Count; i++)
                {
                    DebrisBody d = debris[i];
                    if (d == null) continue;
                    if (Mathf.Abs(d.Z - gear.Z) >= gear.HalfThickness + d.HalfThickness + 0.02f) continue;

                    float dx = d.X - gear.X;
                    float dy = d.Y - gear.Y;
                    float reach = gear.TipRadius + d.Radius + 0.03f;
                    if (dx * dx + dy * dy <= reach * reach)
                    {
                        jammed = true;
                        outJammingDebris.Add(d);
                    }
                }
            }

            return jammed;
        }

        private static WatchSubsystem ClassifySubsystem(string slotName, WatchPartKind kind)
        {
            switch (kind)
            {
                case WatchPartKind.BalanceWheel:
                case WatchPartKind.PalletFork:
                    return WatchSubsystem.Escapement;

                case WatchPartKind.WindingGear:
                    return WatchSubsystem.WindingWorks;

                case WatchPartKind.SettingGear:
                    return WatchSubsystem.TimeSetting;

                case WatchPartKind.AlarmGear:
                case WatchPartKind.AlarmMechanism:
                case WatchPartKind.AlarmHand:
                    return WatchSubsystem.AlarmSystem;

                case WatchPartKind.ChronographLever:
                    return WatchSubsystem.Chronograph;

                case WatchPartKind.Crown:
                    return slotName.Contains("Alarm") ? WatchSubsystem.AlarmSystem : WatchSubsystem.WindingWorks;

                case WatchPartKind.Gear:
                    if (slotName.Contains("Second") || slotName.Contains("Minute") || slotName.Contains("Hour"))
                        return WatchSubsystem.HandTrain;
                    return WatchSubsystem.GoingTrain;

                default:
                    return WatchSubsystem.General;
            }
        }

        private static void BuildComplaints(
            WatchType watchType,
            List<WatchFaultEntry> faults,
            WatchComplaintCatalogSO catalog,
            List<WatchCustomerComplaint> outComplaints)
        {
            Dictionary<WatchMacroSymptom, (int priority, string text, List<WatchFaultEntry> sources)> grouped =
                new Dictionary<WatchMacroSymptom, (int, string, List<WatchFaultEntry>)>();

            List<WatchComplaintCatalogSO.ComplaintRule> matchedRules = new List<WatchComplaintCatalogSO.ComplaintRule>();

            for (int i = 0; i < faults.Count; i++)
            {
                WatchFaultEntry fault = faults[i];
                catalog.GetMatchingRules(watchType, fault, matchedRules);

                for (int r = 0; r < matchedRules.Count; r++)
                {
                    WatchComplaintCatalogSO.ComplaintRule rule = matchedRules[r];
                    if (grouped.TryGetValue(rule.Symptom, out var existing))
                    {
                        if (!existing.sources.Contains(fault))
                        {
                            existing.sources.Add(fault);
                        }
                        if (rule.Priority > existing.priority)
                        {
                            grouped[rule.Symptom] = (rule.Priority, rule.PickText(i), existing.sources);
                        }
                    }
                    else
                    {
                        grouped.Add(rule.Symptom, (rule.Priority, rule.PickText(i), new List<WatchFaultEntry> { fault }));
                    }
                }
            }

            foreach (KeyValuePair<WatchMacroSymptom, (int priority, string text, List<WatchFaultEntry> sources)> kvp in grouped)
            {
                List<WatchFaultEntry> sources = kvp.Value.sources;
                Func<WatchController, bool> checkComplaintFixed = watch =>
                {
                    for (int s = 0; s < sources.Count; s++)
                    {
                        if (!sources[s].IsFixed(watch)) return false;
                    }
                    return true;
                };

                outComplaints.Add(new WatchCustomerComplaint(
                    kvp.Key,
                    kvp.Value.priority,
                    kvp.Value.text,
                    sources,
                    checkComplaintFixed
                ));
            }

            outComplaints.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }

        private static WatchFaultKind MapPartDamage(PartDamageKind kind) => kind switch
        {
            PartDamageKind.MissingTeeth => WatchFaultKind.MissingTeeth,
            PartDamageKind.SnappedSpring => WatchFaultKind.SnappedSpring,
            PartDamageKind.BentPivot => WatchFaultKind.BentPivot,
            PartDamageKind.DryBearing => WatchFaultKind.DryBearing,
            _ => WatchFaultKind.LooseMechanism
        };

        private static string FormatFaultLabel(WatchFaultKind kind) => kind switch
        {
            WatchFaultKind.MissingTeeth => "Missing Teeth",
            WatchFaultKind.SnappedSpring => "Snapped Spring",
            WatchFaultKind.BentPivot => "Bent Pivot",
            WatchFaultKind.DryBearing => "Dry Bearing",
            WatchFaultKind.LooseMechanism => "Loose Mechanism",
            WatchFaultKind.JammedByDebris => "Jammed by Debris",
            WatchFaultKind.LooseDebris => "Loose Debris",
            _ => kind.ToString()
        };
    }
}