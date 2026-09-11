using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// The hold: one slot per fish the boat can carry. Slots are the whole economy — when they run
    /// out you have to sail back and sell before you can cast again.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        public RectTransform grid;
        public Text header;
        public Text hint;
        public GameObject slotTemplate;

        /// <summary>Highest capacity any rod grants, so the slot objects can be built once.</summary>
        public const int MaxSlots = PlayerProgress.BaseCapacity + 3 * 4;

        readonly List<GameObject> _slots = new List<GameObject>();

        public void Refresh()
        {
            var gm = GameManager.Instance;
            var progress = gm.Progress;
            var db = gm.FishDatabase;

            EnsureSlots();

            int value = 0;
            foreach (var fish in progress.Hold) value += fish.value;

            header.text = $"Kho đồ   {progress.Hold.Count}/{progress.Capacity} ô   ·   {value} xu";
            hint.text = progress.HoldFull
                ? "Kho đầy — về quán cá bán bớt mới câu tiếp được."
                : "Nâng cấp cần câu để có thêm ô chứa.";

            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                bool unlocked = i < progress.Capacity;
                slot.SetActive(unlocked);
                if (!unlocked) continue;

                var background = slot.GetComponent<Image>();
                var icon = slot.transform.GetChild(0).GetComponent<Image>();
                var label = slot.transform.GetChild(1).GetComponent<Text>();

                if (i < progress.Hold.Count)
                {
                    var caught = progress.Hold[i];
                    var species = db.GetById(caught.speciesId);

                    icon.enabled = true;
                    icon.sprite = species != null ? species.icon : null;
                    icon.color = Color.white;
                    label.text = species != null
                        ? $"{species.displayName}\n{caught.sizeCm:0.0}cm · {caught.value}xu"
                        : caught.speciesId;
                    label.color = Color.white;
                    background.color = new Color(1f, 1f, 1f, 0.16f);
                }
                else
                {
                    icon.enabled = false;
                    label.text = "trống";
                    label.color = new Color(1f, 1f, 1f, 0.3f);
                    background.color = new Color(1f, 1f, 1f, 0.06f);
                }
            }
        }

        void EnsureSlots()
        {
            if (_slots.Count > 0) return;

            _slots.Add(slotTemplate);
            for (int i = 1; i < MaxSlots; i++)
            {
                var go = Instantiate(slotTemplate, grid);
                go.name = $"Slot{i}";
                _slots.Add(go);
            }
        }
    }
}
