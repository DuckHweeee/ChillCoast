using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ProjectBootstrap
{
    /// <summary>
    /// Builds the tile assets the world is painted with: an animated water tile, plain fill tiles
    /// and the 3x3 auto-tiling shore RuleTile.
    ///   -executeMethod ProjectBootstrap.TileSetup.Run
    /// </summary>
    public static class TileSetup
    {
        const string TileDir = "Assets/Game/Tiles";
        const string ShoreSheet = "Assets/Art/TinyCoastPack/Water/Shore_TS_Animated_16x16.png";
        const string WaterMisc = "Assets/Art/TinyCoastPack/Water/water_misc_16x16.png";
        const string TsWater = "Assets/Art/TinyCoastPack/Water/TS_Water.png";

        public static void Run()
        {
            try
            {
                if (!AssetDatabase.IsValidFolder(TileDir))
                    AssetDatabase.CreateFolder("Assets/Game", "Tiles");

                var shore = LoadSheet(ShoreSheet);
                var misc = LoadSheet(WaterMisc);
                var tsWater = LoadSheet(TsWater);

                // --- Plain fill tiles -------------------------------------------------
                CreateTile("T_Sand", shore["Shore_TS_Animated_16x16_0_1"]);
                CreateTile("T_WetSand", shore["Shore_TS_Animated_16x16_0_2"]);
                CreateTile("T_WaterFlat", shore["Shore_TS_Animated_16x16_0_3"]);
                CreateTile("T_Grass", tsWater["TS_Water_0_2"]);

                // Invisible tile used purely to carry colliders.
                var blocker = CreateTile("T_Blocker", null);
                blocker.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(blocker);

                // --- Animated water ----------------------------------------------------
                CreateAnimatedTile("T_Water", new[]
                {
                    misc["water_misc_16x16_1_0"], misc["water_misc_16x16_1_1"],
                    misc["water_misc_16x16_1_2"], misc["water_misc_16x16_1_3"],
                }, 1.6f);

                CreateAnimatedTile("T_Whirlpool", new[]
                {
                    misc["water_misc_16x16_4_0"], misc["water_misc_16x16_4_1"],
                    misc["water_misc_16x16_4_2"], misc["water_misc_16x16_4_3"],
                }, 4f);

                CreateAnimatedTile("T_Seaweed", new[]
                {
                    misc["water_misc_16x16_0_1"], misc["water_misc_16x16_0_2"],
                    misc["water_misc_16x16_0_3"],
                }, 1.2f);

                // --- Shore RuleTile -----------------------------------------------------
                // Column group 3..5 / row group 1..3 is the widest of the three shoreline
                // variants: foam outside, wet sand, dry sand, transparent centre.
                BuildShoreRuleTile(shore, "RT_Shore", 3, 1);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[TileSetup] Done.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[TileSetup] Failed: {e}");
                EditorApplication.Exit(1);
            }
        }

        static Dictionary<string, Sprite> LoadSheet(string path)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) throw new Exception($"No sprites found in {path} — run SpriteImportSetup first.");
            return sprites;
        }

        static Tile CreateTile(string name, Sprite sprite)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            var path = $"{TileDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tile, path);
            Debug.Log($"[TileSetup] {name}");
            return tile;
        }

        static void CreateAnimatedTile(string name, Sprite[] frames, float fps)
        {
            var tile = ScriptableObject.CreateInstance<AnimatedTile>();
            tile.m_AnimatedSprites = frames;
            tile.m_MinSpeed = fps;
            tile.m_MaxSpeed = fps;
            tile.m_TileColliderType = Tile.ColliderType.None;
            var path = $"{TileDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tile, path);
            Debug.Log($"[TileSetup] {name} ({frames.Length} frames)");
        }

        // The eight neighbour offsets a rule can constrain.
        static readonly Vector3Int N = new Vector3Int(0, 1, 0);
        static readonly Vector3Int S = new Vector3Int(0, -1, 0);
        static readonly Vector3Int W = new Vector3Int(-1, 0, 0);
        static readonly Vector3Int E = new Vector3Int(1, 0, 0);

        const int This = RuleTile.TilingRuleOutput.Neighbor.This;
        const int NotThis = RuleTile.TilingRuleOutput.Neighbor.NotThis;

        static void BuildShoreRuleTile(Dictionary<string, Sprite> sheet, string name, int col0, int row0)
        {
            // A fully transparent cell is dropped at slice time, so a miss means "draw nothing".
            Sprite At(int dr, int dc) =>
                sheet.TryGetValue($"Shore_TS_Animated_16x16_{row0 + dr}_{col0 + dc}", out var s) ? s : null;

            var rule = ScriptableObject.CreateInstance<RuleTile>();
            rule.m_DefaultSprite = At(1, 1);              // transparent centre
            rule.m_DefaultColliderType = Tile.ColliderType.None;
            rule.m_TilingRules = new List<RuleTile.TilingRule>();

            // Corners are checked before edges so a cell with two open sides picks the corner art.
            AddRule(rule, At(0, 0), (N, NotThis), (W, NotThis));   // top-left
            AddRule(rule, At(0, 2), (N, NotThis), (E, NotThis));   // top-right
            AddRule(rule, At(2, 0), (S, NotThis), (W, NotThis));   // bottom-left
            AddRule(rule, At(2, 2), (S, NotThis), (E, NotThis));   // bottom-right
            AddRule(rule, At(0, 1), (N, NotThis));                 // top edge
            AddRule(rule, At(2, 1), (S, NotThis));                 // bottom edge
            AddRule(rule, At(1, 0), (W, NotThis));                 // left edge
            AddRule(rule, At(1, 2), (E, NotThis));                 // right edge
            AddRule(rule, At(1, 1),
                (N, This), (S, This), (W, This), (E, This));       // fully enclosed -> transparent

            var path = $"{TileDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(rule, path);
            Debug.Log($"[TileSetup] {name} ({rule.m_TilingRules.Count} rules)");
        }

        static void AddRule(RuleTile tile, Sprite sprite, params (Vector3Int pos, int neighbor)[] neighbors)
        {
            var r = new RuleTile.TilingRule
            {
                m_Sprites = new[] { sprite },
                m_Output = RuleTile.TilingRuleOutput.OutputSprite.Single,
                m_ColliderType = Tile.ColliderType.None,
                m_RuleTransform = RuleTile.TilingRuleOutput.Transform.Fixed,
                m_NeighborPositions = neighbors.Select(n => n.pos).ToList(),
                m_Neighbors = neighbors.Select(n => n.neighbor).ToList(),
            };
            tile.m_TilingRules.Add(r);
        }
    }
}
