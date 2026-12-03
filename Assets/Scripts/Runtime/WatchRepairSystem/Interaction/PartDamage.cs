namespace Horology
{
    public enum PartDamageKind
    {
        None = 0,
        MissingTeeth = 1,
        BentPivot = 2,
        DryBearing = 3,
        SnappedSpring = 4,
        BrokenMechanism = 5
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
                PartDamageKind.BrokenMechanism => "Broken Mechanism",
                _ => "Good"
            };
        }

        public static string GetSummaryHint(PartDamageKind kind)
        {
            return kind switch
            {
                PartDamageKind.MissingTeeth => "Gear teeth sheared off — slips when gap reaches mesh",
                PartDamageKind.BentPivot => "Arbor bent off-axis — binds once per revolution",
                PartDamageKind.DryBearing => "Pivot starved of oil — high friction (apply Oiler [6] to fix)",
                PartDamageKind.SnappedSpring => "Spring fractured — cannot store or return torque",
                PartDamageKind.BrokenMechanism => "Structural fracture — mechanism will not actuate",
                _ => string.Empty
            };
        }
    }
}