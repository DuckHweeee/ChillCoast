using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChillCoast
{
    [CreateAssetMenu(menuName = "Chill Coast/Fish Database", fileName = "FishDatabase")]
    public class FishDatabase : ScriptableObject
    {
        public List<FishSpecies> species = new List<FishSpecies>();

        readonly List<FishSpecies> _pool = new List<FishSpecies>();

        public FishSpecies GetById(string id) => species.FirstOrDefault(s => s != null && s.id == id);

        /// <summary>All species that can bite here and now, excluding junk.</summary>
        public IEnumerable<FishSpecies> CatchableIn(Zone zone) =>
            species.Where(s => s != null && !s.isJunk && !s.diveOnly && zone >= s.minZone && zone <= s.maxZone);

        /// <summary>Species that swim past a diver in this island's waters right now.</summary>
        public IEnumerable<FishSpecies> DiveableIn(Zone zone, DayPhase phase) =>
            species.Where(s => s != null && s.diveOnly && s.AppearsIn(zone, phase));

        public FishSpecies Roll(Zone zone, DayPhase phase, float luck)
        {
            _pool.Clear();
            float total = 0f;
            foreach (var s in species)
            {
                if (s == null || s.diveOnly || !s.AppearsIn(zone, phase)) continue;
                _pool.Add(s);
                total += s.Weight(luck);
            }
            if (_pool.Count == 0) return null;

            float roll = Random.value * total;
            foreach (var s in _pool)
            {
                roll -= s.Weight(luck);
                if (roll <= 0f) return s;
            }
            return _pool[_pool.Count - 1];
        }
    }
}
