using UnityEngine;
using UnityEngine.Tilemaps;

namespace ChillCoast
{
    /// <summary>Single source of truth for "is this spot land or water", read straight off the tilemaps.</summary>
    public class WorldGrid : MonoBehaviour
    {
        public static WorldGrid Instance { get; private set; }

        public Grid grid;
        public Tilemap landTilemap;

        [Tooltip("Half-width of the playable sea, in tiles, measured from the island centre.")]
        public float seaRadius = 70f;

        public Vector2 islandCenter = Vector2.zero;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector3Int CellOf(Vector3 worldPos) => grid.WorldToCell(worldPos);

        public Vector3 CellCenter(Vector3Int cell) => grid.GetCellCenterWorld(cell);

        public bool IsLand(Vector3Int cell) => landTilemap != null && landTilemap.HasTile(cell);

        public bool IsLand(Vector3 worldPos) => IsLand(CellOf(worldPos));

        public bool IsWater(Vector3Int cell) => !IsLand(cell) && InBounds(cell);

        public bool IsWater(Vector3 worldPos) => IsWater(CellOf(worldPos));

        public bool InBounds(Vector3Int cell)
        {
            var c = CellCenter(cell);
            return Vector2.Distance(new Vector2(c.x, c.y), islandCenter) <= seaRadius;
        }

        /// <summary>Distance in world units from the island centre — the basis for zoning.</summary>
        public float DistanceFromShoreCentre(Vector3 worldPos) =>
            Vector2.Distance(new Vector2(worldPos.x, worldPos.y), islandCenter);
    }
}
