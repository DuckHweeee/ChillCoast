using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Populates the pool: keeps 6–10 fish alive (weighted by rarity, lanes by rarity depth), drops
    /// the zone's hazards and a handful of floor loot at the start. Species come from
    /// <c>FishDatabase.DiveableIn(zone, phase)</c>; when no dive species exist yet a placeholder set
    /// keeps the scene playable. Every sprite it needs is wired by DiveSceneBuilder.
    /// </summary>
    public class DiveSpawner : MonoBehaviour
    {
        [Serializable]
        public class SpriteSet
        {
            public string name;
            public Sprite[] frames;
            public float fps = 8f;
        }

        [Header("Wiring")]
        public DiveLevel level;
        public Material spriteMaterial;

        [Header("Placeholders (used when the database has no dive species)")]
        public List<SpriteSet> placeholderFish = new List<SpriteSet>();

        [Header("Hazard art")]
        public Sprite[] sharkSwim;
        public Sprite[] sharkBite;
        public Sprite[] jellyPink;
        public Sprite[] jellyTeal;
        public Sprite[] anglerSwim;

        [Header("Emission maps (same frame order as the art above)")]
        public Sprite[] jellyPinkGlow;
        public Sprite[] jellyTealGlow;
        public Sprite[] anglerGlow;

        [Header("Loot art")]
        public Sprite[] clamFrames;      // closed -> open
        public Sprite[] chestFrames;     // closed -> open
        public Sprite[] shellSprites;    // one of many
        public Sprite[] coinFrames;

        [Header("Population")]
        public int minFish = 6;
        public int maxFish = 10;
        public float spawnInterval = 1.4f;

        [Header("Sorting")]
        public int lootOrder = -30;
        public int creatureOrder = -20;
        public int hazardOrder = -15;

        public readonly List<DiveCreature> Creatures = new List<DiveCreature>();
        public readonly List<DiveHazard> Hazards = new List<DiveHazard>();
        public readonly List<DiveLoot> Loot = new List<DiveLoot>();

        class Entry
        {
            public FishSpecies species;
            public string id, name;
            public Sprite[] frames;
            public float fps;
            public float weight, speed;
            public int hits;
            public Vector2 sizeRange;
            public Vector2 depthRange;    // 0..1 of the pool
            public bool facesLeft;
            public float scale = 1f;
        }

        readonly List<Entry> _pool = new List<Entry>();
        float _spawnTimer;
        float _totalWeight;
        int _target;
        bool _ready;

        public void Populate(Zone zone, DayPhase phase)
        {
            BuildPool(zone, phase);
            _target = UnityEngine.Random.Range(minFish, maxFish + 1);
            for (int i = 0; i < _target; i++) SpawnFish(true);
            SpawnHazards(zone);
            SpawnLoot(zone);
            _ready = true;
        }

        void Update()
        {
            if (!_ready || Time.timeScale == 0f) return;
            Creatures.RemoveAll(c => c == null);
            if (Creatures.Count >= _target) return;
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer > 0f) return;
            _spawnTimer = spawnInterval * UnityEngine.Random.Range(0.7f, 1.3f);
            SpawnFish(false);
        }

        // ------------------------------------------------------------------ species pool

        void BuildPool(Zone zone, DayPhase phase)
        {
            _pool.Clear();
            var gm = GameManager.Instance;
            var db = gm != null ? gm.FishDatabase : null;
            if (db != null)
            {
                foreach (var s in db.DiveableIn(zone, phase))
                {
                    if (s == null || s.swimFrames == null || s.swimFrames.Length == 0) continue;
                    _pool.Add(new Entry
                    {
                        species = s, id = s.id, name = s.displayName, frames = s.swimFrames, fps = 8f,
                        weight = s.Weight(0f), speed = Mathf.Max(0.3f, s.swimSpeed), hits = Mathf.Max(1, s.diveHits),
                        sizeRange = s.sizeRange, depthRange = DepthFor(s.rarity), facesLeft = s.swimFacesLeft,
                    });
                }
            }

            if (_pool.Count == 0)
            {
                Debug.LogWarning("[Dive] No dive species for this zone yet — spawning placeholder fish.");
                // Borrow real ids from the rod roster so a catch still banks; fall back to a fake id.
                var borrowed = new List<FishSpecies>();
                if (db != null) foreach (var s in db.CatchableIn(zone)) borrowed.Add(s);
                for (int i = 0; i < placeholderFish.Count; i++)
                {
                    var set = placeholderFish[i];
                    if (set == null || set.frames == null || set.frames.Length == 0) continue;
                    var s = borrowed.Count > 0 ? borrowed[i % borrowed.Count] : null;
                    var rarity = s != null ? s.rarity : (Rarity)(i % 4);
                    _pool.Add(new Entry
                    {
                        species = s, id = s != null ? s.id : "placeholder_" + i, name = s != null ? s.displayName : set.name,
                        frames = set.frames, fps = set.fps, weight = s != null ? s.Weight(0f) : 50f,
                        speed = 1.2f + i * 0.4f, hits = 1 + i / 2, sizeRange = s != null ? s.sizeRange : new Vector2(10f, 30f),
                        depthRange = DepthFor(rarity), facesLeft = false,
                    });
                }
            }

            _totalWeight = 0f;
            foreach (var e in _pool) _totalWeight += e.weight;
        }

        /// <summary>Rarer fish live deeper. Fractions of the pool depth.</summary>
        static Vector2 DepthFor(Rarity r) => r switch
        {
            Rarity.Common => new Vector2(0.08f, 0.5f),
            Rarity.Uncommon => new Vector2(0.3f, 0.72f),
            Rarity.Rare => new Vector2(0.5f, 0.9f),
            _ => new Vector2(0.7f, 0.95f),
        };

        Entry RollEntry()
        {
            if (_pool.Count == 0) return null;
            float roll = UnityEngine.Random.value * _totalWeight;
            foreach (var e in _pool)
            {
                roll -= e.weight;
                if (roll <= 0f) return e;
            }
            return _pool[_pool.Count - 1];
        }

        // ------------------------------------------------------------------ fish

        void SpawnFish(bool anywhere)
        {
            var e = RollEntry();
            if (e == null || level == null) return;

            int dir = UnityEngine.Random.value < 0.5f ? 1 : -1;
            float x = anywhere
                ? UnityEngine.Random.Range(level.MinX + 2f, level.MaxX - 2f)
                : (dir > 0 ? -level.halfWidth - 1.5f : level.halfWidth + 1.5f);
            float t = UnityEngine.Random.Range(e.depthRange.x, e.depthRange.y);
            float y = level.surfaceY - 1.5f - t * (level.Depth - 3f);

            var go = new GameObject("Fish_" + e.id);
            go.layer = gameObject.layer;   // the dive camera and its physics only see the Dive layer
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = creatureOrder;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            sr.sprite = e.frames[0];

            var anim = go.AddComponent<SideAnimator>();
            anim.target = sr;
            anim.AddClip("swim", e.frames, e.fps, true);

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            var b = sr.sprite != null ? sr.sprite.bounds.size : Vector3.one;
            col.size = new Vector2(Mathf.Max(0.5f, b.x * 0.8f), Mathf.Max(0.5f, b.y * 0.8f));

            var creature = go.AddComponent<DiveCreature>();
            creature.anim = anim;
            creature.sprite = sr;
            creature.level = level;
            creature.speciesId = e.id;
            creature.displayName = e.name;
            creature.sizeRange = e.sizeRange;
            creature.swimSpeed = e.speed;
            creature.hitsNeeded = e.hits;
            creature.facesLeft = e.facesLeft;
            creature.direction = dir;
            creature.laneY = y;
            creature.bobAmplitude = UnityEngine.Random.Range(0.15f, 0.35f);
            creature.bobPeriod = UnityEngine.Random.Range(1.8f, 3.2f);
            creature.Removed = c => Creatures.Remove(c);
            Creatures.Add(creature);
        }

        // ------------------------------------------------------------------ hazards

        void SpawnHazards(Zone zone)
        {
            if (level == null) return;
            float depth = level.Depth;
            int jellies = zone == Zone.Shallows ? UnityEngine.Random.Range(1, 3) : UnityEngine.Random.Range(2, 4);
            for (int i = 0; i < jellies; i++)
            {
                float x = UnityEngine.Random.Range(level.MinX + 3f, level.MaxX - 3f);
                float lane = level.surfaceY - UnityEngine.Random.Range(0.3f, 0.75f) * depth;
                bool pink = i % 2 == 0;
                var h = MakeHazard("Jellyfish", DiveHazard.Kind.Jellyfish, pink ? jellyPink : jellyTeal, 5f, new Vector3(x, lane, 0f));
                AttachGlow(h.gameObject, h.sprite, pink ? jellyPink : jellyTeal, pink ? jellyPinkGlow : jellyTealGlow,
                           new Color(1f, 0.72f, 0.88f), 0.2f, 0.3f);
                h.laneY = lane;
                h.driftAmplitude = UnityEngine.Random.Range(2f, 4f);
                h.driftPeriod = UnityEngine.Random.Range(6f, 9f);
                h.transform.rotation = Quaternion.Euler(0f, 0f, 90f);   // sheet is drawn head-right; stand it up
            }

            if (zone >= Zone.Reef)
            {
                int sharks = zone == Zone.DeepSea ? UnityEngine.Random.Range(1, 3) : 1;
                for (int i = 0; i < sharks; i++)
                {
                    float lane = level.surfaceY - UnityEngine.Random.Range(0.35f, 0.65f) * depth;
                    float x = i % 2 == 0 ? level.MaxX - 4f : level.MinX + 4f;
                    var h = MakeHazard("Shark", DiveHazard.Kind.Shark, sharkSwim, 8f, new Vector3(x, lane, 0f));
                    if (h.anim != null && sharkBite != null && sharkBite.Length > 0) h.anim.AddClip("bite", sharkBite, 10f, true);
                    h.laneY = lane;
                    h.direction = i % 2 == 0 ? -1 : 1;
                }
            }

            if (zone == Zone.DeepSea && anglerSwim != null && anglerSwim.Length > 0 && UnityEngine.Random.value < 0.6f)
            {
                float lane = level.floorY + 1.6f;
                var h = MakeHazard("SeaAngler", DiveHazard.Kind.Angler, anglerSwim, 6f, new Vector3(UnityEngine.Random.Range(-8f, 8f), lane, 0f));
                AttachGlow(h.gameObject, h.sprite, anglerSwim, anglerGlow, new Color(1f, 0.92f, 0.62f), 0.35f, 0f);
                h.laneY = lane;
                h.patrolSpeed = 0.7f;
            }
        }

        DiveHazard MakeHazard(string name, DiveHazard.Kind kind, Sprite[] frames, float fps, Vector3 pos)
        {
            var go = new GameObject(name);
            go.layer = gameObject.layer;   // the dive camera and its physics only see the Dive layer
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = hazardOrder;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            if (frames != null && frames.Length > 0) sr.sprite = frames[0];

            var anim = go.AddComponent<SideAnimator>();
            anim.target = sr;
            if (frames != null && frames.Length > 0) anim.AddClip(kind == DiveHazard.Kind.Shark ? "swim" : "idle", frames, fps, true);

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            var b = sr.sprite != null ? sr.sprite.bounds.size : Vector3.one;
            col.size = new Vector2(Mathf.Max(0.6f, b.x * 0.7f), Mathf.Max(0.6f, b.y * 0.7f));

            var h = go.AddComponent<DiveHazard>();
            h.kind = kind;
            h.anim = anim;
            h.sprite = sr;
            h.level = level;
            Hazards.Add(h);
            return h;
        }

        /// <summary>
        /// Hang the pack's emission map over a spawned sprite as a second, depth-faded renderer, so
        /// a jellyfish or the angler's lure lights up once it is deep enough for the glow to read.
        /// </summary>
        DiveGlow AttachGlow(GameObject host, SpriteRenderer source, Sprite[] frames, Sprite[] glowFrames,
                            Color color, float pulse, float depthStart)
        {
            if (source == null || frames == null || glowFrames == null || glowFrames.Length == 0) return null;

            var go = new GameObject("Glow");
            go.layer = host.layer;   // anything spawned into the dive must carry the Dive layer
            go.transform.SetParent(host.transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = source.sortingOrder + 1;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;

            var glow = go.AddComponent<DiveGlow>();
            glow.target = sr;
            glow.source = source;
            glow.level = level;
            glow.sourceFrames = frames;
            glow.glowFrames = glowFrames;
            glow.color = color;
            glow.depthStart = depthStart;
            glow.depthFull = Mathf.Max(depthStart + 0.05f, 0.6f);
            glow.pulseAmplitude = pulse;
            glow.zoneScale = level != null ? level.GlowScale : 1f;
            return glow;
        }

        // ------------------------------------------------------------------ loot

        void SpawnLoot(Zone zone)
        {
            if (level == null) return;
            int count = UnityEngine.Random.Range(4, 9);
            int chests = zone switch
            {
                Zone.DeepSea => UnityEngine.Random.Range(1, 3),
                Zone.Reef => UnityEngine.Random.Range(0, 3),
                _ => UnityEngine.Random.Range(0, 2),
            };

            // Spread items along the floor so they never overlap.
            var slots = new List<float>();
            float span = level.MaxX - level.MinX - 4f;
            int n = count + chests;
            for (int i = 0; i < n; i++)
                slots.Add(level.MinX + 2f + span * (i + UnityEngine.Random.Range(0.15f, 0.85f)) / n);
            for (int i = 0; i < slots.Count; i++)
            {
                int j = UnityEngine.Random.Range(i, slots.Count);
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }

            int k = 0;
            for (int i = 0; i < chests; i++, k++)
                MakeLoot(DiveLoot.Kind.Chest, chestFrames, slots[k], UnityEngine.Random.Range(40, 121));
            for (int i = 0; i < count; i++, k++)
            {
                bool clam = UnityEngine.Random.value < 0.55f;
                if (clam) MakeLoot(DiveLoot.Kind.Clam, clamFrames, slots[k], UnityEngine.Random.Range(5, 16));
                else
                {
                    var shell = shellSprites != null && shellSprites.Length > 0
                        ? new[] { shellSprites[UnityEngine.Random.Range(0, shellSprites.Length)] } : null;
                    MakeLoot(DiveLoot.Kind.Shell, shell, slots[k], UnityEngine.Random.Range(3, 9));
                }
            }
        }

        void MakeLoot(DiveLoot.Kind kind, Sprite[] frames, float x, int value)
        {
            var go = new GameObject(kind.ToString());
            go.layer = gameObject.layer;   // the dive camera and its physics only see the Dive layer
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = lootOrder;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            if (frames != null && frames.Length > 0) sr.sprite = frames[0];
            float h = sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
            go.transform.position = new Vector3(x, level.floorY + h * 0.5f - 0.05f, 0f);

            var anim = go.AddComponent<SideAnimator>();
            anim.target = sr;
            if (frames != null && frames.Length > 1) anim.AddClip("open", frames, 6f, false);

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.9f, Mathf.Max(0.8f, h * 0.9f));

            var loot = go.AddComponent<DiveLoot>();
            loot.kind = kind;
            loot.value = value;
            loot.anim = anim;
            loot.sprite = sr;
            loot.coinFrames = coinFrames;
            Loot.Add(loot);
        }
    }
}
