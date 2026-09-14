using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// "Bảng nhiệm vụ" — the overlay listing today's three quests, plus the small HUD hint.
    /// Lives on an always-active holder so the Q hotkey works while the overlay itself is hidden.
    /// </summary>
    public class QuestPanel : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public Text title;
            public Text description;
            public Text progressText;
            public Text reward;
            public Text state;
            public Image fill;
        }

        [Tooltip("The scrim + card that UIManager toggles.")]
        public GameObject root;
        public Text title;
        public Row[] rows = new Row[0];
        [Tooltip("Small HUD line under the zone label: 'Nhiệm vụ: 1/3'.")]
        public Text hudHint;

        [Header("Villager errands")]
        [Tooltip("Heading above the villagers' own errands.")]
        public Text villagerHeading;
        [Tooltip("One line per errand the player has taken on.")]
        public Text[] villagerRows = new Text[0];

        public Color doneColor = new Color(0.55f, 0.85f, 0.45f);
        public Color todoColor = new Color(0.95f, 0.87f, 0.55f);

        bool _registered;

        void Start()
        {
            Register();
            if (QuestManager.Instance != null) QuestManager.Instance.Changed += Refresh;
            if (VillagerQuestManager.Instance != null) VillagerQuestManager.Instance.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (QuestManager.Instance != null) QuestManager.Instance.Changed -= Refresh;
            if (VillagerQuestManager.Instance != null) VillagerQuestManager.Instance.Changed -= Refresh;
        }

        void Register()
        {
            if (_registered || root == null || UIManager.Instance == null) return;
            UIManager.Instance.RegisterPanel(root);
            root.SetActive(false);
            _registered = true;
        }

        void Update()
        {
            // Hotkey exception: GameInput is owned elsewhere, so Q / pad LB is read here for now.
            bool pressed = Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4);
            if (!pressed) return;

            var gm = GameManager.Instance;
            if (gm == null || UIManager.Instance == null || root == null) return;

            if (root.activeSelf) UIManager.Instance.CloseAllAndResume();
            else if (!gm.UIBlocking) Open();
        }

        /// <summary>Wired to cô Tư's Interactable and the Q hotkey.</summary>
        public void Open()
        {
            if (root == null || UIManager.Instance == null) return;
            Register();
            Refresh();
            UIManager.Instance.OpenPanel(root, "quests");
        }

        public void Refresh()
        {
            var qm = QuestManager.Instance;
            if (qm == null) return;

            if (title != null) title.text = $"Bảng nhiệm vụ — Ngày {qm.BoardDay}";
            if (hudHint != null) hudHint.text = $"Nhiệm vụ: {qm.CompletedToday}/{qm.Active.Count}";

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                bool has = i < qm.Active.Count;
                var q = has ? qm.Active[i] : null;

                if (row.title != null) row.title.text = has ? q.title : "";
                if (row.description != null) row.description.text = has ? q.description : "";
                if (row.reward != null) row.reward.text = has ? $"+{q.rewardCoins} xu" : "";
                if (row.progressText != null) row.progressText.text = has ? $"{Mathf.Min(q.progress, q.target)}/{q.target}" : "";
                if (row.state != null)
                {
                    row.state.text = has && q.completed ? "Xong!" : "";
                    row.state.color = doneColor;
                }
                if (row.fill != null)
                {
                    row.fill.fillAmount = has ? q.Ratio : 0f;
                    row.fill.color = has && q.completed ? doneColor : todoColor;
                }
                if (row.title != null) row.title.color = has && q.completed ? doneColor : Color.white;
            }

            RefreshVillagerErrands();
        }

        static readonly List<(string who, string what, int have, int need)> _errands =
            new List<(string, string, int, int)>();

        /// <summary>The villagers' own errands, listed under the daily board so both live in one place.</summary>
        void RefreshVillagerErrands()
        {
            if (villagerRows == null || villagerRows.Length == 0) return;

            _errands.Clear();
            VillagerQuestManager.Instance?.CollectActive(_errands);

            if (villagerHeading != null)
                villagerHeading.text = _errands.Count > 0
                    ? "Nhiệm vụ dân làng"
                    : "Nhiệm vụ dân làng — đi nói chuyện với người có dấu !";

            for (int i = 0; i < villagerRows.Length; i++)
            {
                var line = villagerRows[i];
                if (line == null) continue;
                if (i >= _errands.Count) { line.text = ""; continue; }

                var (who, what, have, need) = _errands[i];
                bool done = have >= need;
                line.text = $"{NameOf(who)}: {what}  ({have}/{need})" + (done ? "  ✔" : "");
                line.color = done ? doneColor : todoColor;
            }
        }

        static string NameOf(string villagerId)
        {
            foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None))
                if (npc.villagerId == villagerId) return npc.displayName;
            return villagerId;
        }
    }
}
