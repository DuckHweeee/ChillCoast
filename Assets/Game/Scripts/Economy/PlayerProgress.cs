using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    [Serializable]
    public struct CaughtFish
    {
        public string speciesId;
        public float sizeCm;
        public int value;
    }

    /// <summary>Everything about the player that survives a save: money, catches, gear and discoveries.</summary>
    public class PlayerProgress
    {
        public const int BaseCapacity = 12;

        public int Coins { get; private set; }
        public int RodLevel { get; private set; }
        public int BoatLevel { get; private set; }
        public int BaitLevel { get; private set; }

        public readonly List<CaughtFish> Hold = new List<CaughtFish>();
        public readonly HashSet<string> Discovered = new HashSet<string>();
        public int BiggestCatchCount => Discovered.Count;

        public int Capacity => BaseCapacity + RodLevel * 4;
        public bool HoldFull => Hold.Count >= Capacity;

        public event Action Changed;

        public void Reset()
        {
            Coins = 0;
            RodLevel = BoatLevel = BaitLevel = 0;
            Hold.Clear();
            Discovered.Clear();
            Raise();
        }

        public bool TryAddFish(FishSpecies species, float sizeCm)
        {
            if (species == null || HoldFull) return false;
            Hold.Add(new CaughtFish
            {
                speciesId = species.id,
                sizeCm = sizeCm,
                value = species.ValueForSize(sizeCm),
            });
            if (!species.isJunk) Discovered.Add(species.id);
            Raise();
            return true;
        }

        public int SellAll()
        {
            int total = 0;
            foreach (var f in Hold) total += f.value;
            Hold.Clear();
            Coins += total;
            Raise();
            return total;
        }

        /// <summary>
        /// Sells just the fish at these hold indices and returns what they fetched. Indices are
        /// sorted and removed from the back so the earlier ones stay valid while we go.
        /// </summary>
        public int SellAt(List<int> indices)
        {
            if (indices == null || indices.Count == 0) return 0;

            var ordered = new List<int>(indices);
            ordered.Sort();
            int total = 0;
            for (int i = ordered.Count - 1; i >= 0; i--)
            {
                int index = ordered[i];
                if (index < 0 || index >= Hold.Count) continue;
                if (i < ordered.Count - 1 && ordered[i] == ordered[i + 1]) continue;   // ignore duplicates
                total += Hold[index].value;
                Hold.RemoveAt(index);
            }

            Coins += total;
            Raise();
            return total;
        }

        public bool TrySpend(int amount)
        {
            if (amount > Coins) return false;
            Coins -= amount;
            Raise();
            return true;
        }

        public void SetLevels(int rod, int boat, int bait)
        {
            RodLevel = Mathf.Max(0, rod);
            BoatLevel = Mathf.Max(0, boat);
            BaitLevel = Mathf.Max(0, bait);
            Raise();
        }

        public void GrantCoins(int amount)
        {
            Coins += amount;
            Raise();
        }

        public void Raise() => Changed?.Invoke();
    }
}
