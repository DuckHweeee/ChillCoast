using UnityEngine;
using UnityEngine.Tilemaps;

namespace ChillCoast
{
    /// <summary>
    /// A villager with a day of their own. Four stations — dawn, day, dusk, night — say where they
    /// should be and what they are doing there; when the clock turns over they walk to the next one
    /// and potter about it. The night station sends them through their own front door, where they
    /// stay until morning. Talking cycles their lines, prefers the line for the current part of the
    /// day, and hands over whatever their personal quest chain has to say.
    /// Movement is plain transform steps checked against <see cref="WorldGrid.IsLand"/> and the pier
    /// planks, so no Rigidbody is needed; the collider only keeps the player from walking through.
    /// </summary>
    public class Npc : MonoBehaviour
    {
        public string displayName = "Người dân";
        [Tooltip("Stable id used by the villager quest chains.")]
        public string villagerId;

        [TextArea] public string[] lines = new string[0];
        [Tooltip("Optional line used instead of the first one during the night phase.")]
        public string nightLine;

        public DirectionalSpriteAnimator anim;
        public SpriteRenderer body;
        [Tooltip("Optional '…' bubble shown while the NPC waits for the player next to them.")]
        public SpriteRenderer bubble;
        [Tooltip("Optional '!' / '?' marker shown when their quest chain wants attention.")]
        public SpriteRenderer questMarker;
        public Sprite questAvailableIcon, questReadyIcon;

        [Header("Home")]
        public Vector2 home;
        public VillagerHome house;

        [Header("Routine")]
        [Tooltip("One station per DayPhase: dawn, day, dusk, night.")]
        public VillagerStation[] stations = new VillagerStation[0];

        [Header("Wander")]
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

        DayPhase _phase = DayPhase.Day;
        VillagerStation _station;
        bool _indoors;
        Interactable _interactable;
        Collider2D _body;

        public bool IsWalking => _walking;
        /// <summary>True while they are inside their house for the night — nobody can talk to them.</summary>
        public bool Indoors => _indoors;

        /// <summary>The spot this part of the day happens around.</summary>
        Vector2 Anchor => _station != null ? _station.position : home;
        float Radius => _station != null ? _station.radius : wanderRadius;

        void Start()
        {
            if (home == Vector2.zero) home = transform.position;
            _idleTimer = Random.Range(idleMin, idleMax);
            _filter = new ContactFilter2D { useTriggers = false, useLayerMask = false };

            _interactable = GetComponent<Interactable>();
            _body = GetComponent<Collider2D>();

            var grid = WorldGrid.Instance;
            if (grid != null && grid.grid != null)
            {
                var dock = grid.grid.transform.Find("Dock");
                if (dock != null) _dock = dock.GetComponent<Tilemap>();
            }

            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null)
            {
                time.PhaseChanged += OnPhaseChanged;
                _phase = time.Phase;
            }
            EnterStation(_phase, snap: true);

            if (anim != null) anim.Play("idle", _facing, true);
            if (bubble != null) bubble.enabled = false;
            if (questMarker != null) questMarker.enabled = false;
        }

        void OnDestroy()
        {
            var time = GameManager.Instance != null ? GameManager.Instance.Time : null;
            if (time != null) time.PhaseChanged -= OnPhaseChanged;
        }

        // ------------------------------------------------------------------ routine

        void OnPhaseChanged(DayPhase phase)
        {
            _phase = phase;
            EnterStation(phase, snap: false);
        }

        /// <summary>
        /// Switches to the station for this phase. <paramref name="snap"/> places them there outright,
        /// which is what a fresh scene or a loaded save wants; otherwise they walk over.
        /// </summary>
        void EnterStation(DayPhase phase, bool snap)
        {
            _station = stations != null && stations.Length > (int)phase ? stations[(int)phase] : null;
            _walking = false;
            _pauseUntil = 0f;

            bool goingHome = _station != null && _station.activity == VillagerActivity.Home;
            if (!goingHome && _indoors) StepOutside();

            var spot = goingHome ? DoorSpot() : Anchor;
            if (snap)
            {
                if (Walkable(spot)) transform.position = new Vector3(spot.x, spot.y, transform.position.z);
                if (goingHome) StepInside();
                return;
            }

            if (Vector2.Distance(transform.position, spot) > 0.4f && Reachable(spot)) BeginWalk(spot);
            else if (goingHome) StepInside();
        }

        Vector2 DoorSpot()
        {
            if (house != null) return house.doorPosition;
            return _station != null ? _station.position : home;
        }

        void StepInside()
        {
            if (_indoors) return;
            _indoors = true;
            _walking = false;
            if (body != null) body.enabled = false;
            if (bubble != null) bubble.enabled = false;
            if (questMarker != null) questMarker.enabled = false;
            // Nobody is standing there any more: no prompt to talk, nothing to bump into.
            if (_interactable != null) _interactable.enabled = false;
            if (_body != null) _body.enabled = false;
            if (house != null) house.OwnerInside = true;
        }

        void StepOutside()
        {
            _indoors = false;
            if (body != null) body.enabled = true;
            if (_interactable != null) _interactable.enabled = true;
            if (_body != null) _body.enabled = true;
            if (house != null) house.OwnerInside = false;
            var spot = DoorSpot();
            if (Walkable(spot)) transform.position = new Vector3(spot.x, spot.y, transform.position.z);
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (_indoors) return;

            var player = PlayerController.Instance;
            bool near = player != null && Vector2.Distance(player.transform.position, transform.position) <= noticeRadius;

            RefreshMarker();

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

            var activity = _station != null ? _station.activity : VillagerActivity.Wander;

            if (activity == VillagerActivity.Home)
            {
                var door = DoorSpot();
                if (Vector2.Distance(transform.position, door) <= 0.5f) StepInside();
                else if (Reachable(door)) BeginWalk(door);
                else StepInside();                     // blocked somehow; slip in anyway
                return;
            }

            _idleTimer -= Time.deltaTime;
            PlayAnim("idle");
            if (_idleTimer > 0f) return;
            _idleTimer = Random.Range(idleMin, idleMax);

            if (activity == VillagerActivity.Work)
            {
                // Stay at the workspot, facing the work. Drift back if nudged away.
                if (Vector2.Distance(transform.position, Anchor) > 0.6f && Reachable(Anchor)) BeginWalk(Anchor);
                else Face(_station.workFacing);
                return;
            }

            if (activity == VillagerActivity.Idle)
            {
                if (Vector2.Distance(transform.position, Anchor) > 1.2f && Reachable(Anchor)) BeginWalk(Anchor);
                return;
            }

            if (PickTarget(out var target)) BeginWalk(target);
        }

        // ------------------------------------------------------------------ talking

        /// <summary>Wired to the Interactable by the scene builder.</summary>
        public void Talk()
        {
            if (_indoors) return;

            var player = PlayerController.Instance;
            if (player != null)
            {
                Face(PlayerController.FacingFrom((Vector2)player.transform.position - (Vector2)transform.position));
                player.FaceTowards(transform.position);
            }

            _walking = false;
            _pauseUntil = Time.time + talkPause;
            PlayAnim("idle");

            // Their own errand comes first; small talk fills the gaps.
            if (VillagerQuestManager.Instance != null && VillagerQuestManager.Instance.TryTalk(this)) return;
            SayFlavour();
        }

        /// <summary>One line of small talk, preferring something that fits this part of the day.</summary>
        public void SayFlavour()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            // Every other chat uses the station's line, so the day still colours what they say.
            if (_station != null && !string.IsNullOrEmpty(_station.line) && _lineIndex % 2 == 0)
            {
                _lineIndex++;
                gm.ShowMessage($"{displayName}: {_station.line}");
                return;
            }

            if (lines == null || lines.Length == 0) return;
            bool night = gm.Time != null && gm.Time.Phase == DayPhase.Night;
            string line = lines[_lineIndex % lines.Length];
            if (night && _lineIndex % lines.Length == 0 && !string.IsNullOrEmpty(nightLine)) line = nightLine;
            _lineIndex++;
            gm.ShowMessage($"{displayName}: {line}");
        }

        /// <summary>Used by the quest chain so a hand-in reads as the villager speaking.</summary>
        public void Say(string text)
        {
            GameManager.Instance?.ShowMessage($"{displayName}: {text}");
        }

        void RefreshMarker()
        {
            if (questMarker == null) return;
            var quests = VillagerQuestManager.Instance;
            if (quests == null) { questMarker.enabled = false; return; }

            var state = quests.MarkerFor(villagerId);
            if (state == VillagerQuestManager.Marker.None) { questMarker.enabled = false; return; }

            questMarker.enabled = true;
            questMarker.sprite = state == VillagerQuestManager.Marker.Ready ? questReadyIcon : questAvailableIcon;
        }

        // ------------------------------------------------------------------ wandering

        bool PickTarget(out Vector2 target)
        {
            var grid = WorldGrid.Instance;
            target = default;
            if (grid == null) return false;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                var offset = Random.insideUnitCircle * Radius;
                var cell = grid.CellOf(Anchor + offset);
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

            if (_station != null && _station.activity == VillagerActivity.Home &&
                Vector2.Distance(transform.position, DoorSpot()) <= 0.8f)
                StepInside();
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
                if (house != null && col.transform.IsChildOf(house.transform)) continue;   // own doorstep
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
