using System;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// "Thành tựu" overlay: every achievement with its reward, locked ones dimmed.
    /// Lives on an always-active holder so the J hotkey works while the overlay is hidden.
    /// </summary>
    public class AchievementPanel : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public Image marker;
            public Text title;
            public Text description;
            public Text reward;
        }

        public GameObject root;
        public Text counter;
        public Row[] rows = new Row[0];

        public Color unlockedMarker = new Color(0.95f, 0.65f, 0.35f);
        public Color lockedMarker = new Color(1f, 1f, 1f, 0.12f);

        bool _registered;

        void Start()
        {
            Register();
            if (AchievementManager.Instance != null) AchievementManager.Instance.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (AchievementManager.Instance != null) AchievementManager.Instance.Changed -= Refresh;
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
            // Hotkey exception: GameInput is owned elsewhere, so J / pad RB is read here for now.
            bool pressed = Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.JoystickButton5);
            if (!pressed) return;

            var gm = GameManager.Instance;
            if (gm == null || UIManager.Instance == null || root == null) return;

            if (root.activeSelf) UIManager.Instance.CloseAllAndResume();
            else if (!gm.UIBlocking) Open();
        }

        /// <summary>Wired to the pause-menu button and the J hotkey.</summary>
        public void Open()
        {
            if (root == null || UIManager.Instance == null) return;
            Register();
            Refresh();
            UIManager.Instance.OpenPanel(root, "achievements");
        }

        public void Refresh()
        {
            var am = AchievementManager.Instance;
            var table = AchievementManager.Table;
            if (counter != null)
                counter.text = am != null ? $"Đã mở {am.UnlockedCount}/{table.Length}" : "";

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                bool has = i < table.Length;
                var def = has ? table[i] : null;
                bool done = has && am != null && am.IsUnlocked(def.Id);

                if (row.title != null)
                {
                    row.title.text = has ? def.Title : "";
                    row.title.color = done ? Color.white : new Color(1f, 1f, 1f, 0.5f);
                }
                if (row.description != null)
                {
                    row.description.text = has ? def.Description : "";
                    row.description.color = done ? new Color(0.91f, 0.96f, 0.88f) : new Color(1f, 1f, 1f, 0.35f);
                }
                if (row.reward != null)
                {
                    row.reward.text = has ? $"+{def.Reward} xu" : "";
                    row.reward.color = done ? new Color(0.95f, 0.65f, 0.35f) : new Color(1f, 1f, 1f, 0.35f);
                }
                if (row.marker != null) row.marker.color = done ? unlockedMarker : lockedMarker;
            }
        }
    }
}
