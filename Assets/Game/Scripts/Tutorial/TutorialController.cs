using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// First-run walkthrough: a small non-blocking hint card above the prompt line that steps
    /// through move → find water → cast → bite → reel → sell → boat, each advancing on the
    /// matching GameEvent (or a polled condition). Runs only for a fresh game with
    /// tutorial_done == 0; holding H (pad Back) for a second skips it for good.
    /// Lives on the HUD canvas; the card widgets are built and wired by TutorialSetup.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // Start runs before GameManager.Start so NewGameStarted is not missed
    public class TutorialController : MonoBehaviour
    {
        [Header("Card")]
        public CanvasGroup card;
        public Text stepLabel;
        public Text titleLabel;
        public Text bodyLabel;
        public Text skipLabel;
        public Image skipFill;

        public float fadeSpeed = 4f;
        public float skipHoldSeconds = 1f;
        public float moveDistanceToPass = 3f;

        enum Step { None, Move, FindWater, Cast, Bite, Reel, Sell, Boat, Done, Finished }

        Step _step = Step.None;
        bool _active;
        float _targetAlpha;
        float _holdTimer;
        float _doneTimer;
        float _moved;
        Vector3 _lastPlayerPos;
        bool _hasLastPos;
        float _pollTimer;

        void Start()
        {
            GameEvents.NewGameStarted += OnNewGame;
            GameEvents.GameLoaded += OnLoaded;
            GameEvents.CastStarted += OnCastStarted;
            GameEvents.ReelStarted += OnReelStarted;
            GameEvents.CastFailed += OnCastFailed;
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.FishSold += OnFishSold;
            GameEvents.Boarded += OnBoarded;

            if (card != null) card.alpha = 0f;
            _targetAlpha = 0f;
        }

        // --- lifecycle ---------------------------------------------------------------------------

        void OnNewGame()
        {
            if (SettingsStore.TutorialDone) return;
            _active = true;
            _moved = 0f;
            _hasLastPos = false;
            Go(Step.Move);
        }

        void OnLoaded()
        {
            // A restored game is past the tutorial by definition.
            _active = false;
            _targetAlpha = 0f;
        }

        void Finish(bool showThanks)
        {
            SettingsStore.TutorialDone = true;
            PlayerPrefs.Save();
            if (showThanks)
            {
                Show("", "Chúc câu vui!", "Bạn đã nắm hết rồi — biển cả là của bạn.");
                _step = Step.Done;
                _doneTimer = 3f;
            }
            else
            {
                _step = Step.Finished;
                _targetAlpha = 0f;
            }
            _active = false;
        }

        // --- steps -------------------------------------------------------------------------------

        void Go(Step step)
        {
            _step = step;
            switch (step)
            {
                case Step.Move:      Show("1/7", "Di chuyển", "WASD / mũi tên / cần trái để đi dạo quanh bờ."); break;
                case Step.FindWater: Show("2/7", "Ra mép nước", "Đứng ở bờ, quay mặt ra biển."); break;
                case Step.Cast:      Show("3/7", "Quăng cần", "Bấm Space (pad A) để quăng phao ra nước."); break;
                case Step.Bite:      Show("4/7", "Chờ cá cắn", "Thấy dấu '!' là bấm Space ngay!"); break;
                case Step.Reel:      Show("5/7", "Kéo cá", "Canh vạch sáng vào vùng cam rồi bấm Space."); break;
                case Step.Sell:      Show("6/7", "Bán cá", "Đem cá tới ông Bảy Râu ở quán, bấm E (pad X)."); break;
                case Step.Boat:      Show("7/7", "Ra khơi", "Lên thuyền ở cầu tàu bằng E để câu xa hơn."); break;
            }
        }

        void Show(string step, string title, string body)
        {
            if (stepLabel != null) stepLabel.text = step;
            if (titleLabel != null) titleLabel.text = title;
            if (bodyLabel != null) bodyLabel.text = body;
            if (skipLabel != null) skipLabel.gameObject.SetActive(!string.IsNullOrEmpty(step));
            if (skipFill != null) skipFill.fillAmount = 0f;
            _targetAlpha = 1f;
        }

        // --- events ------------------------------------------------------------------------------

        void OnCastStarted()
        {
            if (!_active) return;
            if (_step == Step.Move || _step == Step.FindWater || _step == Step.Cast) Go(Step.Bite);
        }

        void OnReelStarted()
        {
            if (!_active) return;
            if (_step == Step.Bite) Go(Step.Reel);
        }

        void OnCastFailed(string reason)
        {
            if (!_active) return;
            if (_step == Step.Bite || _step == Step.Reel) Go(Step.Cast);
        }

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            if (!_active) return;
            if (_step <= Step.Reel) Go(Step.Sell);
        }

        void OnFishSold(int coins, int count)
        {
            if (!_active) return;
            if (_step <= Step.Sell) Go(Step.Boat);
        }

        void OnBoarded()
        {
            if (!_active) return;
            Finish(showThanks: true);
        }

        // --- per frame ---------------------------------------------------------------------------

        void Update()
        {
            if (card != null && !Mathf.Approximately(card.alpha, _targetAlpha))
                card.alpha = Mathf.MoveTowards(card.alpha, _targetAlpha, fadeSpeed * Time.unscaledDeltaTime);

            if (_step == Step.Done)
            {
                _doneTimer -= Time.deltaTime;
                if (_doneTimer <= 0f) { _step = Step.Finished; _targetAlpha = 0f; }
                return;
            }

            if (!_active) return;

            TickSkip();
            if (!_active) return;

            switch (_step)
            {
                case Step.Move: TickMove(); break;
                case Step.FindWater: TickFindWater(); break;
            }
        }

        void TickSkip()
        {
            bool held = GameInput.SkipHeld && !(GameManager.Instance != null && GameManager.Instance.UIBlocking);
            _holdTimer = held ? _holdTimer + Time.unscaledDeltaTime : 0f;
            if (skipFill != null) skipFill.fillAmount = Mathf.Clamp01(_holdTimer / skipHoldSeconds);
            if (_holdTimer >= skipHoldSeconds)
            {
                Finish(showThanks: false);
                if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Đã bỏ qua hướng dẫn.");
            }
        }

        void TickMove()
        {
            var player = PlayerController.Instance;
            if (player == null) return;
            var pos = player.transform.position;
            if (_hasLastPos) _moved += Vector2.Distance(pos, _lastPlayerPos);
            _lastPlayerPos = pos;
            _hasLastPos = true;
            if (_moved >= moveDistanceToPass) Go(Step.FindWater);
        }

        void TickFindWater()
        {
            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = 0.2f;
            if (FacingWater()) Go(Step.Cast);
        }

        /// <summary>Mirrors FishingController.TryCast: the scan stops at the first non-water cell,
        /// so "can cast" simply means the cell directly ahead is open water.</summary>
        static bool FacingWater()
        {
            var player = PlayerController.Instance;
            var grid = WorldGrid.Instance;
            if (player == null || grid == null) return false;
            if (player.Aboard) return true;

            var step = PlayerController.StepFor(player.Facing);
            var ahead = grid.CellOf(player.transform.position) + new Vector3Int(step.x, step.y, 0);
            return grid.IsWater(ahead);
        }
    }
}
