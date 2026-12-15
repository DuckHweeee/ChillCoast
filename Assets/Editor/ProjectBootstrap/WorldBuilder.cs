using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace ProjectBootstrap
{
    /// <summary>Everything a caller needs after <see cref="WorldBuilder.Build"/> has painted the world.</summary>
    public struct WorldLayout
    {
        public ChillCoast.WorldGrid Grid;
        public ChillCoast.ZoneManager Zones;
        public GameObject Root;          // the whole world hierarchy
        public Vector2 PlayerSpawn;      // land on the home island, beside the pier
        public Vector2 BoatSpawn;        // water just off the home island's pier end
        public Vector2 ShopPosition;     // land on the home island
    }

    /// <summary>
    /// Generates the Chill Coast archipelago: four islands with their tilemaps, collision, piers,
    /// scattered props and — on the home island only — the shop hut.
    /// Deterministic: the same <see cref="Seed"/> always produces the same coastlines.
    /// </summary>
    public static class WorldBuilder
    {
        // ---------------------------------------------------------------- tuning

        const int Seed = 20260911;
        const int SeedStride = 7919;                 // per-island seed offset

        const float SeaRadius = 92f;                 // playable edge, measured from the home island
        const int WaterRadius = 98;                  // water + collision fill, so the far island is covered
        const int MapRadius = 100;                   // tilemap rect half-width (a cell of slack for the BFS)
        const int MapSize = MapRadius * 2 + 1;       // 201 x 201 cells

        const float HomeRadius = 17f;
        const int HomeDockLength = 5;
        const int OutpostDockLength = 4;
        const float PierMargin = 4f;                 // tiles of clearance to the next island's water

        // Coastline wobble, expressed per unit of island radius so a small island is proportionally
        // as lumpy as the big one. The constants were tuned on the radius-17 home island.
        const float WobbleAmp = 2.2f / HomeRadius;
        const float Sin3Amp = 2.4f / HomeRadius;
        const float Cos5Amp = 1.5f / HomeRadius;
        const float MaxBulge = 1f + WobbleAmp + Sin3Amp + Cos5Amp;   // ~1.36x the nominal radius

        const string TileDir = "Assets/Game/Tiles";
        const string DockTileDir = TileDir + "/Dock";
        const string WaterMiscSheet = "Assets/Art/TinyCoastPack/Water/water_misc_16x16.png";
        const string PalmSheet = "Assets/Art/TinyCoastPack/Other/Palmtree_n_fruits.png";
        const string MiscDir = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Other/Misc";
        // Grass tufts, beach flowers and shells, drawn by Tools/gen_flora.py — the pack's own
        // Misc/Grass.png is a flat colour swatch, not a plant.
        const string FloraSheet = "Assets/Game/Art/Flora/flora.png";

        static readonly Vector2Int[] Cardinals =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, -1),
        };

        // ---------------------------------------------------------------- island table

        /// <summary>One island plus everything the builder works out about it along the way.</summary>
        sealed class Island
        {
            public string Name;
            public Vector2Int Center;
            public float Radius;
            public ChillCoast.Zone Zone;
            public int RequiredBoatLevel;
            public bool IsHome;

            public readonly List<Vector3Int> Land = new List<Vector3Int>();
            public Vector2Int PierDir;
            public Vector3Int PierFoot;                                   // last land cell before the planks
            public readonly List<Vector3Int> Dock = new List<Vector3Int>();
            public Vector3Int BoatCell;                                   // first open water past the planks
        }

        /// <summary>Built fresh on every call so <see cref="Build"/> keeps no state between runs.</summary>
        static List<Island> CreateIslands() => new List<Island>
        {
            new Island { Name = "Bãi Dừa",      Center = new Vector2Int(0, 0),    Radius = HomeRadius, Zone = ChillCoast.Zone.Shore,    RequiredBoatLevel = 0, IsHome = true },
            new Island { Name = "Đảo San Hô",   Center = new Vector2Int(40, 8),   Radius = 12f,        Zone = ChillCoast.Zone.Shallows, RequiredBoatLevel = 1 },
            new Island { Name = "Đảo Đá Đen",   Center = new Vector2Int(-14, 56), Radius = 13f,        Zone = ChillCoast.Zone.Reef,     RequiredBoatLevel = 2 },
            new Island { Name = "Đảo Sương Mù", Center = new Vector2Int(58, -52), Radius = 14f,        Zone = ChillCoast.Zone.DeepSea,  RequiredBoatLevel = 3 },
        };

        // ---------------------------------------------------------------- entry point

        public static WorldLayout Build()
        {
            // Start from a clean slate so re-running the bootstrap is idempotent.
            var stale = UnityEngine.Object.FindFirstObjectByType<ChillCoast.WorldGrid>(FindObjectsInactive.Include);
            if (stale != null) UnityEngine.Object.DestroyImmediate(stale.gameObject);

            var tiles = LoadTiles();
            var art = LoadArt();
            var islands = CreateIslands();

            // --- terrain ------------------------------------------------------
            var land = new bool[MapSize * MapSize];
            for (int i = 0; i < islands.Count; i++)
                StampIsland(islands[i], new System.Random(Seed + i * SeedStride), land);

            var distToWater = DistanceField(land, sourcesAreLand: false);
            var distToLand = DistanceField(land, sourcesAreLand: true);

            foreach (var island in islands) LayOutPier(island, islands, land);

            var home = islands.First(i => i.IsHome);
            var dockCells = new HashSet<Vector3Int>(islands.SelectMany(i => i.Dock));

            // --- hierarchy ----------------------------------------------------
            var root = new GameObject("World");
            var gridGo = new GameObject("Grid");
            gridGo.transform.SetParent(root.transform, false);
            // Half-cell shift so cell (x,y) is centred exactly on world (x,y) — every
            // coordinate below is then both a cell index and a world position.
            gridGo.transform.localPosition = new Vector3(-0.5f, -0.5f, 0f);
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            var waterMap = CreateLayer(gridGo.transform, "Water", -30);
            var waterDetailMap = CreateLayer(gridGo.transform, "WaterDetail", -25);
            var groundMap = CreateLayer(gridGo.transform, "Ground", -20);
            var dockMap = CreateLayer(gridGo.transform, "Dock", -15);
            var shoreMap = CreateLayer(gridGo.transform, "Shore", -10);
            var collisionMap = CreateLayer(gridGo.transform, "Collision", 0);

            // --- paint ---------------------------------------------------------
            var rng = new System.Random(Seed);
            var bounds = new BoundsInt(-MapRadius, -MapRadius, 0, MapSize, MapSize, 1);

            var waterCells = new TileBase[MapSize * MapSize];
            var groundCells = new TileBase[MapSize * MapSize];
            var shoreCells = new TileBase[MapSize * MapSize];
            var detailCells = new TileBase[MapSize * MapSize];
            var collisionCells = new TileBase[MapSize * MapSize];
            var dockTiles = new TileBase[MapSize * MapSize];

            int seaSq = WaterRadius * WaterRadius;
            for (int y = -MapRadius; y <= MapRadius; y++)
            for (int x = -MapRadius; x <= MapRadius; x++)
            {
                int i = Idx(x, y);
                // Skip the corners of the rect: outside this disc the map is simply empty,
                // and WorldGrid.InBounds already refuses to let anything go there.
                bool inSea = x * x + y * y <= seaSq;
                if (inSea) waterCells[i] = tiles.Water;

                if (land[i])
                {
                    groundCells[i] = distToWater[i] >= 3 ? tiles.Grass : tiles.Sand;
                    shoreCells[i] = tiles.Shore;
                }
                else if (inSea)
                {
                    collisionCells[i] = tiles.Blocker;

                    // Sparse seaweed in the shallow band that hugs every coast.
                    if (distToLand[i] >= 1 && distToLand[i] <= 6 && rng.NextDouble() < 0.06)
                        detailCells[i] = tiles.Seaweed;
                }
            }

            // Whirlpools are landmarks in the outer waters — none at home, more the further out you sail.
            foreach (var island in islands)
                ScatterWhirlpools(island, (int)island.Zone, rng, land, detailCells, dockCells, tiles.Whirlpool);

            var deckTile = CreateDockTile("T_DockDeck", Need(art.WaterMisc, "water_misc_16x16_8_3"));
            var endTile = CreateDockTile("T_DockEnd", Need(art.WaterMisc, "water_misc_16x16_7_0"));

            foreach (var island in islands)
            for (int i = 0; i < island.Dock.Count; i++)
            {
                var c = island.Dock[i];
                if (!InRect(c.x, c.y)) continue;
                int idx = Idx(c.x, c.y);

                dockTiles[idx] = i == island.Dock.Count - 1 ? endTile : deckTile;
                // The Shore layer is what WorldGrid reads as "land", so the pier has to appear
                // there too or the player cannot walk out on it. A plain dock Tile, never RT_Shore.
                shoreCells[idx] = dockTiles[idx];
                detailCells[idx] = null;
                collisionCells[idx] = null;   // walkable water
            }

            waterMap.SetTilesBlock(bounds, waterCells);
            groundMap.SetTilesBlock(bounds, groundCells);
            shoreMap.SetTilesBlock(bounds, shoreCells);
            waterDetailMap.SetTilesBlock(bounds, detailCells);
            dockMap.SetTilesBlock(bounds, dockTiles);
            collisionMap.SetTilesBlock(bounds, collisionCells);
            shoreMap.RefreshAllTiles();

            SetUpCollision(collisionMap);

            // --- home island spawn points ---------------------------------------
            var playerCell = StepInland(home, land);
            var boatCell = home.BoatCell;
            var shopCell = FindClearLand(land, distToWater,
                                         Offset(home.PierFoot, home.PierDir, -6, 2), 3);

            // --- props, signs & shop ---------------------------------------------
            var propRoot = new GameObject("Props");
            propRoot.transform.SetParent(root.transform, false);

            int totalLand = 0;
            for (int i = 0; i < islands.Count; i++)
            {
                var island = islands[i];
                var reserved = new HashSet<Vector3Int>(island.Dock);

                if (island.IsHome)
                {
                    Reserve(reserved, playerCell, 2);
                    Reserve(reserved, shopCell, 2);
                }
                else
                {
                    // A signpost by the pier so arriving somewhere new reads as an event.
                    var signCell = FindClearLand(land, distToWater,
                                                 Offset(island.PierFoot, island.PierDir, -1, 1), 1);
                    BuildSign(propRoot.transform, island, signCell, art.Sign);
                    Reserve(reserved, signCell, 1);
                }

                var group = new GameObject(island.Name);
                group.transform.SetParent(propRoot.transform, false);
                ScatterProps(group.transform, island, new System.Random(Seed + i * SeedStride + 1),
                             distToWater, reserved, art);

                totalLand += island.Land.Count;
                Debug.Log($"[WorldBuilder] {island.Name}: {island.Land.Count} land tiles at ({island.Center.x}, {island.Center.y})");
            }

            BuildShopHut(root.transform, art.Palm, CellToWorld(shopCell), art.Sign);

            // --- components -----------------------------------------------------
            var worldGrid = root.AddComponent<ChillCoast.WorldGrid>();
            worldGrid.grid = grid;
            worldGrid.landTilemap = shoreMap;
            worldGrid.islandCenter = Vector2.zero;
            worldGrid.seaRadius = SeaRadius;

            var zones = root.AddComponent<ChillCoast.ZoneManager>();
            zones.seaRadius = SeaRadius;
            zones.islands = islands.Select(i => new ChillCoast.IslandDefinition
            {
                displayName = i.Name,
                center = i.Center,
                radius = i.Radius,
                zone = i.Zone,
                requiredBoatLevel = i.RequiredBoatLevel,
                isHome = i.IsHome,
            }).ToList();

            VerifyPierZones(islands, zones);

            AssetDatabase.SaveAssets();

            Debug.Log($"[WorldBuilder] {islands.Count} islands, {totalLand} land tiles total, sea radius {SeaRadius}.");
            Debug.Log($"[WorldBuilder] player {CellToWorld(playerCell)}, boat {CellToWorld(boatCell)}, shop {CellToWorld(shopCell)}");

            return new WorldLayout
            {
                Grid = worldGrid,
                Zones = zones,
                Root = root,
                PlayerSpawn = CellToWorld(playerCell),
                BoatSpawn = CellToWorld(boatCell),
                ShopPosition = CellToWorld(shopCell),
            };
        }

        // ---------------------------------------------------------------- island shape

        /// <summary>
        /// Runs one island through the shape pipeline in a local mask — wobbly circle, smoothing,
        /// flood fill — then copies the result into the world's land grid.
        /// </summary>
        static void StampIsland(Island island, System.Random rng, bool[] land)
        {
            int scan = Mathf.CeilToInt(island.Radius * MaxBulge) + 3;
            int span = scan * 2 + 1;

            var mask = GenerateMask(rng, island.Radius, scan, span);
            Smooth(mask, span);
            KeepMainBlob(mask, span, scan, island.Name);

            int overlaps = 0;
            for (int y = -scan; y <= scan; y++)
            for (int x = -scan; x <= scan; x++)
            {
                if (!mask[(x + scan) + (y + scan) * span]) continue;

                int gx = island.Center.x + x, gy = island.Center.y + y;
                if (!InRect(gx, gy)) continue;

                int gi = Idx(gx, gy);
                if (land[gi]) overlaps++;
                land[gi] = true;
                island.Land.Add(new Vector3Int(gx, gy, 0));
            }

            if (overlaps > 0)
                Debug.LogWarning($"[WorldBuilder] {island.Name} overlaps a neighbour on {overlaps} cells.");
        }

        /// <summary>
        /// A circle whose radius is bent by two sine terms plus a smoothly interpolated table of
        /// seeded random offsets, so the coastline meanders instead of being perfectly round.
        /// </summary>
        static bool[] GenerateMask(System.Random rng, float radius, int scan, int span)
        {
            const int Sectors = 24;
            var wobble = new float[Sectors];
            for (int i = 0; i < Sectors; i++)
                wobble[i] = (float)(rng.NextDouble() * 2.0 - 1.0) * WobbleAmp * radius;

            float RadiusAt(float ang)
            {
                float t = (ang + Mathf.PI) / (2f * Mathf.PI) * Sectors;
                int i0 = Mathf.FloorToInt(t);
                float f = t - i0;
                f = f * f * (3f - 2f * f);                  // smoothstep blends neighbouring sectors
                i0 = ((i0 % Sectors) + Sectors) % Sectors;
                int i1 = (i0 + 1) % Sectors;

                return radius
                     + Mathf.Lerp(wobble[i0], wobble[i1], f)
                     + Sin3Amp * radius * Mathf.Sin(3f * ang + 0.7f)
                     + Cos5Amp * radius * Mathf.Cos(5f * ang - 1.1f);
            }

            var mask = new bool[span * span];
            for (int y = -scan; y <= scan; y++)
            for (int x = -scan; x <= scan; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y);
                if (d <= RadiusAt(Mathf.Atan2(y, x))) mask[(x + scan) + (y + scan) * span] = true;
            }
            return mask;
        }

        /// <summary>
        /// Fills single-tile inlets and shaves single-tile spits. The 3x3 shore RuleTile has no
        /// inner-corner art, so concave notches in the coastline render as holes.
        /// </summary>
        static void Smooth(bool[] mask, int span)
        {
            var next = new bool[mask.Length];
            for (int pass = 0; pass < 8; pass++)
            {
                Array.Copy(mask, next, mask.Length);
                bool changed = false;

                for (int y = 1; y < span - 1; y++)
                for (int x = 1; x < span - 1; x++)
                {
                    int i = x + y * span;
                    int landNeighbours =
                        (mask[i + 1] ? 1 : 0) + (mask[i - 1] ? 1 : 0) +
                        (mask[i + span] ? 1 : 0) + (mask[i - span] ? 1 : 0);

                    if (!mask[i] && landNeighbours >= 3) { next[i] = true; changed = true; }
                    else if (mask[i] && 4 - landNeighbours >= 3) { next[i] = false; changed = true; }
                }

                Array.Copy(next, mask, mask.Length);
                if (!changed) break;
            }
        }

        /// <summary>Flood-fills from the island's centre and discards every detached speck.</summary>
        static void KeepMainBlob(bool[] mask, int span, int scan, string name)
        {
            int start = scan + scan * span;
            if (!mask[start])
                throw new Exception($"[WorldBuilder] {name} generated water at its own centre.");

            var keep = new bool[mask.Length];
            var queue = new Queue<Vector2Int>();
            keep[start] = true;
            queue.Enqueue(new Vector2Int(scan, scan));

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var n in Orthogonal(c))
                {
                    if (n.x < 0 || n.y < 0 || n.x >= span || n.y >= span) continue;
                    int ni = n.x + n.y * span;
                    if (!mask[ni] || keep[ni]) continue;
                    keep[ni] = true;
                    queue.Enqueue(n);
                }
            }

            Array.Copy(keep, mask, mask.Length);
        }

        /// <summary>Breadth-first distance in tiles to the nearest land (or water) cell.</summary>
        static int[] DistanceField(bool[] land, bool sourcesAreLand)
        {
            var dist = new int[land.Length];
            var queue = new Queue<Vector2Int>();

            for (int y = -MapRadius; y <= MapRadius; y++)
            for (int x = -MapRadius; x <= MapRadius; x++)
            {
                int i = Idx(x, y);
                if (land[i] == sourcesAreLand) { dist[i] = 0; queue.Enqueue(new Vector2Int(x, y)); }
                else dist[i] = int.MaxValue;
            }

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int d = dist[Idx(c.x, c.y)] + 1;
                foreach (var n in Orthogonal(c))
                {
                    if (!InRect(n.x, n.y)) continue;
                    int ni = Idx(n.x, n.y);
                    if (dist[ni] <= d) continue;
                    dist[ni] = d;
                    queue.Enqueue(n);
                }
            }

            return dist;
        }

        static IEnumerable<Vector2Int> Orthogonal(Vector2Int c)
        {
            yield return new Vector2Int(c.x + 1, c.y);
            yield return new Vector2Int(c.x - 1, c.y);
            yield return new Vector2Int(c.x, c.y + 1);
            yield return new Vector2Int(c.x, c.y - 1);
        }

        /// <summary>Nearest land cell to <paramref name="preferred"/> that is well clear of the waterline.</summary>
        static Vector3Int FindClearLand(bool[] land, int[] distToWater, Vector3Int preferred, int minInland)
        {
            for (int r = 0; r < 24; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;   // walk the ring only
                int x = preferred.x + dx, y = preferred.y + dy;
                if (!InRect(x, y)) continue;
                int i = Idx(x, y);
                if (land[i] && distToWater[i] >= minInland) return new Vector3Int(x, y, 0);
            }
            throw new Exception($"[WorldBuilder] No clear land near {preferred}.");
        }

        // ---------------------------------------------------------------- piers

        /// <summary>
        /// Every island gets a pier. The heading matters: a pier that reaches into a neighbour's
        /// water would put the player in the wrong fish pool the moment they step onto it, so we
        /// take the side that keeps the widest lead over every other island, preferring — among
        /// the headings that are safe by <see cref="PierMargin"/> — the one that faces home.
        /// </summary>
        static void LayOutPier(Island island, List<Island> all, bool[] land)
        {
            int length = island.IsHome ? HomeDockLength : OutpostDockLength;
            var homeCenter = all.First(i => i.IsHome).Center;
            Vector2 toHome = island.IsHome
                ? Vector2.zero
                : ((Vector2)(homeCenter - island.Center)).normalized;

            var best = (safe: false, facing: 0f, margin: float.NegativeInfinity);
            var bestDir = Cardinals[0];
            var bestFoot = new Vector3Int(island.Center.x, island.Center.y, 0);

            foreach (var dir in Cardinals)
            {
                var foot = PierFoot(island, dir, land, length + 1);
                var end = new Vector2(foot.x + dir.x * (length + 1), foot.y + dir.y * (length + 1));

                float margin = float.MaxValue;
                foreach (var other in all)
                {
                    if (other == island) continue;
                    margin = Mathf.Min(margin,
                        Vector2.Distance(end, other.Center) - Vector2.Distance(end, island.Center));
                }

                var candidate = (safe: margin >= PierMargin,
                                 facing: Vector2.Dot(new Vector2(dir.x, dir.y), toHome),
                                 margin: margin);
                if (!Better(candidate, best)) continue;

                best = candidate;
                bestDir = dir;
                bestFoot = foot;
            }

            island.PierDir = bestDir;
            island.PierFoot = bestFoot;
            island.Dock.Clear();
            for (int i = 1; i <= length; i++)
                island.Dock.Add(Offset(bestFoot, bestDir, i, 0));
            island.BoatCell = Offset(bestFoot, bestDir, length + 1, 0);
        }

        static bool Better((bool safe, float facing, float margin) a, (bool safe, float facing, float margin) b)
        {
            if (a.safe != b.safe) return a.safe;
            if (!a.safe) return a.margin > b.margin;
            if (Mathf.Abs(a.facing - b.facing) > 1e-4f) return a.facing > b.facing;
            return a.margin > b.margin;
        }

        /// <summary>
        /// The outermost land cell along <paramref name="dir"/> that has <paramref name="clearance"/>
        /// cells of open water in front of it, so the planks never run back over a bay.
        /// </summary>
        static Vector3Int PierFoot(Island island, Vector2Int dir, bool[] land, int clearance)
        {
            var foot = new Vector3Int(island.Center.x, island.Center.y, 0);
            int limit = Mathf.CeilToInt(island.Radius * MaxBulge) + 2;

            for (int step = 1; step <= limit; step++)
            {
                int x = island.Center.x + dir.x * step, y = island.Center.y + dir.y * step;
                if (!InRect(x, y) || !land[Idx(x, y)]) continue;

                bool clear = true;
                for (int ahead = 1; ahead <= clearance && clear; ahead++)
                {
                    int ax = x + dir.x * ahead, ay = y + dir.y * ahead;
                    clear = InRect(ax, ay) && !land[Idx(ax, ay)];
                }
                if (clear) foot = new Vector3Int(x, y, 0);
            }

            return foot;
        }

        /// <summary>The land cell the player stands on: two steps back down the pier, then inland until dry.</summary>
        static Vector3Int StepInland(Island island, bool[] land)
        {
            var cell = Offset(island.PierFoot, island.PierDir, -2, 0);
            for (int guard = 0; guard < 32; guard++)
            {
                if (InRect(cell.x, cell.y) && land[Idx(cell.x, cell.y)]) return cell;
                cell = Offset(cell, island.PierDir, -1, 0);
            }
            return island.PierFoot;
        }

        static void VerifyPierZones(List<Island> islands, ChillCoast.ZoneManager zones)
        {
            for (int i = 0; i < islands.Count; i++)
            {
                var owner = zones.NearestIsland(CellToWorld(islands[i].BoatCell));
                if (owner != zones.islands[i])
                    Debug.LogError($"[WorldBuilder] {islands[i].Name}'s pier ends in " +
                                   $"{(owner != null ? owner.displayName : "open sea")} water.");
            }
        }

        // ---------------------------------------------------------------- water detail

        static void ScatterWhirlpools(Island island, int count, System.Random rng, bool[] land,
                                      TileBase[] detail, HashSet<Vector3Int> dockCells, TileBase whirlpool)
        {
            float inner = island.Radius * MaxBulge + 4f;
            int seaSq = WaterRadius * WaterRadius;

            for (int placed = 0, attempt = 0; placed < count && attempt < 40; attempt++)
            {
                double ang = rng.NextDouble() * Math.PI * 2.0;
                double rad = inner + rng.NextDouble() * 10.0;
                int x = island.Center.x + (int)Math.Round(Math.Cos(ang) * rad);
                int y = island.Center.y + (int)Math.Round(Math.Sin(ang) * rad);

                if (!InRect(x, y) || x * x + y * y > seaSq) continue;
                int i = Idx(x, y);
                if (land[i] || dockCells.Contains(new Vector3Int(x, y, 0))) continue;

                detail[i] = whirlpool;
                placed++;
            }
        }

        // ---------------------------------------------------------------- tilemaps

        struct TileSet
        {
            public TileBase Water, Sand, Grass, Seaweed, Whirlpool, Blocker, Shore;
        }

        static TileSet LoadTiles() => new TileSet
        {
            Water = LoadTile("T_Water"),
            Sand = LoadTile("T_Sand"),
            Grass = LoadTile("T_Grass"),
            Seaweed = LoadTile("T_Seaweed"),
            Whirlpool = LoadTile("T_Whirlpool"),
            Blocker = LoadTile("T_Blocker"),
            Shore = LoadTile("RT_Shore"),
        };

        static TileBase LoadTile(string name)
        {
            var path = $"{TileDir}/{name}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<TileBase>(path);
            if (tile == null) throw new Exception($"[WorldBuilder] Missing tile {path} — run TileSetup first.");
            return tile;
        }

        static Tilemap CreateLayer(Transform gridTransform, string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(gridTransform, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = sortingOrder;
            return map;
        }

        static void SetUpCollision(Tilemap map)
        {
            map.GetComponent<TilemapRenderer>().enabled = false;

            var body = map.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;

            var composite = map.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

            var tilemapCollider = map.gameObject.AddComponent<TilemapCollider2D>();
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        }

        /// <summary>Creates the pier tiles as real assets so the tilemap keeps a serialisable reference.</summary>
        static Tile CreateDockTile(string name, Sprite sprite)
        {
            if (!AssetDatabase.IsValidFolder(DockTileDir))
                AssetDatabase.CreateFolder(TileDir, "Dock");

            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;   // the pier is walkable

            var path = $"{DockTileDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        // ---------------------------------------------------------------- props

        struct PropArt
        {
            public Dictionary<string, Sprite> Palm, WaterMisc, Flora;
            public Sprite Rock, Bush, Sign, Tree;
        }

        static PropArt LoadArt() => new PropArt
        {
            Palm = LoadSheet(PalmSheet),
            WaterMisc = LoadSheet(WaterMiscSheet),
            Flora = LoadSheet(FloraSheet),
            Rock = LoadSingleSprite($"{MiscDir}/Rock.png"),
            Bush = LoadSingleSprite($"{MiscDir}/Bush.png"),
            Sign = LoadSingleSprite($"{MiscDir}/Sign.png"),
            Tree = LoadSingleSprite($"{MiscDir}/Tree/Tree.png"),
        };

        /// <summary>The 48x54 broadleaf tree is drawn from its base, so its pivot sits this far up.</summary>
        const float TreeBaseOffset = 27f / 16f - 0.5f;

        /// <summary>One row of the flora sheet, in column order.</summary>
        static Sprite[] FloraRow(Dictionary<string, Sprite> sheet, int row)
        {
            var frames = new List<Sprite>();
            for (int col = 0; sheet != null && sheet.TryGetValue($"flora_{row}_{col}", out var sprite); col++)
                frames.Add(sprite);
            return frames.ToArray();
        }

        /// <summary>Fallen palm fruit: coconuts, limes and three ripenesses of banana.</summary>
        static readonly (int row, int col)[] PalmFruit =
        {
            (0, 3), (1, 3), (0, 4), (1, 4), (2, 4),
        };

        static void ScatterProps(Transform parent, Island island, System.Random rng, int[] distToWater,
                                 HashSet<Vector3Int> reserved, PropArt art)
        {
            // Keep props off the waterline, off the pier and out of everyone's elbow room.
            var spots = island.Land
                .Where(c => distToWater[Idx(c.x, c.y)] >= 2 && !reserved.Contains(c))
                .ToList();
            Shuffle(spots, rng);

            // The home island's counts were hand-tuned; the outposts get the same density.
            float density = island.Radius * island.Radius / (HomeRadius * HomeRadius);
            int Scaled(int homeCount) => Mathf.Max(2, Mathf.RoundToInt(homeCount * density));

            var used = new HashSet<Vector3Int>();
            int cursor = 0;

            void Place(int count, int pad, Action<Vector3Int> spawn)
            {
                for (int placed = 0; placed < count && cursor < spots.Count; )
                {
                    var cell = spots[cursor++];
                    if (!TryReserve(used, cell, pad)) continue;
                    spawn(cell);
                    placed++;
                }
            }

            float Jitter() => (float)(rng.NextDouble() - 0.5) * 0.6f;

            Place(Scaled(10), 2, cell =>
            {
                // The palm is a 3x3 block of 16x16 slices; anchor it so the trunk meets the cell's base.
                var palm = BuildBlockProp("Palm", art.Palm, "Palmtree_n_fruits", 0, 0, 3, 3,
                                          CellToWorld3(cell) + new Vector3(0f, -0.5f, 0f), parent);
                var col = palm.AddComponent<CircleCollider2D>();
                col.radius = 0.35f;
                col.offset = new Vector2(0f, 0.3f);
            });

            Place(Scaled(14), 0, cell =>
            {
                var go = SpawnProp("Rock", art.Rock, CellToWorld3(cell), parent);
                var col = go.AddComponent<CircleCollider2D>();
                col.radius = 0.35f;
                col.offset = new Vector2(0f, -0.2f);
            });

            // A stand of broadleaf trees behind the palms. The home island keeps its beach look
            // and only gets a couple; the outposts are the ones that feel like somewhere else.
            if (art.Tree != null)
            {
                Place(Scaled(island.IsHome ? 3 : 9), 2, cell =>
                {
                    var tree = SpawnProp("Tree", art.Tree,
                                         CellToWorld3(cell) + new Vector3(0f, TreeBaseOffset, 0f), parent);
                    var col = tree.AddComponent<CircleCollider2D>();
                    col.radius = 0.4f;
                    col.offset = new Vector2(0f, -TreeBaseOffset - 0.15f);
                });
            }

            Place(Scaled(18), 0, cell => SpawnProp("Bush", art.Bush, CellToWorld3(cell) + new Vector3(Jitter(), Jitter(), 0f), parent));

            var tufts = FloraRow(art.Flora, 0);
            var flowers = FloraRow(art.Flora, 1);
            if (tufts.Length > 0)
                Place(Scaled(34), 0, cell => SpawnProp("GrassTuft", tufts[rng.Next(tufts.Length)],
                                                       CellToWorld3(cell) + new Vector3(Jitter(), Jitter(), 0f), parent));
            if (flowers.Length > 0)
                Place(Scaled(12), 0, cell => SpawnProp("Flowers", flowers[rng.Next(flowers.Length)],
                                                       CellToWorld3(cell) + new Vector3(Jitter(), Jitter(), 0f), parent));

            // Fallen coconuts and bananas, dropped near whatever palm shed them.
            if (art.Palm != null)
            {
                Place(Scaled(9), 0, cell =>
                {
                    var (row, col) = PalmFruit[rng.Next(PalmFruit.Length)];
                    if (!art.Palm.TryGetValue($"Palmtree_n_fruits_{row}_{col}", out var sprite)) return;
                    SpawnProp("Fruit", sprite, CellToWorld3(cell) + new Vector3(Jitter(), Jitter(), 0f), parent);
                });
            }

            ScatterBeachLitter(parent, island, rng, distToWater, reserved, art, used, Scaled(16));
        }

        /// <summary>
        /// The strip of sand the other props are kept off: shells, driftwood and worn pebbles,
        /// right down on the waterline where the tide would have left them.
        /// </summary>
        static void ScatterBeachLitter(Transform parent, Island island, System.Random rng, int[] distToWater,
                                       HashSet<Vector3Int> reserved, PropArt art, HashSet<Vector3Int> used, int count)
        {
            var litter = FloraRow(art.Flora, 2);
            if (litter.Length == 0) return;

            var sand = island.Land
                .Where(c => distToWater[Idx(c.x, c.y)] == 1 && !reserved.Contains(c))
                .ToList();
            Shuffle(sand, rng);

            int placed = 0;
            for (int i = 0; i < sand.Count && placed < count; i++)
            {
                var cell = sand[i];
                if (!TryReserve(used, cell, 1)) continue;
                var jitter = new Vector3((float)(rng.NextDouble() - 0.5) * 0.5f,
                                         (float)(rng.NextDouble() - 0.5) * 0.5f, 0f);
                SpawnProp("BeachLitter", litter[rng.Next(litter.Length)], CellToWorld3(cell) + jitter, parent);
                placed++;
            }
        }

        static GameObject SpawnProp(string name, Sprite sprite, Vector3 position, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 0;   // depth comes from the scene's transparency sort axis
            return go;
        }

        /// <summary>
        /// Assembles a prop that spans several cells out of its individual 16x16 slices.
        /// <paramref name="basePosition"/> is the bottom-centre of the block, where it meets the ground.
        /// A SortingGroup keeps the slices sorting as one object against the transparency sort axis —
        /// without it the crown of a tree would sort separately from its trunk.
        /// </summary>
        static GameObject BuildBlockProp(string name, Dictionary<string, Sprite> sheet, string sheetName,
                                         int topRow, int leftCol, int cols, int rows,
                                         Vector3 basePosition, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePosition;
            root.AddComponent<SortingGroup>().sortingOrder = 0;

            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                // Fully transparent cells are dropped at slice time, so a miss just means "nothing here".
                if (!sheet.TryGetValue($"{sheetName}_{topRow + r}_{leftCol + c}", out var sprite)) continue;

                var slice = new GameObject($"{r}_{c}");
                slice.transform.SetParent(root.transform, false);
                slice.transform.localPosition = new Vector3(c - (cols - 1) * 0.5f, rows - 1 - r + 0.5f, 0f);
                var renderer = slice.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 0;
            }

            return root;
        }

        static bool TryReserve(HashSet<Vector3Int> used, Vector3Int cell, int pad)
        {
            for (int dy = -pad; dy <= pad; dy++)
            for (int dx = -pad; dx <= pad; dx++)
                if (used.Contains(new Vector3Int(cell.x + dx, cell.y + dy, 0))) return false;

            Reserve(used, cell, pad);
            return true;
        }

        static void Reserve(HashSet<Vector3Int> used, Vector3Int cell, int pad)
        {
            for (int dy = -pad; dy <= pad; dy++)
            for (int dx = -pad; dx <= pad; dx++)
                used.Add(new Vector3Int(cell.x + dx, cell.y + dy, 0));
        }

        static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // ---------------------------------------------------------------- landmarks

        /// <summary>A decorative "you have arrived" marker by an outpost's pier. No collider.</summary>
        static void BuildSign(Transform parent, Island island, Vector3Int cell, Sprite sprite)
        {
            var go = new GameObject($"Sign_{island.Name}");
            go.transform.SetParent(parent, false);
            go.transform.position = CellToWorld3(cell);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 0;
        }

        const string ShackSprite = "Assets/Game/Art/fish_shack_48x48.png";

        /// <summary>
        /// The fish buyer's shack. The art pack has no building, so this uses a hut drawn for the
        /// project in the pack's own palette. The NPC who lives here is added by SceneBuilder,
        /// which owns character animation.
        /// </summary>
        static void BuildShopHut(Transform parent, Dictionary<string, Sprite> palmSheet, Vector2 position, Sprite signSprite)
        {
            var hut = new GameObject("ShopHut");
            hut.transform.SetParent(parent, false);
            hut.transform.position = new Vector3(position.x, position.y, 0f);

            var renderer = hut.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShackSprite);
            if (renderer.sprite == null)
            {
                Debug.LogWarning($"[WorldBuilder] {ShackSprite} missing — falling back to the crate.");
                renderer.sprite = Need(palmSheet, "Palmtree_n_fruits_2_3");
            }
            renderer.sortingOrder = 0;

            // Only the lower wall blocks: the roof overhangs and should be walked under.
            var box = hut.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.1f, 1.3f);
            box.offset = new Vector2(0f, -0.75f);

            var sign = new GameObject("ShopSign");
            sign.transform.SetParent(hut.transform, false);
            sign.transform.localPosition = new Vector3(1.75f, -1.1f, 0f);
            var signRenderer = sign.AddComponent<SpriteRenderer>();
            signRenderer.sprite = signSprite;
            signRenderer.sortingOrder = 0;

            var crate = new GameObject("ShopCrate");
            crate.transform.SetParent(hut.transform, false);
            crate.transform.localPosition = new Vector3(-1.6f, -1.15f, 0f);
            var crateRenderer = crate.AddComponent<SpriteRenderer>();
            crateRenderer.sprite = Need(palmSheet, "Palmtree_n_fruits_2_3");
            crateRenderer.sortingOrder = 0;
        }

        // ---------------------------------------------------------------- sprites & helpers

        static Dictionary<string, Sprite> LoadSheet(string path)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0)
                throw new Exception($"[WorldBuilder] No sliced sprites in {path} — run SpriteImportSetup first.");
            return sprites;
        }

        static Sprite Need(Dictionary<string, Sprite> sheet, string name) =>
            sheet.TryGetValue(name, out var sprite)
                ? sprite
                : throw new Exception($"[WorldBuilder] Sprite '{name}' not found in its sheet.");

        static Sprite LoadSingleSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new Exception($"[WorldBuilder] Missing sprite {path}.");
            return sprite;
        }

        static int Idx(int x, int y) => x + MapRadius + (y + MapRadius) * MapSize;

        static bool InRect(int x, int y) =>
            x >= -MapRadius && x <= MapRadius && y >= -MapRadius && y <= MapRadius;

        /// <summary><paramref name="along"/> steps down the pier heading, <paramref name="across"/> to its left.</summary>
        static Vector3Int Offset(Vector3Int origin, Vector2Int dir, int along, int across) =>
            new Vector3Int(origin.x + dir.x * along - dir.y * across,
                           origin.y + dir.y * along + dir.x * across, 0);

        // The grid is shifted half a cell, so a cell index doubles as its own world position.
        static Vector2 CellToWorld(Vector3Int cell) => new Vector2(cell.x, cell.y);

        static Vector3 CellToWorld3(Vector3Int cell) => new Vector3(cell.x, cell.y, 0f);
    }
}
