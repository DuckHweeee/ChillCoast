using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Edit-mode sanity checks for the quest generator (no scene needed):
    ///   unity command eval --code 'ChillCoast.QuestSelfTest.RunAll();'
    /// </summary>
    public static class QuestSelfTest
    {
        static int _passed, _failed;

        public static void RunAll()
        {
            _passed = _failed = 0;
            FishDatabase db = null;
#if UNITY_EDITOR
            db = UnityEditor.AssetDatabase.LoadAssetAtPath<FishDatabase>("Assets/Game/Data/FishDatabase.asset");
#endif
            Check("FishDatabase asset loads", db != null);
            if (db == null) { Report(); return; }

            Run(db);
            Report();
        }

        /// <summary>Same checks against a caller-supplied database (for other test harnesses).</summary>
        public static void Run(FishDatabase db)
        {
            var ids = new HashSet<string>();
            foreach (var s in db.species) if (s != null) ids.Add(s.id);

            for (int day = 1; day <= 10; day++)
            {
                var zone = (Zone)Mathf.Min(3, (day - 1) / 3);   // reach widens every three days
                var board = QuestGenerator.Generate(day, QuestManager.WorldSeed, db, zone, day * 2);
                var again = QuestGenerator.Generate(day, QuestManager.WorldSeed, db, zone, day * 2);

                Check($"day {day}: 3 quests", board.Count == QuestGenerator.QuestsPerDay);

                var seen = new HashSet<string>();
                bool unique = true;
                foreach (var q in board) if (!seen.Add(q.id)) unique = false;
                Check($"day {day}: unique ids", unique);

                foreach (var q in board)
                {
                    Check($"day {day} '{q.title}': target >= 1", q.target >= 1);
                    Check($"day {day} '{q.title}': reward >= {QuestGenerator.MinReward}", q.rewardCoins >= QuestGenerator.MinReward);
                    Check($"day {day} '{q.title}': has title/description",
                          !string.IsNullOrEmpty(q.title) && !string.IsNullOrEmpty(q.description));
                    if (q.type == QuestType.CatchSpecies)
                    {
                        Check($"day {day} '{q.title}': species '{q.speciesId}' exists", ids.Contains(q.speciesId));
                        var s = db.GetById(q.speciesId);
                        Check($"day {day} '{q.title}': species reachable from zone {zone}", s != null && !s.isJunk && s.minZone <= zone);
                    }
                    if (q.type == QuestType.CatchInZone)
                        Check($"day {day} '{q.title}': zone within reach", q.zone <= zone);
                    if (q.type == QuestType.CatchBigger)
                        Check($"day {day} '{q.title}': size > 0", q.sizeCm > 0f);
                    if (q.type == QuestType.CatchSpecies)
                        Check($"day {day} '{q.title}': rod quests never ask for a dive fish", db.GetById(q.speciesId) is { diveOnly: false });
                    if (q.IsDive)
                        Check($"day {day} '{q.title}': dive quests need a boat (reach {zone})", zone >= QuestGenerator.FirstDiveZone);
                    if (q.type == QuestType.DiveSpecies)
                    {
                        var s = db.GetById(q.speciesId);
                        Check($"day {day} '{q.title}': dive species '{q.speciesId}' is dive-only and reachable",
                              s != null && s.diveOnly && s.minZone <= zone);
                    }
                }
                int diveQuests = board.FindAll(q => q.IsDive).Count;
                Check($"day {day}: at most {QuestGenerator.MaxDiveQuests} dive quests ({diveQuests})", diveQuests <= QuestGenerator.MaxDiveQuests);

                bool same = board.Count == again.Count;
                for (int i = 0; same && i < board.Count; i++)
                {
                    var a = board[i]; var b = again[i];
                    same = a.id == b.id && a.type == b.type && a.target == b.target && a.rewardCoins == b.rewardCoins
                        && a.speciesId == b.speciesId && a.title == b.title;
                }
                Check($"day {day}: deterministic", same);
            }

            // Different days should not all look identical.
            var d1 = QuestGenerator.Generate(1, QuestManager.WorldSeed, db, Zone.Shore, 0);
            var d2 = QuestGenerator.Generate(2, QuestManager.WorldSeed, db, Zone.Shore, 0);
            bool differs = false;
            for (int i = 0; i < d1.Count && i < d2.Count; i++) if (d1[i].title != d2[i].title) differs = true;
            Check("day 1 and day 2 boards differ", differs);

            // With a boat, dive quests turn up somewhere in the first ten days; without one, never.
            bool anyDive = false;
            for (int day = 1; day <= 10 && !anyDive; day++)
                foreach (var q in QuestGenerator.Generate(day, QuestManager.WorldSeed, db, Zone.Reef, 5))
                    if (q.IsDive) anyDive = true;
            bool hasDiveFish = db.species.Exists(s => s != null && s.diveOnly);
            Check("a reef boat sees a dive quest within ten days", anyDive || !hasDiveFish);
            bool shoreDive = false;
            for (int day = 1; day <= 10; day++)
                foreach (var q in QuestGenerator.Generate(day, QuestManager.WorldSeed, db, Zone.Shore, 0))
                    if (q.IsDive) shoreDive = true;
            Check("the raft never gets a dive quest", !shoreDive);

            // No reachable species at all must still yield a full board.
            var empty = QuestGenerator.Generate(3, QuestManager.WorldSeed, null, Zone.Shore, 0);
            Check("null database still yields 3 quests", empty.Count == QuestGenerator.QuestsPerDay);
        }

        static void Check(string name, bool ok)
        {
            if (ok) { _passed++; return; }
            _failed++;
            Debug.LogError($"[QuestTest] FAIL {name}");
        }

        static void Report()
        {
            if (_failed == 0) Debug.Log($"[QuestTest] ALL PASS ({_passed} checks)");
            else Debug.LogError($"[QuestTest] {_failed} FAILED, {_passed} passed");
        }
    }
}
