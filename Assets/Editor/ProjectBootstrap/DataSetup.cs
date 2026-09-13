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

            public Entry(int row, int col, string id, string name, Rarity rarity, int value,
                         float minCm, float maxCm, float difficulty, Zone minZone, Zone maxZone,
                         string time = "", bool junk = false, string iconPath = null)
            {
                Row = row; Col = col; Id = id; Name = name; Rarity = rarity; Value = value;
                MinCm = minCm; MaxCm = maxCm; Difficulty = difficulty;
                MinZone = minZone; MaxZone = maxZone; Time = time; Junk = junk; IconPath = iconPath;
            }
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
                else
                {
                    string spriteName = $"FishIcons_n_junk_16x16_{e.Row}_{e.Col}";
                    if (!icons.TryGetValue(spriteName, out icon))
                    {
                        Debug.LogWarning($"[DataSetup] Missing sprite {spriteName} for {e.Id} — skipped.");
                        continue;
                    }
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

            EditorUtility.SetDirty(cat);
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
