using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A pooled spear: flies straight in the facing direction for a short while, tows a 1px rope back
    /// to the diver, and hands the first creature it passes through to <see cref="DiveCreature.Hit"/>.
    /// </summary>
    public class Harpoon : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public LineRenderer rope;
        public float speed = 9f;
        public float lifetime = 1.2f;

        DiverController _owner;
        int _dir = 1;
        float _life;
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

        public void Launch(Vector2 origin, int dir, DiverController owner)
        {
            _owner = owner;
            _dir = dir;
            _life = lifetime;
            transform.position = origin;
            if (sprite != null) sprite.flipX = dir < 0;
            gameObject.SetActive(true);
            if (_body != null) _body.linearVelocity = new Vector2(dir * speed, 0f);
            if (rope != null) { rope.positionCount = 2; UpdateRope(); }
        }

        void Update()
        {
            _life -= Time.deltaTime;
            if (_body == null) transform.position += new Vector3(_dir * speed * Time.deltaTime, 0f, 0f);
            if (_owner != null && _owner.level != null)
            {
                float x = transform.position.x;
                if (x < _owner.level.MinX - 1f || x > _owner.level.MaxX + 1f) _life = 0f;
            }
            if (_life <= 0f) { Despawn(); return; }
            UpdateRope();
        }

        void UpdateRope()
        {
            if (rope == null || _owner == null) return;
            rope.SetPosition(0, _owner.transform.position + new Vector3(0f, -0.05f, 0f));
            rope.SetPosition(1, transform.position);
        }

        public void Despawn()
        {
            if (_body != null) _body.linearVelocity = Vector2.zero;
            gameObject.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var creature = other.GetComponent<DiveCreature>();
            if (creature == null || !creature.Alive) return;
            creature.Hit(this, _dir);
            Despawn();
        }
    }
}
