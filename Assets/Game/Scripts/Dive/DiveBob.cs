using UnityEngine;

namespace ChillCoast
{
    /// <summary>Gentle vertical sine bob for the surface line and drifting decor.</summary>
    public class DiveBob : MonoBehaviour
    {
        public float amplitude = 0.08f;
        public float period = 2.2f;
        public float phase;
        Vector3 _origin;

        void Awake() => _origin = transform.localPosition;

        void Update()
        {
            float y = _origin.y + Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / Mathf.Max(0.1f, period)) * amplitude;
            transform.localPosition = new Vector3(_origin.x, y, _origin.z);
        }
    }
}
