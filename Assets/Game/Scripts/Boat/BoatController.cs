using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A small sailboat the player boards from the dock. It only travels as far out as its hull
    /// is rated for, and it is the only way to reach the outer fishing zones.
    /// </summary>
    public class BoatController : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public Transform seat;
        public Sprite[] horizontalFrames;   // side view, two-frame bob
        public Sprite[] verticalFrames;     // bow-up view, two-frame bob

        public float acceleration = 9f;
        public float drag = 2.6f;
        public float bobFps = 2.6f;

        public bool Aboard { get; private set; }
        public Facing Heading { get; private set; } = Facing.Down;

        Vector2 _velocity;
        float _bobTimer;
        int _bobFrame;

        PlayerController _playerRef;
        FishingController _fishingRef;
        bool _fishingLooked;

        // Resolved on first use: Awake order between the player and the boat is not guaranteed,
        // and a save restored from GameManager.Start may board before this Start would run.
        PlayerController _player => _playerRef != null ? _playerRef : (_playerRef = PlayerController.Instance);

        FishingController _fishing
        {
            get
            {
                if (_fishingRef == null && !_fishingLooked)
                {
                    _fishingLooked = true;
                    _fishingRef = GameManager.Instance != null && GameManager.Instance.Fishing != null
                        ? GameManager.Instance.Fishing
                        : FindFirstObjectByType<FishingController>();
                }
                return _fishingRef;
            }
        }

        void Awake() => ApplySprite();

        void Update()
        {
            _bobTimer += Time.deltaTime;
            if (_bobTimer >= 1f / bobFps)
            {
                _bobTimer = 0f;
                _bobFrame ^= 1;
                ApplySprite();
            }

            if (!Aboard) return;
            if (_fishing != null && _fishing.Phase != FishingPhase.Idle) { Coast(); return; }
            if (GameManager.Instance != null && GameManager.Instance.UIBlocking) { Coast(); return; }

            var input = GameInput.Move;

            var boat = GameManager.Instance.Catalog.Boat(GameManager.Instance.Progress.BoatLevel);
            _velocity += input * acceleration * Time.deltaTime;
            _velocity = Vector2.ClampMagnitude(_velocity, boat.speed);
            _velocity = Vector2.MoveTowards(_velocity, Vector2.zero, drag * Time.deltaTime * (input.sqrMagnitude < 0.01f ? 2f : 0.4f));

            if (input.sqrMagnitude > 0.01f)
            {
                Heading = PlayerController.FacingFrom(input);
                ApplySprite();
                _player.SetFacing(Heading);
            }

            var next = (Vector2)transform.position + _velocity * Time.deltaTime;
            transform.position = ClampToSailableWater(next);
        }

        void Coast()
        {
            _velocity = Vector2.MoveTowards(_velocity, Vector2.zero, drag * 2f * Time.deltaTime);
            transform.position = ClampToSailableWater((Vector2)transform.position + _velocity * Time.deltaTime);
        }

        /// <summary>Keeps the hull off the beach and inside the band of sea its level allows.</summary>
        Vector2 ClampToSailableWater(Vector2 desired)
        {
            var grid = WorldGrid.Instance;
            var zones = ZoneManager.Instance;
            var current = (Vector2)transform.position;

            var boat = GameManager.Instance.Catalog.Boat(GameManager.Instance.Progress.BoatLevel);

            // Resolve each axis on its own so sliding along an obstacle still works.
            var result = current;
            var tryX = new Vector2(desired.x, current.y);
            if (Sailable(tryX, grid, zones, boat.maxZone)) result.x = desired.x;
            var tryY = new Vector2(result.x, desired.y);
            if (Sailable(tryY, grid, zones, boat.maxZone)) result.y = desired.y;

            if (result != desired) _velocity *= 0.35f;
            return result;
        }

        bool Sailable(Vector2 p, WorldGrid grid, ZoneManager zones, Zone maxZone)
        {
            if (grid.IsLand(p)) return false;
            if (!grid.InBounds(grid.CellOf(p))) return false;
            return zones.CanSailTo(p, maxZone);
        }

        public bool CanBoard(Vector3 from) => !Aboard && Vector2.Distance(from, transform.position) <= 1.8f;

        /// <summary>Moves the hull without physics — used when a save is restored.</summary>
        public void Place(Vector2 position, Facing heading)
        {
            _velocity = Vector2.zero;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            Heading = heading;
            ApplySprite();
        }

        /// <param name="announce">False when restoring a save, so no toast or event fires for a boarding that already happened.</param>
        public void Board(bool announce = true)
        {
            if (Aboard) return;
            if (_player == null) { Debug.LogWarning("[Boat] Board() before the player exists."); return; }
            Aboard = true;
            _velocity = Vector2.zero;

            _player.SetAboard(true);
            _player.transform.SetParent(seat, false);
            _player.transform.localPosition = Vector3.zero;
            _player.SetState(PlayerState.Boating);
            _player.SetFacing(Heading);
            if (!announce) return;
            GameEvents.RaiseBoarded();
            GameManager.Instance.ShowMessage("Lên thuyền. E để xuống, Space để câu.");
        }

        public void Disembark()
        {
            if (!Aboard) return;

            var landing = FindLanding(WorldGrid.Instance, transform.position);

            if (landing == null)
            {
                GameManager.Instance.ShowMessage("Xa bờ quá, không lên được.");
                return;
            }

            Unseat();
            _player.Teleport(WorldGrid.Instance.CellCenter(landing.Value));
            GameEvents.RaiseDisembarked();
        }

        /// <summary>Takes the player out of the boat with no landing search or event — the caller places them.</summary>
        public void Unseat()
        {
            if (!Aboard) return;
            Aboard = false;
            _player.transform.SetParent(null, true);
            _player.SetAboard(false);
            _player.SetState(PlayerState.Free);
        }

        /// <summary>
        /// Nearest land cell within four tiles that nothing solid (palm, rock, hut) is standing on,
        /// so the player never pops out inside a collider. Falls back to any land cell.
        /// </summary>
        public static Vector3Int? FindLanding(WorldGrid grid, Vector3 from)
        {
            var origin = grid.CellOf(from);
            Vector3Int? best = null, anyLand = null;
            float bestDistance = float.MaxValue, anyDistance = float.MaxValue;

            for (int dx = -4; dx <= 4; dx++)
                for (int dy = -4; dy <= 4; dy++)
                {
                    var c = origin + new Vector3Int(dx, dy, 0);
                    if (!grid.IsLand(c)) continue;
                    float d = Vector2.Distance(from, grid.CellCenter(c));

                    if (d < anyDistance) { anyDistance = d; anyLand = c; }
                    if (d < bestDistance && Physics2D.OverlapCircle(grid.CellCenter(c), 0.3f) == null)
                    {
                        bestDistance = d;
                        best = c;
                    }
                }

            return best ?? anyLand;
        }

        void ApplySprite()
        {
            if (sprite == null) return;
            bool vertical = Heading == Facing.Up || Heading == Facing.Down;
            var frames = vertical ? verticalFrames : horizontalFrames;
            if (frames == null || frames.Length == 0) return;

            sprite.sprite = frames[_bobFrame % frames.Length];
            sprite.flipX = Heading == Facing.Left;
            sprite.flipY = Heading == Facing.Down;
        }
    }
}
