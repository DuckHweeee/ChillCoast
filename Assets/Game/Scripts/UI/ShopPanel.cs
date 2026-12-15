using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Ông Bảy Râu's counter. The hold is listed one fish at a time with a tick box, so a rare catch
    /// can be kept back while the small fry go; "Bán tất cả" is still there for the usual trip. The
    /// right-hand column buys the next tier of rod, bait and boat.
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        /// <summary>One line of the hold: tick box, icon, name, size and price.</summary>
        [Serializable]
        public class Row
        {
            public GameObject root;
            public Button pick;
            public Image box;        // the tick box background
            public Image tick;       // the check mark, shown when selected
            public Image icon;
            public Text label;
            public Text price;
        }

        [Header("Selling")]
        public Text holdSummary;
        public Button sellButton;          // sell everything
        public Button sellPickedButton;    // sell only what is ticked
        public Text sellPickedLabel;
        public Button pickAllButton;
        public Text pickAllLabel;
        public Row[] rows = new Row[0];
        public Text emptyHint;
        public Scrollbar scrollbar;
        public RectTransform listContent;

        [Header("Upgrades")]
        public Text rodLabel, baitLabel, boatLabel;
        public Button rodButton, baitButton, boatButton;
        public Text rodButtonLabel, baitButtonLabel, boatButtonLabel;
        public Image rodIcon, baitIcon, boatIcon;

        readonly HashSet<int> _picked = new HashSet<int>();
        readonly List<int> _scratch = new List<int>();

        void Awake()
        {
            sellButton.onClick.AddListener(SellAll);
            if (sellPickedButton != null) sellPickedButton.onClick.AddListener(SellPicked);
            if (pickAllButton != null) pickAllButton.onClick.AddListener(TogglePickAll);
            rodButton.onClick.AddListener(() => Buy(UpgradeKind.Rod));
            baitButton.onClick.AddListener(() => Buy(UpgradeKind.Bait));
            boatButton.onClick.AddListener(() => Buy(UpgradeKind.Boat));

            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;     // captured per row
                if (rows[i]?.pick != null) rows[i].pick.onClick.AddListener(() => TogglePick(index));
            }
        }

        void OnEnable() => _picked.Clear();

        enum UpgradeKind { Rod, Bait, Boat }

        // ------------------------------------------------------------------ selling

        void TogglePick(int index)
        {
            var hold = GameManager.Instance.Progress.Hold;
            if (index < 0 || index >= hold.Count) return;
            if (!_picked.Remove(index)) _picked.Add(index);
            Refresh();
        }

        void TogglePickAll()
        {
            var hold = GameManager.Instance.Progress.Hold;
            if (_picked.Count == hold.Count) _picked.Clear();
            else
            {
                _picked.Clear();
                for (int i = 0; i < hold.Count; i++) _picked.Add(i);
            }
            Refresh();
        }

        void SellAll()
        {
            var p = GameManager.Instance.Progress;
            if (p.Hold.Count == 0) { GameManager.Instance.ShowMessage("Giỏ trống, chưa có gì để bán."); return; }

            int count = p.Hold.Count;
            int earned = p.SellAll();
            _picked.Clear();
            GameEvents.RaiseFishSold(earned, count);
            GameManager.Instance.ShowMessage($"Bán {count} con, được {earned} xu.");
            Refresh();
        }

        void SellPicked()
        {
            var p = GameManager.Instance.Progress;
            if (_picked.Count == 0) { GameManager.Instance.ShowMessage("Chưa chọn con nào."); return; }

            _scratch.Clear();
            _scratch.AddRange(_picked);
            int count = _scratch.Count;
            int earned = p.SellAt(_scratch);
            _picked.Clear();
            GameEvents.RaiseFishSold(earned, count);
            GameManager.Instance.ShowMessage($"Bán {count} con, được {earned} xu.");
            Refresh();
        }

        // ------------------------------------------------------------------ buying

        void Buy(UpgradeKind kind)
        {
            var gm = GameManager.Instance;
            var p = gm.Progress;
            var cat = gm.Catalog;

            switch (kind)
            {
                case UpgradeKind.Rod:
                    if (p.RodLevel >= cat.MaxRod) return;
                    var rod = cat.Rod(p.RodLevel + 1);
                    if (!p.TrySpend(rod.price)) { Deny(); return; }
                    p.SetLevels(p.RodLevel + 1, p.BoatLevel, p.BaitLevel);
                    GameEvents.RaiseUpgradePurchased("rod", p.RodLevel);
                    gm.ShowMessage($"Đã mua {rod.displayName}.");
                    break;

                case UpgradeKind.Bait:
                    if (p.BaitLevel >= cat.MaxBait) return;
                    var bait = cat.Bait(p.BaitLevel + 1);
                    if (!p.TrySpend(bait.price)) { Deny(); return; }
                    p.SetLevels(p.RodLevel, p.BoatLevel, p.BaitLevel + 1);
                    GameEvents.RaiseUpgradePurchased("bait", p.BaitLevel);
                    gm.ShowMessage($"Đã mua {bait.displayName}.");
                    break;

                case UpgradeKind.Boat:
                    if (p.BoatLevel >= cat.MaxBoat) return;
                    var boat = cat.Boat(p.BoatLevel + 1);
                    if (!p.TrySpend(boat.price)) { Deny(); return; }
                    p.SetLevels(p.RodLevel, p.BoatLevel + 1, p.BaitLevel);
                    GameEvents.RaiseUpgradePurchased("boat", p.BoatLevel);
                    gm.ShowMessage($"Đã nâng cấp thuyền: {boat.displayName}.");
                    break;
            }
            Refresh();
        }

        static void Deny()
        {
            GameEvents.RaisePurchaseDenied();
            GameManager.Instance.ShowMessage("Không đủ xu.");
        }

        // ------------------------------------------------------------------ drawing

        public void Refresh()
        {
            var gm = GameManager.Instance;
            var p = gm.Progress;
            var cat = gm.Catalog;
            var db = gm.FishDatabase;
            var hold = p.Hold;

            // A pick that no longer points at a fish (sold, or the hold shrank) is dropped.
            _picked.RemoveWhere(i => i >= hold.Count);

            int holdValue = 0;
            foreach (var f in hold) holdValue += f.value;
            int pickedValue = 0;
            foreach (int i in _picked) pickedValue += hold[i].value;

            holdSummary.text = $"Trong giỏ: {hold.Count} con  —  {holdValue} xu";
            sellButton.interactable = hold.Count > 0;

            if (sellPickedButton != null)
            {
                sellPickedButton.interactable = _picked.Count > 0;
                if (sellPickedLabel != null)
                    sellPickedLabel.text = _picked.Count > 0
                        ? $"Bán {_picked.Count} con — {pickedValue} xu"
                        : "Bán đã chọn";
            }
            if (pickAllButton != null)
            {
                pickAllButton.interactable = hold.Count > 0;
                if (pickAllLabel != null)
                    pickAllLabel.text = _picked.Count == hold.Count && hold.Count > 0 ? "Bỏ chọn hết" : "Chọn hết";
            }
            if (emptyHint != null) emptyHint.gameObject.SetActive(hold.Count == 0);

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null || row.root == null) continue;

                bool has = i < hold.Count;
                row.root.SetActive(has);
                if (!has) continue;

                var caught = hold[i];
                var species = db.GetById(caught.speciesId);
                bool picked = _picked.Contains(i);

                if (row.tick != null) row.tick.enabled = picked;
                if (row.icon != null)
                {
                    row.icon.sprite = species != null ? species.icon : null;
                    row.icon.enabled = species != null && species.icon != null;
                }
                if (row.label != null)
                {
                    row.label.text = species != null
                        ? $"{species.displayName}   {caught.sizeCm:0.0} cm"
                        : caught.speciesId;
                    row.label.color = picked ? new Color(1f, 0.94f, 0.72f) : Color.white;
                }
                if (row.price != null) row.price.text = $"{caught.value} xu";
            }

            // The list grows with the hold so the scroll bar has something to measure.
            if (listContent != null)
            {
                float rowHeight = 34f;
                listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, Mathf.Max(1f, hold.Count * rowHeight));
            }

            RefreshUpgrades(p, cat);
        }

        void RefreshUpgrades(PlayerProgress p, UpgradeCatalog cat)
        {
            Upgrade(p.RodLevel, cat.MaxRod, cat.Rod(p.RodLevel).displayName,
                p.RodLevel < cat.MaxRod ? cat.Rod(p.RodLevel + 1).displayName : null,
                p.RodLevel < cat.MaxRod ? cat.Rod(p.RodLevel + 1).price : 0,
                rodLabel, rodButton, rodButtonLabel, p.Coins);

            Upgrade(p.BaitLevel, cat.MaxBait, cat.Bait(p.BaitLevel).displayName,
                p.BaitLevel < cat.MaxBait ? cat.Bait(p.BaitLevel + 1).displayName : null,
                p.BaitLevel < cat.MaxBait ? cat.Bait(p.BaitLevel + 1).price : 0,
                baitLabel, baitButton, baitButtonLabel, p.Coins);

            Upgrade(p.BoatLevel, cat.MaxBoat, cat.Boat(p.BoatLevel).displayName,
                p.BoatLevel < cat.MaxBoat ? cat.Boat(p.BoatLevel + 1).displayName : null,
                p.BoatLevel < cat.MaxBoat ? cat.Boat(p.BoatLevel + 1).price : 0,
                boatLabel, boatButton, boatButtonLabel, p.Coins);

            // The icon shows what is on the boat right now, so the row reads as "this is yours".
            SetIcon(rodIcon, cat.Rod(p.RodLevel).icon);
            SetIcon(baitIcon, cat.Bait(p.BaitLevel).icon);
            SetIcon(boatIcon, cat.Boat(p.BoatLevel).icon);
        }

        /// <summary>Leaves the placeholder from the UI pack in place when a tier has no icon yet.</summary>
        static void SetIcon(Image image, Sprite sprite)
        {
            if (image != null && sprite != null) image.sprite = sprite;
        }

        static void Upgrade(int level, int maxLevel, string current, string next, int price,
                        Text label, Button button, Text buttonLabel, int coins)
        {
            label.text = $"Đang dùng: {current}";
            if (level >= maxLevel)
            {
                buttonLabel.text = "Đã tối đa";
                button.interactable = false;
            }
            else
            {
                buttonLabel.text = $"{next} — {price} xu";
                button.interactable = coins >= price;
            }
        }
    }
}
