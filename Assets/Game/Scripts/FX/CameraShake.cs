using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Small positional shake layered on top of CameraFollow. The offset is removed in Update and
    /// re-added after CameraFollow's LateUpdate (execution order 100), so the follow smoothing never
    /// sees it. Honours the screen_shake PlayerPrefs toggle and stays still while a panel is open.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        public const string KeyScreenShake = "screen_shake";

        [Tooltip("World units; one pixel is 1/16.")]
        public float biteAmplitude = 0.08f;
        public float catchAmplitude = 0.14f;
        public float snapAmplitude = 0.09f;
        public float legendaryAmplitude = 0.3f;

        float _amplitude, _duration, _timer;
        Vector3 _applied;
        FishingController _fishing;

        void Awake() => Instance = this;

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            _fishing = gm.Fishing;
            GameEvents.BiteStarted += OnBite;
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.CastFailed += OnCastFailed;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameEvents.BiteStarted -= OnBite;
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.CastFailed -= OnCastFailed;
        }

        /// <summary>Starts (or strengthens) a shake. Amplitude in world units, duration in seconds.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (PlayerPrefs.GetInt(KeyScreenShake, 1) == 0) return;
            if (amplitude < _amplitude * Mathf.Clamp01(_timer / Mathf.Max(0.01f, _duration))) return;
            _amplitude = amplitude;
            _duration = Mathf.Max(0.02f, duration);
            _timer = _duration;
        }

        public static void Trigger(float amplitude, float duration)
        {
            if (Instance != null) Instance.Shake(amplitude, duration);
        }

        void Update()
        {
            // Give CameraFollow a clean position to smooth from.
            if (_applied != Vector3.zero)
            {
                transform.position -= _applied;
                _applied = Vector3.zero;
            }
        }

        void LateUpdate()
        {
            if (_timer <= 0f) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.UIBlocking) { _timer = 0f; return; }

            _timer -= Time.deltaTime;
            float k = Mathf.Clamp01(_timer / _duration);
            float a = _amplitude * k * k;
            _applied = new Vector3(Random.Range(-a, a), Random.Range(-a, a), 0f);
            transform.position += _applied;
        }

        void OnBite() => Shake(biteAmplitude, 0.15f);

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            if (species == null || species.isJunk) return;
            if (species.rarity == Rarity.Legendary) Shake(legendaryAmplitude, 0.45f);
            else Shake(catchAmplitude, 0.25f);
        }

        void OnCastFailed(string reason)
        {
            // The event fires before the controller resets, so Reeling here means the line snapped.
            if (_fishing != null && _fishing.Phase == FishingPhase.Reeling) Shake(snapAmplitude, 0.2f);
        }
    }
}
