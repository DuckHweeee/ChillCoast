using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    [Serializable]
    public class IslandDefinition
    {
        public string displayName = "Đảo";
        public Vector2 center;
        [Tooltip("Land radius in tiles — used for placement, not for zoning.")]
        public float radius = 17f;
        [Tooltip("Which fish pool the water around this island draws from.")]
        public Zone zone = Zone.Shore;
        [Tooltip("Boat tier needed to sail here. Mirrors the catalog's maxZone for that tier.")]
        public int requiredBoatLevel;
        public bool isHome;
    }

    /// <summary>
    /// The sea is divided by which island you are closest to, so every island has its own fish
    /// pool and its own boat requirement. Sailing between them is gated by the hull you own.
    /// </summary>
    public class ZoneManager : MonoBehaviour
    {
        public static ZoneManager Instance { get; private set; }

        public List<IslandDefinition> islands = new List<IslandDefinition>();

        [Tooltip("Hard edge of the playable sea, measured from the home island.")]
        public float seaRadius = 92f;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public IslandDefinition Home
        {
            get
            {
                foreach (var island in islands)
                    if (island.isHome) return island;
                return islands.Count > 0 ? islands[0] : null;
            }
        }

        /// <summary>The island whose waters this point belongs to — simply the nearest one.</summary>
        public IslandDefinition NearestIsland(Vector3 worldPos)
        {
            IslandDefinition best = null;
            float bestDistance = float.MaxValue;
            var p = new Vector2(worldPos.x, worldPos.y);

            foreach (var island in islands)
            {
                float d = Vector2.Distance(p, island.center);
                if (d < bestDistance) { bestDistance = d; best = island; }
            }
            return best;
        }

        public Zone ZoneAt(Vector3 worldPos)
        {
            var island = NearestIsland(worldPos);
            return island != null ? island.zone : Zone.Shore;
        }

        public string PlaceName(Vector3 worldPos)
        {
            var island = NearestIsland(worldPos);
            return island != null ? island.displayName : "Ngoài khơi";
        }

        /// <summary>True when a boat of this tier is allowed in the water at this point.</summary>
        public bool CanSailTo(Vector3 worldPos, Zone maxZone)
        {
            if (Vector2.Distance(new Vector2(worldPos.x, worldPos.y), HomeCenter) > seaRadius) return false;
            return ZoneAt(worldPos) <= maxZone;
        }

        public Vector2 HomeCenter => Home != null ? Home.center : Vector2.zero;

        public static string NameOf(Zone zone) => zone switch
        {
            Zone.Shore => "Bờ biển",
            Zone.Shallows => "Vùng nông",
            Zone.Reef => "Rạn san hô",
            _ => "Biển sâu",
        };
    }
}
