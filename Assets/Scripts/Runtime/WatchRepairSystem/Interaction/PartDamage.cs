namespace Horology
{
    public enum PartDamageKind
    {
        None = 0,
        MissingTeeth = 1,
        BentPivot = 2,
        Corroded = 3,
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
                PartDamageKind.Corroded => "Corroded",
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
                PartDamageKind.Corroded => "Heavy oxidation — permanent drag (oil will not fix)",
                PartDamageKind.SnappedSpring => "Spring fractured — cannot store or return torque",
                PartDamageKind.BrokenMechanism => "Structural fracture — mechanism will not actuate",
                _ => string.Empty
            };
        }
    }
}