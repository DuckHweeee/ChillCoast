using System;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// One errand in a villager's own story. Reuses <see cref="QuestType"/> so progress is counted
    /// the same way cô Tư's daily board counts it; what differs is that these are asked for in
    /// person, never expire, and only open up as the player's gear improves.
    /// </summary>
    [Serializable]
    public class VillagerStep
    {
        public QuestType type;

        // Type-specific parameters — only the ones the type needs are meaningful.
        public string speciesId;
        public Rarity rarity;
        public Zone zone;
        public DayPhase phase;
        public float sizeCm;

        public int target = 1;
        public int rewardCoins;

        [Tooltip("Hull the player needs before this step is offered at all.")]
        public int requiresBoatLevel;

        [TextArea] public string request;   // said when the errand is handed over
        [TextArea] public string remind;    // said while it is still in progress
        [TextArea] public string thanks;    // said on hand-in
    }

    /// <summary>A villager's three-step story, in order.</summary>
    [Serializable]
    public class VillagerChain
    {
        public string villagerId;
        public VillagerStep[] steps = new VillagerStep[0];

        [TextArea, Tooltip("Said forever after the chain is finished.")]
        public string epilogue;
    }
}
