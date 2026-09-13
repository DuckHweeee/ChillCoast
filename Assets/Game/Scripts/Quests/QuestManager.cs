using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Cô Tư's daily board: three quests a day, rolled from (day, world seed) so a reload shows the
    /// same board. Listens to the event bus for progress, pays out the moment a quest completes,
    /// and rolls a fresh board when the day turns.
    /// </summary>
    public class QuestManager : MonoBehaviour, ISaveModule
    {
        public static QuestManager Instance { get; private set; }

        /// <summary>Fixed world seed; combined with the day number to roll each board.</summary>
        public const int WorldSeed = 20260911;

        [Serializable]
        class State
        {
            public int day;
            public int completedTotal;
            public List<QuestDefinition> quests = new List<QuestDefinition>();
        }

        State _state = new State();

        /// <summary>Today's board, in display order.</summary>
        public List<QuestDefinition> Active => _state.quests;
        public int BoardDay => _state.day;
        /// <summary>Quests completed over the whole run (feeds achievements).</summary>
        public int CompletedTotal => _state.completedTotal;

        public int CompletedToday
        {
            get
            {
                int n = 0;
                foreach (var q in _state.quests) if (q.completed) n++;
                return n;
            }
        }

        /// <summary>Board or progress changed — UI refreshes on this.</summary>
        public event Action Changed;
        /// <summary>A quest just completed (reward already paid).</summary>
        public event Action<QuestDefinition> QuestCompleted;

        public string SaveKey => "quests";

        void Awake()
        {
            Instance = this;
            // GameManager.Awake may not have run yet (same GameObject); its module list is safe to touch early.
            var gm = GameManager.Instance != null ? GameManager.Instance : GetComponent<GameManager>();
            if (gm == null) gm = FindFirstObjectByType<GameManager>();
            gm?.RegisterSaveModule(this);
        }

        void Start()
        {
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.FishSold += OnFishSold;
            DiveSession.Finished += OnDiveFinished;
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.DayChanged += OnDayChanged;
        }

        void OnDestroy()
        {
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.FishSold -= OnFishSold;
            DiveSession.Finished -= OnDiveFinished;
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.DayChanged -= OnDayChanged;
            if (Instance == this) Instance = null;
        }

        // ----------------------------------------------------------------- board

        int CurrentDay
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && gm.Time != null ? gm.Time.day : 1;
            }
        }

        /// <summary>Rolls the board for a day using the player's current reach. Old quests are dropped.</summary>
        public void RegenerateBoard(int day)
        {
            var gm = GameManager.Instance;
            var db = gm != null ? gm.FishDatabase : null;
            var maxZone = Zone.Shore;
            int discovered = 0;
            if (gm != null)
            {
                if (gm.Catalog != null && gm.Catalog.boats != null && gm.Catalog.boats.Length > 0)
                    maxZone = gm.Catalog.Boat(gm.Progress.BoatLevel).maxZone;
                discovered = gm.Progress.Discovered.Count;
            }

            _state.day = day;
            _state.quests = QuestGenerator.Generate(day, WorldSeed, db, maxZone, discovered);
            Changed?.Invoke();
        }

        void OnDayChanged(int day) => RegenerateBoard(day);

        // ----------------------------------------------------------------- progress

        void OnFishLanded(FishSpecies species, float sizeCm, bool added)
        {
            if (!added || species == null) return;
            var gm = GameManager.Instance;
            bool any = false;

            foreach (var q in _state.quests)
            {
                if (q.completed) continue;
                int before = q.progress;

                switch (q.type)
                {
                    case QuestType.CatchSpecies:
                        if (species.id == q.speciesId) q.progress++;
                        break;
                    case QuestType.CatchRarity:
                        if (!species.isJunk && species.rarity == q.rarity) q.progress++;
                        break;
                    case QuestType.CatchAnyN:
                        if (!species.isJunk) q.progress++;
                        break;
                    case QuestType.CatchInZone:
                        if (!species.isJunk && CurrentZone() == q.zone) q.progress++;
                        break;
                    case QuestType.CatchAtPhase:
                        if (!species.isJunk && gm != null && gm.Time != null && gm.Time.Phase == q.phase) q.progress++;
                        break;
                    case QuestType.CatchBigger:
                        if (!species.isJunk && sizeCm >= q.sizeCm) q.progress = q.target;
                        break;
                    case QuestType.DiveCatch:
                        if (species.diveOnly) q.progress++;
                        break;
                    case QuestType.DiveSpecies:
                        if (species.diveOnly && species.id == q.speciesId) q.progress++;
                        break;
                }

                if (q.progress != before)
                {
                    any = true;
                    if (q.progress >= q.target) Complete(q);
                }
            }

            if (any) Changed?.Invoke();
        }

        void OnFishSold(int coins, int count)
        {
            bool any = false;
            foreach (var q in _state.quests)
            {
                if (q.completed || q.type != QuestType.EarnCoins) continue;
                q.progress += coins;
                any = true;
                if (q.progress >= q.target) Complete(q);
            }
            if (any) Changed?.Invoke();
        }

        /// <summary>Chests are only known once the diver surfaces; DiveSession reports them then.</summary>
        void OnDiveFinished(int banked, int dropped, int coins)
        {
            int chests = DiveSession.TreasuresOpened;
            if (chests <= 0) return;
            bool any = false;
            foreach (var q in _state.quests)
            {
                if (q.completed || q.type != QuestType.DiveTreasure) continue;
                q.progress += chests;
                any = true;
                if (q.progress >= q.target) Complete(q);
            }
            if (any) Changed?.Invoke();
        }

        void Complete(QuestDefinition q)
        {
            q.progress = q.target;
            q.completed = true;
            q.claimed = true;   // paid out immediately — no claim step for the demo
            _state.completedTotal++;

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.Progress.GrantCoins(q.rewardCoins);
                gm.ShowMessage($"Hoàn thành: {q.title}! (+{q.rewardCoins} xu)");
            }
            FeatureBridge.PlaySfx("sfx_quest_done");
            QuestCompleted?.Invoke(q);
        }

        static Zone CurrentZone()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null || ZoneManager.Instance == null) return Zone.Shore;
            return ZoneManager.Instance.ZoneAt(gm.Player.transform.position);
        }

        // ----------------------------------------------------------------- save

        public string SaveToJson() => JsonUtility.ToJson(_state);

        public void LoadFromJson(string json)
        {
            var loaded = JsonUtility.FromJson<State>(json);
            if (loaded == null || loaded.quests == null) { ResetState(); return; }
            _state = loaded;
            // The clock is restored before modules load, so a stale board just gets re-rolled.
            if (_state.day != CurrentDay) RegenerateBoard(CurrentDay);
            else Changed?.Invoke();
        }

        public void ResetState()
        {
            _state = new State();
            RegenerateBoard(CurrentDay);
        }
    }
}
