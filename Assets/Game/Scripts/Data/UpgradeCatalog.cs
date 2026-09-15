using System;
using UnityEngine;

namespace ChillCoast
{
    [Serializable]
    public class RodTier
    {
        public string displayName = "Rod";
        public int price;
        [Tooltip("Shown in the shop. Set by DataSetup from Assets/Game/Art/Gear/gear_icons.png.")]
        public Sprite icon;
        [Tooltip("How many tiles beyond the player the bobber lands.")]
        public int castRange = 3;
        [Range(0.05f, 0.5f), Tooltip("Height of the catch bar in the reeling minigame.")]
        public float catchBarSize = 0.22f;
    }

    [Serializable]
    public class BoatTier
    {
        public string displayName = "Raft";
        public int price;
        [Tooltip("Shown in the shop. Set by DataSetup from Assets/Game/Art/Gear/gear_icons.png.")]
        public Sprite icon;
        [Tooltip("Deepest zone this hull may enter.")]
        public Zone maxZone = Zone.Shore;
        public float speed = 3.5f;
    }

    [Serializable]
    public class BaitTier
    {
        public string displayName = "No bait";
        public int price;
        [Tooltip("Shown in the shop. Set by DataSetup from Assets/Game/Art/Gear/gear_icons.png.")]
        public Sprite icon;
        [Tooltip("Seconds shaved off the wait before a bite.")]
        public float waitBonus;
        [Range(0f, 3f), Tooltip("Pushes the roll towards rarer fish.")]
        public float luck;
    }

    [CreateAssetMenu(menuName = "Chill Coast/Upgrade Catalog", fileName = "UpgradeCatalog")]
    public class UpgradeCatalog : ScriptableObject
    {
        public RodTier[] rods;
        public BoatTier[] boats;
        public BaitTier[] baits;

        public RodTier Rod(int level) => rods[Mathf.Clamp(level, 0, rods.Length - 1)];
        public BoatTier Boat(int level) => boats[Mathf.Clamp(level, 0, boats.Length - 1)];
        public BaitTier Bait(int level) => baits[Mathf.Clamp(level, 0, baits.Length - 1)];

        public int MaxRod => rods.Length - 1;
        public int MaxBoat => boats.Length - 1;
        public int MaxBait => baits.Length - 1;
    }
}
