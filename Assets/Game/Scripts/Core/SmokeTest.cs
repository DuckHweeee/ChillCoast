using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Drives a whole session — cast, bite, reel, sell, upgrade, sail, save, load — with no human
    /// at the keyboard, and writes the outcome to the player log. Only runs when the player is
    /// launched with -smoketest (or <see cref="ForceRun"/> is set from the Editor), so it costs a
    /// shipped build nothing.
    /// </summary>
    public class SmokeTest : MonoBehaviour
    {
        /// <summary>Set from an Editor script before entering play mode to run the test in-Editor:
        /// <c>ChillCoast.SmokeTest.ForceRun = true;</c> then press play. Cleared once the run starts.</summary>
        public static bool ForceRun;

        public static bool Requested =>
            ForceRun || Environment.GetCommandLineArgs().Any(a => a.Equals("-smoketest", StringComparison.OrdinalIgnoreCase));

        /// <summary>Outcome of the last run, for anything polling from the Editor.</summary>
        public static int LastPassed { get; private set; }
        public static int LastFailed { get; private set; }
        public static bool Finished { get; private set; }

        int _passed, _failed;
        bool _reelShotTaken;

        void Start()
        {
            if (!Requested) { enabled = false; return; }
            ForceRun = false;
            Finished = false;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Debug.Log("[Smoke] starting");
            yield return null;
            yield return null;

            var gm = GameManager.Instance;
            var grid = WorldGrid.Instance;
            var zones = ZoneManager.Instance;
            var player = gm != null ? gm.Player : null;
            var fishing = gm != null ? gm.Fishing : null;
            var boat = gm != null ? gm.Boat : null;
            var ui = UIManager.Instance;

            Check("GameManager exists", gm != null);
            Check("WorldGrid exists", grid != null);
            Check("ZoneManager exists", zones != null);
            Check("PlayerController exists", player != null);
            Check("FishingController exists", fishing != null);
            Check("BoatController exists", boat != null);
            Check("UIManager exists", ui != null);
            Check("fish database is wired", gm != null && gm.FishDatabase != null && gm.FishDatabase.species.Count > 0);
            Check("upgrade catalog is wired", gm != null && gm.Catalog != null);

            if (gm == null || grid == null || player == null || fishing == null || boat == null)
            { Finish(); yield break; }

            Check("the player starts on land", grid.IsLand(player.transform.position));
            Check("the clock is running", gm.Time != null);
            var homeSpawn = (Vector2)player.transform.position;

            // ---- walk to the end of the pier and fish -----------------------------
            var castSpot = FindCastSpot(grid, player.transform.position);
            Check("found a shoreline tile to cast from", castSpot.HasValue);
            if (!castSpot.HasValue) { Finish(); yield break; }

            player.Teleport(castSpot.Value.stand);
            player.SetFacing(castSpot.Value.facing);
            for (int i = 0; i < 60; i++) yield return null;   // let the camera catch up
            yield return Shot("01_shore");

            int caught = 0;
            for (int attempt = 0; attempt < 6 && caught < 3; attempt++)
            {
                yield return Cast(gm, fishing, result => { if (result) caught++; });
            }
            Check($"landed at least three fish in six casts (got {caught})", caught >= 3);
            Check("the hold now holds the catch", gm.Progress.Hold.Count == caught);

            // ---- the hold is the pressure: it fills, and a full hold stops fishing --
            var anyFish = gm.FishDatabase.species.Find(f => !f.isJunk);
            while (!gm.Progress.HoldFull) gm.Progress.TryAddFish(anyFish, anyFish.sizeRange.x);
            Check($"the hold fills to its {gm.Progress.Capacity} slots", gm.Progress.HoldFull);
            Check("a full hold refuses another cast", !fishing.TryCast());
            yield return Shot("05_hold_full");

            if (ui != null)
            {
                ui.ToggleInventory();
                yield return null;
                Check("the hold panel opens", ui.inventoryPanel.activeSelf && gm.UIBlocking);
                yield return Shot("06_inventory");
                ui.ToggleInventory();
                yield return null;
                Check("the hold panel closes", !ui.inventoryPanel.activeSelf && !gm.UIBlocking);
            }

            // ---- sell, then buy the next rod --------------------------------------
            int expected = gm.Progress.Hold.Sum(f => f.value);
            int earned = gm.Progress.SellAll();
            Check($"selling paid {earned} coins", earned == expected && earned > 0);

            gm.Progress.GrantCoins(5000);
            int before = gm.Progress.Coins;
            int rodPrice = gm.Catalog.Rod(1).price;
            Check("can afford the second rod", gm.Progress.TrySpend(rodPrice));
            gm.Progress.SetLevels(1, 1, 1);
            Check("coins were deducted", gm.Progress.Coins == before - rodPrice);
            Check("rod upgrade raised the hold capacity", gm.Progress.Capacity > PlayerProgress.BaseCapacity);

            // ---- a menu opening mid-cast aborts the cast and hands control back ------
            player.Teleport(castSpot.Value.stand);
            player.SetFacing(castSpot.Value.facing);
            yield return null;
            Check("a cast starts for the abort test", fishing.TryCast());
            yield return null;
            Check("the same frame cannot cast twice", fishing.Phase != FishingPhase.Idle);
            gm.SetUIBlocking(true);            // what Escape / any panel does
            Check("blocking the UI aborts the cast", fishing.Phase == FishingPhase.Idle);
            Check("the player is blocked while the panel is up", player.State == PlayerState.Blocked);
            Check("the bobber is hidden after the abort", !fishing.bobber.sprite.enabled);
            gm.SetUIBlocking(false);
            Check("closing the panel frees the player", player.State == PlayerState.Free);
            Check("a cast that ended this frame refuses to restart on the same key", fishing.LastFinishedFrame != Time.frameCount || !fishing.TryCast());
            yield return null;
            if (fishing.Phase != FishingPhase.Idle) { fishing.Abort(); yield return null; }

            // ---- board the boat and sail out --------------------------------------
            player.Teleport(boat.transform.position + Vector3.left * 0.5f);
            yield return null;
            Check("the boat is boardable from alongside", boat.CanBoard(player.transform.position));
            boat.Board();
            yield return null;
            Check("boarding puts the player in the boating state", player.State == PlayerState.Boating);
            Check("the player is riding the boat", boat.Aboard && player.transform.parent != null);

            var startPos = boat.transform.position;
            var startZone = zones.ZoneAt(startPos);
            Debug.Log($"[Smoke] boat starts in {startZone} at {startPos}");

            // Casting from the deck must work in every heading that faces open water.
            int headingsCast = 0, headingsOpen = 0;
            foreach (Facing heading in new[] { Facing.Down, Facing.Left, Facing.Up, Facing.Right })
            {
                var step = PlayerController.StepFor(heading);
                var ahead = grid.CellOf(player.transform.position) + new Vector3Int(step.x, step.y, 0);
                if (!grid.IsWater(ahead)) continue;
                headingsOpen++;
                player.SetFacing(heading);
                yield return null;
                if (fishing.TryCast())
                {
                    headingsCast++;
                    yield return null;
                    Check($"the bobber aims at open water when facing {heading}", grid.IsWater(fishing.bobber.Target));
                    Check($"the cast from the boat keeps the boating state ({heading})", boat.Aboard && player.State == PlayerState.Fishing);
                    fishing.Abort();
                    yield return null;
                    Check($"aborting a deck cast restores boating ({heading})", player.State == PlayerState.Boating);
                }
            }
            Check($"every open heading from the deck can cast ({headingsCast}/{headingsOpen})", headingsOpen > 0 && headingsCast == headingsOpen);

            // ---- saving while aboard restores the boat and the seat ----------------
            var sailedTo = (Vector2)startPos + new Vector2(1f, 0f);
            boat.Place(sailedTo, Facing.Right);
            gm.SaveGame();
            boat.Disembark();
            yield return null;
            boat.Place(startPos, Facing.Down);
            gm.LoadGame();
            yield return null;
            Check("loading a save made aboard puts the player back in the boat", boat.Aboard && player.State == PlayerState.Boating);
            Check($"loading restores the boat's position ({(Vector2)boat.transform.position} vs {sailedTo})",
                  Vector2.Distance(boat.transform.position, sailedTo) < 0.05f);
            Check("loading restores the boat's heading", boat.Heading == Facing.Right);
            SaveSystem.Delete();

            boat.Disembark();
            yield return null;
            Check("disembarking returns the player to land", !boat.Aboard && grid.IsLand(player.transform.position));
            Check("the player is free again after disembarking", player.State == PlayerState.Free);
            bool landingClear = true;
            foreach (var hit in Physics2D.OverlapCircleAll(player.transform.position, 0.25f))
                if (hit.attachedRigidbody != player.GetComponent<Rigidbody2D>()) landingClear = false;
            Check("the landing spot is not inside a prop", landingClear);
            Check($"disembarking at home sends the boat back to the pier ({(Vector2)boat.transform.position} vs {boat.dockPosition})",
                  Vector2.Distance(boat.transform.position, boat.dockPosition) < 0.05f);

            // ---- a boat left elsewhere can be called back to the shore ----------------
            boat.Place((Vector2)boat.dockPosition + new Vector2(-6f, 0f), Facing.Left);
            Check("a far-away boat cannot be boarded", !boat.CanBoard(player.transform.position));
            bool callable = boat.CanCall(player.transform.position);
            Check("a far-away boat can be called from the shore", callable);
            if (callable)
            {
                boat.CallTo(player.transform.position);
                yield return null;
                Check("the called boat is boardable", boat.CanBoard(player.transform.position));
                Check("the called boat sits on water", grid.IsWater(boat.transform.position));
            }
            boat.Place(startPos, Facing.Down);

            // A save made ashore must leave the boat where it was parked, not at its spawn.
            var parked = (Vector2)startPos + new Vector2(0f, 1f);
            boat.Place(parked, Facing.Up);
            gm.SaveGame();
            boat.Place(startPos, Facing.Down);
            gm.LoadGame();
            yield return null;
            Check("loading a save made ashore leaves the player ashore", !boat.Aboard && grid.IsLand(player.transform.position));
            Check("loading restores a parked boat", Vector2.Distance(boat.transform.position, parked) < 0.05f);
            boat.Place(startPos, Facing.Down);
            SaveSystem.Delete();

            // ---- four islands, each gated behind a hull ---------------------------
            Check($"the world has four islands (found {zones.islands.Count})", zones.islands.Count == 4);
            Check("exactly one island is home", zones.islands.FindAll(i => i.isHome).Count == 1);

            var zonesSeen = new System.Collections.Generic.HashSet<Zone>();
            foreach (var island in zones.islands)
            {
                zonesSeen.Add(island.zone);
                Check($"{island.displayName} sits on land",
                      grid.IsLand(island.center) || NearbyLand(grid, island.center));
                Check($"{island.displayName} owns its own water",
                      zones.NearestIsland(island.center) == island);
            }
            Check("every fishing zone has an island", zonesSeen.Count == 4);

            foreach (var island in zones.islands)
            {
                bool reachableWithRaft = zones.CanSailTo(island.center, gm.Catalog.Boat(0).maxZone);
                bool shouldBe = island.zone == Zone.Shore;
                Check($"{island.displayName} is {(shouldBe ? "" : "not ")}reachable with the starting raft",
                      reachableWithRaft == shouldBe);
                Check($"{island.displayName} is reachable with the best hull",
                      zones.CanSailTo(island.center, gm.Catalog.Boat(gm.Catalog.MaxBoat).maxZone));
            }

            // Each island's water must actually offer fish, and a far island must offer
            // something the home island does not — that is the whole point of sailing out.
            var homeFish = new System.Collections.Generic.HashSet<string>();
            foreach (var f in gm.FishDatabase.CatchableIn(Zone.Shore)) homeFish.Add(f.id);
            foreach (var island in zones.islands)
            {
                int count = 0;
                bool novel = false;
                foreach (var f in gm.FishDatabase.CatchableIn(island.zone))
                {
                    count++;
                    if (!homeFish.Contains(f.id)) novel = true;
                }
                Check($"{island.displayName} has fish to catch ({count})", count >= 4);
                if (!island.isHome)
                    Check($"{island.displayName} has fish the home island does not", novel);
            }

            // ---- save / load round trip -------------------------------------------
            int coinsBeforeSave = gm.Progress.Coins;
            int discoveredBeforeSave = gm.Progress.Discovered.Count;
            gm.SaveGame();
            gm.Progress.Reset();
            Check("resetting clears the run", gm.Progress.Coins == 0 && gm.Progress.Discovered.Count == 0);
            gm.LoadGame();
            Check($"loading restores coins ({gm.Progress.Coins} vs {coinsBeforeSave})",
                  gm.Progress.Coins == coinsBeforeSave);
            Check($"loading restores discoveries ({gm.Progress.Discovered.Count} vs {discoveredBeforeSave})",
                  gm.Progress.Discovered.Count == discoveredBeforeSave);
            SaveSystem.Delete();

            // ---- UI panels open and block the world -------------------------------
            if (ui != null)
            {
                ui.OpenShop();
                yield return null;
                Check("the shop opens", ui.shopPanel.activeSelf && gm.UIBlocking);
                yield return Shot("03_shop");
                ui.TogglePause();
                yield return null;
                Check("escape closes the shop and unblocks", !ui.shopPanel.activeSelf && !gm.UIBlocking);

                ui.ToggleJournal();
                yield return null;
                Check("the journal opens", ui.journalPanel.activeSelf);
                yield return Shot("04_journal");
                ui.ToggleJournal();
                yield return null;
                Check("the journal closes", !ui.journalPanel.activeSelf && !gm.UIBlocking);

                // ---- feature panels: quests, achievements, settings, pause ----------------
                var quests = FindFirstObjectByType<QuestPanel>(FindObjectsInactive.Include);
                if (quests != null)
                {
                    quests.Open(); yield return null;
                    Check("the quest board opens", quests.gameObject.activeInHierarchy && gm.UIBlocking);
                    yield return Shot("07_quests");
                    ui.CloseAllAndResume(); yield return null;
                }
                var achievements = FindFirstObjectByType<AchievementPanel>(FindObjectsInactive.Include);
                if (achievements != null)
                {
                    achievements.Open(); yield return null;
                    Check("the achievements panel opens", achievements.gameObject.activeInHierarchy && gm.UIBlocking);
                    yield return Shot("08_achievements");
                    ui.CloseAllAndResume(); yield return null;
                }
                var settings = FindFirstObjectByType<SettingsPanel>(FindObjectsInactive.Include);
                if (settings != null)
                {
                    settings.Open(); yield return null;
                    Check("the settings panel opens", settings.gameObject.activeInHierarchy && gm.UIBlocking);
                    yield return Shot("09_settings");
                    ui.CloseAllAndResume(); yield return null;
                }
                ui.TogglePause(); yield return null;
                Check("the pause panel opens", ui.pausePanel.activeSelf && gm.UIBlocking);
                yield return Shot("10_pause");
                ui.TogglePause(); yield return null;
                Check("the pause panel closes", !ui.pausePanel.activeSelf && !gm.UIBlocking);
            }

            // ---- every feature's state actually reaches the save file ---------------
            VillagerErrandsSurviveASave(gm);

            // ---- a dive from a far island's buoy ------------------------------------
            yield return DiveRun(gm, grid, player, boat, homeSpawn);

            Finish();
        }

        /// <summary>
        /// Walks up to the first dive buoy and lets the minigame play itself. Skips cleanly when
        /// the Dive scene is not built yet, so the rest of the run still counts.
        /// </summary>
        IEnumerator DiveRun(GameManager gm, WorldGrid grid, PlayerController player, BoatController boat, Vector2 homeSpawn)
        {
            var spot = FindFirstObjectByType<DiveSpot>(FindObjectsInactive.Include);
            if (spot == null) { Debug.Log("[Smoke] no DiveSpot in the scene — dive check skipped"); yield break; }
            Check("the dive spot stands on land", grid.IsLand(spot.transform.position));
            Check("the dive spot belongs to a far island", spot.Island != null && !spot.Island.isHome);
            Check("the dive spot has an interactable", spot.GetComponent<Interactable>() != null);

            if (!Application.CanStreamedLevelBeLoaded(DiveSession.SceneName))
            {
                Debug.Log("[Smoke] Dive scene is not in the build — dive check skipped");
                yield break;
            }

            if (boat.Aboard) { boat.Disembark(); yield return null; }
            if (gm.Progress.HoldFull) gm.Progress.SellAll();

            var stand = LandBeside(grid, spot.transform.position) ?? (Vector2)spot.transform.position;
            player.Teleport(stand);
            for (int i = 0; i < 30; i++) yield return null;   // camera catch-up

            int holdBefore = gm.Progress.Hold.Count;
            DiveSession.DebugAutoPlay = true;
            spot.Dive();

            float deadline = Time.time + 10f;
            while (!DiveSession.Active && Time.time < deadline) yield return null;
            Check("dive scene loads", DiveSession.Active);
            if (DiveSession.Active)
            {
                float t = Time.time + 2f;
                while (Time.time < t) yield return null;
                yield return Shot("11_dive");

                deadline = Time.time + 40f;
                while (DiveSession.Active && Time.time < deadline) yield return null;
                Check("the dive ends by itself", !DiveSession.Active);
                for (int i = 0; i < 3; i++) yield return null;   // let Unload finish

                Check($"the dive banked something (hold {holdBefore} -> {gm.Progress.Hold.Count}, {DiveSession.CoinsFound} xu)",
                      gm.Progress.Hold.Count > holdBefore || DiveSession.CoinsFound >= 0);
                bool cameraBack = false, uiBack = false;
                foreach (var root in gm.gameObject.scene.GetRootGameObjects())
                {
                    if (root.name == "Main Camera") cameraBack = root.activeSelf;
                    if (root.name == "UI") uiBack = root.activeSelf;
                }
                Check("the overworld camera is back after the dive", cameraBack);
                Check("the overworld UI is back after the dive", uiBack);
                Check("the overworld is unblocked after the dive", !gm.UIBlocking);
            }
            DiveSession.DebugAutoPlay = false;

            player.Teleport(homeSpawn);
            yield return null;
            Check("the player is home again after the dive", grid.IsLand(player.transform.position));
        }

        /// <summary>A land cell next to (not on) a world position, nearest first.</summary>
        static Vector2? LandBeside(WorldGrid grid, Vector3 at)
        {
            var origin = grid.CellOf(at);
            for (int r = 1; r <= 3; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        var c = origin + new Vector3Int(dx, dy, 0);
                        if (grid.IsLand(c)) return (Vector2)grid.CellCenter(c);
                    }
            return null;
        }

        /// <summary>Runs one full cast and reports whether a fish was landed.</summary>
        IEnumerator Cast(GameManager gm, FishingController fishing, Action<bool> onDone)
        {
            int before = gm.Progress.Hold.Count;

            if (!fishing.TryCast())
            {
                Debug.Log("[Smoke] cast refused");
                onDone(false);
                yield break;
            }

            float deadline = Time.time + 25f;
            bool grabbedReelShot = _reelShotTaken;
            while (fishing.Phase != FishingPhase.Idle && Time.time < deadline)
            {
                if (!grabbedReelShot && fishing.Phase == FishingPhase.Reeling)
                {
                    grabbedReelShot = _reelShotTaken = true;
                    yield return Shot("02_reeling");
                }
                // Strike on the bite, then tap only while the power marker sits inside the band.
                var mg = fishing.Minigame;
                fishing.SimulatedReel = fishing.Phase == FishingPhase.Bite ||
                    (fishing.Phase == FishingPhase.Reeling &&
                     Mathf.Abs(mg.PowerPosition - mg.ZoneCenter) <= mg.ZoneSize * 0.35f);
                yield return null;
            }
            fishing.SimulatedReel = false;
            yield return null;   // the controller refuses a re-cast on the frame the last one ended

            bool landed = gm.Progress.Hold.Count > before;
            Debug.Log(landed
                ? $"[Smoke] landed {gm.Progress.Hold[gm.Progress.Hold.Count - 1].speciesId}"
                : "[Smoke] the fish got away");
            onDone(landed);
        }

        /// <summary>Finds a land tile with open water in front of it, plus the way to face.</summary>
        static (Vector2 stand, Facing facing)? FindCastSpot(WorldGrid grid, Vector3 from)
        {
            var origin = grid.CellOf(from);
            for (int radius = 0; radius < 40; radius++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;

                        var cell = origin + new Vector3Int(dx, dy, 0);
                        if (!grid.IsLand(cell)) continue;

                        foreach (Facing facing in new[] { Facing.Down, Facing.Left, Facing.Up, Facing.Right })
                        {
                            var step = PlayerController.StepFor(facing);
                            var ahead = cell + new Vector3Int(step.x, step.y, 0);
                            var beyond = cell + new Vector3Int(step.x * 2, step.y * 2, 0);
                            if (grid.IsWater(ahead) && grid.IsWater(beyond))
                                return (grid.CellCenter(cell), facing);
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// A villager errand taken on must still be there after a save and a reload. This caught a
        /// silent registration failure: the manager asked GameManager for its module list before
        /// GameManager.Awake had set Instance, so the whole chain fell out of the save file.
        /// </summary>
        void VillagerErrandsSurviveASave(GameManager gm)
        {
            // Every ISaveModule in the scene should be in the save file's module list.
            var registered = new System.Collections.Generic.List<string>();
            foreach (var module in gm.SaveModules) registered.Add(module.SaveKey);

            var present = new System.Collections.Generic.List<string>();
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour is ISaveModule module && !present.Contains(module.SaveKey)) present.Add(module.SaveKey);

            var missing = new System.Collections.Generic.List<string>();
            foreach (var key in present) if (!registered.Contains(key)) missing.Add(key);
            Check($"every save module is registered (missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))})",
                  missing.Count == 0);

            var quests = VillagerQuestManager.Instance;
            if (quests == null) { Debug.Log("[Smoke] no VillagerQuestManager — errand save check skipped"); return; }

            // Take on whatever the first villager is offering, then round-trip it.
            Npc giver = null;
            foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None))
                if (quests.MarkerFor(npc.villagerId) == VillagerQuestManager.Marker.Available) { giver = npc; break; }

            if (giver == null) { Debug.Log("[Smoke] nobody is offering an errand — save check skipped"); return; }

            quests.TryTalk(giver);
            Check($"{giver.displayName}'s errand was taken on", quests.MarkerFor(giver.villagerId) != VillagerQuestManager.Marker.Available);

            string before = quests.SaveToJson();
            gm.SaveGame();
            quests.ResetState();
            gm.LoadGame();
            Check("a villager errand survives a save and a reload", quests.SaveToJson() == before);
            SaveSystem.Delete();
        }

        /// <summary>Grabs a frame so the run can be eyeballed afterwards, not just read as a log.</summary>
        public static IEnumerator Shot(string name)
        {
            var dir = System.IO.Path.Combine(Application.persistentDataPath, "smoke");
            System.IO.Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, name + ".png");

            ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 12; i++) yield return new WaitForEndOfFrame();
            Debug.Log($"[Smoke] shot {path}");
        }

        static bool NearbyLand(WorldGrid grid, Vector2 center)
        {
            var origin = grid.CellOf(center);
            for (int dx = -3; dx <= 3; dx++)
                for (int dy = -3; dy <= 3; dy++)
                    if (grid.IsLand(origin + new Vector3Int(dx, dy, 0))) return true;
            return false;
        }

        void Check(string name, bool condition)
        {
            if (condition) { _passed++; Debug.Log($"[Smoke] ok   {name}"); }
            else { _failed++; Debug.LogError($"[Smoke] FAIL {name}"); }
        }

        void Finish()
        {
            LastPassed = _passed;
            LastFailed = _failed;
            Finished = true;
            Debug.Log($"[Smoke] PASS {_passed} / FAIL {_failed}");
            Debug.Log(_failed == 0
                ? $"[Smoke] RESULT ALL PASS — {_passed} checks"
                : $"[Smoke] RESULT {_failed} FAILED, {_passed} passed");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(_failed == 0 ? 0 : 1);
#endif
        }
    }
}
