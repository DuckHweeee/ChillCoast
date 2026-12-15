using System;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A small sailboat the player boards from the dock. It only travels as far out as its hull
    /// is rated for, and it is the only way to reach the outer fishing zones.
    /// </summary>
    public class BoatController : MonoBehaviour
    {
        /// <summary>
        /// One hull's worth of art: three views, each a two-frame bob. The bow views are drawn
        /// separately rather than mirrored, because a mast has to keep pointing up the screen
        /// whichever way the boat is sailing.
        /// </summary>
        [Serializable]
        public class HullArt
        {
            public Sprite[] side;      // bow to the right; mirrored for Left
            public Sprite[] bowUp;     // sailing away from the camera
            public Sprite[] bowDown;   // sailing towards it

            public bool Complete => side != null && side.Length > 0
                                 && bowUp != null && bowUp.Length > 0
                                 && bowDown != null && bowDown.Length > 0;
        }

        public SpriteRenderer sprite;
        public Transform seat;

        [Tooltip("One entry per level of UpgradeCatalog.boats, poorest hull first.")]
        public HullArt[] hulls = new HullArt[0];

        public float acceleration = 9f;
        public float drag = 2.6f;
        public float bobFps = 2.6f;

        [Tooltip("Where the boat lives when nobody is using it — the water off the home pier. Set by the scene builder.")]
        public Vector2 dockPosition;

        [Tooltip("How far the boat may be for 'E' to still count as boarding.")]
        public float boardRange = 1.8f;

        /// <summary>The hull can be called to the player's shore when it is at least this far away.</summary>
        public const float CallRange = 2.5f;

        float _wallMessageCooldown;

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

            if (result != desired)
            {
                _velocity *= 0.35f;

                // Open water that this hull is not rated for: say so, so the invisible edge of the
                // zone never reads as a bug. Land and the sea edge stay silent.
                if (Aboard && grid.IsWater(desired) && grid.InBounds(grid.CellOf(desired)) && !zones.CanSailTo(desired, boat.maxZone))
                {
                    if (_wallMessageCooldown <= 0f)
                    {
                        _wallMessageCooldown = 3f;
                        var target = zones.NearestIsland(desired);
                        string where = target != null ? target.displayName : "vùng đó";
                        GameManager.Instance.ShowMessage($"{boat.displayName} không ra tới {where} được — nâng cấp thuyền ở quán ông Bảy Râu.");
                    }
                }
            }
            if (_wallMessageCooldown > 0f) _wallMessageCooldown -= Time.deltaTime;
            return result;
        }

        bool Sailable(Vector2 p, WorldGrid grid, ZoneManager zones, Zone maxZone)
        {
            if (grid.IsLand(p)) return false;
            if (!grid.InBounds(grid.CellOf(p))) return false;
            return zones.CanSailTo(p, maxZone);
        }

        public bool CanBoard(Vector3 from) => !Aboard && Vector2.Distance(from, transform.position) <= boardRange;

        /// <summary>
        /// True when the player stands on land beside open water while the boat is somewhere else:
        /// pressing E then brings the hull to them instead of leaving them stranded.
        /// </summary>
        public bool CanCall(Vector3 from)
        {
            if (Aboard || CanBoard(from)) return false;
            if (Vector2.Distance(from, transform.position) < CallRange) return false;
            var grid = WorldGrid.Instance;
            if (grid == null || !grid.IsLand(from)) return false;
            return FindMooring(grid, from) != null;
        }

        /// <summary>Brings the boat to the water cell beside the player.</summary>
        public void CallTo(Vector3 from)
        {
            var grid = WorldGrid.Instance;
            var mooring = FindMooring(grid, from);
            if (mooring == null) return;
            Place(grid.CellCenter(mooring.Value), Heading);
            GameManager.Instance.ShowMessage("Thuyền đã về cạnh bờ.");
        }

        /// <summary>Sends the boat back to the home pier.</summary>
        public void ReturnToDock()
        {
            Place(dockPosition, Facing.Down);
        }

        /// <summary>Nearest open-water cell (within three tiles) that this hull could sit in beside a spot on land.</summary>
        public static Vector3Int? FindMooring(WorldGrid grid, Vector3 from)
        {
            var origin = grid.CellOf(from);
            Vector3Int? best = null;
            float bestDistance = float.MaxValue;
            for (int dx = -3; dx <= 3; dx++)
                for (int dy = -3; dy <= 3; dy++)
                {
                    var c = origin + new Vector3Int(dx, dy, 0);
                    if (!grid.IsWater(c)) continue;
                    float d = Vector2.Distance(from, grid.CellCenter(c));
                    if (d < bestDistance) { bestDistance = d; best = c; }
                }
            return best;
        }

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
            var grid = WorldGrid.Instance;
            var landingPos = grid.CellCenter(landing.Value);
            _player.Teleport(landingPos);

            // Park the hull where it can be boarded again: back at the pier when landing on the
            // home island, otherwise in the water right beside the player.
            var zones = ZoneManager.Instance;
            bool atHome = zones != null && zones.NearestIsland(landingPos) == zones.Home;
            if (atHome && dockPosition != Vector2.zero)
            {
                ReturnToDock();
            }
            else
            {
                var mooring = FindMooring(grid, landingPos);
                if (mooring != null) Place(grid.CellCenter(mooring.Value), Heading);
            }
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

        /// <summary>
        /// The hull the player has paid for. Read fresh rather than cached: ApplySprite already runs
        /// on every bob tick, so a hull bought at the shop is on the water within half a second.
        /// </summary>
        public HullArt CurrentHull
        {
            get
            {
                if (hulls == null || hulls.Length == 0) return null;
                var gm = GameManager.Instance;
                int level = gm != null && gm.Progress != null ? gm.Progress.BoatLevel : 0;
                return hulls[Mathf.Clamp(level, 0, hulls.Length - 1)];
            }
        }

        void ApplySprite()
        {
            if (sprite == null) return;
            var art = CurrentHull;
            if (art == null) return;

            var frames = Heading == Facing.Up ? art.bowUp
                       : Heading == Facing.Down ? art.bowDown
                       : art.side;
            if (frames == null || frames.Length == 0) return;

            sprite.sprite = frames[_bobFrame % frames.Length];
            sprite.flipX = Heading == Facing.Left;
            sprite.flipY = false;   // the bow views are drawn, not mirrored, so the mast stays up
        }
    }
}
