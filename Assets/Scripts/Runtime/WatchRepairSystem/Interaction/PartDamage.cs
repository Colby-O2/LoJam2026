namespace Horology
{
    public enum PartDamageKind
    {
        None = 0,
        MissingTeeth = 1,
        BentPivot = 2,
        DryBearing = 3,
        SnappedSpring = 4,
        LooseMechanism = 5
    }

    public static class PartDamageUtil
    {
        public static string GetDisplayLabel(PartDamageKind kind)
        {
            return kind switch
            {
                PartDamageKind.MissingTeeth => "Missing Teeth",
                PartDamageKind.BentPivot => "Bent Pivot",
                PartDamageKind.DryBearing => "Dry Bearing",
                PartDamageKind.SnappedSpring => "Snapped Spring",
                PartDamageKind.LooseMechanism => "Loose Mechanism",
                _ => "Good"
            };
        }

        public static string GetSummaryHint(PartDamageKind kind)
        {
            return kind switch
            {
                PartDamageKind.MissingTeeth => "Gear teeth sheared off — drag Spare Teeth with Tweezers [3] to repair",
                PartDamageKind.BentPivot => "Arbor bent off-axis — Right-click with Tweezers [3] to straighten",
                PartDamageKind.DryBearing => "Pivot starved of oil — high friction (apply Oiler [6] to fix)",
                PartDamageKind.SnappedSpring => "Spring fractured — drag Spare Springs with Tweezers [3] to repair",
                PartDamageKind.LooseMechanism => "Retaining screw backed out — Right-click with Screwdriver [2] to tighten",
                _ => string.Empty
            };
        }
    }
}