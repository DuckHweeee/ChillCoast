using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The reeling minigame: a power marker sweeps the bar and the player taps to stop it inside
    /// the target band. The fish itself is never shown — you are reading the rod, not watching the
    /// fish — so every tap is a commitment. Pure logic, so the UI can render it however it likes.
    /// </summary>
    public class FishingMinigame
    {
        /// <summary>Sweeping marker, 0 at the bottom of the bar and 1 at the top.</summary>
        public float PowerPosition { get; private set; }

        /// <summary>Centre of the band the player is aiming for.</summary>
        public float ZoneCenter { get; private set; }

        /// <summary>Height of that band, as a fraction of the bar.</summary>
        public float ZoneSize { get; private set; }

        public float Progress { get; private set; }
        public bool Running { get; private set; }

        /// <summary>True for a short moment after a tap, so the UI can flash the result.</summary>
        public bool LastTapHit { get; private set; }
        public bool LastTapPerfect { get; private set; }
        public float FlashTimer { get; private set; }

        public int Hits { get; private set; }
        public int Misses { get; private set; }

        float _speed;
        int _direction;
        float _difficulty;

        /// <summary>Current sweep speed in bar lengths per second (read by the simulated player in the tests).</summary>
        public float Speed => _speed;
        /// <summary>+1 while the marker climbs, -1 while it falls.</summary>
        public int Direction => _direction;

        // Tuned against the simulated player in LogicTests.MinigameMonteCarlo: with the starting
        // rod a Common lands ~98%, Uncommon ~85%, Rare ~70%, Legendary ~35%; the best rod lifts
        // a Legendary to ~75%. Change these and re-run the tests.
        public const float StartProgress = 0.34f;
        public const float HitGain = 0.30f;
        public const float PerfectGain = 0.44f;
        public const float MissLoss = 0.22f;
        public const float IdleDrain = 0.045f;     // doing nothing slowly loses the fish
        public const float SpeedRamp = 1.08f;      // each tap makes the next one a little faster
        public const float SpeedMin = 0.7f;        // bar lengths per second for a difficulty-0 fish
        public const float SpeedMax = 1.8f;        // ...and for a difficulty-1 fish
        public const float SpeedCap = 2.6f;
        public const float ZoneShrink = 0.45f;     // a difficulty-1 fish narrows the rod's band to this fraction
        public const float ZoneMin = 0.09f;
        const float FlashTime = 0.18f;
        public const float PerfectBand = 0.35f;    // inner fraction of the zone that counts as perfect

        public void Begin(float difficulty, float rodZoneSize)
        {
            _difficulty = Mathf.Clamp01(difficulty);
            _speed = Mathf.Lerp(SpeedMin, SpeedMax, _difficulty);
            _direction = Random.value < 0.5f ? 1 : -1;

            // A harder fish narrows the band the rod gives you, but never past the point of fairness.
            ZoneSize = Mathf.Clamp(rodZoneSize * Mathf.Lerp(1f, ZoneShrink, _difficulty), ZoneMin, 0.6f);

            PowerPosition = Random.Range(0.2f, 0.8f);
            PickNewZone();

            Progress = StartProgress;
            Hits = Misses = 0;
            LastTapHit = LastTapPerfect = false;
            FlashTimer = 0f;
            Running = true;
        }

        /// <summary>Advance one frame. <paramref name="tapped"/> is a rising edge, not a held key.
        /// Returns 1 on a catch, -1 on a loss, 0 while the fight is still on.</summary>
        public int Tick(float dt, bool tapped)
        {
            if (!Running) return 0;

            if (FlashTimer > 0f) FlashTimer = Mathf.Max(0f, FlashTimer - dt);

            // Sweep, bouncing off both ends of the bar.
            PowerPosition += _direction * _speed * dt;
            if (PowerPosition >= 1f) { PowerPosition = 1f; _direction = -1; }
            else if (PowerPosition <= 0f) { PowerPosition = 0f; _direction = 1; }

            Progress = Mathf.Clamp01(Progress - IdleDrain * dt);

            if (tapped) Resolve();

            if (Progress >= 1f) { Running = false; return 1; }
            if (Progress <= 0f) { Running = false; return -1; }
            return 0;
        }

        void Resolve()
        {
            float offset = Mathf.Abs(PowerPosition - ZoneCenter);
            float half = ZoneSize * 0.5f;

            LastTapHit = offset <= half;
            LastTapPerfect = LastTapHit && offset <= half * PerfectBand;
            FlashTimer = FlashTime;

            if (LastTapHit)
            {
                Hits++;
                Progress += LastTapPerfect ? PerfectGain : HitGain;
                _speed = Mathf.Min(_speed * SpeedRamp, SpeedCap);
                PickNewZone();
            }
            else
            {
                Misses++;
                Progress -= MissLoss;
            }

            Progress = Mathf.Clamp01(Progress);
            GameEvents.RaiseTapResolved(LastTapHit, LastTapPerfect);
        }

        /// <summary>Moves the band somewhere new, and never right under the marker.</summary>
        void PickNewZone()
        {
            float half = ZoneSize * 0.5f;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float candidate = Random.Range(half, 1f - half);
                if (Mathf.Abs(candidate - PowerPosition) > half * 1.2f || attempt == 7)
                {
                    ZoneCenter = candidate;
                    return;
                }
            }
        }

        public void Cancel() => Running = false;
    }
}
