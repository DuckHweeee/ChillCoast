namespace ChillCoast
{
    /// <summary>Sprite sheet row order used by every character sheet in the art pack.</summary>
    public enum Facing { Down = 0, Left = 1, Up = 2, Right = 3 }

    public enum DayPhase { Dawn, Day, Dusk, Night }

    public enum Rarity { Common, Uncommon, Rare, Legendary }

    /// <summary>How far from shore a spot is. Each zone needs a boat of at least the same level.</summary>
    public enum Zone { Shore = 0, Shallows = 1, Reef = 2, DeepSea = 3 }
}
