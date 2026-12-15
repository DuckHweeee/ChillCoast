using System.Collections.Generic;
using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

namespace ProjectBootstrap
{
    /// <summary>
    /// Puts a dive buoy on the beach of every far island: a sign with a bobbing orb, a small
    /// collider and an Interactable that starts the dive minigame in that island's waters.
    /// The home island has none — diving is what the boat upgrades unlock.
    /// </summary>
    [InitializeOnLoad]
    static class DiveSpotSetup
    {
        const string SignSprite = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Other/Misc/Sign.png";
        const string OrbSprite = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Other/Blue_orb.png";

        const float PropClearance = 1.5f;      // tiles from any prop collider or sign
        const float PierClearance = 2f;        // tiles from any pier plank, so the walkway stays open
        const float IdealPierDistance = 4f;    // visible the moment the player steps off the pier

        static readonly Vector3Int[] Cardinals =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
        };

        static DiveSpotSetup() { SceneHooks.Register("divespots", game: Install, order: 210); }

        static void Install(GameSceneContext ctx)
        {
            var world = ctx.World;
            var grid = world.Grid;
            var zones = world.Zones;
            if (grid == null || grid.grid == null || zones == null)
            {
                Debug.LogWarning("[DiveSpotSetup] No world grid/zones — no dive spots placed.");
                return;
            }

            var sign = AssetDatabase.LoadAssetAtPath<Sprite>(SignSprite);
            var orb = AssetDatabase.LoadAssetAtPath<Sprite>(OrbSprite);
            if (sign == null) Debug.LogWarning($"[DiveSpotSetup] {SignSprite} not found — buoys will be invisible.");

            var dock = FindDockLayer(grid);
            var dockCells = DockCells(dock);
            var obstacles = Obstacles(world.Root);

            var parent = new GameObject("DiveSpots");
            parent.transform.SetParent(world.Root != null ? world.Root.transform : null, false);

            for (int i = 0; i < zones.islands.Count; i++)
            {
                var island = zones.islands[i];
                if (island.isHome) continue;

                var cell = FindBeachCell(grid, island, zones.HomeCenter, dockCells, obstacles);
                var pos = grid.CellCenter(cell);
                Build(parent.transform, i, island, pos, sign, orb);
                obstacles.Add(new Vector2(pos.x, pos.y));
                Debug.Log($"[DiveSpotSetup] {island.displayName}: dive spot at ({pos.x:0.#}, {pos.y:0.#})");
            }
        }

        // ----------------------------------------------------------------- placement

        /// <summary>
        /// A land cell with open water beside it, a few tiles from the pier foot on the side that
        /// faces home, clear of the planks and of every prop. Deterministic: the scan order is fixed.
        /// </summary>
        static Vector3Int FindBeachCell(WorldGrid grid, IslandDefinition island, Vector2 home,
                                        HashSet<Vector3Int> dockCells, List<Vector2> obstacles)
        {
            var center = grid.CellOf(new Vector3(island.center.x, island.center.y, 0f));
            var foot = PierFoot(grid, island, dockCells, center);
            var toHome = (home - island.center).normalized;
            int scan = Mathf.CeilToInt(island.radius * 1.5f) + 3;

            Vector3Int best = center;
            float bestScore = float.MaxValue;

            // Two passes: first with the pier-distance window, then without it, so a cramped
            // island still gets a buoy somewhere sensible.
            for (int pass = 0; pass < 2 && bestScore == float.MaxValue; pass++)
            {
                for (int dy = -scan; dy <= scan; dy++)
                for (int dx = -scan; dx <= scan; dx++)
                {
                    var c = center + new Vector3Int(dx, dy, 0);
                    if (!grid.IsLand(c) || dockCells.Contains(c)) continue;
                    if (!HasWaterNeighbour(grid, c)) continue;

                    var w = grid.CellCenter(c);
                    var p = new Vector2(w.x, w.y);
                    if (TooClose(p, dockCells, grid, PierClearance)) continue;
                    if (TooClose(p, obstacles, PropClearance)) continue;

                    float pierDistance = Vector2.Distance(p, PierFootWorld(grid, foot));
                    if (pass == 0 && (pierDistance < 2.5f || pierDistance > 8f)) continue;

                    float facing = Vector2.Dot((p - island.center).normalized, toHome);
                    float score = Mathf.Abs(pierDistance - IdealPierDistance) - facing * 2f;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
            }

            if (bestScore == float.MaxValue)
                Debug.LogWarning($"[DiveSpotSetup] {island.displayName}: no free beach cell — using the island centre.");
            return best;
        }

        /// <summary>The land cell the pier starts from: the neighbour of the plank nearest the island centre.</summary>
        static Vector3Int PierFoot(WorldGrid grid, IslandDefinition island, HashSet<Vector3Int> dockCells, Vector3Int center)
        {
            Vector3Int nearest = center;
            float bestDistance = float.MaxValue;
            float limit = island.radius * 1.6f + 2f;
            foreach (var d in dockCells)
            {
                float dist = Vector2.Distance(new Vector2(d.x, d.y), island.center);
                if (dist > limit || dist >= bestDistance) continue;
                bestDistance = dist;
                nearest = d;
            }
            if (bestDistance == float.MaxValue) return center;

            foreach (var step in Cardinals)
            {
                var n = nearest + step;
                if (grid.IsLand(n) && !dockCells.Contains(n)) return n;
            }
            return nearest;
        }

        static Vector2 PierFootWorld(WorldGrid grid, Vector3Int foot)
        {
            var w = grid.CellCenter(foot);
            return new Vector2(w.x, w.y);
        }

        static bool HasWaterNeighbour(WorldGrid grid, Vector3Int cell)
        {
            foreach (var step in Cardinals)
                if (grid.IsWater(cell + step)) return true;
            return false;
        }

        static bool TooClose(Vector2 p, List<Vector2> points, float clearance)
        {
            foreach (var o in points)
                if (Vector2.Distance(p, o) < clearance) return true;
            return false;
        }

        static bool TooClose(Vector2 p, HashSet<Vector3Int> cells, WorldGrid grid, float clearance)
        {
            foreach (var c in cells)
            {
                var w = grid.CellCenter(c);
                if (Vector2.Distance(p, new Vector2(w.x, w.y)) < clearance) return true;
            }
            return false;
        }

        // ----------------------------------------------------------------- scene queries

        static Tilemap FindDockLayer(WorldGrid grid)
        {
            foreach (var map in grid.grid.GetComponentsInChildren<Tilemap>(true))
                if (map.name == "Dock") return map;
            return null;
        }

        static HashSet<Vector3Int> DockCells(Tilemap dock)
        {
            var cells = new HashSet<Vector3Int>();
            if (dock == null) return cells;
            foreach (var c in dock.cellBounds.allPositionsWithin)
                if (dock.HasTile(c)) cells.Add(c);
            return cells;
        }

        /// <summary>
        /// Everything already standing in the world: prop colliders (palms, rocks…), bushes and the
        /// arrival signs. Edit-mode physics is unreliable on colliders built this frame, so this
        /// reads transforms instead of casting.
        /// </summary>
        static List<Vector2> Obstacles(GameObject worldRoot)
        {
            var points = new List<Vector2>();
            if (worldRoot == null) return points;
            foreach (var col in worldRoot.GetComponentsInChildren<Collider2D>(true))
            {
                if (col.GetComponent<TilemapCollider2D>() != null || col.GetComponent<CompositeCollider2D>() != null) continue;
                var p = col.transform.position;
                points.Add(new Vector2(p.x, p.y));
            }
            foreach (var sr in worldRoot.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!sr.name.StartsWith("Sign_") && sr.name != "Bush") continue;   // bushes have no collider but would hide the buoy
                var p = sr.transform.position;
                points.Add(new Vector2(p.x, p.y));
            }
            return points;
        }

        // ----------------------------------------------------------------- objects

        static void Build(Transform parent, int islandIndex, IslandDefinition island, Vector3 pos, Sprite sign, Sprite orb)
        {
            var go = new GameObject($"DiveSpot_{island.displayName}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sign;
            renderer.sortingOrder = 0;

            var orbGo = new GameObject("Orb");
            orbGo.transform.SetParent(go.transform, false);
            orbGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var orbRenderer = orbGo.AddComponent<SpriteRenderer>();
            orbRenderer.sprite = orb;
            orbRenderer.sortingOrder = 1;

            var body = go.AddComponent<CircleCollider2D>();
            body.radius = 0.3f;
            body.offset = new Vector2(0f, -0.2f);

            var spot = go.AddComponent<DiveSpot>();
            spot.islandIndex = islandIndex;
            spot.orb = orbGo.transform;

            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = "lặn xuống biển";
            interactable.priority = 5;
            interactable.radius = 2.0f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(interactable.onInteract, new UnityAction(spot.Dive));
        }
    }
}
