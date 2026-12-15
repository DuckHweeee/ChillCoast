using System;

namespace ChillCoast
{
    /// <summary>What a quest asks the player to do. One quest has exactly one type.</summary>
    public enum QuestType
    {
        CatchSpecies,   // land N of a named species
        CatchRarity,    // land N fish of a rarity
        CatchAnyN,      // land N fish of any kind (junk excluded)
        EarnCoins,      // sell fish worth N xu in total
        CatchInZone,    // land N fish while in a zone
        CatchAtPhase,   // land N fish during a phase of the day
        CatchBigger,    // land one fish at least sizeCm long
        DiveCatch,      // spear N dive-only fish (any species)
        DiveTreasure,   // open N chests while diving
        DiveSpecies,    // spear N of a named dive-only species
    }

    /// <summary>
    /// One entry on cô Tư's board. Plain data so the whole board round-trips through JsonUtility
    /// inside the save file; the manager owns progress and completion.
    /// </summary>
    [Serializable]
    public class QuestDefinition
    {
        public bool IsDive => type == QuestType.DiveCatch || type == QuestType.DiveTreasure || type == QuestType.DiveSpecies;

        public string id;
        public string title;
        public string description;
        public QuestType type;

        // Type-specific parameters (only the ones the type needs are meaningful).
        public string speciesId;
        public Rarity rarity;
        public Zone zone;
        public DayPhase phase;
        public float sizeCm;

        public int target = 1;
        public int progress;
        public int rewardCoins;
        public bool completed;
        public bool claimed;

        public float Ratio => target <= 0 ? 0f : UnityEngine.Mathf.Clamp01(progress / (float)target);
    }
}
