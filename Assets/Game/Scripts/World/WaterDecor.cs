using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A piece of the sea that will not hold still: kelp leaning with the swell, a crate riding it,
    /// a patch of foam winking on and off. Purely decorative and deliberately cheap — one sine per
    /// frame, no physics, no allocation — because there are a few hundred of these in the water.
    /// </summary>
    public class WaterDecor : MonoBehaviour
    {
        public enum Motion
        {
            /// <summary>Rocks side to side around its base, like weed in the current.</summary>
            Sway,
            /// <summary>Rides up and down on the swell.</summary>
            Bob,
            /// <summary>Fades in and out where the water catches the light.</summary>
            Glint,
        }

        public SpriteRenderer body;
        public Motion motion = Motion.Sway;

        [Tooltip("Degrees for Sway, world units for Bob, unused by Glint.")]
        public float amount = 6f;
        public float period = 3f;

        Vector3 _origin;
        float _phase;
        Color _colour = Color.white;

        void Start()
        {
            _origin = transform.localPosition;
            // Random phase, so a bed of kelp does not move as one block.
            _phase = Random.value * Mathf.PI * 2f;
            if (body != null) _colour = body.color;
        }

        void Update()
        {
            float t = Mathf.Sin(Time.time * (Mathf.PI * 2f / Mathf.Max(0.1f, period)) + _phase);

            switch (motion)
            {
                case Motion.Sway:
                    transform.localRotation = Quaternion.Euler(0f, 0f, t * amount);
                    break;
                case Motion.Bob:
                    transform.localPosition = _origin + new Vector3(0f, t * amount, 0f);
                    break;
                case Motion.Glint:
                    if (body != null)
                    {
                        _colour.a = Mathf.Max(0f, t) * 0.85f;
                        body.color = _colour;
                    }
                    break;
            }
        }
    }
}
