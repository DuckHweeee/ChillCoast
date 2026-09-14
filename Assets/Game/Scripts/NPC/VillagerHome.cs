using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A villager's house. Swaps to a lit sprite after dark, and answers a knock with a line about
    /// whoever lives there — the door never opens, so the inside stays the player's imagination.
    /// </summary>
    public class VillagerHome : MonoBehaviour
    {
        public string ownerName = "Người dân";
        public SpriteRenderer body;
        public Sprite daySprite;
        public Sprite nightSprite;

        [Tooltip("Where the owner stands to go in and out, in world space.")]
        public Vector2 doorPosition;

        [TextArea, Tooltip("Shown when the player knocks while the owner is out.")]
        public string knockLineAway = "Cửa khoá. Chắc chủ nhà đi vắng.";

        [TextArea, Tooltip("Shown when the player knocks at night, with the owner inside.")]
        public string knockLineHome = "Trong nhà có tiếng người. Chắc họ sắp ngủ rồi.";

        /// <summary>Set by the villager when they step inside for the night.</summary>
        public bool OwnerInside { get; set; }

        DayPhase _phase = DayPhase.Day;

        void Start()
        {
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null)
            {
                time.PhaseChanged += OnPhaseChanged;
                OnPhaseChanged(time.Phase);
            }
            else
            {
                Apply();
            }
        }

        void OnDestroy()
        {
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.PhaseChanged -= OnPhaseChanged;
        }

        void OnPhaseChanged(DayPhase phase)
        {
            _phase = phase;
            Apply();
        }

        void Apply()
        {
            if (body == null) return;
            bool dark = _phase == DayPhase.Night || _phase == DayPhase.Dusk;
            var wanted = dark && nightSprite != null ? nightSprite : daySprite;
            if (wanted != null && body.sprite != wanted) body.sprite = wanted;
        }

        /// <summary>Interactable target: knock on the door.</summary>
        public void Knock()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.ShowMessage(OwnerInside
                ? $"Nhà {ownerName} — {knockLineHome}"
                : $"Nhà {ownerName} — {knockLineAway}");
        }
    }
}
