using System.Collections;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The diver: four-way swimming with acceleration and drag, a slow sink when idle, the speargun
    /// held in <see cref="gun"/> with its single tethered spear, and the hurt reaction hazards
    /// trigger. Input comes from <see cref="GameInput"/> unless <see cref="autoPilot"/> is set
    /// (DebugAutoPlay).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class DiverController : MonoBehaviour
    {
        [Header("Wiring")]
        public SideAnimator anim;
        public SpriteRenderer sprite;
        public DiveLevel level;
        public HarpoonGun gun;
        public Harpoon[] harpoons;
        public ParticleSystem bubbles;
        public Transform mouth;

        [Header("Swimming")]
        public float horizontalSpeed = 5f;
        public float verticalSpeed = 3.6f;
        public float acceleration = 14f;
        public float drag = 2.5f;
        [Tooltip("Shortest gap between shots; the line coming home is usually the slower gate.")]
        public float harpoonCooldown = 0.25f;
        public float bubbleInterval = 1.5f;

        [Header("Hurt")]
        public float knockback = 2f;
        public float invulnerableSeconds = 0.8f;

        /// <summary>+1 facing right, -1 facing left.</summary>
        public int Facing { get; private set; } = 1;
        public bool InputEnabled = true;
        public bool Invulnerable { get; private set; }
        /// <summary>True when a spear is on the gun — the held sprite and <see cref="Fire"/> both read it.</summary>
        public bool Loaded
        {
            get
            {
                if (harpoons == null) return false;
                foreach (var h in harpoons)
                    if (h != null && h.InFlight) return false;
                return true;
            }
        }
        /// <summary>Set by DiveAutoPlay; when true, <see cref="autoMove"/>/<see cref="autoFire"/> replace the player.</summary>
        public bool autoPilot;
        public Vector2 autoMove;
        public bool autoFire;
        /// <summary>Last movement request (player or autopilot) — DiveManager reads the "hold Up at the surface" gesture from it.</summary>
        public Vector2 MoveInput { get; private set; }
        public bool AtSurface => level != null && transform.position.y > level.SurfaceBand;

        Rigidbody2D _body;
        float _cooldown;
        float _bubbleTimer;
        float _shootTimer;
        bool _hurt;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0.15f;
            _body.freezeRotation = true;
            _body.linearDamping = drag;
        }

        void Update()
        {
            if (Time.timeScale == 0f) return;

            Vector2 move = Vector2.zero;
            bool fire = false;
            if (InputEnabled)
            {
                move = autoPilot ? Vector2.ClampMagnitude(autoMove, 1f) : GameInput.Move;
                fire = autoPilot ? autoFire : GameInput.CastDown;
                if (autoPilot) autoFire = false;
            }
            MoveInput = move;

            if (Mathf.Abs(move.x) > 0.2f) Facing = move.x > 0f ? 1 : -1;
            if (anim != null) anim.FlipX = Facing < 0;

            _cooldown -= Time.deltaTime;
            if (fire && _cooldown <= 0f) Fire();

            // Animation: shoot pose wins while the launch frames play, hurt while stunned.
            _shootTimer -= Time.deltaTime;
            if (anim != null && !_hurt)
            {
                if (_shootTimer > 0f) anim.Play("shoot");
                else if (move.sqrMagnitude > 0.05f) anim.Play("swim");
                else anim.Play("idle");
            }

            // Bubbles from the mouth every so often, a bigger puff while moving.
            _bubbleTimer -= Time.deltaTime;
            if (_bubbleTimer <= 0f && bubbles != null && !AtSurface)
            {
                _bubbleTimer = bubbleInterval * Random.Range(0.8f, 1.2f);
                var pos = mouth != null ? mouth.position : transform.position;
                var p = new ParticleSystem.EmitParams { position = pos };
                bubbles.Emit(p, move.sqrMagnitude > 0.05f ? 3 : 2);
            }
        }

        void FixedUpdate()
        {
            if (Time.timeScale == 0f) return;
            var move = MoveInput;
            var target = new Vector2(move.x * horizontalSpeed, move.y * verticalSpeed);
            var v = _body.linearVelocity;
            if (move.sqrMagnitude > 0.01f)
                v = Vector2.MoveTowards(v, target, acceleration * Time.fixedDeltaTime);
            // Surfacing: no bouncing out of the water.
            if (level != null && transform.position.y >= level.MaxY && v.y > 0f) v.y = 0f;
            _body.linearVelocity = v;

            if (level != null)
            {
                var p = level.Clamp(_body.position);
                if (p != _body.position) _body.position = p;
            }
        }

        /// <summary>
        /// Fire the spear off the gun in the facing direction. False when the line is still out or
        /// the shot is on cooldown — the gun shows its empty frame for exactly that time.
        /// </summary>
        public bool Fire()
        {
            if (_cooldown > 0f || harpoons == null) return false;
            foreach (var h in harpoons)
            {
                if (h == null || h.InFlight) continue;
                h.Launch(gun, Facing, this);
                _cooldown = harpoonCooldown;
                _shootTimer = 0.3f;
                if (anim != null) anim.Play("shoot", true);
                if (gun != null) gun.Kick();
                DiveAudio.Play("sfx_cast");
                return true;
            }
            return false;
        }

        /// <summary>Knocked by a hazard at <paramref name="from"/>: shove away, lose air, blink for a moment.</summary>
        public void Hurt(Vector2 from)
        {
            if (Invulnerable) return;
            var dir = ((Vector2)transform.position - from);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
            dir.Normalize();
            _body.linearVelocity = dir * knockback * 4f;
            DiveManager.Instance?.OnDiverHurt();
            DiveAudio.Play("sfx_tap_miss");
            StartCoroutine(HurtRoutine());
        }

        IEnumerator HurtRoutine()
        {
            Invulnerable = true;
            _hurt = true;
            if (anim != null) anim.Play("hurt", true);
            float t = 0f;
            while (t < invulnerableSeconds)
            {
                t += Time.deltaTime;
                if (sprite != null) sprite.color = Mathf.Repeat(t, 0.16f) < 0.08f ? new Color(1f, 0.55f, 0.55f, 0.6f) : Color.white;
                if (t > 0.35f) _hurt = false;
                yield return null;
            }
            if (sprite != null) sprite.color = Color.white;
            _hurt = false;
            Invulnerable = false;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!InputEnabled) return;
            var hazard = other.GetComponent<DiveHazard>();
            if (hazard != null) { Hurt(other.transform.position); return; }
            var loot = other.GetComponent<DiveLoot>();
            if (loot != null) loot.Collect(this);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            // A jellyfish that keeps drifting through the diver stings again once the blink ends.
            if (!InputEnabled || Invulnerable) return;
            if (other.GetComponent<DiveHazard>() != null) Hurt(other.transform.position);
        }
    }
}
