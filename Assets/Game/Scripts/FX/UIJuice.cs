using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Little HUD motions: the catch card pops in, the bite '!' bounces, the coin counter counts up,
    /// and a soft flash celebrates rare catches. Plain Update lerps, unscaled time, no tween library.
    /// </summary>
    public class UIJuice : MonoBehaviour
    {
        [Header("Wired by FxSetup (found by name if empty)")]
        public RectTransform catchCard;
        public RectTransform biteAlert;
        public Text coinsLabel;
        public Image flash;

        public float punchDuration = 0.28f;
        public float coinTweenDuration = 0.5f;
        public float flashDuration = 0.4f;

        static readonly Color FlashGold = new Color(1f, 0.9f, 0.55f);
        static readonly Color FlashWhite = new Color(1f, 1f, 1f);

        bool _cardWasActive;
        float _punchT = 1f;
        float _coinT = 1f;
        int _coinFrom, _coinTo, _coinShown;
        float _flashT = 1f;
        Color _flashColor = FlashWhite;
        float _coinPunchT = 1f;
        PlayerProgress _progress;

        void Awake()
        {
            var root = transform;
            if (catchCard == null) catchCard = FindRect(root, "CatchCard");
            if (biteAlert == null) biteAlert = FindRect(root, "BiteAlert");
            if (coinsLabel == null) { var r = FindRect(root, "CoinsLabel"); if (r != null) coinsLabel = r.GetComponent<Text>(); }
            if (flash == null) { var r = FindRect(root, "ScreenFlash"); if (r != null) flash = r.GetComponent<Image>(); }
            if (flash != null) { var c = flash.color; c.a = 0f; flash.color = c; flash.raycastTarget = false; }
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            _progress = gm.Progress;
            _coinShown = _coinTo = _progress.Coins;
            _progress.Changed += OnProgressChanged;
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.NewGameStarted += SnapCoins;
            GameEvents.GameLoaded += SnapCoins;
        }

        void OnDestroy()
        {
            if (_progress != null) _progress.Changed -= OnProgressChanged;
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.NewGameStarted -= SnapCoins;
            GameEvents.GameLoaded -= SnapCoins;
        }

        void SnapCoins()
        {
            if (_progress == null) return;
            _coinShown = _coinTo = _coinFrom = _progress.Coins;
            _coinT = 1f;
        }

        void OnProgressChanged()
        {
            int coins = _progress.Coins;
            if (coins > _coinTo)
            {
                _coinFrom = _coinShown;
                _coinTo = coins;
                _coinT = 0f;
                _coinPunchT = 0f;
            }
            else if (coins < _coinTo)
            {
                _coinFrom = _coinShown = _coinTo = coins;   // spending drops straight down
                _coinT = 1f;
                _coinPunchT = 0f;
            }
        }

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            if (species == null || species.isJunk || species.rarity < Rarity.Rare) return;
            _flashColor = species.rarity == Rarity.Legendary ? FlashGold : FlashWhite;
            _flashT = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool paused = GameManager.Instance != null && GameManager.Instance.UIBlocking;

            // Catch card: pop when it appears.
            if (catchCard != null)
            {
                bool active = catchCard.gameObject.activeSelf;
                if (active && !_cardWasActive) _punchT = 0f;
                _cardWasActive = active;
                if (active && _punchT < 1f)
                {
                    _punchT = Mathf.Min(1f, _punchT + dt / punchDuration);
                    catchCard.localScale = Vector3.one * Punch(_punchT);
                }
                else if (!active) catchCard.localScale = Vector3.one;
            }

            // Bite alert: bounce while visible.
            if (biteAlert != null && biteAlert.gameObject.activeSelf)
            {
                float s = 1f + 0.18f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f));
                biteAlert.localScale = new Vector3(s, s, 1f);
                biteAlert.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 14f) * 8f);
            }

            // Coins: count up.
            if (coinsLabel != null)
            {
                if (_coinT < 1f)
                {
                    _coinT = Mathf.Min(1f, _coinT + dt / coinTweenDuration);
                    float e = 1f - (1f - _coinT) * (1f - _coinT);
                    _coinShown = Mathf.RoundToInt(Mathf.Lerp(_coinFrom, _coinTo, e));
                    coinsLabel.text = $"{_coinShown} xu";
                }
                if (_coinPunchT < 1f)
                {
                    _coinPunchT = Mathf.Min(1f, _coinPunchT + dt / punchDuration);
                    coinsLabel.rectTransform.localScale = Vector3.one * Mathf.Lerp(Punch(_coinPunchT), 1f, 0.5f);
                }
            }

            // Flash: quick in, soft out.
            if (flash != null && _flashT < 1f)
            {
                _flashT = paused ? 1f : Mathf.Min(1f, _flashT + dt / flashDuration);
                var c = _flashColor;
                c.a = 0.35f * (1f - _flashT) * (1f - _flashT);
                flash.color = c;
            }
        }

        /// <summary>0.6 → 1.08 → 1.0 over t in [0,1].</summary>
        static float Punch(float t)
        {
            if (t < 0.45f) return Mathf.Lerp(0.6f, 1.08f, 1f - (1f - t / 0.45f) * (1f - t / 0.45f));
            return Mathf.Lerp(1.08f, 1f, (t - 0.45f) / 0.55f);
        }

        static RectTransform FindRect(Transform root, string name)
        {
            if (root.name == name) return root as RectTransform;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindRect(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
