using System;
using UnityEngine;

namespace ChillCoast
{
    public enum WeatherKind { Sunny = 0, Cloudy = 1, Rain = 2, Storm = 3 }

    /// <summary>
    /// One weather per day, rolled from (day, world seed) so it is the same after a reload.
    /// Exposes the fishing multipliers; visuals are driven through <see cref="rain"/> and
    /// <see cref="WeatherLightModifier"/>.
    /// </summary>
    public class WeatherManager : MonoBehaviour, ISaveModule
    {
        public static WeatherManager Instance { get; private set; }

        public const int WorldSeed = 20260911;
        /// <summary>Storms are held back until the player has found their feet.</summary>
        public const int FirstStormDay = 3;

        [Tooltip("Rain streaks, a child of the camera. Emission is set per weather.")]
        public ParticleSystem rain;
        public float rainRate = 150f;
        public float stormRate = 350f;

        [Serializable]
        class State
        {
            public int day;
            public WeatherKind kind;
        }

        State _state = new State { day = 1, kind = WeatherKind.Sunny };

        public WeatherKind Kind => _state.kind;
        public int Day => _state.day;

        /// <summary>Applied to the wait before a bite — rain wakes the fish up.</summary>
        public float BiteTimeMultiplier => _state.kind switch
        {
            WeatherKind.Rain => 0.8f,
            WeatherKind.Storm => 0.7f,
            _ => 1f,
        };

        /// <summary>Added to the bait's luck when rolling the species.</summary>
        public float LuckBonus => _state.kind switch
        {
            WeatherKind.Rain => 0.3f,
            WeatherKind.Storm => 0.6f,
            _ => 0f,
        };

        /// <summary>Multiplier for the global light's intensity.</summary>
        public float LightMultiplier => _state.kind switch
        {
            WeatherKind.Cloudy => 0.88f,
            WeatherKind.Rain => 0.78f,
            WeatherKind.Storm => 0.62f,
            _ => 1f,
        };

        public string Name => NameOf(_state.kind);

        public static string NameOf(WeatherKind k) => k switch
        {
            WeatherKind.Sunny => "Nắng",
            WeatherKind.Cloudy => "Nhiều mây",
            WeatherKind.Rain => "Mưa",
            _ => "Bão",
        };

        /// <summary>Fired whenever the day's weather is (re)applied.</summary>
        public event Action<WeatherKind> Changed;

        public string SaveKey => "weather";

        // ----------------------------------------------------------------- roll

        /// <summary>Sunny 45%, Cloudy 25%, Rain 20%, Storm 10% (storm falls back to rain before day 3).</summary>
        public static WeatherKind Roll(int day, int seed)
        {
            // Hashed rather than System.Random: neighbouring seeds draw correlated first values.
            uint h = unchecked((uint)QuestGenerator.Mix(seed * 31 + 7, day));
            double r = h / 4294967296.0;
            if (r < 0.45) return WeatherKind.Sunny;
            if (r < 0.70) return WeatherKind.Cloudy;
            if (r < 0.90) return WeatherKind.Rain;
            return day < FirstStormDay ? WeatherKind.Rain : WeatherKind.Storm;
        }

        // ----------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            var gm = GameManager.Instance != null ? GameManager.Instance : GetComponent<GameManager>();
            if (gm == null) gm = FindFirstObjectByType<GameManager>();
            gm?.RegisterSaveModule(this);
        }

        void Start()
        {
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.DayChanged += OnDayChanged;
            Apply(CurrentDay, announce: false);
        }

        void OnDestroy()
        {
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.DayChanged -= OnDayChanged;
            if (Instance == this) Instance = null;
        }

        int CurrentDay
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && gm.Time != null ? gm.Time.day : 1;
            }
        }

        void OnDayChanged(int day) => Apply(day, announce: true);

        void Apply(int day, bool announce)
        {
            _state.day = day;
            _state.kind = Roll(day, WorldSeed);
            ApplyVisuals();
            if (announce && GameManager.Instance != null)
                GameManager.Instance.ShowMessage($"Ngày {day} — trời {Name.ToLowerInvariant()}.");
            Changed?.Invoke(_state.kind);
        }

        void ApplyVisuals()
        {
            if (rain == null) return;
            float rate = _state.kind switch
            {
                WeatherKind.Rain => rainRate,
                WeatherKind.Storm => stormRate,
                _ => 0f,
            };
            var emission = rain.emission;
            emission.rateOverTime = rate;
            if (rate > 0f) { if (!rain.isPlaying) rain.Play(); }
            else if (rain.isPlaying) rain.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        // ----------------------------------------------------------------- save

        public string SaveToJson() => JsonUtility.ToJson(_state);

        public void LoadFromJson(string json)
        {
            var loaded = JsonUtility.FromJson<State>(json);
            if (loaded != null) _state = loaded;
            // Weather is a pure function of the day, so a mismatch just re-rolls.
            Apply(CurrentDay, announce: false);
        }

        public void ResetState() => Apply(CurrentDay, announce: false);
    }
}
