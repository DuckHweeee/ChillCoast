using System.Collections;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// One spearable fish. Swims across its lane with a gentle bob, turns now and then, darts when
    /// grazed, and once it has taken <see cref="hitsNeeded"/> harpoons it flashes, is pulled to the
    /// diver and is recorded in <see cref="DiveSession.Caught"/>.
    /// </summary>
    public class DiveCreature : MonoBehaviour
    {
        public SideAnimator anim;
        public SpriteRenderer sprite;
        public DiveLevel level;

        [Header("Species")]
        public string speciesId;
        public string displayName = "Cá";
        public Vector2 sizeRange = new Vector2(10f, 30f);
        public float swimSpeed = 1.5f;
        public int hitsNeeded = 1;
        public bool facesLeft;

        [Header("Motion")]
        public int direction = 1;
        public float laneY;
        public float bobAmplitude = 0.25f;
        public float bobPeriod = 2.4f;
        public float turnEvery = 6f;

        public int Hits { get; private set; }
        public bool Alive { get; private set; } = true;
        /// <summary>Raised when the creature leaves the pool or is caught, so the spawner can refill.</summary>
        public System.Action<DiveCreature> Removed;

        float _bobPhase;
        float _turnTimer;
        float _dartTimer;
        float _dartSpeed;
        float _hitFlash;
        Color _baseColor = Color.white;

        void Start()
        {
            _bobPhase = Random.value * 10f;
            _turnTimer = turnEvery * Random.Range(0.6f, 1.6f);
            if (sprite != null) _baseColor = sprite.color;
            ApplyFacing();
            if (anim != null) anim.Play("swim", true);
        }

        void Update()
        {
            if (!Alive) return;

            _turnTimer -= Time.deltaTime;
            if (_turnTimer <= 0f)
            {
                _turnTimer = turnEvery * Random.Range(0.6f, 1.6f);
                if (Random.value < 0.4f) Turn();
            }

            float speed = swimSpeed;
            if (_dartTimer > 0f) { _dartTimer -= Time.deltaTime; speed = _dartSpeed; }

            var p = transform.position;
            p.x += direction * speed * Time.deltaTime;
            p.y = laneY + Mathf.Sin((Time.time + _bobPhase) * Mathf.PI * 2f / bobPeriod) * bobAmplitude;
            transform.position = p;

            if (_hitFlash > 0f)
            {
                _hitFlash -= Time.deltaTime;
                if (sprite != null) sprite.color = _hitFlash > 0f ? new Color(1f, 0.5f, 0.5f) : _baseColor;
            }

            // Off the far edge of the pool — gone for good, the spawner sends another.
            if (level != null && (p.x < -level.halfWidth - 3f || p.x > level.halfWidth + 3f)) Remove();
        }

        public void Turn()
        {
            direction = -direction;
            ApplyFacing();
        }

        void ApplyFacing()
        {
            bool flip = direction < 0;
            if (facesLeft) flip = !flip;
            if (anim != null) anim.FlipX = flip;
            else if (sprite != null) sprite.flipX = flip;
        }

        /// <summary>A harpoon passed through. <paramref name="fromDir"/> is the spear's travel direction.</summary>
        public void Hit(Harpoon harpoon, int fromDir)
        {
            if (!Alive) return;
            Hits++;
            if (Hits >= Mathf.Max(1, hitsNeeded))
            {
                StartCoroutine(CatchRoutine(harpoon));
                return;
            }
            // Grazed: flee in the spear's direction for a moment.
            direction = fromDir == 0 ? direction : fromDir;
            ApplyFacing();
            _dartTimer = 0.7f;
            _dartSpeed = swimSpeed * 3f + 2f;
            _turnTimer = Mathf.Max(_turnTimer, 1.5f);
            _hitFlash = 0.15f;
            DiveAudio.Play("sfx_tap_hit");
        }

        IEnumerator CatchRoutine(Harpoon harpoon)
        {
            Alive = false;
            var collider = GetComponent<Collider2D>();
            if (collider != null) collider.enabled = false;
            if (anim != null && anim.Has("hurt")) anim.Play("hurt", true);

            // Flash white twice.
            for (int i = 0; i < 4; i++)
            {
                if (sprite != null) sprite.color = (i % 2 == 0) ? new Color(1.6f, 1.6f, 1.6f) : _baseColor;
                yield return new WaitForSeconds(0.06f);
            }

            var diver = DiveManager.Instance != null ? DiveManager.Instance.diver : null;
            var start = transform.position;
            float t = 0f;
            while (t < 1f && diver != null)
            {
                t += Time.deltaTime / 0.35f;
                var target = diver.transform.position;
                transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t));
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.5f, t);
                yield return null;
            }

            float size = Random.Range(sizeRange.x, sizeRange.y);
            DiveManager.Instance?.RegisterCatch(this, size);
            Remove();
        }

        void Remove()
        {
            Alive = false;
            Removed?.Invoke(this);
            Removed = null;
            Destroy(gameObject);
        }
    }
}
