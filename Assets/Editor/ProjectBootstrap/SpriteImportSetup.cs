using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Applies pixel-art import settings to every texture under Assets/Art and grid-slices the
    /// sheets listed in <see cref="Sheets"/>. Run headless with:
    ///   -executeMethod ProjectBootstrap.SpriteImportSetup.Run
    /// </summary>
    public static class SpriteImportSetup
    {
        public const int PixelsPerUnit = 16;

        // assetPath (relative to Assets/Art) -> cell size. Anything not listed stays a Single sprite.
        static readonly Dictionary<string, Vector2Int> Sheets = new Dictionary<string, Vector2Int>
        {
            { "TinyCoastPack/Water/Shore_TS_16x16.png",                        new Vector2Int(16, 16) },
            { "TinyCoastPack/Water/Shore_TS_Animated_16x16.png",               new Vector2Int(16, 16) },
            { "TinyCoastPack/Water/Shore_TS_Animated_noBG_16x16_updated.png",  new Vector2Int(16, 16) },
            { "TinyCoastPack/Water/TS_Water.png",                              new Vector2Int(16, 16) },
            { "TinyCoastPack/Water/TS_Dirt_Water.png",                         new Vector2Int(16, 16) },
            { "TinyCoastPack/Water/water_misc_16x16.png",                      new Vector2Int(16, 16) },
            { "TinyCoastPack/Boat/boat_base_64x64.png",                        new Vector2Int(64, 64) },
            { "TinyCoastPack/Boat/boat_sails_32x64.png",                       new Vector2Int(32, 64) },
            { "TinyCoastPack/Boat/boat_upgrades_16x16.png",                    new Vector2Int(16, 16) },
            { "TinyCoastPack/Other/Palmtree_n_fruits.png",                     new Vector2Int(16, 16) },
            { "TinyCoastPack/Other/fishing_rod_16x16.png",                     new Vector2Int(16, 16) },
            { "TinyCoastPack/Other/crab_animation_16x16.png",                  new Vector2Int(16, 16) },
            { "TinyCoastPack/Other/baits_16x16.png",                           new Vector2Int(16, 16) },
            { "TinyCoastPack/Other/FishIcons_n_junk_16x16.png",                new Vector2Int(16, 16) },
            { "TinyCoastPack/Tiny Adventure Pack/Other/Misc/Chest.png",        new Vector2Int(16, 16) },
            { "FishingFree/global.png",                                        new Vector2Int(16, 16) },
            { "FishingFree/global_free_recoloured.png",                        new Vector2Int(16, 16) },
        };

        // Extra sheets discovered by filename pattern (there are six of each character).
        static readonly (string suffix, Vector2Int cell)[] PatternSheets =
        {
            ("_fishingrod_animation_32x32.png", new Vector2Int(32, 32)),
            ("_idle_16px.png",                  new Vector2Int(16, 16)),
            ("_walk_16px.png",                  new Vector2Int(16, 16)),
            ("_4_sides_16px.png",               new Vector2Int(16, 16)),
            ("_Sword_32px.png",                 new Vector2Int(32, 32)),
        };

        const string ArtRoot = "Assets/Art";

        public static void Run()
        {
            try
            {
                var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
                var paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                                 .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                                 .OrderBy(p => p)
                                 .ToList();

                Debug.Log($"[SpriteImportSetup] {paths.Count} textures under {ArtRoot}");

                int sliced = 0, single = 0;
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var path in paths)
                    {
                        var cell = ResolveCell(path);
                        if (ApplyImportSettings(path, cell.HasValue))
                        {
                            if (cell.HasValue) sliced++; else single++;
                        }
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.Refresh();
                }

                // Slicing needs the importer already reimported as Multiple, so it runs in a second pass.
                int totalRects = 0;
                foreach (var path in paths)
                {
                    var cell = ResolveCell(path);
                    if (cell.HasValue)
                        totalRects += SliceGrid(path, cell.Value);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[SpriteImportSetup] Done. {sliced} sheets sliced into {totalRects} sprites, {single} single sprites.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SpriteImportSetup] Failed: {e}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Live-Editor entry point: same as Run() but scoped to one folder and never exits.</summary>
        public static void RunLive(string root)
        {
            var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { root })
                                     .Select(AssetDatabase.GUIDToAssetPath)
                                     .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                                     .OrderBy(p => p)
                                     .ToList();
            AssetDatabase.StartAssetEditing();
            try { foreach (var path in paths) ApplyImportSettings(path, ResolveCell(path).HasValue); }
            finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }

            int total = 0, sheets = 0;
            foreach (var path in paths)
            {
                var cell = ResolveCell(path);
                if (cell.HasValue) { total += SliceGrid(path, cell.Value); sheets++; }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SpriteImportSetup] {root}: {paths.Count} textures, {sheets} sheets sliced into {total} sprites.");
        }

        // The SpearFishing pack names its cell size in the file or folder ("Fish1 - 16x16/Orange.png",
        // "Chests-16x32.png"). Layer and emission-map sheets stay single sprites.
        const string SpearFishingRoot = "SpearFishing Assets Pack/";
        static readonly System.Text.RegularExpressions.Regex CellHint = new System.Text.RegularExpressions.Regex(@"(\d+)x(\d+)");

        static Vector2Int? ResolveCell(string assetPath)
        {
            var rel = assetPath.Substring(ArtRoot.Length + 1);
            if (Sheets.TryGetValue(rel, out var cell)) return cell;

            if (rel.StartsWith(SpearFishingRoot))
            {
                if (rel.Contains("/Layers/") || rel.Contains("/Emission Maps/")) return null;
                var segments = rel.Substring(SpearFishingRoot.Length).Split('/');
                // File name first, then the nearest folder.
                for (int i = segments.Length - 1; i >= 0; i--)
                {
                    var m = CellHint.Match(segments[i]);
                    if (m.Success) return new Vector2Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
                }
                return null;
            }

            var file = Path.GetFileName(assetPath);
            foreach (var (suffix, patternCell) in PatternSheets)
                if (file.EndsWith(suffix, StringComparison.Ordinal)) return patternCell;

            return null;
        }

        static bool ApplyImportSettings(string assetPath, bool multiple)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[SpriteImportSetup] Not a TextureImporter: {assetPath}");
                return false;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = true;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;   // avoids tight-mesh seams on tiles
            settings.spriteExtrude = 0;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return true;
        }

        /// <summary>Grid-slices top-left to bottom-right, naming each sprite "&lt;file&gt;_&lt;row&gt;_&lt;col&gt;" and dropping empty cells.</summary>
        static int SliceGrid(string assetPath, Vector2Int cell)
        {
            var importer = AssetImporter.GetAtPath(assetPath);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null)
            {
                Debug.LogError($"[SpriteImportSetup] No data provider for {assetPath}");
                return 0;
            }
            provider.InitSpriteEditorDataProvider();

            var editCapability = provider.GetDataProvider<ISpriteFrameEditCapability>();
            if (editCapability == null)
                throw new Exception($"Edit capability not supported by importer for {assetPath}. Operation aborted.");

            var capability = editCapability.GetEditCapability();
            if (!capability.HasCapability(EEditCapability.CreateAndDeleteSprite) ||
                !capability.HasCapability(EEditCapability.EditSpriteName) ||
                !capability.HasCapability(EEditCapability.EditSpriteRect))
                throw new Exception($"Importer does not support slicing for {assetPath}. Operation aborted.");

            var textureProvider = provider.GetDataProvider<ITextureDataProvider>();
            if (textureProvider == null)
                throw new Exception($"No texture data provider for {assetPath}. Operation aborted.");

            textureProvider.GetTextureActualWidthAndHeight(out var width, out var height);
            var readable = textureProvider.GetReadableTexture2D();
            if (readable == null)
            {
                Debug.LogError($"[SpriteImportSetup] Texture not readable: {assetPath}");
                return 0;
            }

            var baseName = Path.GetFileNameWithoutExtension(assetPath);
            int cols = width / cell.x;
            int rows = height / cell.y;
            var rects = new List<SpriteRect>();

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    // Unity texture space has its origin bottom-left; rows are counted from the top.
                    int x = c * cell.x;
                    int y = height - (r + 1) * cell.y;
                    if (IsEmpty(readable, x, y, cell.x, cell.y)) continue;

                    rects.Add(new SpriteRect
                    {
                        name = $"{baseName}_{r}_{c}",
                        spriteID = GUID.Generate(),
                        rect = new Rect(x, y, cell.x, cell.y),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        border = Vector4.zero,
                    });
                }
            }

            provider.SetSpriteRects(rects.ToArray());
            provider.Apply();
            ((AssetImporter)provider.targetObject).SaveAndReimport();

            Debug.Log($"[SpriteImportSetup] {baseName}: {cols}x{rows} grid of {cell.x}x{cell.y} -> {rects.Count} sprites");
            return rects.Count;
        }

        static bool IsEmpty(Texture2D tex, int x, int y, int w, int h)
        {
            if (x + w > tex.width || y + h > tex.height) return true;
            var pixels = tex.GetPixels(x, y, w, h);
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 0.01f) return false;
            return true;
        }
    }
}
