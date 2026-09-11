using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Sell the hold and buy the next tier of rod, bait and boat.</summary>
    public class ShopPanel : MonoBehaviour
    {
        public Text holdSummary;
        public Button sellButton;
        public Text rodLabel, baitLabel, boatLabel;
        public Button rodButton, baitButton, boatButton;
        public Text rodButtonLabel, baitButtonLabel, boatButtonLabel;

        void Awake()
        {
            sellButton.onClick.AddListener(SellAll);
            rodButton.onClick.AddListener(() => Buy(UpgradeKind.Rod));
            baitButton.onClick.AddListener(() => Buy(UpgradeKind.Bait));
            boatButton.onClick.AddListener(() => Buy(UpgradeKind.Boat));
        }

        enum UpgradeKind { Rod, Bait, Boat }

        void SellAll()
        {
            var p = GameManager.Instance.Progress;
            if (p.Hold.Count == 0)
            {
                GameManager.Instance.ShowMessage("Giỏ trống, chưa có gì để bán.");
                return;
            }
            int count = p.Hold.Count;
            int earned = p.SellAll();
            GameEvents.RaiseFishSold(earned, count);
            GameManager.Instance.ShowMessage($"Bán được {earned} xu.");
            Refresh();
        }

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

        public void Refresh()
        {
            var gm = GameManager.Instance;
            var p = gm.Progress;
            var cat = gm.Catalog;

            int holdValue = 0;
            foreach (var f in p.Hold) holdValue += f.value;
            holdSummary.text = $"Trong giỏ: {p.Hold.Count} con  —  {holdValue} xu";
            sellButton.interactable = p.Hold.Count > 0;

            Row(p.RodLevel, cat.MaxRod, cat.Rod(p.RodLevel).displayName,
                p.RodLevel < cat.MaxRod ? cat.Rod(p.RodLevel + 1).displayName : null,
                p.RodLevel < cat.MaxRod ? cat.Rod(p.RodLevel + 1).price : 0,
                rodLabel, rodButton, rodButtonLabel, p.Coins);

            Row(p.BaitLevel, cat.MaxBait, cat.Bait(p.BaitLevel).displayName,
                p.BaitLevel < cat.MaxBait ? cat.Bait(p.BaitLevel + 1).displayName : null,
                p.BaitLevel < cat.MaxBait ? cat.Bait(p.BaitLevel + 1).price : 0,
                baitLabel, baitButton, baitButtonLabel, p.Coins);

            Row(p.BoatLevel, cat.MaxBoat, cat.Boat(p.BoatLevel).displayName,
                p.BoatLevel < cat.MaxBoat ? cat.Boat(p.BoatLevel + 1).displayName : null,
                p.BoatLevel < cat.MaxBoat ? cat.Boat(p.BoatLevel + 1).price : 0,
                boatLabel, boatButton, boatButtonLabel, p.Coins);
        }

        static void Row(int level, int maxLevel, string current, string next, int price,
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
