using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChillCoast;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Exercises the game's rules without needing the player loop, so it can be run from a
    /// headless or unfocused Editor:  ProjectBootstrap.LogicTests.RunAll()
    /// </summary>
    public static class LogicTests
    {
        static int _passed, _failed;
        static readonly List<string> _failures = new List<string>();

        public static void RunAll()
        {
            _passed = _failed = 0;
            _failures.Clear();

            var db = AssetDatabase.LoadAssetAtPath<FishDatabase>("Assets/Game/Data/FishDatabase.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<UpgradeCatalog>("Assets/Game/Data/UpgradeCatalog.asset");

            Check("FishDatabase asset loads", db != null);
            Check("UpgradeCatalog asset loads", catalog != null);
            if (db == null || catalog == null) { Report(); return; }

            DataIntegrity(db);
            DiveSpecies(db);
            ZoneCoverage(db);
            RollRespectsZoneAndTime(db);
            BaitImprovesRarity(db);
            ValueScalesWithSize(db);
            UpgradesAreProgressive(catalog);
            EconomyRules(db);
            SaveRoundTrip();
            SaveBlobs();
            EventBus();
            PhaseBoundaries();
            ZoneBands();
            MinigameBehaviour(catalog);
            JournalFits(db);
            Achievements();

            var rates = MinigameMonteCarlo(db, catalog);
            EconomySimulation(db, catalog, rates);

            Report();
        }

        // ---------------------------------------------------------------- data

        static void DataIntegrity(FishDatabase db)
        {
            Check("roster is not empty", db.species.Count > 0);
            Check("no null species", db.species.All(s => s != null));
            Check("every species has an icon", db.species.All(s => s.icon != null),
                  () => string.Join(", ", db.species.Where(s => s.icon == null).Select(s => s.id)));
            Check("every species has an id and a name",
                  db.species.All(s => !string.IsNullOrEmpty(s.id) && !string.IsNullOrEmpty(s.displayName)));
            Check("ids are unique", db.species.Select(s => s.id).Distinct().Count() == db.species.Count);
            Check("size ranges are ordered", db.species.All(s => s.sizeRange.x < s.sizeRange.y),
                  () => string.Join(", ", db.species.Where(s => s.sizeRange.x >= s.sizeRange.y).Select(s => s.id)));
            Check("zone ranges are ordered", db.species.All(s => s.minZone <= s.maxZone));
            Check("difficulty is in range", db.species.All(s => s.difficulty >= 0f && s.difficulty <= 1f));
            Check("rarer fish are worth more on average",
                  Avg(db, Rarity.Legendary) > Avg(db, Rarity.Rare) &&
                  Avg(db, Rarity.Rare) > Avg(db, Rarity.Uncommon) &&
                  Avg(db, Rarity.Uncommon) > Avg(db, Rarity.Common));
        }

        static float Avg(FishDatabase db, Rarity rarity)
        {
            var set = db.species.Where(s => s.rarity == rarity && !s.isJunk).ToList();
            return set.Count == 0 ? 0f : (float)set.Average(s => s.baseValue);
        }

        /// <summary>
        /// Dive fish live on one far island each, carry a side-view swim loop for the minigame,
        /// and never bite a rod — the rod's Roll must skip them and DiveableIn must find them.
        /// </summary>
        static void DiveSpecies(FishDatabase db)
        {
            var dive = db.species.Where(s => s != null && s.diveOnly).ToList();
            Check($"there are dive-only species ({dive.Count})", dive.Count >= 6);
            Check("every dive species has at least 4 swim frames",
                  dive.All(s => s.swimFrames != null && s.swimFrames.Length >= 4 && s.swimFrames.All(f => f != null)),
                  () => string.Join(", ", dive.Where(s => s.swimFrames == null || s.swimFrames.Length < 4).Select(s => s.id)));
            Check("every dive species needs at least one harpoon hit", dive.All(s => s.diveHits >= 1));
            Check("every dive species swims at a positive speed", dive.All(s => s.swimSpeed > 0f));
            Check("every dive species lives on exactly one far island (minZone == maxZone != Shore)",
                  dive.All(s => s.minZone == s.maxZone && s.minZone != Zone.Shore),
                  () => string.Join(", ", dive.Where(s => s.minZone != s.maxZone || s.minZone == Zone.Shore).Select(s => s.id)));
            Check("every dive species has a journal icon", dive.All(s => s.icon != null));
            Check("no dive species is junk", dive.All(s => !s.isJunk));
            Check("legendary dive fish take the most hits",
                  dive.Where(s => s.rarity == Rarity.Legendary).All(s => s.diveHits >= 3) &&
                  dive.Where(s => s.rarity == Rarity.Common).All(s => s.diveHits == 1));

            bool rolled = false;
            foreach (Zone zone in Enum.GetValues(typeof(Zone)))
                foreach (DayPhase phase in Enum.GetValues(typeof(DayPhase)))
                    for (int i = 0; i < 2000 && !rolled; i++)
                    {
                        var fish = db.Roll(zone, phase, 1.6f);
                        if (fish != null && fish.diveOnly) rolled = true;
                    }
            Check("the rod never rolls a dive-only species (2000 rolls per zone/phase, best bait)", !rolled);
            Check("CatchableIn never lists a dive-only species",
                  Enum.GetValues(typeof(Zone)).Cast<Zone>().All(z => db.CatchableIn(z).All(s => !s.diveOnly)));

            foreach (var zone in new[] { Zone.Shallows, Zone.Reef, Zone.DeepSea })
            {
                int n = db.DiveableIn(zone, DayPhase.Day).Count();
                Check($"DiveableIn({zone}, Day) offers something to spear ({n})", n >= 2);
                Check($"DiveableIn({zone}, Day) only lists dive fish of that zone",
                      db.DiveableIn(zone, DayPhase.Day).All(s => s.diveOnly && s.minZone == zone));
            }
            Check("nothing dives off the home island", !db.DiveableIn(Zone.Shore, DayPhase.Day).Any());

            // Balance: a handful of speared fish should pay about what a rod trip to the same island does.
            foreach (var zone in new[] { Zone.Shallows, Zone.Reef, Zone.DeepSea })
            {
                var rod = db.species.Where(s => !s.isJunk && !s.diveOnly && s.rarity < Rarity.Legendary && s.AppearsIn(zone, DayPhase.Day)).ToList();
                var spear = db.DiveableIn(zone, DayPhase.Day).Where(s => s.rarity < Rarity.Legendary).ToList();
                if (rod.Count == 0 || spear.Count == 0) continue;
                float rodTrip = rod.Average(s => MeanValue(s)) * 12f;   // a full base hold
                float goodDive = spear.Average(s => MeanValue(s)) * 4.5f;   // 3-6 fish
                Check($"{zone}: a good dive ({goodDive:0} xu) is 15-100% of a rod trip ({rodTrip:0} xu)",
                      goodDive >= rodTrip * 0.15f && goodDive <= rodTrip);
            }
        }

        /// <summary>No zone/time combination may be a dead end where nothing can ever bite.</summary>
        static void ZoneCoverage(FishDatabase db)
        {
            foreach (Zone zone in Enum.GetValues(typeof(Zone)))
            {
                foreach (DayPhase phase in Enum.GetValues(typeof(DayPhase)))
                {
                    int available = db.species.Count(s => s.AppearsIn(zone, phase) && !s.isJunk && !s.diveOnly);
                    Check($"{zone}/{phase} has catchable fish (found {available})", available >= 3);
                }
            }
        }

        static void RollRespectsZoneAndTime(FishDatabase db)
        {
            foreach (Zone zone in Enum.GetValues(typeof(Zone)))
            {
                foreach (DayPhase phase in Enum.GetValues(typeof(DayPhase)))
                {
                    bool ok = true;
                    for (int i = 0; i < 3000 && ok; i++)
                    {
                        var fish = db.Roll(zone, phase, 0f);
                        if (fish == null || !fish.AppearsIn(zone, phase)) ok = false;
                    }
                    Check($"Roll({zone},{phase}) only returns valid fish", ok);
                }
            }
        }

        static void BaitImprovesRarity(FishDatabase db)
        {
            float plain = RareShare(db, Zone.Reef, DayPhase.Night, 0f);
            float baited = RareShare(db, Zone.Reef, DayPhase.Night, 1.6f);
            Check($"bait raises the rare+ share ({plain:P1} -> {baited:P1})", baited > plain);
        }

        static float RareShare(FishDatabase db, Zone zone, DayPhase phase, float luck)
        {
            const int n = 20000;
            int rare = 0;
            for (int i = 0; i < n; i++)
            {
                var fish = db.Roll(zone, phase, luck);
                if (fish != null && fish.rarity >= Rarity.Rare) rare++;
            }
            return rare / (float)n;
        }

        static void ValueScalesWithSize(FishDatabase db)
        {
            bool ok = true;
            foreach (var s in db.species)
            {
                int small = s.ValueForSize(s.sizeRange.x);
                int big = s.ValueForSize(s.sizeRange.y);
                if (big <= small || small < 1) { ok = false; break; }
            }
            Check("a bigger fish is always worth more", ok);
        }

        static void UpgradesAreProgressive(UpgradeCatalog cat)
        {
            Check("four rod tiers", cat.rods.Length == 4);
            Check("four bait tiers", cat.baits.Length == 4);
            Check("four boat tiers", cat.boats.Length == 4);
            Check("starting gear is free",
                  cat.Rod(0).price == 0 && cat.Bait(0).price == 0 && cat.Boat(0).price == 0);
            Check("rod prices, range and bar size all increase",
                  Increasing(cat.rods.Select(r => (float)r.price)) &&
                  Increasing(cat.rods.Select(r => (float)r.castRange)) &&
                  Increasing(cat.rods.Select(r => r.catchBarSize)));
            Check("bait prices, wait bonus and luck all increase",
                  Increasing(cat.baits.Select(b => (float)b.price)) &&
                  Increasing(cat.baits.Select(b => b.waitBonus)) &&
                  Increasing(cat.baits.Select(b => b.luck)));
            Check("boat prices, reach and speed all increase",
                  Increasing(cat.boats.Select(b => (float)b.price)) &&
                  Increasing(cat.boats.Select(b => (float)b.maxZone)) &&
                  Increasing(cat.boats.Select(b => b.speed)));
            Check("the best boat reaches the deep sea", cat.Boat(cat.MaxBoat).maxZone == Zone.DeepSea);
            Check("tier lookups clamp instead of throwing",
                  cat.Rod(-5) == cat.Rod(0) && cat.Boat(99).maxZone == Zone.DeepSea);
            // A missing icon means Tools/gen_gear.py has not been run, or the sheet lost its slices
            // on a reimport — either way the shop silently falls back to the pack placeholder.
            Check("every upgrade tier has its own icon",
                  cat.rods.All(r => r.icon != null) &&
                  cat.baits.All(b => b.icon != null) &&
                  cat.boats.All(b => b.icon != null));
        }

        static bool Increasing(IEnumerable<float> values)
        {
            float previous = float.NegativeInfinity;
            foreach (var v in values)
            {
                if (v <= previous) return false;
                previous = v;
            }
            return true;
        }

        static void EconomyRules(FishDatabase db)
        {
            var progress = new PlayerProgress();
            var fish = db.species.First(s => !s.isJunk);

            Check("a new run starts broke", progress.Coins == 0);
            Check("base hold capacity is 12", progress.Capacity == 12);

            for (int i = 0; i < progress.Capacity; i++)
                Check($"fish {i + 1} fits in the hold", progress.TryAddFish(fish, fish.sizeRange.y));

            Check("the hold reports full", progress.HoldFull);
            Check("a full hold rejects the next fish", !progress.TryAddFish(fish, fish.sizeRange.y));

            int expected = progress.Hold.Sum(f => f.value);
            int earned = progress.SellAll();
            Check($"selling pays out exactly the hold's value ({earned})", earned == expected && earned > 0);
            Check("selling empties the hold", progress.Hold.Count == 0);
            Check("coins went up by the sale", progress.Coins == earned);

            Check("cannot overspend", !progress.TrySpend(earned + 1));
            Check("coins survive a failed purchase", progress.Coins == earned);
            Check("can spend what you have", progress.TrySpend(earned));
            Check("spending everything leaves zero", progress.Coins == 0);

            progress.SetLevels(2, 1, 3);
            Check("rod level raises hold capacity", progress.Capacity == 12 + 2 * 4);

            var junk = db.species.FirstOrDefault(s => s.isJunk);
            if (junk != null)
            {
                var fresh = new PlayerProgress();
                fresh.TryAddFish(junk, junk.sizeRange.x);
                Check("junk never counts as a discovery", fresh.Discovered.Count == 0);
                fresh.TryAddFish(fish, fish.sizeRange.x);
                Check("a real fish does count as a discovery", fresh.Discovered.Contains(fish.id));
            }
        }

        static void SaveRoundTrip()
        {
            var data = new SaveData
            {
                coins = 1234, rodLevel = 2, boatLevel = 1, baitLevel = 3,
                day = 7, timeOfDay = 0.42f, playerX = 3.5f, playerY = -2.25f,
            };
            data.hold.Add(new CaughtFish { speciesId = "seabass", sizeCm = 31.5f, value = 26 });
            data.discovered.Add("seabass");
            data.discovered.Add("clownfish");

            SaveSystem.Write(data);
            Check("a save file exists after writing", SaveSystem.HasSave);

            var loaded = SaveSystem.Read();
            Check("save round-trips",
                  loaded != null && loaded.coins == 1234 && loaded.rodLevel == 2 &&
                  loaded.boatLevel == 1 && loaded.baitLevel == 3 && loaded.day == 7 &&
                  Mathf.Approximately(loaded.timeOfDay, 0.42f) &&
                  loaded.hold.Count == 1 && loaded.hold[0].speciesId == "seabass" &&
                  loaded.discovered.Count == 2);

            SaveSystem.Delete();
            Check("deleting removes the save", !SaveSystem.HasSave);
            Check("reading with no save returns null", SaveSystem.Read() == null);
        }

        static void SaveBlobs()
        {
            var data = new SaveData { coins = 7 };
            data.SetBlob("quests", "{\"done\":[\"q1\",\"q2\"]}");
            data.SetBlob("weather", "{\"rain\":true}");
            data.SetBlob("quests", "{\"done\":[\"q1\"]}");   // overwrite keeps one entry per key
            Check("SetBlob replaces an existing key", data.modules.Count == 2);

            var json = JsonUtility.ToJson(data);
            var back = JsonUtility.FromJson<SaveData>(json);
            Check("blobs survive JsonUtility", back.GetBlob("quests") == "{\"done\":[\"q1\"]}" && back.GetBlob("weather") == "{\"rain\":true}");
            Check("an unknown blob key reads as null", back.GetBlob("nope") == null);
            Check("a blob with nested quotes round-trips intact", back.GetBlob("quests").Contains("\"q1\""));

            var v1 = JsonUtility.FromJson<SaveData>("{\"version\":1,\"coins\":5,\"playerX\":2.5}");
            Check("a v1 save still loads", v1 != null && v1.coins == 5 && Mathf.Approximately(v1.playerX, 2.5f));
            Check("a v1 save carries no boat state", !v1.HasBoatState && !v1.aboard);
            Check("a fresh save is the current version", new SaveData().version == SaveData.CurrentVersion && new SaveData().HasBoatState);
        }

        static void EventBus()
        {
            int calls = 0, landed = 0;
            Action onCast = () => calls++;
            Action<FishSpecies, float, bool> onLanded = (s, size, added) => landed++;
            GameEvents.CastStarted += onCast;
            GameEvents.FishLanded += onLanded;
            GameEvents.RaiseCastStarted();
            GameEvents.RaiseFishLanded(null, 1f, true);
            Check("subscribers receive events", calls == 1 && landed == 1);

            GameEvents.ClearAll();
            GameEvents.RaiseCastStarted();
            GameEvents.RaiseFishLanded(null, 1f, true);
            Check("ClearAll drops every subscriber", calls == 1 && landed == 1);
            Check("raising with no subscribers is safe", RaisesNothing());
        }

        static bool RaisesNothing()
        {
            try
            {
                GameEvents.RaiseBobberLanded(); GameEvents.RaiseBiteStarted(); GameEvents.RaiseReelStarted();
                GameEvents.RaiseTapResolved(true, false); GameEvents.RaiseCastFailed(""); GameEvents.RaiseFishSold(1, 1);
                GameEvents.RaiseUpgradePurchased("rod", 1); GameEvents.RaisePurchaseDenied(); GameEvents.RaiseBoarded();
                GameEvents.RaiseDisembarked(); GameEvents.RaiseZoneEntered(Zone.Reef); GameEvents.RaisePanelOpened("x");
                GameEvents.RaisePanelClosed(); GameEvents.RaiseGameSaved(); GameEvents.RaiseGameLoaded(); GameEvents.RaiseNewGameStarted();
                return true;
            }
            catch { return false; }
        }

        /// <summary>The roster must not outgrow the journal grid silently; capacity comes from UIBuilder.</summary>
        static void JournalFits(FishDatabase db)
        {
            int shown = db.species.Count(s => s != null && !s.isJunk);
            int cells = UIBuilder.JournalCells;
            Check($"the journal grid ({cells} cells) has room for every species ({shown})", shown <= cells);
            Check("the hold panel has a slot for every capacity a rod can grant",
                  InventoryPanel.MaxSlots >= PlayerProgress.BaseCapacity + 3 * 4);
        }

        static void Achievements()
        {
            var table = AchievementManager.Table;
            Check($"achievement ids are unique ({table.Length})", table.Select(a => a.Id).Distinct().Count() == table.Length);
            Check("every achievement has a title, description and reward",
                  table.All(a => !string.IsNullOrEmpty(a.Title) && !string.IsNullOrEmpty(a.Description) && a.Reward > 0 && a.Condition != null));
            var ids = new HashSet<string>(table.Select(a => a.Id));
            Check("the dive achievements are on the table",
                  ids.Contains("first_dive") && ids.Contains("chests_5") && ids.Contains("spear_30") && ids.Contains("breath_60"));
            Check("the achievement panel's three columns hold the table (max 24 rows)", table.Length <= 24);
        }

        static void PhaseBoundaries()
        {
            Check("04:00 is night", TimeOfDay.PhaseFor(4f) == DayPhase.Night);
            Check("06:00 is dawn", TimeOfDay.PhaseFor(6f) == DayPhase.Dawn);
            Check("12:00 is day", TimeOfDay.PhaseFor(12f) == DayPhase.Day);
            Check("18:00 is dusk", TimeOfDay.PhaseFor(18f) == DayPhase.Dusk);
            Check("22:00 is night", TimeOfDay.PhaseFor(22f) == DayPhase.Night);
            Check("the clock never lands outside a phase",
                  Enumerable.Range(0, 240).All(i => Enum.IsDefined(typeof(DayPhase), TimeOfDay.PhaseFor(i / 10f))));
        }

        static void ZoneBands()
        {
            var go = new GameObject("~ZoneTest");
            try
            {
                var zones = go.AddComponent<ZoneManager>();
                zones.seaRadius = 92f;
                zones.islands = new List<IslandDefinition>
                {
                    new IslandDefinition { displayName = "Bãi Dừa",      center = new Vector2(0f, 0f),    radius = 17f, zone = Zone.Shore,    requiredBoatLevel = 0, isHome = true },
                    new IslandDefinition { displayName = "Đảo San Hô",   center = new Vector2(40f, 8f),   radius = 12f, zone = Zone.Shallows, requiredBoatLevel = 1 },
                    new IslandDefinition { displayName = "Đảo Đá Đen",   center = new Vector2(-14f, 56f), radius = 13f, zone = Zone.Reef,     requiredBoatLevel = 2 },
                    new IslandDefinition { displayName = "Đảo Sương Mù", center = new Vector2(58f, -52f), radius = 14f, zone = Zone.DeepSea,  requiredBoatLevel = 3 },
                };

                Check("the home island is the one flagged home", zones.Home.displayName == "Bãi Dừa");
                Check("home water is the shore zone", zones.ZoneAt(new Vector3(6f, 3f)) == Zone.Shore);

                foreach (var island in zones.islands)
                {
                    Check($"{island.displayName} owns the water at its centre",
                          zones.NearestIsland(island.center) == island);
                    Check($"{island.displayName} reports its own zone",
                          zones.ZoneAt(island.center) == island.zone);
                    Check($"{island.displayName} names the place",
                          zones.PlaceName(island.center) == island.displayName);
                }

                // The gate that makes the boat upgrades matter.
                Check("a raft may sail home water", zones.CanSailTo(new Vector3(10f, 0f), Zone.Shore));
                Check("a raft may not reach the reef island",
                      !zones.CanSailTo(new Vector3(-14f, 56f), Zone.Shore));
                Check("a skiff reaches the shallows island but not the reef",
                      zones.CanSailTo(new Vector3(40f, 8f), Zone.Shallows) &&
                      !zones.CanSailTo(new Vector3(-14f, 56f), Zone.Shallows));
                Check("the best hull reaches every island",
                      zones.islands.TrueForAll(i => zones.CanSailTo(i.center, Zone.DeepSea)));
                Check("nothing sails past the edge of the map",
                      !zones.CanSailTo(new Vector3(200f, 0f), Zone.DeepSea));

                Check("each island claims a different zone",
                      zones.islands.Select(i => i.zone).Distinct().Count() == zones.islands.Count);
                Check("every zone has a Vietnamese name",
                      Enum.GetValues(typeof(Zone)).Cast<Zone>().All(z => !string.IsNullOrEmpty(ZoneManager.NameOf(z))));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void MinigameBehaviour(UpgradeCatalog cat)
        {
            const float dt = 1f / 60f;
            float rodZone = cat.Rod(0).catchBarSize;

            // Tapping only while the marker is inside the band should land the fish every time.
            int wins = 0;
            for (int run = 0; run < 60; run++)
                if (PlayTimed(0.3f, rodZone, perfectPlayer: true) == 1) wins++;
            Check($"a well-timed fight is always won ({wins}/60)", wins == 60);

            // Never tapping must always lose — the idle drain guarantees it.
            int losses = 0;
            for (int run = 0; run < 60; run++)
                if (PlayTimed(0.3f, rodZone, perfectPlayer: true, neverTap: true) == -1) losses++;
            Check($"never tapping always loses the fish ({losses}/60)", losses == 60);

            // Tapping blindly at a fixed cadence should mostly fail.
            int blindWins = 0;
            for (int run = 0; run < 120; run++)
                if (PlayTimed(0.5f, rodZone, perfectPlayer: false) == 1) blindWins++;
            float blindRate = blindWins / 120f;
            Check($"mashing without aiming rarely works (win rate {blindRate:P0})", blindRate < 0.5f);

            // Difficulty has to bite: the same careful player wins less against a hard fish per tap.
            var easy = new FishingMinigame();
            easy.Begin(0.1f, rodZone);
            var hard = new FishingMinigame();
            hard.Begin(0.95f, rodZone);
            Check($"a harder fish gets a narrower band ({hard.ZoneSize:0.000} < {easy.ZoneSize:0.000})",
                  hard.ZoneSize < easy.ZoneSize);
            Check("the band never gets unfairly narrow", hard.ZoneSize >= 0.09f);

            // A better rod has to widen the band.
            var withBestRod = new FishingMinigame();
            withBestRod.Begin(0.5f, cat.Rod(cat.MaxRod).catchBarSize);
            var withWorstRod = new FishingMinigame();
            withWorstRod.Begin(0.5f, cat.Rod(0).catchBarSize);
            Check($"a better rod widens the band ({withBestRod.ZoneSize:0.000} > {withWorstRod.ZoneSize:0.000})",
                  withBestRod.ZoneSize > withWorstRod.ZoneSize);

            // Nothing may leave the bar, whatever the input does.
            var bounds = new FishingMinigame();
            bounds.Begin(0.9f, rodZone);
            bool inside = true;
            for (int i = 0; i < 5000 && bounds.Running; i++)
            {
                bounds.Tick(dt, UnityEngine.Random.value > 0.85f);
                float half = bounds.ZoneSize * 0.5f;
                if (bounds.PowerPosition < -1e-4f || bounds.PowerPosition > 1f + 1e-4f) inside = false;
                if (bounds.ZoneCenter < half - 1e-4f || bounds.ZoneCenter > 1f - half + 1e-4f) inside = false;
                if (bounds.Progress < 0f || bounds.Progress > 1f) inside = false;
            }
            Check("the marker and the band stay inside the bar", inside);

            // The marker must actually sweep, and turn around at both ends.
            var sweep = new FishingMinigame();
            sweep.Begin(0.5f, rodZone);
            float low = 1f, high = 0f;
            for (int i = 0; i < 600; i++)
            {
                sweep.Tick(dt, false);
                low = Mathf.Min(low, sweep.PowerPosition);
                high = Mathf.Max(high, sweep.PowerPosition);
            }
            Check($"the marker sweeps the whole bar ({low:0.00}..{high:0.00})", low < 0.1f && high > 0.9f);

            // A hit has to be reported so the UI can flash it.
            var flash = new FishingMinigame();
            flash.Begin(0.2f, 0.9f);
            int guard = 0;
            while (Mathf.Abs(flash.PowerPosition - flash.ZoneCenter) > flash.ZoneSize * 0.2f && guard++ < 2000)
                flash.Tick(dt, false);
            flash.Tick(dt, true);
            Check("a tap inside the band registers as a hit", flash.LastTapHit && flash.Hits == 1);
            Check("a hit sets the flash timer for the UI", flash.FlashTimer > 0f);

            var stopped = new FishingMinigame();
            stopped.Begin(0.3f, rodZone);
            stopped.Cancel();
            Check("cancelling stops the minigame", !stopped.Running && stopped.Tick(dt, true) == 0);
        }

        /// <summary>
        /// Plays one fight. A "perfect" player taps only while the marker is inside the band;
        /// otherwise it taps on a fixed cadence, which is what mashing looks like.
        /// </summary>
        static int PlayTimed(float difficulty, float rodZone, bool perfectPlayer, bool neverTap = false)
        {
            const float dt = 1f / 60f;
            var game = new FishingMinigame();
            game.Begin(difficulty, rodZone);

            int result = 0;
            for (int i = 0; i < 5400 && result == 0; i++)
            {
                bool tap;
                if (neverTap) tap = false;
                else if (perfectPlayer)
                    tap = Mathf.Abs(game.PowerPosition - game.ZoneCenter) <= game.ZoneSize * 0.35f;
                else
                    tap = i % 23 == 0;

                result = game.Tick(dt, tap);
            }
            return result;
        }

        // ---------------------------------------------------------------- balance

        static readonly Rarity[] Rarities = { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Legendary };

        /// <summary>
        /// A simulated human plays the reeling minigame: they aim for the moment the marker crosses
        /// the band's centre, with 120-200 ms of reaction latency (anticipated on average, leaving
        /// ±40 ms of jitter) plus 45 ms of motor noise, and 10% of taps are plain blunders. Reports
        /// the catch rate per rarity tier (at the roster's mean difficulty) for every rod.
        /// Returns rates[rod][rarity].
        /// </summary>
        static float[][] MinigameMonteCarlo(FishDatabase db, UpgradeCatalog cat)
        {
            const int fights = 400;
            var rng = new System.Random(20260911);
            var difficulty = Rarities.Select(r => MeanDifficulty(db, r)).ToArray();
            var rates = new float[cat.rods.Length][];

            var table = new StringBuilder();
            table.AppendLine("[Test] Minigame Monte Carlo — catch rate of a simulated human, 400 fights per cell");
            table.AppendLine("       rod            Common  Uncommon  Rare   Legendary   (difficulty " +
                             string.Join(" / ", difficulty.Select(d => d.ToString("0.00"))) + ")");
            for (int rod = 0; rod < cat.rods.Length; rod++)
            {
                rates[rod] = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    int wins = 0;
                    for (int f = 0; f < fights; f++)
                        if (PlayHuman(difficulty[i], cat.Rod(rod).catchBarSize, rng) == 1) wins++;
                    rates[rod][i] = wins / (float)fights;
                }
                table.AppendLine($"       {cat.Rod(rod).displayName,-16}" + string.Join("", rates[rod].Select(r => $"{r,7:P0}  ")));
            }
            Debug.Log(table.ToString());

            var r0 = rates[0];
            var rMax = rates[cat.MaxRod];
            Check($"rod 0: a Common is nearly a sure thing ({r0[0]:P0} >= 90%)", r0[0] >= 0.90f);
            Check($"rod 0: an Uncommon is usually landed ({r0[1]:P0} in 70-95%)", r0[1] >= 0.70f && r0[1] <= 0.95f);
            Check($"rod 0: a Rare is a real fight ({r0[2]:P0} in 50-80%)", r0[2] >= 0.50f && r0[2] <= 0.80f);
            Check($"rod 0: a Legendary is hard but reachable ({r0[3]:P0} in 22-48%)", r0[3] >= 0.22f && r0[3] <= 0.48f);
            Check($"best rod: a Legendary is reachable by a normal human ({rMax[3]:P0} >= 60%)", rMax[3] >= 0.60f);
            Check($"best rod lifts the Legendary rate by 20 points ({rMax[3] - r0[3]:P0})", rMax[3] - r0[3] >= 0.20f);
            Check("each rod tier makes rares and legendaries easier (within noise)",
                  Enumerable.Range(1, cat.MaxRod).All(r => rates[r][3] >= rates[r - 1][3] - 0.05f && rates[r][2] >= rates[r - 1][2] - 0.05f));
            Check("harder tiers are harder for the same rod",
                  Enumerable.Range(0, cat.rods.Length).All(r => r0[0] >= r0[1] - 0.03f && rates[r][1] >= rates[r][2] - 0.03f && rates[r][2] >= rates[r][3] - 0.03f));
            return rates;
        }

        static float MeanDifficulty(FishDatabase db, Rarity rarity)
        {
            var set = db.species.Where(s => s != null && !s.isJunk && !s.diveOnly && s.rarity == rarity).ToList();
            return set.Count == 0 ? 0.5f : set.Average(s => s.difficulty);
        }

        /// <summary>One fight with the simulated human. 1 = landed, -1 = lost.</summary>
        static int PlayHuman(float difficulty, float rodZone, System.Random rng)
        {
            const float dt = 1f / 60f;
            var game = new FishingMinigame();
            game.Begin(difficulty, rodZone);

            float t = 0f, plan = 0f;
            bool hasPlan = false;
            int result = 0;
            while (result == 0 && t < 90f)
            {
                if (!hasPlan)
                {
                    plan = rng.NextDouble() < 0.10
                        ? t + Range(rng, 0.05f, 1.5f)                                             // blunder
                        : t + CrossingTime(game) + Range(rng, -0.04f, 0.04f) + Gauss(rng, 0.045f);
                    hasPlan = true;
                }
                bool tap = t >= plan;
                result = game.Tick(dt, tap);
                t += dt;
                if (tap) hasPlan = false;
            }
            return result;
        }

        /// <summary>Seconds until the marker next crosses the band centre, bouncing off a wall if needed.</summary>
        static float CrossingTime(FishingMinigame g)
        {
            float d = g.ZoneCenter - g.PowerPosition;
            if ((d > 0f && g.Direction > 0) || (d < 0f && g.Direction < 0)) return Mathf.Abs(d) / g.Speed;
            float wall = g.Direction > 0 ? 1f - g.PowerPosition : g.PowerPosition;
            float back = Mathf.Abs(g.ZoneCenter - (g.Direction > 0 ? 1f : 0f));
            return (wall + back) / g.Speed;
        }

        static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        static float Gauss(System.Random rng, float sigma)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2)) * sigma;
        }

        /// <summary>
        /// Expected coins per real minute for a gear set, fishing the deepest zone the boat reaches:
        /// the bite pool (weighted by rarity and bait luck, averaged over the four phases) times
        /// the simulated catch rate, over the cast cycle (flight, wait minus bait bonus, bite,
        /// reel, popup), minus the walk back to the shop every time the hold fills.
        /// </summary>
        const float CastOverheadSeconds = 6f;    // cast flight + bite reaction + reel + popup
        const float SellTripSeconds = 25f;       // pier to Bảy Râu and back
        const float BiteReactionRate = 0.95f;    // the '!' is occasionally missed

        static (float coinsPerMinute, float coinsPerCatch, float catchesPerMinute) Income(
            FishDatabase db, UpgradeCatalog cat, float[][] rates, int rod, int bait, int boat, Vector2 waitRange)
        {
            var zone = cat.Boat(boat).maxZone;
            float luck = cat.Bait(bait).luck;
            float value = 0f, landed = 0f;

            foreach (DayPhase phase in Enum.GetValues(typeof(DayPhase)))
            {
                // Dive fish never bite a rod, so they are not part of the rod economy.
                var pool = db.species.Where(s => s != null && !s.diveOnly && s.AppearsIn(zone, phase)).ToList();
                float total = pool.Sum(s => s.Weight(luck));
                foreach (var s in pool)
                {
                    float p = s.Weight(luck) / total / 4f;
                    float land = rates[rod][(int)s.rarity] * BiteReactionRate;
                    value += p * land * MeanValue(s);
                    landed += p * land;
                }
            }

            float wait = Mathf.Max(0.6f, (waitRange.x + waitRange.y) * 0.5f - cat.Bait(bait).waitBonus);
            float castsPerMinute = 60f / (CastOverheadSeconds + wait);
            int capacity = PlayerProgress.BaseCapacity + rod * 4;
            float catchesPerMinute = castsPerMinute * landed;
            float tripsPerMinute = catchesPerMinute / capacity;
            float efficiency = 60f / (60f + tripsPerMinute * SellTripSeconds);

            return (value * castsPerMinute * efficiency, value / Mathf.Max(landed, 1e-6f), catchesPerMinute * efficiency);
        }

        /// <summary>Average sale value over a uniformly rolled size: baseValue x mean of Lerp(0.7, 1.8).</summary>
        static float MeanValue(FishSpecies s) => s.baseValue * 1.25f;

        static void EconomySimulation(FishDatabase db, UpgradeCatalog cat, float[][] rates)
        {
            Vector2 waitRange;
            var probe = new GameObject("~FishingProbe");
            try { waitRange = probe.AddComponent<FishingController>().waitRange; }
            finally { UnityEngine.Object.DestroyImmediate(probe); }

            // The natural order for a demo: cheapest first, then each boat as soon as it is affordable.
            var order = new[] { "bait", "rod", "boat", "bait", "rod", "boat", "rod", "bait", "boat" };
            int rod = 0, bait = 0, boat = 0;
            float minutes = 0f;
            var milestones = new Dictionary<string, float>();
            var timeline = new List<float>();

            var table = new StringBuilder();
            table.AppendLine($"[Test] Economy simulation — efficient play, wait {waitRange.x}-{waitRange.y}s, {CastOverheadSeconds}s per cast, {SellTripSeconds}s per sell trip");
            table.AppendLine("       upgrade               price   coins/min  xu/catch  catch/min   afford at");
            foreach (var kind in order)
            {
                var (perMinute, perCatch, catchesPerMinute) = Income(db, cat, rates, rod, bait, boat, waitRange);
                int level = (kind == "rod" ? rod : kind == "bait" ? bait : boat) + 1;
                int price = kind == "rod" ? cat.Rod(level).price : kind == "bait" ? cat.Bait(level).price : cat.Boat(level).price;
                string name = kind == "rod" ? cat.Rod(level).displayName : kind == "bait" ? cat.Bait(level).displayName : cat.Boat(level).displayName;

                minutes += price / Mathf.Max(perMinute, 1e-3f);
                milestones[$"{kind}{level}"] = minutes;
                timeline.Add(minutes);
                table.AppendLine($"       {kind + level,-6} {name,-15} {price,5}   {perMinute,8:0.0}   {perCatch,7:0.0}   {catchesPerMinute,7:0.00}   {minutes,6:0.0} min");

                if (kind == "rod") rod = level; else if (kind == "bait") bait = level; else boat = level;
            }

            var deepPool = db.species.Where(s => s != null && !s.isJunk && !s.diveOnly && s.AppearsIn(Zone.DeepSea, DayPhase.Night) && s.rarity < Rarity.Legendary).ToList();
            float deepAverage = deepPool.Average(s => MeanValue(s));
            float legendaryMin = db.species.Where(s => s.rarity == Rarity.Legendary && !s.diveOnly).Min(s => MeanValue(s));
            float legendaryMax = db.species.Where(s => s.rarity == Rarity.Legendary && !s.diveOnly).Max(s => MeanValue(s));
            table.AppendLine($"       deep-sea non-legendary catch averages {deepAverage:0} xu; a Legendary pays {legendaryMin:0}-{legendaryMax:0} xu");
            Debug.Log(table.ToString());

            float first = milestones.Values.Min();
            Check($"the first upgrade lands inside three minutes ({first:0.0} min)", first <= 3f);
            Check($"the first boat lands at 4-8 minutes ({milestones["boat1"]:0.0} min)", milestones["boat1"] >= 4f && milestones["boat1"] <= 8f);
            Check($"the reef boat lands at 12-24 minutes ({milestones["boat2"]:0.0} min)", milestones["boat2"] >= 12f && milestones["boat2"] <= 24f);
            Check($"everything is maxed in 25-45 minutes ({minutes:0.0} min)", minutes >= 25f && minutes <= 45f);
            Check("upgrades arrive in the intended order (each later than the last)",
                  timeline.Zip(timeline.Skip(1), (a, b) => b >= a).All(x => x));
            Check($"a Legendary is a jackpot: at least 6x a deep-sea catch ({legendaryMin:0} vs {deepAverage:0})", legendaryMin >= deepAverage * 6f);
            Check("the top jackpot is the rift crab", db.species.OrderByDescending(s => s.baseValue).First().id == "riftcrab");
            Check("the rift crab exists, is legendary, and has its own icon",
                  db.GetById("riftcrab") != null && db.GetById("riftcrab").rarity == Rarity.Legendary && db.GetById("riftcrab").icon != null &&
                  db.GetById("riftcrab").icon.texture != null && db.GetById("riftcrab").icon.texture.name == "fish_riftcrab_64x64");

            var shoreIncome = Income(db, cat, rates, 0, 0, 0, waitRange);
            Check($"starting gear earns something every cast ({shoreIncome.coinsPerCatch:0.0} xu per catch)", shoreIncome.coinsPerCatch >= 8f);
            float junkShare = JunkShare(db, Zone.Shore, 0f);
            Check($"junk is a nuisance, not a flood ({junkShare:P0} of shore bites in 10-25%)", junkShare >= 0.10f && junkShare <= 0.25f);
        }

        static float JunkShare(FishDatabase db, Zone zone, float luck)
        {
            var pool = db.species.Where(s => s != null && !s.diveOnly && s.AppearsIn(zone, DayPhase.Day)).ToList();
            float total = pool.Sum(s => s.Weight(luck));
            return pool.Where(s => s.isJunk).Sum(s => s.Weight(luck)) / total;
        }

        // ---------------------------------------------------------------- harness

        static void Check(string name, bool condition, Func<string> detail = null)
        {
            if (condition) { _passed++; return; }
            _failed++;
            var extra = detail != null ? $"  ({detail()})" : "";
            _failures.Add(name + extra);
        }

        static void Report()
        {
            foreach (var f in _failures) Debug.LogError($"[Test] FAIL  {f}");
            Debug.Log(_failed == 0
                ? $"[Test] ALL PASS — {_passed} checks."
                : $"[Test] {_failed} FAILED, {_passed} passed.");
        }
    }
}
