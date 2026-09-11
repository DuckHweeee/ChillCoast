using UnityEngine;

namespace ChillCoast
{
    /// <summary>Arcs from the rod tip to the target cell, then bobs until it is reeled in.</summary>
    public class Bobber : MonoBehaviour
    {
        public SpriteRenderer sprite;
        public float flightTime = 0.35f;
        public float arcHeight = 1.4f;

        Vector3 _from, _to;
        float _t = -1f;
        bool _landed;

        public bool Landed => _landed;
        public Vector3 Target => _to;

        void Awake() => Hide();

        public void Hide()
        {
            _t = -1f;
            _landed = false;
            if (sprite != null) sprite.enabled = false;
        }

        public void Cast(Vector3 from, Vector3 to)
        {
            _from = from;
            _to = to;
            _t = 0f;
            _landed = false;
            transform.position = from;
            if (sprite != null) sprite.enabled = true;
        }

        void Update()
        {
            if (_t < 0f) return;

            if (!_landed)
            {
                _t += Time.deltaTime / Mathf.Max(0.01f, flightTime);
                float k = Mathf.Clamp01(_t);
                var p = Vector3.Lerp(_from, _to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * arcHeight;
                transform.position = p;
                if (k >= 1f) _landed = true;
            }
            else
            {
                var p = _to;
                p.y += Mathf.Sin(Time.time * 3.2f) * 0.05f;
                transform.position = p;
            }
        }
    }
}
