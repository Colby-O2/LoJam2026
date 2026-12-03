using System;
using UnityEngine;

namespace Horology
{
    public enum WatchPartKind
    {
        Screw,
        HandCap,
        Hand,
        AlarmHand,
        Dial,
        SectorPlate,
        Gear,
        PalletFork,
        BalanceWheel,
        Crown,
        WindingGear,
        SettingGear,
        ChronographLever,
        AlarmGear,
        AlarmMechanism
    }

    public readonly struct PartSpec : IEquatable<PartSpec>
    {
        public WatchPartKind Kind { get; }
        public string VariantId { get; }
        public int PrimarySizeKey { get; }
        public int SecondarySizeKey { get; }
        public int AxialSteps { get; }
        public int TeethA { get; }
        public int TeethB { get; }

        public PartSpec(
            WatchPartKind kind,
            string variantId = "",
            int primarySizeKey = 0,
            int secondarySizeKey = 0,
            int axialSteps = 0,
            int teethA = 0,
            int teethB = 0)
        {
            Kind = kind;
            VariantId = variantId ?? string.Empty;
            PrimarySizeKey = primarySizeKey;
            SecondarySizeKey = secondarySizeKey;
            AxialSteps = axialSteps;
            TeethA = teethA;
            TeethB = teethB;
        }

        public static PartSpec Simple(WatchPartKind kind) => new PartSpec(kind);

        public static PartSpec Unique(WatchPartKind kind, string variantId) => new PartSpec(kind, variantId);

        public static PartSpec SingleGear(WatchPartKind kind, float radius, int teeth) =>
            new PartSpec(kind, string.Empty, Mathf.RoundToInt(radius * 1000.0f), 0, 0, teeth, 0);

        public static PartSpec CompoundGear(WatchPartKind kind, float rPrimary, int teethA, float rSecondary, int teethB, int axialSteps) =>
            new PartSpec(kind, string.Empty, Mathf.RoundToInt(rPrimary * 1000.0f), Mathf.RoundToInt(rSecondary * 1000.0f), axialSteps, teethA, teethB);

        public bool Matches(PartSpec other) => Equals(other);

        public bool Equals(PartSpec other) =>
            Kind == other.Kind
            && VariantId == other.VariantId
            && PrimarySizeKey == other.PrimarySizeKey
            && SecondarySizeKey == other.SecondarySizeKey
            && AxialSteps == other.AxialSteps
            && TeethA == other.TeethA
            && TeethB == other.TeethB;

        public override bool Equals(object obj) => obj is PartSpec other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, VariantId, PrimarySizeKey, SecondarySizeKey, AxialSteps, TeethA, TeethB);
    }
}