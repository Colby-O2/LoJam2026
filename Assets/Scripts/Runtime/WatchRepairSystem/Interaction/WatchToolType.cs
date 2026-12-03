namespace Horology
{
    public enum WatchToolType
    {
        Hand = 0,
        Screwdriver = 1,
        Tweezers = 2,
        HandPuller = 3,
        MagnifyingGlass = 4,
        Oiler = 5
    }

    public enum SlotActionFailure
    {
        None,
        NotOccupied,
        AlreadyOccupied,
        IncompatibleSpec,
        BlockedByParts,
        BlockedByDebris,
        MissingSupports,
        WrongTool
    }
}