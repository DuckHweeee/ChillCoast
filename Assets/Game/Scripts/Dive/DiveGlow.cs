using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The emission layer of one dive sprite: a second renderer, drawn just in front of the thing it
    /// lights, showing the SpearFishing pack's "Emission Maps" cell for whatever frame the sprite is
    /// on. It is invisible near the surface and fades in with depth, so the deeper tiers of the pool
    /// are lit by their own bioluminescence while the shallows stay plain daylight art.
    /// <para>
    /// Static glows (corals, floor crystals) are wired with <see cref="source"/> null and their
    /// component disabled — <see cref="DiveLevel.ApplyZone"/> calls <see cref="Apply"/> once per dive.
    /// Animated ones (seaweed, jellyfish, the angler's lamp) keep following their source frame.
    /// </para>
    /// </summary>
    public class DiveGlow : MonoBehaviour
    {
        [Header("Wiring")]
        public SpriteRenderer target;
        [Tooltip("The lit sprite this glow shadows. Null for a glow that never changes frame.")]
        public SpriteRenderer source;
        public DiveLevel level;

        [Header("Frame lookup (parallel arrays, source frame -> glow frame)")]
        public Sprite[] sourceFrames;
        public Sprite[] glowFrames;

        [Header("Look")]
        public Color color = Color.white;
        [Tooltip("Depth (0 surface, 1 floor) where the glow starts to show.")]
        [Range(0f, 1f)] public float depthStart = 0.3f;
        [Tooltip("Depth where the glow reaches full strength.")]
        [Range(0f, 1f)] public float depthFull = 0.85f;
        [Tooltip("Strength at full depth before the zone's own multiplier.")]
        [Range(0f, 2f)] public float strength = 1f;
        public float pulseAmplitude = 0.18f;
        public float pulsePeriod = 2.6f;

        /// <summary>Set by <see cref="DiveLevel.ApplyZone"/>: deep water and night glow brighter.</summary>
        [HideInInspector] public float zoneScale = 1f;

        float _phase;

        void Awake()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
            _phase = Random.value * 10f;
        }

        void OnEnable() => Apply();

        void LateUpdate()
        {
            Follow();
            Apply();
        }

        /// <summary>Copy the source's current frame and mirroring onto the glow layer.</summary>
        void Follow()
        {
            if (source == null || target == null) return;
            target.flipX = source.flipX;
            target.flipY = source.flipY;
            var glow = Lookup(source.sprite);
            if (glow != target.sprite) target.sprite = glow;
        }

        Sprite Lookup(Sprite from)
        {
            if (from == null || sourceFrames == null || glowFrames == null) return null;
            int n = Mathf.Min(sourceFrames.Length, glowFrames.Length);
            for (int i = 0; i < n; i++)
                if (sourceFrames[i] == from) return glowFrames[i];
            return null;
        }

        /// <summary>Fade the glow for the current depth, zone and pulse.</summary>
        public void Apply()
        {
            if (target == null) return;
            float t = level != null ? level.DepthT(transform.position.y) : 1f;
            float depth = depthFull <= depthStart ? 1f : Mathf.Clamp01((t - depthStart) / (depthFull - depthStart));
            float pulse = pulseAmplitude <= 0f ? 1f
                : 1f + pulseAmplitude * Mathf.Sin((Time.time + _phase) * Mathf.PI * 2f / Mathf.Max(0.1f, pulsePeriod));
            float a = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, depth) * strength * zoneScale * pulse);
            var c = color;
            c.a *= a;
            target.color = c;
            if (target.enabled != a > 0.004f) target.enabled = a > 0.004f;
        }
    }
}
