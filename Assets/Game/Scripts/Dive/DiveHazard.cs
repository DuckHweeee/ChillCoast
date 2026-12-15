using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Things that sting or bite. Sharks patrol a lane and rush the diver when close; jellyfish drift
    /// up and down; the sea angler crawls slowly along the abyss floor. The diver handles the touch
    /// itself (<see cref="DiverController.OnTriggerEnter2D"/>), so this only moves and animates.
    /// </summary>
    public class DiveHazard : MonoBehaviour
    {
        public enum Kind { Shark, Jellyfish, Angler }

        public Kind kind = Kind.Jellyfish;
        public SideAnimator anim;
        public SpriteRenderer sprite;
        public DiveLevel level;

        [Header("Motion")]
        public float patrolSpeed = 1.4f;
        public float chaseSpeed = 3.4f;
        public float chaseRange = 6f;
        public float laneY = -12f;
        public float driftAmplitude = 3f;
        public float driftPeriod = 7f;
        public int direction = 1;

        float _phase;
        float _turnTimer;
        bool _chasing;

        void Start()
        {
            _phase = Random.value * 10f;
            _turnTimer = Random.Range(4f, 9f);
            if (anim != null)
            {
                anim.Play(kind == Kind.Shark ? "swim" : "idle", true);
                if (!anim.Has("idle") && anim.Has("swim")) anim.Play("swim", true);
            }
            ApplyFacing();
        }

        void Update()
        {
            switch (kind)
            {
                case Kind.Shark: UpdateShark(); break;
                case Kind.Angler: UpdateAngler(); break;
                default: UpdateJelly(); break;
            }
        }

        void UpdateJelly()
        {
            var p = transform.position;
            float t = (Time.time + _phase) * Mathf.PI * 2f / driftPeriod;
            p.y = laneY + Mathf.Sin(t) * driftAmplitude;
            p.x += Mathf.Cos(t * 0.5f) * 0.35f * Time.deltaTime;
            if (level != null) p.x = Mathf.Clamp(p.x, level.MinX + 1f, level.MaxX - 1f);
            transform.position = p;
        }

        void UpdateShark()
        {
            var diver = DiveManager.Instance != null ? DiveManager.Instance.diver : null;
            var p = transform.position;
            float dist = diver != null ? Vector2.Distance(p, diver.transform.position) : 999f;
            bool chase = diver != null && diver.InputEnabled && dist < chaseRange;
            if (chase != _chasing)
            {
                _chasing = chase;
                if (anim != null) anim.Play(chase && anim.Has("bite") ? "bite" : "swim", true);
            }

            if (chase)
            {
                var to = (Vector2)(diver.transform.position - p);
                if (Mathf.Abs(to.x) > 0.3f) direction = to.x > 0f ? 1 : -1;
                var step = to.normalized * chaseSpeed * Time.deltaTime;
                p += (Vector3)step;
            }
            else
            {
                _turnTimer -= Time.deltaTime;
                if (_turnTimer <= 0f) { _turnTimer = Random.Range(4f, 9f); direction = -direction; }
                p.x += direction * patrolSpeed * Time.deltaTime;
                p.y = Mathf.MoveTowards(p.y, laneY + Mathf.Sin((Time.time + _phase) * 0.8f) * 0.6f, Time.deltaTime * 1.5f);
            }

            if (level != null)
            {
                if (p.x < level.MinX + 1.5f) { p.x = level.MinX + 1.5f; direction = 1; }
                if (p.x > level.MaxX - 1.5f) { p.x = level.MaxX - 1.5f; direction = -1; }
                p.y = Mathf.Clamp(p.y, level.MinY + 1f, level.SurfaceBand - 1.5f);
            }
            transform.position = p;
            ApplyFacing();
        }

        void UpdateAngler()
        {
            var p = transform.position;
            _turnTimer -= Time.deltaTime;
            if (_turnTimer <= 0f) { _turnTimer = Random.Range(6f, 12f); direction = -direction; }
            p.x += direction * patrolSpeed * Time.deltaTime;
            p.y = laneY + Mathf.Sin((Time.time + _phase) * 0.9f) * 0.3f;
            if (level != null)
            {
                if (p.x < level.MinX + 1.5f) { p.x = level.MinX + 1.5f; direction = 1; }
                if (p.x > level.MaxX - 1.5f) { p.x = level.MaxX - 1.5f; direction = -1; }
            }
            transform.position = p;
            ApplyFacing();
        }

        void ApplyFacing()
        {
            if (kind == Kind.Jellyfish) return;   // rotated to face up; no mirroring
            if (anim != null) anim.FlipX = direction < 0;
            else if (sprite != null) sprite.flipX = direction < 0;
        }
    }
}
