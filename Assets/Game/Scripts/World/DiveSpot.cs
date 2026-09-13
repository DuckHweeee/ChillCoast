using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// A buoy on the beach of a far island. Interacting starts a dive in that island's waters
    /// through <see cref="DiveSession"/>. Also bobs its orb so the spot reads as "something to do".
    /// </summary>
    public class DiveSpot : MonoBehaviour
    {
        [Tooltip("Index into ZoneManager.islands — the island whose fish pool the dive uses.")]
        public int islandIndex;

        [Tooltip("The orb above the sign; bobbed up and down in Update.")]
        public Transform orb;
        public float bobAmplitude = 0.12f;
        public float bobSpeed = 2.2f;

        Vector3 _orbRest;

        void Start()
        {
            if (orb != null) _orbRest = orb.localPosition;
        }

        void Update()
        {
            if (orb == null) return;
            float y = _orbRest.y + Mathf.Sin(Time.time * bobSpeed + islandIndex) * bobAmplitude;
            orb.localPosition = new Vector3(_orbRest.x, y, _orbRest.z);
        }

        /// <summary>The island this spot belongs to, or null when the scene has no zones.</summary>
        public IslandDefinition Island
        {
            get
            {
                var zones = ZoneManager.Instance;
                if (zones == null || islandIndex < 0 || islandIndex >= zones.islands.Count) return null;
                return zones.islands[islandIndex];
            }
        }

        /// <summary>Interactable target: starts the dive, or explains why not.</summary>
        public void Dive()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (gm.Boat != null && gm.Boat.Aboard)
            {
                gm.ShowMessage("Xuống thuyền rồi hãy lặn.");
                return;
            }
            if (gm.Progress.HoldFull)
            {
                gm.ShowMessage("Giỏ đầy rồi — bán cá đã!");
                return;
            }

            var island = Island;
            if (island == null)
            {
                Debug.LogWarning($"[DiveSpot] {name}: island {islandIndex} not found.");
                return;
            }
            DiveSession.Begin(island);
        }
    }
}
