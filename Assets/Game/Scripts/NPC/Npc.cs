using UnityEngine;
using UnityEngine.Tilemaps;

namespace ChillCoast
{
    /// <summary>
    /// A villager. Idles a few seconds, strolls to a random land cell near home, and stops to face
    /// the player when they come close. Talking cycles through a handful of cosy lines. At night
    /// everyone drifts back to their home spot and stands still.
    /// Movement is plain transform steps checked against <see cref="WorldGrid.IsLand"/> and the pier
    /// planks, so no Rigidbody is needed; the collider only keeps the player from walking through.
    /// </summary>
    public class Npc : MonoBehaviour
    {
        public string displayName = "Người dân";
        [TextArea] public string[] lines = new string[0];
        [Tooltip("Optional line used instead of the first one during the night phase.")]
        public string nightLine;

        public DirectionalSpriteAnimator anim;
        [Tooltip("Optional '…' bubble shown while the NPC waits for the player next to them.")]
        public SpriteRenderer bubble;

        [Header("Wander")]
        public Vector2 home;
        public float wanderRadius = 4f;
        public float moveSpeed = 1.5f;
        public float idleMin = 2f, idleMax = 5f;
        [Tooltip("The NPC stops and turns to the player inside this range.")]
        public float noticeRadius = 1.5f;
        [Tooltip("Seconds of standing still after a chat.")]
        public float talkPause = 3f;

        Tilemap _dock;
        Vector2 _target;
        bool _walking;
        float _idleTimer;
        float _pauseUntil;
        int _lineIndex;
        Facing _facing = Facing.Down;
        readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
        ContactFilter2D _filter;

        public bool IsWalking => _walking;

        void Start()
        {
            if (home == Vector2.zero) home = transform.position;
            _idleTimer = Random.Range(idleMin, idleMax);
            _filter = new ContactFilter2D { useTriggers = false, useLayerMask = false };

            var grid = WorldGrid.Instance;
            if (grid != null && grid.grid != null)
            {
                var dock = grid.grid.transform.Find("Dock");
                if (dock != null) _dock = dock.GetComponent<Tilemap>();
            }

            if (anim != null) anim.Play("idle", _facing, true);
            if (bubble != null) bubble.enabled = false;
        }

        void Update()
        {
            var player = PlayerController.Instance;
            bool near = player != null && Vector2.Distance(player.transform.position, transform.position) <= noticeRadius;
            bool night = GameManager.Instance != null && GameManager.Instance.Time != null
                         && GameManager.Instance.Time.Phase == DayPhase.Night;

            if (near)
            {
                // Stop and turn to whoever came to say hello.
                _walking = false;
                Face(PlayerController.FacingFrom((Vector2)player.transform.position - (Vector2)transform.position));
                PlayAnim("idle");
                if (bubble != null) bubble.enabled = true;
                return;
            }
            if (bubble != null) bubble.enabled = false;

            if (Time.time < _pauseUntil) { PlayAnim("idle"); return; }

            if (_walking)
            {
                Step();
                return;
            }

            _idleTimer -= Time.deltaTime;
            PlayAnim("idle");
            if (_idleTimer > 0f) return;
            _idleTimer = Random.Range(idleMin, idleMax);

            if (night)
            {
                // Head home once, then stay put until morning.
                if (Vector2.Distance(transform.position, home) > 0.6f && Reachable(home)) BeginWalk(home);
                return;
            }

            if (PickTarget(out var target)) BeginWalk(target);
        }

        // ------------------------------------------------------------------ talking

        /// <summary>Wired to the Interactable by the scene builder.</summary>
        public void Talk()
        {
            if (lines == null || lines.Length == 0) return;

            var player = PlayerController.Instance;
            if (player != null)
            {
                Face(PlayerController.FacingFrom((Vector2)player.transform.position - (Vector2)transform.position));
                player.FaceTowards(transform.position);
            }

            var gm = GameManager.Instance;
            bool night = gm != null && gm.Time != null && gm.Time.Phase == DayPhase.Night;
            string line = lines[_lineIndex % lines.Length];
            if (night && _lineIndex % lines.Length == 0 && !string.IsNullOrEmpty(nightLine)) line = nightLine;
            _lineIndex = (_lineIndex + 1) % lines.Length;

            gm?.ShowMessage($"{displayName}: {line}");
            _walking = false;
            _pauseUntil = Time.time + talkPause;
            PlayAnim("idle");
        }

        // ------------------------------------------------------------------ wandering

        bool PickTarget(out Vector2 target)
        {
            var grid = WorldGrid.Instance;
            target = default;
            if (grid == null) return false;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                var offset = Random.insideUnitCircle * wanderRadius;
                var cell = grid.CellOf(home + offset);
                var centre = grid.CellCenter(cell);
                var candidate = new Vector2(centre.x, centre.y);
                if (Vector2.Distance(candidate, transform.position) < 1f) continue;
                if (!Walkable(candidate) || !Reachable(candidate)) continue;
                target = candidate;
                return true;
            }
            return false;
        }

        void BeginWalk(Vector2 target)
        {
            _target = target;
            _walking = true;
            Face(PlayerController.FacingFrom(target - (Vector2)transform.position));
            PlayAnim("walk");
        }

        void Step()
        {
            Vector2 pos = transform.position;
            var delta = _target - pos;
            float dist = delta.magnitude;
            if (dist < 0.05f) { Arrive(); return; }

            float step = Mathf.Min(moveSpeed * Time.deltaTime, dist);
            var next = pos + delta / dist * step;
            if (!Walkable(next)) { Arrive(); return; }

            transform.position = new Vector3(next.x, next.y, transform.position.z);
            Face(PlayerController.FacingFrom(delta));
            PlayAnim("walk");
        }

        void Arrive()
        {
            _walking = false;
            _idleTimer = Random.Range(idleMin, idleMax);
            PlayAnim("idle");
        }

        /// <summary>Land, and never the pier planks (which WorldGrid counts as land).</summary>
        bool Walkable(Vector2 p)
        {
            var grid = WorldGrid.Instance;
            if (grid == null) return false;
            var cell = grid.CellOf(p);
            if (!grid.IsLand(cell)) return false;
            if (_dock != null && _dock.HasTile(cell)) return false;
            return true;
        }

        /// <summary>Straight line to the target is clear of props (palms, rocks, huts) and other villagers.</summary>
        bool Reachable(Vector2 target)
        {
            Vector2 from = transform.position;
            var dir = target - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;
            int n = Physics2D.CircleCast(from, 0.25f, dir / dist, _filter, _hits, dist);
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                return false;
            }
            return true;
        }

        void Face(Facing f) { _facing = f; }

        void PlayAnim(string clip)
        {
            if (anim != null) anim.Play(clip, _facing);
        }
    }
}
