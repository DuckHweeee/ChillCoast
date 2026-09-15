using System.Collections.Generic;
using ChillCoast;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Puts living things in the water and on the sand. TinyCoastPack ships a twelve-row crab
    /// animation and a transparent set of kelp, foam and floating crates that nothing was using;
    /// this scatters them round every island — crabs on the beach that bolt when you get close,
    /// kelp leaning in the current, buoys riding the swell.
    ///
    /// None of it is catchable. The rod and the harpoon stay the only ways to earn, so the economy
    /// LogicTests balances is untouched.
    /// </summary>
    [InitializeOnLoad]
    static class SeaLifeSetup
    {
        const string CrabSheet = "Assets/Art/TinyCoastPack/Other/crab_animation_16x16.png";
        const string WaterMiscSheet = "Assets/Art/TinyCoastPack/Water/water_misc_16x16.png";

        const int Seed = 20260915;
        const int DecorSortingOrder = -5;      // over the shore tilemap (-10), under the boat (-1)

        /// <summary>
        /// The pack drew its kelp onto a flat blue tile; lifted off it, the dark outline pops.
        /// Fading it — rather than tinting it, which turns the fronds yellow — lets the water read
        /// as being on top of it.
        /// </summary>
        static readonly Color Submerged = new Color(1f, 1f, 1f, 0.7f);

        /// <summary>Row of the crab sheet each colourway starts at; +0 is the front walk, +1 the back.</summary>
        static readonly (int row, string name, string line, int weight)[] Crabs =
        {
            (0, "Cua đá",   "Con cua đỏ giơ càng lên rồi lùi vào hốc đá.", 6),
            (4, "Cua xanh", "Con cua xám lẩn rất nhanh xuống mép nước.",   3),
            (8, "Cua vàng", "Cua vàng! Ông Bảy Râu bảo gặp nó là ngày may mắn.", 1),
        };

        /// <summary>Rows 5-8 of water_misc are the same art as rows 0-4 but without the blue backing.</summary>
        const int KelpRow = 5;
        const int FoamRow = 6;
        static readonly int[] FloatRows = { 7, 8 };

        static SeaLifeSetup() { SceneHooks.Register("sealife", game: Install, order: 230); }

        static void Install(GameSceneContext ctx)
        {
            var world = ctx.World;
            var grid = world.Grid;
            var zones = world.Zones;
            if (grid == null || grid.grid == null || zones == null)
            {
                Debug.LogWarning("[SeaLifeSetup] No world grid/zones — no sea life placed.");
                return;
            }

            var crabSprites = LoadSheet(CrabSheet);
            var waterSprites = LoadSheet(WaterMiscSheet);

            var root = new GameObject("SeaLife");
            root.transform.SetParent(world.Root != null ? world.Root.transform : null, false);
            var crabParent = Child(root.transform, "Crabs");
            var decorParent = Child(root.transform, "WaterDecor");

            var rng = new System.Random(Seed);
            int crabs = 0, decor = 0;

            for (int i = 0; i < zones.islands.Count; i++)
            {
                var island = zones.islands[i];
                CollectShore(grid, island, out var beach, out var shallows);
                Shuffle(beach, rng);
                Shuffle(shallows, rng);

                // Density follows the island's area so a small outpost is not swarming.
                float scale = island.radius * island.radius / (17f * 17f);
                crabs += PlaceCrabs(crabParent, grid, beach, rng, crabSprites, Count(7, scale));
                decor += PlaceDecor(decorParent, grid, shallows, rng, waterSprites, Count(26, scale));
            }

            Debug.Log($"[SeaLifeSetup] {crabs} crabs on the sand, {decor} pieces of water decor.");
        }

        static int Count(int atHome, float scale) => Mathf.Max(2, Mathf.RoundToInt(atHome * scale));

        // ----------------------------------------------------------------- placement

        /// <summary>
        /// Splits the coastline into the dry cells a crab can walk on and the wet ones kelp can
        /// grow in. Both are one to three tiles of the waterline, so nothing appears mid-ocean.
        /// </summary>
        static void CollectShore(WorldGrid grid, IslandDefinition island,
                                 out List<Vector3Int> beach, out List<Vector3Int> shallows)
        {
            beach = new List<Vector3Int>();
            shallows = new List<Vector3Int>();

            var centre = grid.CellOf(new Vector3(island.center.x, island.center.y, 0f));
            int scan = Mathf.CeilToInt(island.radius * 1.45f) + 4;

            for (int dy = -scan; dy <= scan; dy++)
                for (int dx = -scan; dx <= scan; dx++)
                {
                    var cell = centre + new Vector3Int(dx, dy, 0);
                    if (!grid.InBounds(cell)) continue;

                    if (grid.IsLand(cell))
                    {
                        // Dry sand only: the outermost ring of land is painted as the waterline
                        // itself, so a crab standing there looks like it is swimming.
                        if (HasNeighbour(grid, cell, wantLand: false, reach: 1)) continue;
                        // ...but still the second ring, so they stay on sand and off the grass.
                        if (HasNeighbour(grid, cell, wantLand: false, reach: 2)) beach.Add(cell);
                    }
                    else if (HasNeighbour(grid, cell, wantLand: true, reach: 3))
                    {
                        shallows.Add(cell);
                    }
                }
        }

        /// <summary>True when some cell within <paramref name="reach"/> is land (or water) as asked.</summary>
        static bool HasNeighbour(WorldGrid grid, Vector3Int cell, bool wantLand, int reach)
        {
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var c = cell + new Vector3Int(dx, dy, 0);
                    if (!grid.InBounds(c)) continue;
                    if (grid.IsLand(c) == wantLand) return true;
                }
            return false;
        }

        static int PlaceCrabs(Transform parent, WorldGrid grid, List<Vector3Int> beach, System.Random rng,
                              Dictionary<string, Sprite> sheet, int wanted)
        {
            if (sheet.Count == 0) return 0;

            int totalWeight = 0;
            foreach (var c in Crabs) totalWeight += c.weight;

            var used = new HashSet<Vector3Int>();
            int placed = 0;
            for (int i = 0; i < beach.Count && placed < wanted; i++)
            {
                var cell = beach[i];
                if (!Reserve(used, cell, 3)) continue;

                // The gold one is rare on purpose — one in ten, and only where the sand is roomy.
                int roll = rng.Next(totalWeight);
                var kind = Crabs[0];
                foreach (var c in Crabs)
                {
                    if (roll < c.weight) { kind = c; break; }
                    roll -= c.weight;
                }

                var front = Row(sheet, "crab_animation_16x16", kind.row);
                var back = Row(sheet, "crab_animation_16x16", kind.row + 1);
                if (front.Length == 0) continue;

                BuildCrab(parent, grid.CellCenter(cell), kind.name, kind.line, front, back);
                placed++;
            }
            return placed;
        }

        static void BuildCrab(Transform parent, Vector3 position, string name, string line,
                              Sprite[] front, Sprite[] back)
        {
            var go = new GameObject($"Crab_{name}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = front[0];
            renderer.sortingOrder = 0;      // depth comes from the scene's transparency sort axis

            var critter = go.AddComponent<SeaCritter>();
            critter.body = renderer;
            critter.frontFrames = front;
            critter.backFrames = back;
            critter.displayName = name;
            critter.line = line;

            // Small enough that it never steals the E press from a villager or a dive buoy.
            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = "Nhìn con cua";
            interactable.radius = 0.9f;
            interactable.priority = 1;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(interactable.onInteract, critter.Look);
        }

        static int PlaceDecor(Transform parent, WorldGrid grid, List<Vector3Int> shallows, System.Random rng,
                              Dictionary<string, Sprite> sheet, int wanted)
        {
            if (sheet.Count == 0) return 0;

            var kelp = Row(sheet, "water_misc_16x16", KelpRow);
            var foam = Row(sheet, "water_misc_16x16", FoamRow);
            var floats = new List<Sprite>();
            foreach (int row in FloatRows) floats.AddRange(Row(sheet, "water_misc_16x16", row));

            var used = new HashSet<Vector3Int>();
            int placed = 0;
            for (int i = 0; i < shallows.Count && placed < wanted; i++)
            {
                var cell = shallows[i];
                if (!Reserve(used, cell, 2)) continue;

                var position = grid.CellCenter(cell) + new Vector3(Jitter(rng), Jitter(rng), 0f);
                int roll = rng.Next(10);

                if (roll < 4 && kelp.Length > 0)
                    BuildDecor(parent, "Kelp", position, kelp[rng.Next(kelp.Length)],
                               WaterDecor.Motion.Sway, 7f, (float)(2.4 + rng.NextDouble() * 1.6), Submerged);
                else if (roll < 8 && foam.Length > 0)
                    BuildDecor(parent, "Foam", position, foam[rng.Next(foam.Length)],
                               WaterDecor.Motion.Glint, 0f, (float)(1.6 + rng.NextDouble() * 1.8), Color.white);
                else if (floats.Count > 0)
                    BuildDecor(parent, "Flotsam", position, floats[rng.Next(floats.Count)],
                               WaterDecor.Motion.Bob, 0.07f, (float)(2.2 + rng.NextDouble()), Color.white);
                else
                    continue;

                placed++;
            }
            return placed;
        }

        static void BuildDecor(Transform parent, string name, Vector3 position, Sprite sprite,
                               WaterDecor.Motion motion, float amount, float period, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = DecorSortingOrder;
            renderer.color = tint;

            var decor = go.AddComponent<WaterDecor>();
            decor.body = renderer;
            decor.motion = motion;
            decor.amount = amount;
            decor.period = period;
        }

        // ----------------------------------------------------------------- helpers

        static float Jitter(System.Random rng) => (float)(rng.NextDouble() - 0.5) * 0.5f;

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Dictionary<string, Sprite> LoadSheet(string path)
        {
            var map = new Dictionary<string, Sprite>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Sprite sprite) map[sprite.name] = sprite;
            if (map.Count == 0)
                Debug.LogWarning($"[SeaLifeSetup] No sliced sprites in {path} — run SpriteImportSetup first.");
            return map;
        }

        /// <summary>One row of a grid-sliced sheet, in column order.</summary>
        static Sprite[] Row(Dictionary<string, Sprite> sheet, string file, int row)
        {
            var frames = new List<Sprite>();
            for (int col = 0; sheet.TryGetValue($"{file}_{row}_{col}", out var sprite); col++)
                frames.Add(sprite);
            return frames.ToArray();
        }

        static bool Reserve(HashSet<Vector3Int> used, Vector3Int cell, int pad)
        {
            for (int dy = -pad; dy <= pad; dy++)
                for (int dx = -pad; dx <= pad; dx++)
                    if (used.Contains(cell + new Vector3Int(dx, dy, 0))) return false;

            for (int dy = -pad; dy <= pad; dy++)
                for (int dx = -pad; dx <= pad; dx++)
                    used.Add(cell + new Vector3Int(dx, dy, 0));
            return true;
        }

        static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
