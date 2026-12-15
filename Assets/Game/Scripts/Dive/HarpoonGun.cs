using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The speargun in the diver's hand. It is its own sprite drawn just behind the diver, parked on
    /// whichever hand the current animation pose puts it in, mirrored with the facing, and swapped
    /// between the loaded and the empty frame so the player can see at a glance whether there is a
    /// spear to fire. Firing kicks it back a little and it settles again as the line reels in.
    /// <para>
    /// Offsets are in tiles from the diver's origin and were measured off the hand pixels of
    /// <c>Diver-32x32/Diver 1.png</c>; <see cref="loadedGrip"/>/<see cref="emptyGrip"/> are where the
    /// hand closes around the top of each gun sprite's handle, so the grip stays under the hand when
    /// the frame swaps.
    /// </para>
    /// </summary>
    public class HarpoonGun : MonoBehaviour
    {
        [Header("Wiring")]
        public SpriteRenderer target;
        public DiverController diver;
        public SideAnimator diverAnim;
        [Tooltip("Empty child transform at the barrel mouth: where the spear leaves and the line is tied.")]
        public Transform muzzle;

        [Header("Frames")]
        public Sprite loaded;
        public Sprite empty;

        [Header("Hand positions (tiles, facing right)")]
        public Vector2 idleHand = new Vector2(0.281f, -0.125f);
        public Vector2 swimHand = new Vector2(0.438f, -0.125f);
        public Vector2 shootHand = new Vector2(0.5f, 0.063f);
        public Vector2 hurtHand = new Vector2(0.5f, 0.063f);

        [Header("Grip inside the sprite (tiles)")]
        public Vector2 loadedGrip = new Vector2(-0.469f, -0.156f);
        public Vector2 emptyGrip = new Vector2(-0.313f, -0.125f);

        [Header("Muzzle + recoil")]
        public Vector2 muzzleOffset = new Vector2(0.406f, 0.063f);
        public float recoil = 0.28f;
        public float recoilRecover = 5f;

        float _kick;

        void Awake()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
            if (diver == null) diver = GetComponentInParent<DiverController>();
        }

        /// <summary>Shove the gun back along the barrel; <see cref="LateUpdate"/> eases it home.</summary>
        public void Kick() => _kick = recoil;

        void LateUpdate()
        {
            if (diver == null || target == null) return;

            bool hasSpear = diver.Loaded;
            target.sprite = hasSpear ? loaded : empty;
            target.flipX = diver.Facing < 0;

            _kick = Mathf.MoveTowards(_kick, 0f, recoilRecover * recoil * Time.deltaTime);

            var hand = HandFor(diverAnim != null ? diverAnim.CurrentClip : null);
            var grip = hasSpear ? loadedGrip : emptyGrip;
            var local = hand - grip;
            local.x -= _kick;                      // recoil is always backwards along the barrel
            local.x *= diver.Facing;               // mirror the whole rig for a left-facing diver
            transform.localPosition = local;

            if (muzzle != null)
                muzzle.localPosition = new Vector3(muzzleOffset.x * diver.Facing, muzzleOffset.y, 0f);
        }

        Vector2 HandFor(string clip) => clip switch
        {
            "shoot" => shootHand,
            "swim" => swimHand,
            "hurt" => hurtHand,
            _ => idleHand,
        };
    }
}
