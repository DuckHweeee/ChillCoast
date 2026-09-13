using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Pure, deterministic quest board generation. Given the same (day, seed, reach) it always
    /// produces the same three quests, so a reload shows the board the player left.
    /// No scene access — usable from edit-mode tests.
    /// </summary>
    public static class QuestGenerator
    {
        public const int QuestsPerDay = 3;
        public const int MinReward = 30;
        /// <summary>Dive quests appear once the boat reaches the first far island; never more than this many a day.</summary>
        public const int MaxDiveQuests = 2;
        public const Zone FirstDiveZone = Zone.Shallows;

        /// <summary>
        /// Builds the board for a day.
        /// <paramref name="maxZone"/> is the deepest zone the player's boat reaches; only species
        /// that appear somewhere in Shore..maxZone are ever asked for.
        /// <paramref name="discoveredCount"/> nudges difficulty up as the journal fills.
        /// </summary>
        public static List<QuestDefinition> Generate(int day, int seed, FishDatabase db, Zone maxZone, int discoveredCount)
        {
            var rng = new System.Random(Mix(seed, day));
            var result = new List<QuestDefinition>(QuestsPerDay);

            var reachable = new List<FishSpecies>();
            var diveable = new List<FishSpecies>();
            if (db != null)
                foreach (var s in db.species)
                {
                    if (s == null || s.isJunk || s.minZone > maxZone) continue;
                    if (s.diveOnly) diveable.Add(s); else reachable.Add(s);
                }
            bool canDive = maxZone >= FirstDiveZone;

            // Harder boards as the run goes on: more fish per quest, larger sizes.
            float scale = 1f + Mathf.Min(day - 1, 9) * 0.08f + (int)maxZone * 0.15f + Mathf.Min(discoveredCount, 20) * 0.01f;

            // Shuffle the type list and take distinct types so the three quests never repeat a shape.
            var types = new List<QuestType>((QuestType[])Enum.GetValues(typeof(QuestType)));
            if (reachable.Count == 0)
            {
                types.Remove(QuestType.CatchSpecies);
                types.Remove(QuestType.CatchRarity);
                types.Remove(QuestType.CatchBigger);
            }
            if (!canDive)
            {
                types.Remove(QuestType.DiveCatch);
                types.Remove(QuestType.DiveTreasure);
                types.Remove(QuestType.DiveSpecies);
            }
            if (diveable.Count == 0)
            {
                types.Remove(QuestType.DiveCatch);
                types.Remove(QuestType.DiveSpecies);
            }
            Shuffle(types, rng);

            int slot = 0, dives = 0;
            foreach (var type in types)
            {
                if (result.Count >= QuestsPerDay) break;
                bool isDive = type == QuestType.DiveCatch || type == QuestType.DiveTreasure || type == QuestType.DiveSpecies;
                if (isDive && dives >= MaxDiveQuests) continue;
                var q = isDive
                    ? BuildDive(type, rng, diveable, maxZone, scale)
                    : Build(type, day, slot, rng, reachable, maxZone, scale);
                if (q == null) continue;
                if (isDive) dives++;
                q.id = $"d{day}_{slot}_{type}";
                q.rewardCoins = Mathf.Max(MinReward, q.rewardCoins);
                q.target = Mathf.Max(1, q.target);
                result.Add(q);
                slot++;
            }

            // Pathological databases (nothing reachable) still get a full board of generic quests.
            while (result.Count < QuestsPerDay)
            {
                var q = Build(QuestType.CatchAnyN, day, slot, rng, reachable, maxZone, scale);
                q.id = $"d{day}_{slot}_any";
                q.rewardCoins = Mathf.Max(MinReward, q.rewardCoins);
                result.Add(q);
                slot++;
            }
            return result;
        }

        static QuestDefinition Build(QuestType type, int day, int slot, System.Random rng,
                                     List<FishSpecies> reachable, Zone maxZone, float scale)
        {
            var q = new QuestDefinition { type = type };
            float mult = Lerp(1.5f, 2.5f, (float)rng.NextDouble());   // reward ≈ 1.5–2.5× the fish involved

            switch (type)
            {
                case QuestType.CatchSpecies:
                {
                    var s = Pick(reachable, rng, preferCommon: true);
                    if (s == null) return null;
                    int n = s.rarity switch
                    {
                        Rarity.Common => 2 + rng.Next(0, 2),
                        Rarity.Uncommon => 1 + rng.Next(0, 2),
                        _ => 1,
                    };
                    n = Mathf.RoundToInt(n * scale);
                    q.speciesId = s.id;
                    q.target = Mathf.Max(1, n);
                    q.rewardCoins = Mathf.RoundToInt(MidValue(s) * q.target * mult);
                    q.title = $"Câu {q.target} con {s.displayName}";
                    q.description = $"Cô Tư muốn có {q.target} con {s.displayName} cho bữa tối.{TimeHint(s)}";
                    return q;
                }

                case QuestType.CatchRarity:
                {
                    var choices = new List<Rarity>();
                    foreach (var s in reachable) if (!choices.Contains(s.rarity)) choices.Add(s.rarity);
                    if (choices.Count == 0) return null;
                    // Legendaries are a treat, not a chore: never ask for them explicitly.
                    choices.Remove(Rarity.Legendary);
                    if (choices.Count == 0) return null;
                    var r = choices[rng.Next(choices.Count)];
                    int n = r switch { Rarity.Common => 4, Rarity.Uncommon => 2, _ => 1 };
                    q.rarity = r;
                    q.target = Mathf.Max(1, Mathf.RoundToInt(n * scale));
                    q.rewardCoins = Mathf.RoundToInt(AverageValue(reachable, s => s.rarity == r) * q.target * mult);
                    q.title = $"Câu {q.target} con cá {RarityName(r).ToLowerInvariant()}";
                    q.description = $"Bất kỳ loài nào thuộc hạng {RarityName(r).ToLowerInvariant()} đều tính.";
                    return q;
                }

                case QuestType.CatchAnyN:
                {
                    int n = Mathf.RoundToInt((5 + rng.Next(0, 3)) * scale);
                    q.target = n;
                    q.rewardCoins = Mathf.RoundToInt(Mathf.Max(6f, AverageValue(reachable, s => s.rarity == Rarity.Common)) * n * 1.5f);
                    q.title = $"Câu {n} con cá";
                    q.description = "Cá gì cũng được, miễn không phải rác.";
                    return q;
                }

                case QuestType.EarnCoins:
                {
                    float avg = Mathf.Max(8f, AverageValue(reachable, s => true));
                    int n = Mathf.RoundToInt(avg * (6 + rng.Next(0, 4)) * scale / 10f) * 10;
                    n = Mathf.Max(60, n);
                    q.target = n;
                    q.rewardCoins = Mathf.RoundToInt(n * 0.45f);
                    q.title = $"Bán cá được {n} xu";
                    q.description = "Mang cá ra quán ông Bảy Râu bán, cộng dồn trong ngày.";
                    return q;
                }

                case QuestType.CatchInZone:
                {
                    var z = (Zone)rng.Next(0, (int)maxZone + 1);
                    int n = Mathf.Max(1, Mathf.RoundToInt(3 * scale));
                    q.zone = z;
                    q.target = n;
                    float avg = AverageValue(reachable, s => s.minZone <= z && s.maxZone >= z);
                    q.rewardCoins = Mathf.RoundToInt(Mathf.Max(8f, avg) * n * mult);
                    q.title = $"Câu {n} con ở {ZoneManager.NameOf(z).ToLowerInvariant()}";
                    q.description = $"Thả câu ở {ZoneManager.NameOf(z).ToLowerInvariant()} là được tính.";
                    return q;
                }

                case QuestType.CatchAtPhase:
                {
                    var p = (DayPhase)rng.Next(0, 4);
                    int n = Mathf.Max(1, Mathf.RoundToInt((2 + rng.Next(0, 2)) * scale));
                    q.phase = p;
                    q.target = n;
                    q.rewardCoins = Mathf.RoundToInt(Mathf.Max(8f, AverageValue(reachable, s => true)) * n * mult);
                    q.title = $"Câu {n} con lúc {PhaseName(p).ToLowerInvariant()}";
                    q.description = $"Chỉ những con câu được lúc {PhaseName(p).ToLowerInvariant()} mới tính.";
                    return q;
                }

                case QuestType.CatchBigger:
                {
                    var s = Pick(reachable, rng, preferCommon: true);
                    if (s == null) return null;
                    float t = Lerp(0.55f, 0.8f, (float)rng.NextDouble());
                    int cm = Mathf.Max(5, Mathf.RoundToInt(Mathf.Lerp(s.sizeRange.x, s.sizeRange.y, t)));
                    q.sizeCm = cm;
                    q.target = 1;
                    q.rewardCoins = Mathf.RoundToInt(s.ValueForSize(cm) * mult);
                    q.title = $"Câu một con dài từ {cm} cm";
                    q.description = $"Loài nào cũng được — cô Tư chỉ cần một con thật to (ví dụ {s.displayName}).";
                    return q;
                }
            }
            return null;
        }

        /// <summary>
        /// Dive quests. Only the far islands have dive spots, so the "typical dive catch" the rewards
        /// lean on is the dive roster of the deepest island the boat reaches.
        /// </summary>
        static QuestDefinition BuildDive(QuestType type, System.Random rng, List<FishSpecies> diveable, Zone maxZone, float scale)
        {
            var q = new QuestDefinition { type = type };
            float mult = Lerp(1.5f, 2.5f, (float)rng.NextDouble());
            string place = ZoneManager.NameOf(maxZone).ToLowerInvariant();

            switch (type)
            {
                case QuestType.DiveCatch:
                {
                    int n = Mathf.Max(2, Mathf.RoundToInt((3 + rng.Next(0, 3)) * scale));
                    q.zone = maxZone;
                    q.target = n;
                    q.rewardCoins = Mathf.RoundToInt(Mathf.Max(10f, AverageValue(diveable, s => true)) * n * mult);
                    q.title = $"Lặn bắt {n} con cá";
                    q.description = $"Đâm lao dưới nước là được tính, loài nào cũng được. Phao lặn ở {place}.";
                    return q;
                }

                case QuestType.DiveTreasure:
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt((1 + rng.Next(0, 2)) * scale));
                    q.zone = maxZone;
                    q.target = n;
                    // A chest is worth roughly a couple of common dive fish; pay a little over the odds.
                    q.rewardCoins = Mathf.RoundToInt(Mathf.Max(12f, AverageValue(diveable, s => true)) * 2f * n * mult);
                    q.title = n == 1 ? "Mở một rương dưới đáy biển" : $"Mở {n} rương dưới đáy biển";
                    q.description = "Cô Tư nghe đồn dưới đáy có rương gỗ. Lặn xuống và mở chúng ra.";
                    return q;
                }

                case QuestType.DiveSpecies:
                {
                    var s = Pick(diveable, rng, preferCommon: true);
                    if (s == null) return null;
                    int n = s.rarity switch
                    {
                        Rarity.Common => 2 + rng.Next(0, 2),
                        Rarity.Uncommon => 1 + rng.Next(0, 2),
                        _ => 1,
                    };
                    n = Mathf.Max(1, Mathf.RoundToInt(n * scale));
                    q.speciesId = s.id;
                    q.zone = s.minZone;
                    q.target = n;
                    q.rewardCoins = Mathf.RoundToInt(MidValue(s) * n * mult);
                    q.title = $"Lặn bắt {n} con {s.displayName}";
                    q.description = $"Chỉ gặp khi lặn ở {ZoneManager.NameOf(s.minZone).ToLowerInvariant()}.{TimeHint(s)}";
                    return q;
                }
            }
            return null;
        }

        // ----------------------------------------------------------------- helpers

        static FishSpecies Pick(List<FishSpecies> pool, System.Random rng, bool preferCommon)
        {
            if (pool.Count == 0) return null;
            // Weighted so common fish dominate the board but rarer ones still appear.
            float total = 0f;
            foreach (var s in pool) total += PickWeight(s, preferCommon);
            float roll = (float)rng.NextDouble() * total;
            foreach (var s in pool)
            {
                roll -= PickWeight(s, preferCommon);
                if (roll <= 0f) return s;
            }
            return pool[pool.Count - 1];
        }

        static float PickWeight(FishSpecies s, bool preferCommon) => s.rarity switch
        {
            Rarity.Common => preferCommon ? 10f : 4f,
            Rarity.Uncommon => 5f,
            Rarity.Rare => 2f,
            _ => 0.5f,
        };

        static float MidValue(FishSpecies s) => s.ValueForSize((s.sizeRange.x + s.sizeRange.y) * 0.5f);

        static float AverageValue(List<FishSpecies> pool, Func<FishSpecies, bool> filter)
        {
            // Weighted by how often each rarity actually bites, so a rare fish in reach does not
            // inflate the "typical catch" value the rewards are based on.
            float sum = 0f, weight = 0f;
            foreach (var s in pool)
            {
                if (!filter(s)) continue;
                float w = s.rarity switch { Rarity.Common => 10f, Rarity.Uncommon => 4f, Rarity.Rare => 1f, _ => 0.2f };
                sum += MidValue(s) * w;
                weight += w;
            }
            return weight <= 0f ? 0f : sum / weight;
        }

        static string TimeHint(FishSpecies s)
        {
            if (!s.dawn && !s.day && !s.dusk && !s.night) return "";
            var parts = new List<string>();
            if (s.dawn) parts.Add("bình minh");
            if (s.day) parts.Add("ban ngày");
            if (s.dusk) parts.Add("hoàng hôn");
            if (s.night) parts.Add("ban đêm");
            return (s.diveOnly ? " Chỉ xuất hiện lúc " : " Chỉ cắn câu lúc ") + string.Join("/", parts) + ".";
        }

        public static string RarityName(Rarity r) => r switch
        {
            Rarity.Common => "Thường",
            Rarity.Uncommon => "Hiếm vừa",
            Rarity.Rare => "Hiếm",
            _ => "Huyền thoại",
        };

        public static string PhaseName(DayPhase p) => p switch
        {
            DayPhase.Dawn => "Bình minh",
            DayPhase.Day => "Ban ngày",
            DayPhase.Dusk => "Hoàng hôn",
            _ => "Ban đêm",
        };

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>
        /// Scrambles (seed, day) into a well-spread int. System.Random's first draws are strongly
        /// correlated for neighbouring seeds, so consecutive days would otherwise look alike.
        /// </summary>
        public static int Mix(int seed, int day)
        {
            uint h = unchecked((uint)seed * 0x9E3779B1u) ^ unchecked((uint)day * 0x85EBCA77u);
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return unchecked((int)h);
        }
    }
}
