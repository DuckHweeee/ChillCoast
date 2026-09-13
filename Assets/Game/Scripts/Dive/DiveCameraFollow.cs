using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Follows the diver — fully in y, a little in x — and never shows past the pool walls, floor or
    /// the sky band above the surface. Reads the live orthographic size so the PixelPerfectCamera's
    /// zoom is respected.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class DiveCameraFollow : MonoBehaviour
    {
        public Transform target;
        public DiveLevel level;
        public float smoothing = 6f;
        public float horizontalFollow = 0.6f;
        public float skyAbove = 2.5f;
        public float floorBelow = 2f;

        Camera _camera;

        void Awake() => _camera = GetComponent<Camera>();

        void Start() => Snap();

        void LateUpdate()
        {
            if (target == null) return;
            var desired = Desired();
            var p = transform.position;
            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            p.x = Mathf.Lerp(p.x, desired.x, k);
            p.y = Mathf.Lerp(p.y, desired.y, k);
            transform.position = p;
        }

        public void Snap()
        {
            if (target == null) return;
            var d = Desired();
            transform.position = new Vector3(d.x, d.y, transform.position.z);
        }

        Vector2 Desired()
        {
            float x = target.position.x * horizontalFollow;
            float y = target.position.y;
            if (level != null && _camera != null)
            {
                float halfH = _camera.orthographicSize;
                float halfW = halfH * _camera.aspect;
                float minX = -level.halfWidth + halfW, maxX = level.halfWidth - halfW;
                float minY = level.floorY - floorBelow + halfH, maxY = level.surfaceY + skyAbove - halfH;
                x = minX > maxX ? 0f : Mathf.Clamp(x, minX, maxX);
                y = minY > maxY ? (minY + maxY) * 0.5f : Mathf.Clamp(y, minY, maxY);
            }
            return new Vector2(x, y);
        }
    }
}
