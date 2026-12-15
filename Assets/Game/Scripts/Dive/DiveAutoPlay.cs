using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Plays the dive by itself when <see cref="DiveSession.DebugAutoPlay"/> is set: swims at the
    /// nearest fish, fires when lined up, grabs nearby loot, and surfaces after a while (or once
    /// three fish are in the bag). Exists for the smoke test; never enabled for players.
    /// </summary>
    public class DiveAutoPlay : MonoBehaviour
    {
        public float surfaceAfter = 12f;
        public int fishTarget = 3;

        DiverController _diver;
        DiveSpawner _spawner;
        float _time;
        float _fireTimer;

        void Awake()
        {
            _diver = GetComponent<DiverController>();
        }

        void Update()
        {
            var mgr = DiveManager.Instance;
            if (_diver == null || mgr == null || mgr.Ending || mgr.Paused) return;
            if (_spawner == null) _spawner = mgr.spawner;
            _diver.autoPilot = true;
            _time += Time.deltaTime;

            var me = (Vector2)transform.position;
            bool done = _time >= surfaceAfter || mgr.FishCaught >= fishTarget || mgr.Oxygen < 0.2f;
            if (done)
            {
                // Head straight up; DiveManager ends the dive once Up is held at the surface.
                _diver.autoMove = new Vector2(Mathf.Clamp(-me.x * 0.1f, -0.3f, 0.3f), 1f);
                if (_diver.AtSurface && _time > surfaceAfter + 4f) mgr.Surface();
                return;
            }

            // Nearest live fish.
            DiveCreature best = null;
            float bestD = float.MaxValue;
            if (_spawner != null)
            {
                foreach (var c in _spawner.Creatures)
                {
                    if (c == null || !c.Alive) continue;
                    float d = Vector2.SqrMagnitude((Vector2)c.transform.position - me);
                    if (d < bestD) { bestD = d; best = c; }
                }
            }

            // A loot item closer than 4 tiles wins over a far fish.
            DiveLoot loot = null;
            float lootD = 16f;
            if (_spawner != null)
            {
                foreach (var l in _spawner.Loot)
                {
                    if (l == null || l.Opened) continue;
                    float d = Vector2.SqrMagnitude((Vector2)l.transform.position - me);
                    if (d < lootD) { lootD = d; loot = l; }
                }
            }

            if (loot != null && (best == null || lootD < bestD * 0.5f))
            {
                _diver.autoMove = ((Vector2)loot.transform.position - me).normalized;
                return;
            }
            if (best == null)
            {
                _diver.autoMove = new Vector2(Mathf.Sin(_time), -0.3f);
                return;
            }

            var fish = (Vector2)best.transform.position;
            var to = fish - me;
            // Stand ~3 tiles beside the fish on its lane, then shoot along it.
            float side = Mathf.Sign(to.x == 0f ? 1f : to.x);
            var stand = new Vector2(fish.x - side * 3f, fish.y);
            var steer = stand - me;
            if (steer.magnitude < 0.6f) steer = new Vector2(side * 0.35f, steer.y);   // keep facing the fish
            _diver.autoMove = Vector2.ClampMagnitude(steer, 1f);

            _fireTimer -= Time.deltaTime;
            bool aligned = Mathf.Abs(to.y) < 0.6f && Mathf.Abs(to.x) < 7f && _diver.Facing == (int)side;
            if (aligned && _fireTimer <= 0f)
            {
                _diver.autoFire = true;
                _fireTimer = 0.65f;
            }
        }
    }
}
