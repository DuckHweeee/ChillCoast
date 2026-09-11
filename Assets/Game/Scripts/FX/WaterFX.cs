using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Foam splashes and ripple rings at the bobber. The two particle systems are built by FxSetup;
    /// this component only decides when and where to emit. The ripple sprite is drawn at runtime so
    /// no texture asset is needed.
    /// </summary>
    public class WaterFX : MonoBehaviour
    {
        public static WaterFX Instance { get; private set; }

        public ParticleSystem splash;
        public ParticleSystem ripple;
        public Bobber bobber;
        public FishingController fishing;

        [Tooltip("Seconds between ripples while a fish is nibbling.")]
        public float biteRippleInterval = 0.4f;

        float _rippleTimer;
        Texture2D _ringTexture;

        void Awake()
        {
            Instance = this;
            if (ripple != null)
            {
                var renderer = ripple.GetComponent<ParticleSystemRenderer>();
                if (renderer != null && renderer.sharedMaterial != null)
                {
                    _ringTexture = MakeRingTexture(32);
                    renderer.material.mainTexture = _ringTexture;   // instance, not the shared asset
                }
            }
        }

        void Start()
        {
            GameEvents.BobberLanded += OnBobberLanded;
            GameEvents.BiteStarted += OnBiteStarted;
            GameEvents.FishLanded += OnFishLanded;
            GameEvents.CastFailed += OnCastFailed;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameEvents.BobberLanded -= OnBobberLanded;
            GameEvents.BiteStarted -= OnBiteStarted;
            GameEvents.FishLanded -= OnFishLanded;
            GameEvents.CastFailed -= OnCastFailed;
            if (_ringTexture != null) Destroy(_ringTexture);
        }

        void Update()
        {
            if (fishing == null || fishing.Phase != FishingPhase.Bite) { _rippleTimer = 0f; return; }
            _rippleTimer -= Time.deltaTime;
            if (_rippleTimer <= 0f)
            {
                _rippleTimer = biteRippleInterval;
                Ripple(BobberPos(), 0.8f);
            }
        }

        Vector3 BobberPos() => bobber != null ? bobber.Target : transform.position;

        /// <summary>Foam burst at a world position; scale 1 is a bobber landing.</summary>
        public void Splash(Vector3 pos, float scale)
        {
            if (splash == null) return;
            splash.transform.position = pos;
            var main = splash.main;
            main.startSpeedMultiplier = 2.6f * scale;
            splash.Emit(Mathf.RoundToInt(Random.Range(8, 15) * scale));
        }

        /// <summary>One expanding ring at a world position.</summary>
        public void Ripple(Vector3 pos, float scale)
        {
            if (ripple == null) return;
            ripple.transform.position = pos;
            var main = ripple.main;
            main.startSizeMultiplier = scale;
            ripple.Emit(1);
        }

        void OnBobberLanded()
        {
            var p = BobberPos();
            Splash(p, 1f);
            Ripple(p, 1f);
        }

        void OnBiteStarted() => Ripple(BobberPos(), 1f);

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            var p = BobberPos();
            Splash(p, species != null && species.rarity >= Rarity.Rare ? 2.2f : 1.6f);
            Ripple(p, 1.4f);
        }

        void OnCastFailed(string reason)
        {
            // Before the controller resets: Casting means the bobber never hit the water.
            if (fishing != null && fishing.Phase == FishingPhase.Casting) return;
            var p = BobberPos();
            Splash(p, 1.3f);
            Ripple(p, 1.2f);
        }

        /// <summary>A crisp 2px white ring on transparent, point-filtered so it stays pixel-art.</summary>
        static Texture2D MakeRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float outer = size * 0.5f - 0.5f;
            float inner = outer - 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    bool on = d <= outer && d >= inner;
                    pixels[y * size + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
