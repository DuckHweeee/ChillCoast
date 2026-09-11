using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// One-stop audio: a clip registry filled by the scene installer, a small SFX pool with light
    /// pitch variation, two crossfading music sources and two ambience beds. Reacts to GameEvents so
    /// gameplay code never has to know a sound exists. Each scene builds its own instance.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Serializable]
        public class Entry
        {
            public string id;
            public AudioClip[] variants;
        }

        [Tooltip("Filled by AudioSetup at build time. Ids are the sfx_/amb_/mus_ clip names.")]
        public List<Entry> clips = new List<Entry>();

        [Header("Levels")]
        public float musicCrossfade = 2.5f;
        public float footstepInterval = 0.28f;
        public float footstepVolume = 0.35f;
        [Range(0f, 0.2f)] public float sfxPitchJitter = 0.04f;

        // PlayerPrefs keys shared with the settings panel.
        public const string KeyMaster = "vol_master";
        public const string KeyMusic = "vol_music";
        public const string KeySfx = "vol_sfx";

        const int SfxPoolSize = 6;

        readonly Dictionary<string, AudioClip[]> _lookup = new Dictionary<string, AudioClip[]>();
        AudioSource[] _sfx;
        AudioSource[] _music;     // two, for crossfades
        AudioSource _waves, _night;
        int _sfxNext;

        int _musicActive;         // index into _music currently fading in / playing
        float _musicFade = 1f;    // 0..1 progress of the current crossfade
        float _musicLevel = 1f;   // per-scene music scale (menu plays quieter)
        float _wavesTarget, _wavesCurrent, _nightTarget, _nightCurrent;

        static float _master = 1f, _musicVol = 0.7f, _sfxVol = 1f;

        // Carries the music across a scene load so the menu→game transition does not restart the loop.
        static string s_lastMusicId;
        static float s_lastMusicTime;

        float _stepTimer;
        Rigidbody2D _playerBody;
        TimeOfDay _time;
        FishingController _fishing;
        PlayerController _player;
        BoatController _boat;
        WorldGrid _grid;

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            Instance = this;
            foreach (var e in clips)
                if (e != null && !string.IsNullOrEmpty(e.id) && e.variants != null && e.variants.Length > 0)
                    _lookup[e.id] = e.variants;

            _sfx = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++) _sfx[i] = MakeSource("SFX " + i, false);
            _music = new[] { MakeSource("Music A", true), MakeSource("Music B", true) };
            _waves = MakeSource("Ambience Waves", true);
            _night = MakeSource("Ambience Night", true);

            ReadPrefs();
        }

        AudioSource MakeSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.ignoreListenerPause = false;
            return src;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            bool inGame = gm != null;

            if (inGame)
            {
                _time = gm.Time;
                _fishing = gm.Fishing;
                _player = gm.Player;
                _boat = gm.Boat;
                _grid = WorldGrid.Instance;
                if (_player != null) _playerBody = _player.GetComponent<Rigidbody2D>();

                GameEvents.CastStarted += OnCastStarted;
                GameEvents.BobberLanded += OnBobberLanded;
                GameEvents.BiteStarted += OnBiteStarted;
                GameEvents.TapResolved += OnTapResolved;
                GameEvents.FishLanded += OnFishLanded;
                GameEvents.CastFailed += OnCastFailed;
                GameEvents.FishSold += OnFishSold;
                GameEvents.UpgradePurchased += OnUpgradePurchased;
                GameEvents.PurchaseDenied += OnPurchaseDenied;
                GameEvents.PanelOpened += OnPanelOpened;
                GameEvents.PanelClosed += OnPanelClosed;
                GameEvents.Boarded += OnBoarded;
                GameEvents.Disembarked += OnBoarded;
                if (_time != null) _time.PhaseChanged += OnPhaseChanged;

                _musicLevel = 1f;
                PlayMusic(MusicFor(_time != null ? _time.Phase : DayPhase.Day), instant: true);
                _nightTarget = NightLevel(_time != null ? _time.Phase : DayPhase.Day);
            }
            else
            {
                // Main menu: a quiet daytime loop over the sea.
                _musicLevel = 0.6f;
                PlayMusic("mus_day", instant: true);
                _nightTarget = 0f;
            }

            StartAmbience(_waves, "amb_waves");
            StartAmbience(_night, "amb_night");
            _wavesTarget = 0.35f;
            _wavesCurrent = _wavesTarget;
            _nightCurrent = _nightTarget;
            ApplyVolumes();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;

            var m = _music != null ? _music[_musicActive] : null;
            if (m != null && m.clip != null && m.isPlaying)
            {
                s_lastMusicId = m.clip.name;
                s_lastMusicTime = m.time;
            }

            GameEvents.CastStarted -= OnCastStarted;
            GameEvents.BobberLanded -= OnBobberLanded;
            GameEvents.BiteStarted -= OnBiteStarted;
            GameEvents.TapResolved -= OnTapResolved;
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.CastFailed -= OnCastFailed;
            GameEvents.FishSold -= OnFishSold;
            GameEvents.UpgradePurchased -= OnUpgradePurchased;
            GameEvents.PurchaseDenied -= OnPurchaseDenied;
            GameEvents.PanelOpened -= OnPanelOpened;
            GameEvents.PanelClosed -= OnPanelClosed;
            GameEvents.Boarded -= OnBoarded;
            GameEvents.Disembarked -= OnBoarded;
            if (_time != null) _time.PhaseChanged -= OnPhaseChanged;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Music crossfade.
            if (_musicFade < 1f)
            {
                _musicFade = Mathf.Min(1f, _musicFade + dt / Mathf.Max(0.05f, musicCrossfade));
                if (_musicFade >= 1f) _music[1 - _musicActive].Stop();
            }

            // Ambience follows where the player is.
            if (_player != null)
            {
                bool onWater = (_boat != null && _boat.Aboard)
                               || (_fishing != null && _fishing.Phase != FishingPhase.Idle)
                               || (_grid != null && NearWater(_player.transform.position));
                _wavesTarget = onWater ? 0.6f : 0.3f;
            }
            _wavesCurrent = Mathf.MoveTowards(_wavesCurrent, _wavesTarget, dt * 0.4f);
            _nightCurrent = Mathf.MoveTowards(_nightCurrent, _nightTarget, dt * 0.25f);

            ApplyLevels();
            TickFootsteps(dt);
        }

        bool NearWater(Vector3 p)
        {
            // Any water tile within two cells counts as "at the shore".
            var c = _grid.CellOf(p);
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    if (_grid.IsWater(c + new Vector3Int(dx, dy, 0))) return true;
            return false;
        }

        void TickFootsteps(float dt)
        {
            if (_player == null || _playerBody == null) { return; }
            bool walking = _player.State == PlayerState.Free && !_player.Aboard
                           && _playerBody.linearVelocity.sqrMagnitude > 0.5f
                           && (GameManager.Instance == null || !GameManager.Instance.UIBlocking);
            if (!walking) { _stepTimer = footstepInterval * 0.5f; return; }

            _stepTimer -= dt;
            if (_stepTimer <= 0f)
            {
                _stepTimer = footstepInterval;
                Play("sfx_step", footstepVolume);
            }
        }

        // ------------------------------------------------------------------ volumes

        static void ReadPrefs()
        {
            _master = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 1f));
            _musicVol = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.7f));
            _sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 1f));
        }

        /// <summary>Re-reads vol_master / vol_music / vol_sfx from PlayerPrefs. The settings panel calls this.</summary>
        public static void ApplyVolumes()
        {
            ReadPrefs();
            if (Instance != null) Instance.ApplyLevels();
        }

        void ApplyLevels()
        {
            if (_music == null) return;
            float music = _master * _musicVol * _musicLevel;
            _music[_musicActive].volume = music * _musicFade;
            _music[1 - _musicActive].volume = music * (1f - _musicFade);

            float amb = _master * _sfxVol;
            _waves.volume = amb * _wavesCurrent;
            _night.volume = amb * _nightCurrent;
        }

        // ------------------------------------------------------------------ playback

        AudioClip Pick(string id)
        {
            if (string.IsNullOrEmpty(id) || !_lookup.TryGetValue(id, out var set) || set.Length == 0) return null;
            return set.Length == 1 ? set[0] : set[UnityEngine.Random.Range(0, set.Length)];
        }

        /// <summary>Plays one SFX by id (a random variant if several exist) with a little pitch wobble.</summary>
        public static void Play(string id) => Play(id, 1f);

        public static void Play(string id, float volumeScale)
        {
            if (Instance != null) Instance.PlayInternal(id, volumeScale);
        }

        /// <summary>2D playback; the position is accepted so callers can stay position-aware later.</summary>
        public static void PlayAt(string id, Vector3 worldPos) => Play(id, 1f);

        void PlayInternal(string id, float volumeScale)
        {
            var clip = Pick(id);
            if (clip == null) return;

            AudioSource src = null;
            for (int i = 0; i < _sfx.Length; i++)
            {
                var candidate = _sfx[(_sfxNext + i) % _sfx.Length];
                if (!candidate.isPlaying) { src = candidate; break; }
            }
            if (src == null) src = _sfx[_sfxNext];
            _sfxNext = (_sfxNext + 1) % _sfx.Length;

            src.clip = clip;
            src.pitch = 1f + UnityEngine.Random.Range(-sfxPitchJitter, sfxPitchJitter);
            src.volume = _master * _sfxVol * Mathf.Clamp01(volumeScale);
            src.Play();
        }

        void StartAmbience(AudioSource src, string id)
        {
            var clip = Pick(id);
            if (clip == null) return;
            src.clip = clip;
            src.volume = 0f;
            src.Play();
        }

        static string MusicFor(DayPhase phase) =>
            phase == DayPhase.Dusk || phase == DayPhase.Night ? "mus_night" : "mus_day";

        static float NightLevel(DayPhase phase) => phase switch
        {
            DayPhase.Night => 0.5f,
            DayPhase.Dusk => 0.25f,
            _ => 0f,
        };

        /// <summary>Crossfades to the music loop with the given id; no-op if it is already playing.</summary>
        public void PlayMusic(string id, bool instant = false)
        {
            var clip = Pick(id);
            if (clip == null) return;
            var current = _music[_musicActive];
            if (current.clip == clip && current.isPlaying) return;

            int next = current.isPlaying ? 1 - _musicActive : _musicActive;
            var src = _music[next];
            src.clip = clip;
            src.loop = true;
            src.volume = 0f;
            src.Play();
            // Resume where the previous scene left this loop, so a scene load is not a restart.
            if (s_lastMusicId == clip.name && s_lastMusicTime > 0f && s_lastMusicTime < clip.length)
                src.time = s_lastMusicTime;
            s_lastMusicId = null;

            _musicActive = next;
            _musicFade = instant ? 1f : 0f;
            if (instant) _music[1 - next].Stop();
            ApplyLevels();
        }

        // ------------------------------------------------------------------ event handlers

        void OnCastStarted() => Play("sfx_cast");
        void OnBobberLanded() => Play("sfx_splash");
        void OnBiteStarted() => Play("sfx_bite");
        void OnTapResolved(bool hit, bool perfect) => Play(hit ? (perfect ? "sfx_tap_perfect" : "sfx_tap_hit") : "sfx_tap_miss");
        void OnCastFailed(string reason) => Play("sfx_fail", 0.8f);
        void OnFishSold(int coins, int count) => Play("sfx_coin");
        void OnUpgradePurchased(string kind, int level) => Play("sfx_buy");
        void OnPurchaseDenied() => Play("sfx_denied");
        void OnPanelOpened(string id) => Play("sfx_ui_open", 0.8f);
        void OnPanelClosed() => Play("sfx_ui_close", 0.8f);
        void OnBoarded() => Play("sfx_board");

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            if (species == null) return;
            if (species.isJunk) { Play("sfx_tap_miss", 0.6f); return; }
            Play(species.rarity >= Rarity.Rare ? "sfx_catch_rare" : "sfx_catch");
        }

        void OnPhaseChanged(DayPhase phase)
        {
            PlayMusic(MusicFor(phase));
            _nightTarget = NightLevel(phase);
        }
    }
}
