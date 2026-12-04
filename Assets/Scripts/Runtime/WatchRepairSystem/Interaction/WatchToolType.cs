namespace Horology
{
    public enum WatchToolType
    {
        Hand = 0,
        Screwdriver = 1,
        Tweezers = 2,
        MagnifyingGlass = 3,
        Oiler = 4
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