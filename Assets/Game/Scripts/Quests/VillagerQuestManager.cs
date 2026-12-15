using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The villagers' own errands: one three-step story each, asked for face to face and never
    /// expiring. Cô Tư's board stays the daily churn; this is the part of the island that remembers
    /// you. Progress is counted off the same event bus, and the whole thing rides in the save file
    /// as its own blob.
    /// </summary>
    public class VillagerQuestManager : MonoBehaviour, ISaveModule
    {
        public static VillagerQuestManager Instance { get; private set; }

        public enum Marker { None, Available, Ready }

        [Serializable]
        class Progress
        {
            public string villagerId;
            public int step;            // which step of the chain they are on
            public bool accepted;       // the player has taken it on
            public int count;           // progress towards the current step
        }

        [Serializable]
        class State
        {
            public List<Progress> villagers = new List<Progress>();
            public int stepsDone;
        }

        [Tooltip("Filled by the scene builder from VillagerQuestCatalog.")]
        public List<VillagerChain> chains = new List<VillagerChain>();

        State _state = new State();

        public string SaveKey => "villagerquests";

        /// <summary>Total steps handed in across every villager — the achievements watch this.</summary>
        public int StepsDone => _state.stepsDone;

        public event Action Changed;

        void Awake()
        {
            Instance = this;
            // GameManager.Awake may not have run yet (same GameObject), so Instance can still be null.
            var gm = GameManager.Instance != null ? GameManager.Instance : GetComponent<GameManager>();
            if (gm == null) gm = FindFirstObjectByType<GameManager>();
            gm?.RegisterSaveModule(this);
        }

        void Start()
        {
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.FishSold += OnFishSold;
            DiveSession.Finished += OnDiveFinished;
        }

        void OnDestroy()
        {
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.FishSold -= OnFishSold;
            DiveSession.Finished -= OnDiveFinished;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ lookup

        VillagerChain ChainOf(string villagerId)
        {
            foreach (var c in chains)
                if (c != null && c.villagerId == villagerId) return c;
            return null;
        }

        Progress ProgressOf(string villagerId)
        {
            foreach (var p in _state.villagers)
                if (p.villagerId == villagerId) return p;
            var fresh = new Progress { villagerId = villagerId };
            _state.villagers.Add(fresh);
            return fresh;
        }

        /// <summary>The step a villager is offering or waiting on, or null when their story is over.</summary>
        VillagerStep CurrentStep(string villagerId, out Progress progress)
        {
            progress = ProgressOf(villagerId);
            var chain = ChainOf(villagerId);
            if (chain == null || progress.step >= chain.steps.Length) return null;
            return chain.steps[progress.step];
        }

        bool Unlocked(VillagerStep step)
        {
            var gm = GameManager.Instance;
            if (gm == null) return false;
            return gm.Progress.BoatLevel >= step.requiresBoatLevel;
        }

        /// <summary>What to float above this villager's head right now.</summary>
        public Marker MarkerFor(string villagerId)
        {
            if (string.IsNullOrEmpty(villagerId)) return Marker.None;
            var step = CurrentStep(villagerId, out var progress);
            if (step == null || !Unlocked(step)) return Marker.None;
            if (!progress.accepted) return Marker.Available;
            return progress.count >= step.target ? Marker.Ready : Marker.None;
        }

        /// <summary>Describes every errand the player has taken on, for the quest board.</summary>
        public void CollectActive(List<(string who, string what, int have, int need)> into)
        {
            if (into == null) return;
            foreach (var p in _state.villagers)
            {
                if (!p.accepted) continue;
                var chain = ChainOf(p.villagerId);
                if (chain == null || p.step >= chain.steps.Length) continue;
                var step = chain.steps[p.step];
                into.Add((p.villagerId, Describe(step), Mathf.Min(p.count, step.target), step.target));
            }
        }

        // ------------------------------------------------------------------ talking

        /// <summary>
        /// Handles one chat. Returns true when the errand did the talking, false to let the villager
        /// fall back to small talk.
        /// </summary>
        public bool TryTalk(Npc npc)
        {
            if (npc == null || string.IsNullOrEmpty(npc.villagerId)) return false;

            var step = CurrentStep(npc.villagerId, out var progress);
            if (step == null)
            {
                var done = ChainOf(npc.villagerId);
                if (done != null && !string.IsNullOrEmpty(done.epilogue) && UnityEngine.Random.value < 0.5f)
                {
                    npc.Say(done.epilogue);
                    return true;
                }
                return false;
            }

            if (!Unlocked(step)) return false;       // not ready to ask yet — small talk instead

            if (!progress.accepted)
            {
                progress.accepted = true;
                progress.count = 0;
                npc.Say(step.request);
                Changed?.Invoke();
                return true;
            }

            if (progress.count < step.target)
            {
                npc.Say($"{step.remind} ({progress.count}/{step.target})");
                return true;
            }

            // Hand-in: pay, thank, and move the story on.
            GameManager.Instance.Progress.GrantCoins(step.rewardCoins);
            progress.step++;
            progress.accepted = false;
            progress.count = 0;
            _state.stepsDone++;
            npc.Say($"{step.thanks} (+{step.rewardCoins} xu)");
            Play("sfx_quest_done");
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ progress

        void OnFishLanded(FishSpecies species, float sizeCm, bool added)
        {
            if (species == null || !added || species.isJunk) return;
            var gm = GameManager.Instance;
            var zone = gm != null && gm.Player != null && ZoneManager.Instance != null
                ? ZoneManager.Instance.ZoneAt(gm.Player.transform.position)
                : Zone.Shore;
            var phase = gm != null && gm.Time != null ? gm.Time.Phase : DayPhase.Day;

            ForEachActive((step, progress) =>
            {
                switch (step.type)
                {
                    case QuestType.CatchSpecies:
                        if (!species.diveOnly && species.id == step.speciesId) progress.count++;
                        break;
                    case QuestType.CatchAnyN:
                        if (!species.diveOnly) progress.count++;
                        break;
                    case QuestType.CatchRarity:
                        if (!species.diveOnly && species.rarity == step.rarity) progress.count++;
                        break;
                    case QuestType.CatchInZone:
                        if (!species.diveOnly && zone == step.zone) progress.count++;
                        break;
                    case QuestType.CatchAtPhase:
                        if (!species.diveOnly && phase == step.phase) progress.count++;
                        break;
                    case QuestType.CatchBigger:
                        if (!species.diveOnly && sizeCm >= step.sizeCm) progress.count++;
                        break;
                    case QuestType.DiveCatch:
                        if (species.diveOnly) progress.count++;
                        break;
                    case QuestType.DiveSpecies:
                        if (species.diveOnly && species.id == step.speciesId) progress.count++;
                        break;
                }
            });
        }

        void OnFishSold(int coins, int count)
        {
            ForEachActive((step, progress) =>
            {
                if (step.type == QuestType.EarnCoins) progress.count += coins;
            });
        }

        void OnDiveFinished(int banked, int dropped, int coins)
        {
            int chests = DiveSession.TreasuresOpened;
            if (chests <= 0) return;
            ForEachActive((step, progress) =>
            {
                if (step.type == QuestType.DiveTreasure) progress.count += chests;
            });
        }

        /// <summary>Runs the action over every errand the player has actually taken on.</summary>
        void ForEachActive(Action<VillagerStep, Progress> action)
        {
            bool touched = false;
            foreach (var p in _state.villagers)
            {
                if (!p.accepted) continue;
                var chain = ChainOf(p.villagerId);
                if (chain == null || p.step >= chain.steps.Length) continue;
                var step = chain.steps[p.step];
                int before = p.count;
                action(step, p);
                if (p.count != before)
                {
                    touched = true;
                    if (before < step.target && p.count >= step.target)
                        GameManager.Instance?.ShowMessage($"Xong việc của {NameOf(p.villagerId)} — quay lại gặp họ nhé!");
                }
            }
            if (touched) Changed?.Invoke();
        }

        static string NameOf(string villagerId)
        {
            foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None))
                if (npc.villagerId == villagerId) return npc.displayName;
            return villagerId;
        }

        public static string Describe(VillagerStep step)
        {
            switch (step.type)
            {
                case QuestType.CatchSpecies: return $"Câu {step.target} con {SpeciesName(step.speciesId)}";
                case QuestType.CatchAnyN: return $"Câu {step.target} con cá";
                case QuestType.CatchRarity: return $"Câu {step.target} con loại {RarityName(step.rarity)}";
                case QuestType.CatchInZone: return $"Câu {step.target} con ở {ZoneManager.NameOf(step.zone)}";
                case QuestType.CatchAtPhase: return $"Câu {step.target} con lúc {PhaseName(step.phase)}";
                case QuestType.CatchBigger: return $"Câu một con dài từ {step.sizeCm:0} cm";
                case QuestType.EarnCoins: return $"Bán cá được {step.target} xu";
                case QuestType.DiveCatch: return $"Lặn bắn {step.target} con cá";
                case QuestType.DiveSpecies: return $"Lặn bắn {step.target} con {SpeciesName(step.speciesId)}";
                case QuestType.DiveTreasure: return $"Mở {step.target} rương dưới biển";
                default: return "Việc vặt";
            }
        }

        static string SpeciesName(string id)
        {
            var db = GameManager.Instance != null ? GameManager.Instance.FishDatabase : null;
            var species = db != null ? db.GetById(id) : null;
            return species != null ? species.displayName : id;
        }

        static string RarityName(Rarity r) => r switch
        {
            Rarity.Common => "thường",
            Rarity.Uncommon => "ít gặp",
            Rarity.Rare => "hiếm",
            _ => "huyền thoại",
        };

        static string PhaseName(DayPhase p) => p switch
        {
            DayPhase.Dawn => "sáng sớm",
            DayPhase.Day => "ban ngày",
            DayPhase.Dusk => "chiều tà",
            _ => "ban đêm",
        };

        static void Play(string sfx)
        {
            var type = Type.GetType("ChillCoast.AudioManager, Assembly-CSharp");
            type?.GetMethod("Play", new[] { typeof(string) })?.Invoke(null, new object[] { sfx });
        }

        // ------------------------------------------------------------------ save

        public string SaveToJson() => JsonUtility.ToJson(_state);

        public void LoadFromJson(string json)
        {
            _state = JsonUtility.FromJson<State>(json) ?? new State();
            _state.villagers ??= new List<Progress>();
            Changed?.Invoke();
        }

        public void ResetState()
        {
            _state = new State();
            Changed?.Invoke();
        }
    }
}
