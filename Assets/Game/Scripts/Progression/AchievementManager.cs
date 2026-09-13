using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>One achievement: what it is called, what it needs, what it pays.</summary>
    public sealed class AchievementDef
    {
        public string Id;
        public string Title;
        public string Description;
        public int Reward;
        public Func<AchievementManager, bool> Condition;

        public AchievementDef(string id, string title, string description, int reward, Func<AchievementManager, bool> condition)
        {
            Id = id; Title = title; Description = description; Reward = reward; Condition = condition;
        }
    }

    /// <summary>
    /// Tracks run-wide counters (fish landed, coins sold, zones visited…) off the event bus and
    /// unlocks achievements from a static table. Unlocks pay out immediately and show a toast.
    /// </summary>
    public class AchievementManager : MonoBehaviour, ISaveModule
    {
        public static AchievementManager Instance { get; private set; }

        [Serializable]
        public class Counters
        {
            public int fishCaught;          // non-junk fish added to the hold
            public int coinsFromSales;
            public float biggestCm;
            public bool caughtNight;
            public bool boarded;
            public bool boughtRod, boughtBait, boughtBoat;
            public bool maxedAnyUpgrade;
            public bool gotUncommon, gotRare, gotLegendary;
            public List<int> zonesVisited = new List<int>();
            public int questsCompleted;
            public int dives;               // dives finished (surfaced or not)
            public int diveFish;            // dive-only fish banked
            public int chestsOpened;
            public float longestSafeDive;   // seconds underwater on the longest dive that did not run out of air
            public List<string> unlocked = new List<string>();
        }

        Counters _c = new Counters();

        /// <summary>Live counters — read-only for UI.</summary>
        public Counters State => _c;

        /// <summary>Fired after an achievement unlocked and its reward was paid.</summary>
        public event Action<AchievementDef> Unlocked;
        /// <summary>Any counter or unlock changed.</summary>
        public event Action Changed;

        public string SaveKey => "achievements";

        // ----------------------------------------------------------------- table

        static int NonJunkSpecies()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.FishDatabase == null) return 0;
            int n = 0;
            foreach (var s in gm.FishDatabase.species) if (s != null && !s.isJunk) n++;
            return n;
        }

        static int Discovered() => GameManager.Instance != null ? GameManager.Instance.Progress.Discovered.Count : 0;

        public static readonly AchievementDef[] Table =
        {
            new AchievementDef("first_catch",  "Con đầu tiên",       "Câu được con cá đầu tiên.",             20,  m => m._c.fishCaught >= 1),
            new AchievementDef("fish_10",      "Tay câu tập sự",     "Câu được 10 con cá.",                   40,  m => m._c.fishCaught >= 10),
            new AchievementDef("fish_50",      "Ngư dân thực thụ",   "Câu được 50 con cá.",                   120, m => m._c.fishCaught >= 50),
            new AchievementDef("fish_150",     "Huyền thoại bến cá", "Câu được 150 con cá.",                  300, m => m._c.fishCaught >= 150),
            new AchievementDef("first_uncommon","Có gì lạ lạ",       "Câu được một con hạng hiếm vừa.",       30,  m => m._c.gotUncommon),
            new AchievementDef("first_rare",   "Của hiếm",           "Câu được một con hạng hiếm.",           80,  m => m._c.gotRare),
            new AchievementDef("first_legend", "Chuyện kể bên bếp",  "Câu được một con huyền thoại.",         250, m => m._c.gotLegendary),
            new AchievementDef("sold_500",     "Buôn may bán đắt",   "Bán cá được tổng cộng 500 xu.",         50,  m => m._c.coinsFromSales >= 500),
            new AchievementDef("sold_2500",    "Ông chủ nhỏ",        "Bán cá được tổng cộng 2500 xu.",        200, m => m._c.coinsFromSales >= 2500),
            new AchievementDef("all_upgrades", "Sắm sửa đủ bộ",      "Mua mỗi loại nâng cấp ít nhất một lần.",60,  m => m._c.boughtRod && m._c.boughtBait && m._c.boughtBoat),
            new AchievementDef("max_upgrade",  "Đồ xịn nhất",        "Nâng một món đồ lên mức tối đa.",       150, m => m._c.maxedAnyUpgrade),
            new AchievementDef("boarded",      "Ra khơi",            "Lên thuyền lần đầu.",                   20,  m => m._c.boarded),
            new AchievementDef("all_zones",    "Đi khắp vùng biển",  "Ghé thăm cả bốn vùng biển.",            120, m => m._c.zonesVisited.Count >= 4),
            new AchievementDef("journal_10",   "Sổ tay dày lên",     "Sưu tầm 10 loài cá.",                   60,  m => Discovered() >= 10),
            new AchievementDef("journal_20",   "Nhà sưu tầm",        "Sưu tầm 20 loài cá.",                   150, m => Discovered() >= 20),
            new AchievementDef("journal_all",  "Sổ tay hoàn chỉnh",  "Sưu tầm đủ mọi loài cá.",               400, m => NonJunkSpecies() > 0 && Discovered() >= NonJunkSpecies()),
            new AchievementDef("big_100",      "Cá khủng",           "Câu được một con dài từ 100 cm.",       100, m => m._c.biggestCm >= 100f),
            new AchievementDef("night_catch",  "Cú đêm",             "Câu được cá lúc ban đêm.",              30,  m => m._c.caughtNight),
            new AchievementDef("quests_5",     "Người quen của cô Tư","Hoàn thành 5 nhiệm vụ.",               100, m => m._c.questsCompleted >= 5),
            new AchievementDef("first_dive",   "Thợ lặn tập sự",     "Lặn xuống biển lần đầu.",               30,  m => m._c.dives >= 1),
            new AchievementDef("chests_5",     "Kho báu dưới đáy",   "Mở 5 rương dưới đáy biển.",             120, m => m._c.chestsOpened >= 5),
            new AchievementDef("spear_30",     "Vua săn lao",        "Đâm lao được 30 con cá.",               200, m => m._c.diveFish >= 30),
            new AchievementDef("breath_60",    "Nín thở",            "Lặn liền 60 giây mà không hết hơi.",    80,  m => m._c.longestSafeDive >= 60f),
        };

        public bool IsUnlocked(string id) => _c.unlocked.Contains(id);

        public int UnlockedCount => _c.unlocked.Count;

        // ----------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            var gm = GameManager.Instance != null ? GameManager.Instance : GetComponent<GameManager>();
            if (gm == null) gm = FindFirstObjectByType<GameManager>();
            gm?.RegisterSaveModule(this);
        }

        void Start()
        {
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.FishSold += OnFishSold;
            GameEvents.UpgradePurchased += OnUpgrade;
            GameEvents.Boarded += OnBoarded;
            GameEvents.ZoneEntered += OnZone;
            DiveSession.Finished += OnDiveFinished;
            if (QuestManager.Instance != null) QuestManager.Instance.QuestCompleted += OnQuestCompleted;
        }

        void OnDestroy()
        {
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.FishSold -= OnFishSold;
            GameEvents.UpgradePurchased -= OnUpgrade;
            GameEvents.Boarded -= OnBoarded;
            GameEvents.ZoneEntered -= OnZone;
            DiveSession.Finished -= OnDiveFinished;
            if (QuestManager.Instance != null) QuestManager.Instance.QuestCompleted -= OnQuestCompleted;
            if (Instance == this) Instance = null;
        }

        // ----------------------------------------------------------------- counters

        void OnFishLanded(FishSpecies species, float sizeCm, bool added)
        {
            if (!added || species == null || species.isJunk) return;
            _c.fishCaught++;
            if (species.diveOnly) _c.diveFish++;
            if (sizeCm > _c.biggestCm) _c.biggestCm = sizeCm;
            switch (species.rarity)
            {
                case Rarity.Uncommon: _c.gotUncommon = true; break;
                case Rarity.Rare: _c.gotRare = true; break;
                case Rarity.Legendary: _c.gotLegendary = true; break;
            }
            var gm = GameManager.Instance;
            if (gm != null && gm.Time != null && gm.Time.Phase == DayPhase.Night) _c.caughtNight = true;
            Evaluate();
        }

        void OnFishSold(int coins, int count)
        {
            _c.coinsFromSales += Mathf.Max(0, coins);
            Evaluate();
        }

        void OnUpgrade(string kind, int level)
        {
            var gm = GameManager.Instance;
            var cat = gm != null ? gm.Catalog : null;
            switch (kind)
            {
                case "rod":  _c.boughtRod = true;  if (cat != null && level >= cat.MaxRod) _c.maxedAnyUpgrade = true; break;
                case "bait": _c.boughtBait = true; if (cat != null && level >= cat.MaxBait) _c.maxedAnyUpgrade = true; break;
                case "boat": _c.boughtBoat = true; if (cat != null && level >= cat.MaxBoat) _c.maxedAnyUpgrade = true; break;
            }
            Evaluate();
        }

        void OnBoarded()
        {
            _c.boarded = true;
            Evaluate();
        }

        void OnZone(Zone zone)
        {
            if (!_c.zonesVisited.Contains((int)zone)) _c.zonesVisited.Add((int)zone);
            Evaluate();
        }

        void OnQuestCompleted(QuestDefinition q)
        {
            _c.questsCompleted++;
            Evaluate();
        }

        /// <summary>Raised on the overworld side once a dive's loot is banked (fish already counted via FishLanded).</summary>
        void OnDiveFinished(int banked, int dropped, int coins)
        {
            _c.dives++;
            _c.chestsOpened += Mathf.Max(0, DiveSession.TreasuresOpened);
            if (!DiveSession.Drowned && DiveSession.SecondsUnderwater > _c.longestSafeDive)
                _c.longestSafeDive = DiveSession.SecondsUnderwater;
            Evaluate();
        }

        /// <summary>Unlocks everything whose condition now holds. Safe to call often.</summary>
        public void Evaluate()
        {
            foreach (var def in Table)
            {
                if (_c.unlocked.Contains(def.Id)) continue;
                bool ok;
                try { ok = def.Condition(this); }
                catch (Exception e) { Debug.LogWarning($"[Achievements] '{def.Id}' check failed: {e.Message}"); continue; }
                if (ok) Unlock(def);
            }
            Changed?.Invoke();
        }

        void Unlock(AchievementDef def)
        {
            _c.unlocked.Add(def.Id);
            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.Progress.GrantCoins(def.Reward);
                gm.ShowMessage($"Thành tựu: {def.Title} (+{def.Reward} xu)");
            }
            FeatureBridge.PlaySfx("sfx_achievement");
            Unlocked?.Invoke(def);
        }

        // ----------------------------------------------------------------- save

        public string SaveToJson() => JsonUtility.ToJson(_c);

        public void LoadFromJson(string json)
        {
            var loaded = JsonUtility.FromJson<Counters>(json);
            _c = loaded ?? new Counters();
            if (_c.unlocked == null) _c.unlocked = new List<string>();
            if (_c.zonesVisited == null) _c.zonesVisited = new List<int>();
            Changed?.Invoke();
        }

        public void ResetState()
        {
            _c = new Counters();
            Changed?.Invoke();
        }
    }
}
