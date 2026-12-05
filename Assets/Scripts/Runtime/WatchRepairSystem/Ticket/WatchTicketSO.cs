using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Horology
{
    [Serializable]
    public struct TicketInfo
    {
        public int TicketNumber;
        public string Title;
    }

    [Serializable]
    public struct TicketDamageEntry
    {
        public string SlotOrPartName;
        public WatchFaultKind FaultKind;
        public float MissingToothAngle;
        public float MissingToothHalfArc;

        public TicketDamageEntry(
            string slotOrPartName,
            WatchFaultKind faultKind,
            float missingToothAngle = 0.0f,
            float missingToothHalfArc = 0.58f)
        {
            SlotOrPartName = slotOrPartName;
            FaultKind = faultKind;
            MissingToothAngle = missingToothAngle;
            MissingToothHalfArc = missingToothHalfArc;
        }
    }

    [Serializable]
    public class WatchTicketGenerator
    {
        [Header("Seed")]
        [SerializeField] private bool _useRandomSeed = true;
        [SerializeField] private uint _seed = 1337;
        [SerializeField] private bool _randomizeWatchType = true;
        [SerializeField] private WatchType _fixedWatchType = WatchType.Wristwatch;

        [Header("Watch Complexity")]
        [SerializeField, Range(1, 5)] private int _minIntermediateWheels = 2;
        [SerializeField, Range(1, 5)] private int _maxIntermediateWheels = 4;
        [SerializeField, Range(1, 6)] private int _minPanelCount = 2;
        [SerializeField, Range(1, 6)] private int _maxPanelCount = 5;
        [SerializeField, Range(2, 8)] private int _minPillarCount = 4;
        [SerializeField, Range(2, 8)] private int _maxPillarCount = 6;
        [SerializeField] private bool _startWithPanelsInstalled = true;

        [Header("Fault Generation")]
        [SerializeField, Range(0, 6)] private int _minFaultCount = 1;
        [SerializeField, Range(0, 6)] private int _maxFaultCount = 3;
        [SerializeField] private bool _allowDebrisFaults = true;
        [SerializeField, Range(0, 3)] private int _maxDebrisFaults = 1;

        public bool UseRandomSeed { get => _useRandomSeed; set => _useRandomSeed = value; }
        public uint Seed { get => _seed; set => _seed = value; }
        public bool RandomizeWatchType { get => _randomizeWatchType; set => _randomizeWatchType = value; }
        public WatchType FixedWatchType { get => _fixedWatchType; set => _fixedWatchType = value; }
        public int MinFaultCount { get => _minFaultCount; set => _minFaultCount = Mathf.Max(0, value); }
        public int MaxFaultCount { get => _maxFaultCount; set => _maxFaultCount = Mathf.Max(_minFaultCount, value); }
        public bool AllowDebrisFaults { get => _allowDebrisFaults; set => _allowDebrisFaults = value; }
        public int MaxDebrisFaults { get => _maxDebrisFaults; set => _maxDebrisFaults = Mathf.Max(0, value); }

        public void Populate(WatchTicketSO ticket, int ticketNumberOverride = -1)
        {
            if (ticket == null) return;

            uint activeSeed = _useRandomSeed
                ? (uint)UnityEngine.Random.Range(1, int.MaxValue)
                : (_seed != 0 ? _seed : 1337u);
            _seed = activeSeed;

            WatchRng rng = new WatchRng(activeSeed);

            WatchType watchType = _randomizeWatchType
                ? (WatchType)(rng.NextUInt() % 4u)
                : _fixedWatchType;

            WatchConfigSO cfg = ticket.EnsureWatchConfig();
            cfg.ApplyPreset(watchType, activeSeed);

            int minW = Mathf.Min(_minIntermediateWheels, _maxIntermediateWheels);
            int maxW = Mathf.Max(_minIntermediateWheels, _maxIntermediateWheels);
            int minP = Mathf.Min(_minPanelCount, _maxPanelCount);
            int maxP = Mathf.Max(_minPanelCount, _maxPanelCount);
            int minPil = Mathf.Min(_minPillarCount, _maxPillarCount);
            int maxPil = Mathf.Max(_minPillarCount, _maxPillarCount);

            cfg.IntermediateWheels = NextRangeInt(rng, minW, maxW);
            cfg.PanelCount = NextRangeInt(rng, minP, maxP);
            cfg.PillarCount = NextRangeInt(rng, minPil, maxPil);
            cfg.StartWithPanelsInstalled = _startWithPanelsInstalled;
            cfg.BrokenPartCount = 0;

            int ticketNum = ticketNumberOverride > 0
                ? ticketNumberOverride
                : (ticket.Ticket.TicketNumber > 0 ? ticket.Ticket.TicketNumber : NextRangeInt(rng, 100, 999));

            ticket.Ticket = new TicketInfo
            {
                TicketNumber = ticketNum,
                Title = $"Ticket #{ticketNum}"
            };

            List<TicketDamageEntry> damages = ticket.Damages;
            damages.Clear();

            int minF = Mathf.Min(_minFaultCount, _maxFaultCount);
            int maxF = Mathf.Max(_minFaultCount, _maxFaultCount);
            int targetFaults = NextRangeInt(rng, minF, maxF);

            List<string> candidates = BuildCandidateSlots(watchType, cfg.IntermediateWheels, cfg.AllowCrownRemoval);
            int debrisAdded = 0;

            for (int i = 0; i < targetFaults && candidates.Count > 0; i++)
            {
                bool spawnLooseDebris = _allowDebrisFaults
                    && debrisAdded < _maxDebrisFaults
                    && (rng.NextUInt() % 8u) == 0u;

                if (spawnLooseDebris)
                {
                    damages.Add(new TicketDamageEntry("CaseInterior", WatchFaultKind.LooseDebris));
                    debrisAdded++;
                    continue;
                }

                int pickIdx = (int)(rng.NextUInt() % (uint)candidates.Count);
                string slotName = candidates[pickIdx];
                candidates.RemoveAt(pickIdx);

                bool canJamWithDebris = _allowDebrisFaults && debrisAdded < _maxDebrisFaults && CanSlotBeJammed(slotName);
                WatchFaultKind fault = PickFaultForSlot(slotName, rng, canJamWithDebris);
                if (fault == WatchFaultKind.JammedByDebris) debrisAdded++;

                float gapAngle = rng.Range(0.0f, 2.0f * Mathf.PI);
                damages.Add(new TicketDamageEntry(slotName, fault, gapAngle, 0.58f));
            }
        }

        private static List<string> BuildCandidateSlots(WatchType watchType, int intermediateWheels, bool allowCrownRemoval)
        {
            List<string> slots = new List<string>
            {
                "MainspringBarrel",
                "CenterWheel",
                "EscapeWheel",
                "PalletFork",
                "BalanceWheel",
                "SecondWheel",
                "MinuteReduction",
                "MinuteWheel",
                "CrownWheel",
                "RatchetWheel"
            };

            for (int i = 0; i < intermediateWheels; i++)
            {
                slots.Add($"TrainWheel_{i}");
            }

            if (allowCrownRemoval)
            {
                slots.Add("Crown");
            }

            if (watchType == WatchType.AlarmClock)
            {
                slots.Add("AlarmWheel");
                slots.Add("AlarmReleaseLever");
                if (allowCrownRemoval) slots.Add("AlarmSetCrown");
            }
            else if (watchType == WatchType.Stopwatch)
            {
                slots.Add("ChronographBrakeLever");
                slots.Add("ColumnWheel");
                slots.Add("ResetHammer");
            }

            return slots;
        }

        private static bool CanSlotBeJammed(string slotName)
        {
            return slotName != "Crown"
                && slotName != "AlarmSetCrown"
                && slotName != "PalletFork"
                && !slotName.Contains("Lever")
                && !slotName.Contains("Hammer")
                && !slotName.Contains("ColumnWheel");
        }

        private static WatchFaultKind PickFaultForSlot(string slotName, WatchRng rng, bool allowDebrisJam)
        {
            if (allowDebrisJam && (rng.NextUInt() % 4u) == 0u)
            {
                return WatchFaultKind.JammedByDebris;
            }

            if (slotName == "MainspringBarrel" || slotName == "BalanceWheel")
            {
                uint r = rng.NextUInt() % 3u;
                return r == 0 ? WatchFaultKind.SnappedSpring
                    : (r == 1 ? WatchFaultKind.BentPivot : WatchFaultKind.DryBearing);
            }

            if (slotName == "PalletFork")
            {
                return (rng.NextUInt() % 2u) == 0 ? WatchFaultKind.BentPivot : WatchFaultKind.DryBearing;
            }

            if (slotName == "Crown" || slotName == "AlarmSetCrown"
                || slotName.Contains("Lever") || slotName.Contains("Hammer") || slotName == "ColumnWheel")
            {
                return WatchFaultKind.LooseMechanism;
            }

            uint g = rng.NextUInt() % 3u;
            return g == 0 ? WatchFaultKind.MissingTeeth
                : (g == 1 ? WatchFaultKind.BentPivot : WatchFaultKind.DryBearing);
        }

        private static int NextRangeInt(WatchRng rng, int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(rng.NextUInt() % (uint)(maxInclusive - minInclusive + 1));
        }

        private static string FormatWatchType(WatchType type) => type switch
        {
            WatchType.PocketWatch => "Pocket Watch",
            WatchType.AlarmClock => "Alarm Clock",
            WatchType.Stopwatch => "Stopwatch",
            _ => "Wristwatch"
        };
    }

    [CreateAssetMenu(fileName = "WatchTicket", menuName = "Watch Sim/Watch Ticket")]
    public class WatchTicketSO : ScriptableObject
    {
        [Header("Ticket")]
        [SerializeField] private TicketInfo _ticket = new TicketInfo { TicketNumber = 101 };

        [Header("Watch Configuration")]
        [SerializeField] private WatchConfigSO _watchConfig;

        [Header("Damage List")]
        [SerializeField] private List<TicketDamageEntry> _damages = new List<TicketDamageEntry>();

        [Header("Procedural Generator")]
        [SerializeField] private WatchTicketGenerator _procedural = new WatchTicketGenerator();

        public TicketInfo Ticket { get => _ticket; set => _ticket = value; }
        public WatchConfigSO WatchConfig { get => _watchConfig; set => _watchConfig = value; }
        public List<TicketDamageEntry> Damages => _damages;
        public WatchTicketGenerator Procedural => _procedural;

        public WatchConfigSO EnsureWatchConfig()
        {
            if (_watchConfig != null) return _watchConfig;

            _watchConfig = CreateInstance<WatchConfigSO>();
            _watchConfig.name = $"{name}_WatchConfig";

#if UNITY_EDITOR
            if (AssetDatabase.Contains(this))
            {
                AssetDatabase.AddObjectToAsset(_watchConfig, this);
                EditorUtility.SetDirty(_watchConfig);
                EditorUtility.SetDirty(this);
                AssetDatabase.SaveAssets();
            }
#endif
            return _watchConfig;
        }

        [ContextMenu("Populate Ticket")]
        public void PopulateProcedurally()
        {
            PopulateProcedurally(-1);
        }

        public void PopulateProcedurally(int ticketNumberOverride)
        {
            _procedural ??= new WatchTicketGenerator();
            _procedural.Populate(this, ticketNumberOverride);

#if UNITY_EDITOR
            if (AssetDatabase.Contains(this))
            {
                EditorUtility.SetDirty(this);
                if (_watchConfig != null) EditorUtility.SetDirty(_watchConfig);
                AssetDatabase.SaveAssets();
            }
#endif
        }

        public void ApplyDamagesToWatch(WatchController watch)
        {
            if (watch == null || _damages == null) return;

            for (int i = 0; i < _damages.Count; i++)
            {
                TicketDamageEntry entry = _damages[i];
                watch.SetManualError(
                    entry.SlotOrPartName,
                    entry.FaultKind,
                    entry.MissingToothAngle,
                    entry.MissingToothHalfArc
                );
            }
        }

        public static WatchTicketSO CreateProceduralRuntime(
            int ticketNumber = 101,
            WatchTicketGenerator generator = null)
        {
            WatchTicketSO ticket = CreateInstance<WatchTicketSO>();
            if (generator != null) ticket._procedural = generator;
            ticket.PopulateProcedurally(ticketNumber);
            return ticket;
        }
    }
}