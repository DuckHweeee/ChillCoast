using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A crab on the sand. It sidles about its own patch of beach, stops to feel around, and
    /// scuttles for the nearest cover when the player crowds it — the shoreline is never empty,
    /// but nothing here can be caught, so the economy stays exactly where the tests left it.
    /// Movement is plain transform steps checked against <see cref="WorldGrid"/>, like the villagers.
    /// </summary>
    public class SeaCritter : MonoBehaviour
    {
        public SpriteRenderer body;

        [Tooltip("Walk cycle seen from the front — the crab is coming towards the camera.")]
        public Sprite[] frontFrames = new Sprite[0];
        [Tooltip("Walk cycle seen from behind.")]
        public Sprite[] backFrames = new Sprite[0];

        public float fps = 6f;
        public float speed = 0.55f;
        public float fleeSpeed = 2.3f;

        [Tooltip("How far from its spawn the critter will wander.")]
        public float roamRadius = 2.5f;
        [Tooltip("Closer than this and it bolts.")]
        public float shyRadius = 1.5f;
        [Tooltip("Seconds it keeps running after being startled.")]
        public float fleeTime = 1.6f;

        [TextArea, Tooltip("What the game says when the player crouches down for a look.")]
        public string line = "Con cua né sang một bên, giơ càng lên dọa.";

        [Tooltip("Shown instead of the name when the player looks at it.")]
        public string displayName = "Cua";

        Vector2 _home;
        Vector2 _target;
        float _frameTimer;
        int _frame;
        float _restTimer;
        float _fleeUntil;
        bool _walking;

        void Start()
        {
            _home = transform.position;
            _target = _home;
            _restTimer = Random.Range(0.5f, 2.5f);
            _frame = Random.Range(0, 4);
            ApplyFrame(Vector2.down);
        }

        void Update()
        {
            var me = (Vector2)transform.position;
            var player = PlayerController.Instance;

            if (player != null)
            {
                var away = me - (Vector2)player.transform.position;
                if (away.sqrMagnitude <= shyRadius * shyRadius)
                {
                    _fleeUntil = Time.time + fleeTime;
                    // Run directly away, but stay inside the patch so it never ends up in the sea.
                    _target = ClampToPatch(me + away.normalized * roamRadius, roamRadius * 1.5f);
                }
            }

            bool fleeing = Time.time < _fleeUntil;
            var step = _target - me;

            if (step.sqrMagnitude < 0.02f && !fleeing)
            {
                _walking = false;
                _restTimer -= Time.deltaTime;
                if (_restTimer <= 0f)
                {
                    _restTimer = Random.Range(1.5f, 4.5f);
                    _target = ClampToPatch(_home + Random.insideUnitCircle * roamRadius, roamRadius);
                }
            }
            else
            {
                _walking = true;
                var dir = step.normalized;
                var next = me + dir * (fleeing ? fleeSpeed : speed) * Time.deltaTime;
                if (Walkable(next)) transform.position = next;
                else _target = me;          // hemmed in: stop and pick somewhere else next tick
                Animate(dir);
            }

            if (!_walking) Animate(Vector2.down);
        }

        /// <summary>Nearest point to <paramref name="wanted"/> that is dry land within the patch.</summary>
        Vector2 ClampToPatch(Vector2 wanted, float radius)
        {
            var offset = Vector2.ClampMagnitude(wanted - _home, radius);
            var candidate = _home + offset;
            // Walk back towards home until the spot is on land — the beach edge is never far.
            for (int i = 0; i < 6 && !Walkable(candidate); i++)
                candidate = Vector2.Lerp(candidate, _home, 0.35f);
            return Walkable(candidate) ? candidate : _home;
        }

        /// <summary>
        /// Dry sand: land, and not the outermost ring of it. The shore tileset paints that ring as
        /// the waterline itself, so a crab standing on it looks like it is out for a swim.
        /// </summary>
        static bool Walkable(Vector2 position)
        {
            var grid = WorldGrid.Instance;
            if (grid == null) return true;

            var cell = grid.CellOf(position);
            if (!grid.IsLand(cell)) return false;
            for (int i = 0; i < Cardinals.Length; i++)
                if (!grid.IsLand(cell + Cardinals[i])) return false;
            return true;
        }

        static readonly Vector3Int[] Cardinals =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
        };

        void Animate(Vector2 dir)
        {
            if (_walking)
            {
                _frameTimer += Time.deltaTime;
                float period = 1f / Mathf.Max(1f, fps);
                while (_frameTimer >= period)
                {
                    _frameTimer -= period;
                    _frame++;
                }
            }
            ApplyFrame(dir);
        }

        void ApplyFrame(Vector2 dir)
        {
            if (body == null) return;
            var frames = dir.y > 0.35f && backFrames.Length > 0 ? backFrames : frontFrames;
            if (frames == null || frames.Length == 0) return;

            body.sprite = frames[_frame % frames.Length];
            if (Mathf.Abs(dir.x) > 0.1f) body.flipX = dir.x < 0f;
        }

        /// <summary>Interactable target: have a look, and send it scuttling.</summary>
        public void Look()
        {
            _fleeUntil = Time.time + fleeTime;
            _target = ClampToPatch(_home + Random.insideUnitCircle.normalized * roamRadius, roamRadius);
            GameManager.Instance?.ShowDialogue(displayName, line);
        }
    }
}
