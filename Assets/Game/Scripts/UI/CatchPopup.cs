using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Brief card showing what was just landed.</summary>
    public class CatchPopup : MonoBehaviour
    {
        public GameObject root;
        public Image icon;
        public Text title;
        public Text detail;
        public float duration = 2.4f;

        float _timer;

        void Start()
        {
            GameManager.Instance.FishLanded += Show;
            root.SetActive(false);
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.FishLanded -= Show;
        }

        void Show(FishSpecies species, float size, bool added)
        {
            if (species == null) return;

            root.SetActive(true);
            icon.sprite = species.icon;
            icon.enabled = species.icon != null;
            title.text = species.displayName;
            detail.text = species.isJunk
                ? "Rác biển…"
                : $"{size:0.0} cm  ·  {species.ValueForSize(size)} xu  ·  {RarityName(species.rarity)}";
            _timer = duration;
        }

        void Update()
        {
            if (_timer <= 0f) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f) root.SetActive(false);
        }

        static string RarityName(Rarity r) => r switch
        {
            Rarity.Common => "Thường",
            Rarity.Uncommon => "Ít gặp",
            Rarity.Rare => "Hiếm",
            _ => "Huyền thoại",
        };
    }
}
