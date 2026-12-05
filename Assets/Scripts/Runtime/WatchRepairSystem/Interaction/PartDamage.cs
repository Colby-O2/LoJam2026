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
                PartDamageKind.MissingTeeth => "Gear teeth sheared off\nDrag Spare Teeth with Tweezers [3] to repair",
                PartDamageKind.BentPivot => "Arbor bent off-axis\n<b>Right-click</b> with Tweezers [3] to straighten",
                PartDamageKind.DryBearing => "Pivot has high friction\nApply Oiler [4] to fix",
                PartDamageKind.SnappedSpring => "Spring fractured\nDrag Spare Springs with Tweezers [3] to repair",
                PartDamageKind.LooseMechanism => "Retaining screw backed out\nRight-click with Screwdriver [2] to tighten",
                _ => string.Empty
            };
        }
    }
}