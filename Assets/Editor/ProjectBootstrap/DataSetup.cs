using System;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Authors the fish roster and the upgrade catalog as assets.
    ///   -executeMethod ProjectBootstrap.DataSetup.Run
    /// </summary>
    public static class DataSetup
    {
        const string DataDir = "Assets/Game/Data";
        const string FishDir = "Assets/Game/Data/Fish";
        const string IconSheet = "Assets/Art/TinyCoastPack/Other/FishIcons_n_junk_16x16.png";
        /// <summary>Row 0 rods, row 1 baits, row 2 boats; the column is the level. See Tools/gen_gear.py.</summary>
        const string GearIconSheet = "Assets/Game/Art/Gear/gear_icons.png";

        readonly struct Entry
        {
            public readonly int Row, Col;
            public readonly string Id, Name;
            public readonly Rarity Rarity;
            public readonly int Value;
            public readonly float MinCm, MaxCm, Difficulty;
            public readonly Zone MinZone, MaxZone;
            public readonly string Time;      // "" = any; d=dawn, a=day, u=dusk, n=night
            public readonly bool Junk;
            /// <summary>Optional single-sprite asset used instead of the 16x16 icon sheet (Row/Col ignored).</summary>
            public readonly string IconPath;
            /// <summary>Optional sliced sheet the icon's Row/Col refer to instead of the 16x16 icon sheet.</summary>
            public readonly string IconSheet;

            // Diving: a side-view swim animation from the SpearFishing pack. SwimSheet == null means rod-only.
            public readonly string SwimSheet;
            public readonly int SwimRow;
            public readonly float SwimSpeed;
            public readonly int DiveHits;
            public readonly bool SwimFacesLeft;

            public Entry(int row, int col, string id, string name, Rarity rarity, int value,
                         float minCm, float maxCm, float difficulty, Zone minZone, Zone maxZone,
                         string time = "", bool junk = false, string iconPath = null, string iconSheet = null,
                         string swimSheet = null, int swimRow = 0, float swimSpeed = 1.5f, int diveHits = 1, bool swimFacesLeft = false)
            {
                Row = row; Col = col; Id = id; Name = name; Rarity = rarity; Value = value;
                MinCm = minCm; MaxCm = maxCm; Difficulty = difficulty;
                MinZone = minZone; MaxZone = maxZone; Time = time; Junk = junk; IconPath = iconPath; IconSheet = iconSheet;
                SwimSheet = swimSheet; SwimRow = swimRow; SwimSpeed = swimSpeed; DiveHits = diveHits; SwimFacesLeft = swimFacesLeft;
            }

            public bool DiveOnly => !string.IsNullOrEmpty(SwimSheet);
        }

        // ---------------------------------------------------------------- dive roster helpers

        const string SpearDir = "Assets/Art/SpearFishing Assets Pack/Sprites";
        /// <summary>18x18 journal icons for the pack's creatures (no frame, no background). Rows 8-11 are the fish.</summary>
        const string DiveIconSheet = SpearDir + "/Icons - 18x18/Icons - No Border.png";
        const string Fish1 = SpearDir + "/Fish1 - 16x16/";
        const string Fish2 = SpearDir + "/Fish2 - 32x16/";
        const string Fish3 = SpearDir + "/Fish3 - 32x16/";

        /// <summary>
        /// A dive-only species: met only with the harpoon, on the one island whose zone it names.
        /// Icon row/col index the 18x18 icon sheet; iconRow -1 uses the first swim frame instead.
        /// Difficulty only feeds the rod minigame, so it is derived from rarity for the record.
        /// </summary>
        static Entry Dive(int iconRow, int iconCol, string id, string name, Rarity rarity, int value,
                          float minCm, float maxCm, Zone zone, string swimSheet, int swimRow, float speed, int hits,
                          string time = "", bool facesLeft = false)
        {
            float difficulty = rarity switch { Rarity.Common => 0.25f, Rarity.Uncommon => 0.4f, Rarity.Rare => 0.6f, _ => 0.85f };
            return new Entry(iconRow, iconCol, id, name, rarity, value, minCm, maxCm, difficulty, zone, zone, time,
                             iconSheet: DiveIconSheet, swimSheet: swimSheet, swimRow: swimRow, swimSpeed: speed, diveHits: hits,
                             swimFacesLeft: facesLeft);
        }

        static readonly Entry[] Roster =
        {
            // --- Shore -------------------------------------------------------------------
            new Entry( 3, 0, "anchovy",    "Cá cơm",           Rarity.Common,     6,   6f,  14f, 0.10f, Zone.Shore,    Zone.Shallows),
            new Entry( 3, 1, "goby",       "Cá bống",          Rarity.Common,     8,   8f,  18f, 0.12f, Zone.Shore,    Zone.Shallows),
            new Entry( 4, 0, "mudskipper", "Cá kèo",           Rarity.Common,    10,  10f,  22f, 0.15f, Zone.Shore,    Zone.Shallows),
            new Entry( 4, 2, "mullet",     "Cá đối",           Rarity.Common,    12,  14f,  30f, 0.18f, Zone.Shore,    Zone.Reef),
            new Entry(15, 0, "starfish",   "Sao biển",         Rarity.Common,     9,   8f,  20f, 0.08f, Zone.Shore,    Zone.Reef),
            new Entry(17, 0, "shrimp",     "Tôm bạc",          Rarity.Common,    11,   4f,  12f, 0.20f, Zone.Shore,    Zone.Reef),
            new Entry(10, 0, "clownfish",  "Cá hề",            Rarity.Uncommon,  28,   6f,  13f, 0.30f, Zone.Shore,    Zone.Reef),
            new Entry(18, 0, "rockcrab",   "Cua đá",           Rarity.Uncommon,  34,  10f,  24f, 0.35f, Zone.Shore,    Zone.Reef),

            // --- Shallows ----------------------------------------------------------------
            new Entry( 5, 0, "seabass",    "Cá vược",          Rarity.Common,    20,  25f,  55f, 0.30f, Zone.Shallows, Zone.Reef),
            new Entry( 5, 2, "snapper",    "Cá hồng",          Rarity.Uncommon,  40,  22f,  48f, 0.38f, Zone.Shallows, Zone.DeepSea),
            new Entry( 6, 1, "needlefish", "Cá lìm kìm",       Rarity.Common,    16,  18f,  40f, 0.32f, Zone.Shallows, Zone.Reef),
            new Entry( 9, 0, "flounder",   "Cá bơn",           Rarity.Uncommon,  38,  20f,  46f, 0.28f, Zone.Shallows, Zone.DeepSea),
            new Entry(12, 0, "angelfish",  "Cá thần tiên",     Rarity.Uncommon,  44,   9f,  20f, 0.42f, Zone.Shallows, Zone.Reef),
            new Entry(13, 3, "butterfly",  "Cá bướm",          Rarity.Uncommon,  46,   8f,  18f, 0.45f, Zone.Shallows, Zone.Reef),
            new Entry(16, 0, "pufferfish", "Cá nóc vàng",      Rarity.Uncommon,  52,  12f,  28f, 0.48f, Zone.Shallows, Zone.DeepSea),
            new Entry(14, 0, "seahorse",   "Cá ngựa",          Rarity.Rare,     110,   5f,  14f, 0.55f, Zone.Shallows, Zone.Reef, "du"),
            new Entry(19, 0, "lobster",    "Tôm hùm",          Rarity.Rare,     140,  20f,  45f, 0.58f, Zone.Shallows, Zone.DeepSea, "un"),

            // --- Reef --------------------------------------------------------------------
            new Entry( 8, 0, "spinypuffer","Cá nóc gai",       Rarity.Uncommon,  60,  14f,  32f, 0.50f, Zone.Reef,     Zone.DeepSea),
            new Entry(11, 0, "marlinet",   "Cá kiếm nhỏ",      Rarity.Uncommon,  66,  35f,  80f, 0.55f, Zone.Reef,     Zone.DeepSea),
            new Entry(13, 0, "bluebutter", "Cá bướm xanh",     Rarity.Uncommon,  58,   9f,  19f, 0.47f, Zone.Reef,     Zone.DeepSea),
            new Entry(20, 0, "moray",      "Lươn biển",        Rarity.Uncommon,  72,  40f, 110f, 0.60f, Zone.Reef,     Zone.DeepSea, "un"),
            new Entry(21, 3, "urchin",     "Nhím biển",        Rarity.Uncommon,  55,   6f,  16f, 0.40f, Zone.Reef,     Zone.DeepSea),
            new Entry( 7, 0, "coelacanth", "Cá vây tay",       Rarity.Rare,     190,  50f, 140f, 0.68f, Zone.Reef,     Zone.DeepSea, "un"),
            new Entry(21, 1, "jellyfish",  "Sứa biển",         Rarity.Rare,     160,  12f,  40f, 0.52f, Zone.Reef,     Zone.DeepSea, "un"),
            new Entry(21, 2, "octopus",    "Bạch tuộc",        Rarity.Rare,     205,  30f,  90f, 0.70f, Zone.Reef,     Zone.DeepSea),
            new Entry(21, 4, "nautilus",   "Ốc anh vũ",        Rarity.Rare,     230,  10f,  26f, 0.62f, Zone.Reef,     Zone.DeepSea),

            // --- Deep sea ----------------------------------------------------------------
            new Entry( 5, 5, "tuna",       "Cá ngừ đại dương", Rarity.Rare,     260,  60f, 180f, 0.72f, Zone.DeepSea,  Zone.DeepSea),
            new Entry( 8, 5, "giantpuffer","Cá nóc khổng lồ",  Rarity.Rare,     240,  35f,  85f, 0.66f, Zone.DeepSea,  Zone.DeepSea),
            new Entry( 7, 5, "anglerfish", "Cá cần câu",       Rarity.Legendary,800,  25f,  70f, 0.85f, Zone.DeepSea,  Zone.DeepSea, "n"),
            new Entry(11, 5, "marlin",     "Cá cờ",            Rarity.Legendary,950, 120f, 320f, 0.92f, Zone.DeepSea,  Zone.DeepSea, "du"),
            new Entry(19, 5, "kinglobster","Tôm hùm hoàng đế", Rarity.Legendary,850,  35f,  70f, 0.80f, Zone.DeepSea,  Zone.DeepSea, "n"),
            new Entry(20, 5, "seaserpent", "Hải xà",           Rarity.Legendary,1100, 150f, 400f, 0.95f, Zone.DeepSea,  Zone.DeepSea, "n"),
            // The top jackpot: a hand-drawn 64x64 icon rather than a sheet cell.
            new Entry( 0, 0, "riftcrab",   "Cua Vực Thẳm",     Rarity.Legendary,1400,  90f, 220f, 0.90f, Zone.DeepSea,  Zone.DeepSea, "un",
                      iconPath: "Assets/Game/Art/fish_riftcrab_64x64.png"),

            // --- Dive only (harpoon; one island each) --------------------------------------
            // Values sit inside the same band as that zone's rod fish, so a good dive (3-6 fish plus
            // a chest or two) pays about what a rod trip to the same island does.
            // Sheets: Fish1 faces LEFT (flipX in the minigame); everything else faces right. Row 0 is the plain swim loop.
            Dive( 9, 2, "coral_orange",   "Cá san hô cam",   Rarity.Common,     14,   8f,  16f, Zone.Shallows, Fish1 + "Orange.png", 0, 1.6f, 1, facesLeft: true),
            Dive( 9, 4, "coral_pink",     "Cá san hô hồng",  Rarity.Common,     15,   8f,  16f, Zone.Shallows, Fish1 + "Pink.png",   0, 1.8f, 1, facesLeft: true),
            Dive(11, 1, "stripe_blue",    "Cá lam sọc",      Rarity.Uncommon,   36,  14f,  28f, Zone.Shallows, Fish2 + "Blue.png",   0, 2.2f, 1),
            Dive(10, 5, "stripe_green",   "Cá xanh rêu",     Rarity.Common,     22,  14f,  28f, Zone.Shallows, Fish2 + "Green.png",  0, 1.9f, 1),
            Dive(-1, 0, "dive_shrimp",    "Tôm he",          Rarity.Common,     18,   6f,  12f, Zone.Shallows, SpearDir + "/Shrimp - 16x32.png", 0, 1.2f, 1),   // no icon in the pack: first swim frame
            Dive(11, 0, "stripe_purple",  "Cá tím rạn",      Rarity.Uncommon,   48,  14f,  28f, Zone.Reef,     Fish2 + "Purple.png", 0, 2.4f, 1),
            Dive(10, 3, "rock_grey",      "Cá xám đá",       Rarity.Uncommon,   52,  20f,  40f, Zone.Reef,     Fish3 + "Grey.png",   0, 2.6f, 1),
            Dive(10, 1, "rock_red",       "Cá đỏ lửa",       Rarity.Rare,      120,  20f,  40f, Zone.Reef,     Fish3 + "Red.png",    0, 3.2f, 2),
            Dive( 9, 0, "dive_squid",     "Mực ống",         Rarity.Uncommon,   60,  15f,  35f, Zone.Reef,     SpearDir + "/Squid - 32x16.png", 0, 2.0f, 1),
            Dive(10, 4, "deep_orange",    "Cá cam vực",      Rarity.Uncommon,   80,  16f,  32f, Zone.DeepSea,  Fish2 + "Orange.png", 0, 2.6f, 1),
            Dive(10, 2, "rock_blue",      "Cá lam biển sâu", Rarity.Rare,      150,  22f,  44f, Zone.DeepSea,  Fish3 + "Blue.png",   0, 3.4f, 2),
            Dive( 8, 1, "dive_swordfish", "Cá kiếm bạc",     Rarity.Legendary, 900, 120f, 260f, Zone.DeepSea,  SpearDir + "/SwordFish - 48x32/SwordFish.png", 0, 4.5f, 3, "un"),
            Dive( 8, 3, "dive_sawshark",  "Cá cưa",          Rarity.Legendary,1000, 130f, 280f, Zone.DeepSea,  SpearDir + "/SawShark - 48x32/SawShark.png",   0, 3.8f, 3, "n"),

            // --- Junk --------------------------------------------------------------------
            new Entry( 0, 0, "pebble",     "Hòn cuội",         Rarity.Common,     1,   3f,   9f, 0.10f, Zone.Shore,    Zone.DeepSea, "", true),
            new Entry( 1, 0, "oldboot",    "Giày rách",        Rarity.Common,     2,  20f,  30f, 0.14f, Zone.Shore,    Zone.DeepSea, "", true),
            new Entry( 1, 1, "trashcan",   "Thùng rác cũ",     Rarity.Common,     3,  30f,  50f, 0.16f, Zone.Shore,    Zone.DeepSea, "", true),
            new Entry( 1, 3, "oldanchor",  "Mỏ neo gỉ",        Rarity.Common,     5,  40f,  70f, 0.22f, Zone.Shallows, Zone.DeepSea, "", true),
            new Entry( 0, 4, "seaweed",    "Rong biển",        Rarity.Common,     2,  10f,  40f, 0.10f, Zone.Shore,    Zone.DeepSea, "", true),
        };

        /// <summary>Batch-mode entry point: does the work then quits with a status code.</summary>
        public static void Run()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[DataSetup] Failed: {e}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Entry point for a live Editor — never calls Exit.</summary>
        public static void Build()
        {
            EnsureFolder("Assets/Game", "Data");
            EnsureFolder(DataDir, "Fish");

            var icons = AssetDatabase.LoadAllAssetsAtPath(IconSheet).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (icons.Count == 0) throw new Exception($"No sprites in {IconSheet} — run SpriteImportSetup first.");
            var sheets = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, Sprite>>();

            var db = LoadOrCreate<FishDatabase>($"{DataDir}/FishDatabase.asset");
            db.species.Clear();

            foreach (var e in Roster)
            {
                Sprite icon;
                if (!string.IsNullOrEmpty(e.IconPath))
                {
                    icon = AssetDatabase.LoadAssetAtPath<Sprite>(e.IconPath);
                    if (icon == null)
                    {
                        Debug.LogWarning($"[DataSetup] Missing icon {e.IconPath} for {e.Id} — skipped.");
                        continue;
                    }
                }
                else if (e.DiveOnly && e.Row < 0)
                {
                    icon = null;   // filled in from the swim frames below
                }
                else
                {
                    var sheet = string.IsNullOrEmpty(e.IconSheet) ? icons : Sheet(sheets, e.IconSheet);
                    string file = string.IsNullOrEmpty(e.IconSheet) ? "FishIcons_n_junk_16x16" : System.IO.Path.GetFileNameWithoutExtension(e.IconSheet);
                    string spriteName = $"{file}_{e.Row}_{e.Col}";
                    if (!sheet.TryGetValue(spriteName, out icon))
                    {
                        Debug.LogWarning($"[DataSetup] Missing sprite {spriteName} for {e.Id} — skipped.");
                        continue;
                    }
                }

                // Dive fish: one row of the swim sheet, in column order. Rod fish get an empty array.
                Sprite[] swimFrames = System.Array.Empty<Sprite>();
                if (e.DiveOnly)
                {
                    swimFrames = SwimRow(sheets, e.SwimSheet, e.SwimRow);
                    if (swimFrames.Length < 2)
                    {
                        Debug.LogWarning($"[DataSetup] {e.SwimSheet} row {e.SwimRow} has {swimFrames.Length} frames for {e.Id} — skipped.");
                        continue;
                    }
                    if (icon == null) icon = swimFrames[0];
                }

                var fish = LoadOrCreate<FishSpecies>($"{FishDir}/Fish_{e.Id}.asset");
                fish.id = e.Id;
                fish.displayName = e.Name;
                fish.icon = icon;
                fish.rarity = e.Rarity;
                fish.baseValue = e.Value;
                fish.sizeRange = new Vector2(e.MinCm, e.MaxCm);
                fish.difficulty = e.Difficulty;
                fish.minZone = e.MinZone;
                fish.maxZone = e.MaxZone;
                fish.dawn = e.Time.Contains('d');
                fish.day = e.Time.Contains('a');
                fish.dusk = e.Time.Contains('u');
                fish.night = e.Time.Contains('n');
                fish.isJunk = e.Junk;
                fish.diveOnly = e.DiveOnly;
                fish.swimFrames = swimFrames;
                fish.swimSpeed = e.SwimSpeed;
                fish.diveHits = Mathf.Max(1, e.DiveHits);
                fish.swimFacesLeft = e.SwimFacesLeft;
                EditorUtility.SetDirty(fish);

                db.species.Add(fish);
            }
            EditorUtility.SetDirty(db);

            BuildCatalog();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[DataSetup] {db.species.Count} species written.");
        }

        static void BuildCatalog()
        {
            var cat = LoadOrCreate<UpgradeCatalog>($"{DataDir}/UpgradeCatalog.asset");
            var gear = AssetDatabase.LoadAllAssetsAtPath(GearIconSheet).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (gear.Count == 0)
                Debug.LogWarning($"[DataSetup] No sprites in {GearIconSheet} — run Tools/gen_gear.py, then Chill Coast/Reimport Sprites.");

            Sprite GearIcon(int row, int level)
            {
                gear.TryGetValue($"gear_icons_{row}_{level}", out var sprite);
                return sprite;
            }

            // Prices are tuned by LogicTests.EconomySimulation (bait1 -> rod1 -> boat1 -> ...):
            // first upgrade in ~1 min, the first boat in ~6 min, everything in ~35 min of efficient play.
            cat.rods = new[]
            {
                new RodTier { displayName = "Cần tre",           price = 0,    castRange = 3, catchBarSize = 0.22f },
                new RodTier { displayName = "Cần sợi thủy tinh", price = 120,  castRange = 4, catchBarSize = 0.26f },
                new RodTier { displayName = "Cần carbon",        price = 450,  castRange = 5, catchBarSize = 0.31f },
                new RodTier { displayName = "Cần huyền thoại",   price = 1500, castRange = 7, catchBarSize = 0.37f },
            };

            cat.baits = new[]
            {
                new BaitTier { displayName = "Không mồi",     price = 0,    waitBonus = 0f,   luck = 0f },
                new BaitTier { displayName = "Giun đất",      price = 60,   waitBonus = 0.8f, luck = 0.3f },
                new BaitTier { displayName = "Tôm mồi",       price = 300,  waitBonus = 1.6f, luck = 0.8f },
                new BaitTier { displayName = "Mồi phát sáng", price = 1000, waitBonus = 2.4f, luck = 1.6f },
            };

            cat.boats = new[]
            {
                new BoatTier { displayName = "Bè tre",         price = 0,    maxZone = Zone.Shore,    speed = 3.2f },
                new BoatTier { displayName = "Xuồng gỗ",       price = 260,  maxZone = Zone.Shallows, speed = 4.0f },
                new BoatTier { displayName = "Thuyền buồm",    price = 1100, maxZone = Zone.Reef,     speed = 4.8f },
                new BoatTier { displayName = "Tàu viễn dương", price = 3000, maxZone = Zone.DeepSea,  speed = 5.6f },
            };

            for (int i = 0; i < cat.rods.Length; i++) cat.rods[i].icon = GearIcon(0, i);
            for (int i = 0; i < cat.baits.Length; i++) cat.baits[i].icon = GearIcon(1, i);
            for (int i = 0; i < cat.boats.Length; i++) cat.boats[i].icon = GearIcon(2, i);

            EditorUtility.SetDirty(cat);
        }

        /// <summary>Loads (once per Build) every sprite of a sliced sheet, keyed by name.</summary>
        static System.Collections.Generic.Dictionary<string, Sprite> Sheet(
            System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, Sprite>> cache, string path)
        {
            if (cache.TryGetValue(path, out var sprites)) return sprites;
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) Debug.LogWarning($"[DataSetup] No sliced sprites in {path} — run SpriteImportSetup first.");
            cache[path] = sprites;
            return sprites;
        }

        /// <summary>One row of a grid-sliced sheet ("&lt;file&gt;_&lt;row&gt;_&lt;col&gt;"), ordered by column.</summary>
        static Sprite[] SwimRow(
            System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, Sprite>> cache, string path, int row)
        {
            var sprites = Sheet(cache, path);
            string prefix = $"{System.IO.Path.GetFileNameWithoutExtension(path)}_{row}_";
            return sprites.Values
                .Where(s => s.name.StartsWith(prefix, StringComparison.Ordinal))
                .Select(s => (sprite: s, col: int.TryParse(s.name.Substring(prefix.Length), out var c) ? c : int.MaxValue))
                .Where(p => p.col != int.MaxValue)
                .OrderBy(p => p.col)
                .Select(p => p.sprite)
                .ToArray();
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
