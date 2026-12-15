using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The spear on the end of the gun's line. It flies straight out in the facing direction, paying
    /// out the rope behind it, and once it has run its range — or struck something, or reached the
    /// wall — it is reeled back to the muzzle. The gun is empty for the whole trip and reloads the
    /// moment the spear is home, so the line, not a stopwatch, is what paces the shooting.
    /// </summary>
    public class Harpoon : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public LineRenderer rope;
        public float speed = 16f;
        [Tooltip("How far the line pays out before the spear is reeled back, in tiles.")]
        public float range = 7f;
        public float returnSpeed = 22f;
        [Tooltip("Safety net: the spear comes back no matter what after this long.")]
        public float lifetime = 1.6f;

        /// <summary>True while the spear is out — the gun is empty and cannot fire.</summary>
        public bool InFlight => gameObject.activeSelf;
        /// <summary>True once the spear has turned around and is being reeled in.</summary>
        public bool Returning { get; private set; }

        DiverController _owner;
        HarpoonGun _gun;
        int _dir = 1;
        float _life;
        float _travelled;
        Rigidbody2D _body;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            if (_body != null)
            {
                _body.bodyType = RigidbodyType2D.Kinematic;
                _body.gravityScale = 0f;
            }
        }

        /// <summary>Fire from <paramref name="gun"/>'s muzzle. <paramref name="dir"/> is +1 right, -1 left.</summary>
        public void Launch(HarpoonGun gun, int dir, DiverController owner)
        {
            _owner = owner;
            _gun = gun;
            _dir = dir;
            _life = lifetime;
            _travelled = 0f;
            Returning = false;
            transform.position = Anchor();
            if (sprite != null) sprite.flipX = dir < 0;
            gameObject.SetActive(true);
            if (_body != null) _body.linearVelocity = new Vector2(dir * speed, 0f);
            if (rope != null) { rope.positionCount = 2; UpdateRope(); }
        }

        void Update()
        {
            if (Time.timeScale == 0f) return;
            _life -= Time.deltaTime;

            if (Returning) ReelIn();
            else FlyOut();

            UpdateRope();
        }

        void FlyOut()
        {
            float step = speed * Time.deltaTime;
            if (_body == null) transform.position += new Vector3(_dir * step, 0f, 0f);
            _travelled += step;

            bool spent = _travelled >= range || _life <= 0f;
            if (!spent && _owner != null && _owner.level != null)
            {
                float x = transform.position.x;
                spent = x <= _owner.level.MinX || x >= _owner.level.MaxX;
            }
            if (spent) BeginReturn();
        }

        void ReelIn()
        {
            var home = Anchor();
            transform.position = Vector3.MoveTowards(transform.position, home, returnSpeed * Time.deltaTime);
            if (_life <= -2f || Vector3.SqrMagnitude(transform.position - home) < 0.04f) Despawn();
        }

        /// <summary>Stop the spear where it is and haul it back in.</summary>
        public void BeginReturn()
        {
            if (Returning) return;
            Returning = true;
            if (_body != null) _body.linearVelocity = Vector2.zero;
        }

        Vector3 Anchor()
        {
            if (_gun != null && _gun.muzzle != null) return _gun.muzzle.position;
            if (_owner != null) return _owner.transform.position + new Vector3(_dir * 0.55f, -0.05f, 0f);
            return transform.position;
        }

        void UpdateRope()
        {
            if (rope == null) return;
            rope.SetPosition(0, Anchor());
            rope.SetPosition(1, transform.position);
        }

        void Despawn()
        {
            if (_body != null) _body.linearVelocity = Vector2.zero;
            Returning = false;
            gameObject.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Returning) return;
            var creature = other.GetComponent<DiveCreature>();
            if (creature == null || !creature.Alive) return;
            creature.Hit(this, _dir);
            BeginReturn();
        }
    }
}
