using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Follows whatever the player is currently controlling. Runs in LateUpdate so the pixel-perfect
    /// camera snaps the final position without fighting physics interpolation.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform player;
        public BoatController boat;
        public float smoothing = 8f;

        Vector3 _velocity;

        void LateUpdate()
        {
            var target = boat != null && boat.Aboard ? boat.transform : player;
            if (target == null) return;

            var goal = new Vector3(target.position.x, target.position.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _velocity, 1f / Mathf.Max(0.01f, smoothing));
        }
    }
}
