using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ChillCoast
{
    /// <summary>Advances the clock and tints the URP global 2D light to match the hour.</summary>
    public class TimeOfDay : MonoBehaviour
    {
        [Tooltip("Real seconds for one in-game day. Six minutes puts a night (20:00-05:00, ~2 min) inside every ~6 min of play, so night-only fish are reachable in a short session.")]
        public float dayLengthSeconds = 360f;

        [Range(0f, 1f)] public float normalizedTime = 0.25f;   // 0 = midnight, 0.5 = noon
        public int day = 1;
        public Light2D globalLight;

        [Header("Light colours")]
        public Color nightColor = new Color(0.35f, 0.42f, 0.72f);
        public Color dawnColor = new Color(0.98f, 0.72f, 0.62f);
        public Color dayColor = Color.white;
        public Color duskColor = new Color(0.97f, 0.63f, 0.52f);

        public float nightIntensity = 0.55f;
        public float dayIntensity = 1f;

        public event Action<int> DayChanged;
        public event Action<DayPhase> PhaseChanged;

        DayPhase _phase = DayPhase.Day;
        public DayPhase Phase => _phase;

        /// <summary>Clock as 24h, e.g. 6.5 = 06:30.</summary>
        public float Hour => normalizedTime * 24f;

        public string ClockText
        {
            get
            {
                int h = Mathf.FloorToInt(Hour);
                int m = Mathf.FloorToInt((Hour - h) * 60f);
                return $"{h:00}:{m:00}";
            }
        }

        void Start()
        {
            _phase = PhaseFor(Hour);
            Apply();
        }

        void Update()
        {
            if (dayLengthSeconds <= 0f) return;

            normalizedTime += Time.deltaTime / dayLengthSeconds;
            while (normalizedTime >= 1f)
            {
                normalizedTime -= 1f;
                day++;
                DayChanged?.Invoke(day);
            }

            var phase = PhaseFor(Hour);
            if (phase != _phase)
            {
                _phase = phase;
                PhaseChanged?.Invoke(phase);
            }

            Apply();
        }

        public static DayPhase PhaseFor(float hour)
        {
            if (hour >= 5f && hour < 8f) return DayPhase.Dawn;
            if (hour >= 8f && hour < 17f) return DayPhase.Day;
            if (hour >= 17f && hour < 20f) return DayPhase.Dusk;
            return DayPhase.Night;
        }

        void Apply()
        {
            if (globalLight == null) return;

            float h = Hour;
            Color c;
            float intensity;

            if (h < 5f)            { c = nightColor; intensity = nightIntensity; }
            else if (h < 8f)       { float t = Mathf.InverseLerp(5f, 8f, h);  c = Color.Lerp(nightColor, dawnColor, t); intensity = Mathf.Lerp(nightIntensity, dayIntensity, t); }
            else if (h < 10f)      { float t = Mathf.InverseLerp(8f, 10f, h); c = Color.Lerp(dawnColor, dayColor, t);   intensity = dayIntensity; }
            else if (h < 17f)      { c = dayColor; intensity = dayIntensity; }
            else if (h < 20f)      { float t = Mathf.InverseLerp(17f, 20f, h); c = Color.Lerp(dayColor, duskColor, t);  intensity = Mathf.Lerp(dayIntensity, nightIntensity + 0.15f, t); }
            else                   { float t = Mathf.InverseLerp(20f, 24f, h); c = Color.Lerp(duskColor, nightColor, t); intensity = Mathf.Lerp(nightIntensity + 0.15f, nightIntensity, t); }

            globalLight.color = c;
            globalLight.intensity = intensity;
        }
    }
}
