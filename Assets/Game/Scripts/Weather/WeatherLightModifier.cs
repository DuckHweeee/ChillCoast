using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ChillCoast
{
    /// <summary>
    /// Dims the global light for overcast days and adds the odd lightning flash in a storm.
    /// Runs after TimeOfDay (which writes the intensity every Update) so the multiply never accumulates.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class WeatherLightModifier : MonoBehaviour
    {
        public Light2D globalLight;
        public WeatherManager weather;

        [Header("Lightning")]
        public Vector2 flashIntervalSeconds = new Vector2(8f, 15f);
        public float flashSeconds = 0.1f;
        public float flashBoost = 0.7f;

        float _nextFlash;
        float _flashLeft;

        void Start() => ScheduleFlash();

        void LateUpdate()
        {
            if (globalLight == null || weather == null) return;

            float intensity = globalLight.intensity * weather.LightMultiplier;

            if (weather.Kind == WeatherKind.Storm)
            {
                _nextFlash -= Time.deltaTime;
                if (_nextFlash <= 0f)
                {
                    _flashLeft = flashSeconds;
                    ScheduleFlash();
                }
                if (_flashLeft > 0f)
                {
                    _flashLeft -= Time.deltaTime;
                    intensity += flashBoost;
                }
            }

            globalLight.intensity = intensity;
        }

        void ScheduleFlash() => _nextFlash = Random.Range(flashIntervalSeconds.x, flashIntervalSeconds.y);
    }
}
