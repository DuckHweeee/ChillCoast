using UnityEngine;

namespace ChillCoast
{
    public enum PlayerState { Free, Fishing, Boating, Blocked }

    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public float moveSpeed = 4.5f;
        public DirectionalSpriteAnimator anim;
        public SpriteRenderer spriteRenderer;
        public Transform rodTip;

        public PlayerState State { get; private set; } = PlayerState.Free;
        public Facing Facing { get; private set; } = Facing.Down;

        Rigidbody2D _rb;
        Vector2 _input;

        void Awake()
        {
            Instance = this;
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            _input = State == PlayerState.Free ? GameInput.Move : Vector2.zero;

            if (State == PlayerState.Free)
            {
                if (_input.sqrMagnitude > 0.01f)
                {
                    Facing = FacingFrom(_input);
                    anim.Play("walk", Facing);
                }
                else
                {
                    anim.Play("idle", Facing);
                }
            }
        }

        void FixedUpdate()
        {
            _rb.linearVelocity = _input * moveSpeed;
        }

        public static Facing FacingFrom(Vector2 dir)
        {
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
                return dir.x > 0f ? Facing.Right : Facing.Left;
            return dir.y > 0f ? Facing.Up : Facing.Down;
        }

        public static Vector2Int StepFor(Facing facing) => facing switch
        {
            Facing.Down => new Vector2Int(0, -1),
            Facing.Left => new Vector2Int(-1, 0),
            Facing.Up => new Vector2Int(0, 1),
            _ => new Vector2Int(1, 0),
        };

        /// <summary>True while the player is sitting in the boat; physics is handed over to the hull.</summary>
        public bool Aboard { get; private set; }

        public void SetState(PlayerState state)
        {
            State = state;
            if (state != PlayerState.Free) _rb.linearVelocity = Vector2.zero;
            _rb.simulated = !Aboard;
            if (spriteRenderer != null) spriteRenderer.enabled = true;
            if (state == PlayerState.Boating || (Aboard && state == PlayerState.Free))
                anim.Play("idle", Facing);
        }

        public void SetAboard(bool aboard)
        {
            Aboard = aboard;
            _rb.simulated = !aboard;
            if (aboard) _rb.linearVelocity = Vector2.zero;
        }

        public void SetFacing(Facing facing)
        {
            Facing = facing;
            if (State != PlayerState.Fishing) anim.Play("idle", facing);
        }

        public void FaceTowards(Vector2 worldPoint)
        {
            Facing = FacingFrom(worldPoint - (Vector2)transform.position);
        }

        public void Teleport(Vector2 position)
        {
            _rb.position = position;
            transform.position = position;
        }
    }
}
