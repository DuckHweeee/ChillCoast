using UnityEngine;

namespace ChillCoast
{
    [CreateAssetMenu(menuName = "Chill Coast/Fish Species", fileName = "Fish_")]
    public class FishSpecies : ScriptableObject
    {
        public string id;
        public string displayName;
        public Sprite icon;
        public Rarity rarity = Rarity.Common;

        [Tooltip("Coins per catch before the size bonus.")]
        public int baseValue = 10;

        [Tooltip("Length in centimetres: rolled per catch and scales the sale price.")]
        public Vector2 sizeRange = new Vector2(10f, 30f);

        [Range(0f, 1f), Tooltip("Drives how fast and how erratically the fish moves in the reeling minigame.")]
        public float difficulty = 0.3f;

        [Tooltip("Shallowest zone this fish appears in; it also shows up in every deeper zone.")]
        public Zone minZone = Zone.Shore;

        public Zone maxZone = Zone.DeepSea;

        [Tooltip("Leave all off to mean 'any time of day'.")]
        public bool dawn, day, dusk, night;

        [Tooltip("Junk still gets reeled in but is worth almost nothing and never counts as a discovery.")]
        public bool isJunk;

        [Header("Diving")]
        [Tooltip("Only met while diving (never bites a rod). Zone gating still applies: the dive spot's island zone.")]
        public bool diveOnly;
        [Tooltip("Side-view swim animation from the SpearFishing pack, facing right. Empty for rod-only fish.")]
        public Sprite[] swimFrames;
        [Tooltip("The pack's Fish1 sheets are drawn facing left; the minigame mirrors these with flipX.")]
        public bool swimFacesLeft;
        [Tooltip("Swim speed in tiles per second in the dive minigame.")]
        public float swimSpeed = 1.5f;
        [Tooltip("Harpoon hits needed to land it in the dive minigame.")]
        public int diveHits = 1;

        public bool AppearsIn(Zone zone, DayPhase phase)
        {
            if (zone < minZone || zone > maxZone) return false;
            if (!dawn && !day && !dusk && !night) return true;
            return phase switch
            {
                DayPhase.Dawn => dawn,
                DayPhase.Day => day,
                DayPhase.Dusk => dusk,
                _ => night,
            };
        }

        public const float JunkWeight = 30f;

        /// <summary>Rarer fish are drawn less often; luck from bait flattens the curve. Junk is
        /// its own light bucket so it stays a nuisance (~15% of shore bites) rather than a flood.</summary>
        public float Weight(float luck)
        {
            if (isJunk) return JunkWeight;
            float baseWeight = rarity switch
            {
                Rarity.Common => 100f,
                Rarity.Uncommon => 40f,
                Rarity.Rare => 12f,
                _ => 5f,
            };
            if (rarity == Rarity.Common) return baseWeight;
            return baseWeight * (1f + luck);
        }

        public int ValueForSize(float sizeCm)
        {
            float t = Mathf.InverseLerp(sizeRange.x, sizeRange.y, sizeCm);
            return Mathf.Max(1, Mathf.RoundToInt(baseValue * Mathf.Lerp(0.7f, 1.8f, t)));
        }
    }
}
