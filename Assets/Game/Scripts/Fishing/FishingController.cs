using System;
using UnityEngine;

namespace ChillCoast
{
    public enum FishingPhase { Idle, Casting, Waiting, Bite, Reeling }

    /// <summary>
    /// Drives one cast from start to finish: aim at water, fly the bobber out, wait for a bite,
    /// react to it in time, then play the reeling minigame.
    /// </summary>
    public class FishingController : MonoBehaviour
    {
        public PlayerController player;
        public DirectionalSpriteAnimator anim;
        public Bobber bobber;

        [Tooltip("Seconds the '!' stays up before the fish gets away.")]
        public float biteWindow = 1.1f;
        public Vector2 waitRange = new Vector2(1.4f, 5.5f);

        public FishingPhase Phase { get; private set; } = FishingPhase.Idle;
        public FishingMinigame Minigame { get; } = new FishingMinigame();
        public FishSpecies HookedSpecies { get; private set; }
        public Zone CurrentZone { get; private set; }

        public event Action<FishingPhase> PhaseChanged;
        public event Action<FishSpecies, float, bool> Landed;   // species, size, added to hold
        public event Action<string> Message;

        float _timer;
        PlayerState _stateBeforeCast = PlayerState.Free;
        int _finishedFrame = -1;

        /// <summary>Frame on which the last cast ended, so the same key press cannot start a new one.</summary>
        public int LastFinishedFrame => _finishedFrame;

        void Update()
        {
            switch (Phase)
            {
                case FishingPhase.Idle:
                    break;

                case FishingPhase.Casting:
                    anim.Pose("fish", player.Facing, Mathf.Clamp(Mathf.RoundToInt(_timer * 12f), 0, 1));
                    if (bobber.Landed)
                    {
                        var bait = GameManager.Instance.Catalog.Bait(GameManager.Instance.Progress.BaitLevel);
                        _timer = Mathf.Max(0.6f, UnityEngine.Random.Range(waitRange.x, waitRange.y) - bait.waitBonus);
                        SetPhase(FishingPhase.Waiting);
                        GameEvents.RaiseBobberLanded();
                        anim.Pose("fish", player.Facing, 2);
                    }
                    else
                    {
                        _timer += Time.deltaTime;
                    }
                    break;

                case FishingPhase.Waiting:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) OnBite();
                    else if (CancelPressed()) Cancel("Thu cần.");
                    break;

                case FishingPhase.Bite:
                    _timer -= Time.deltaTime;
                    if (ReelPressed())
                    {
                        var rod = GameManager.Instance.Catalog.Rod(GameManager.Instance.Progress.RodLevel);
                        Minigame.Begin(HookedSpecies != null ? HookedSpecies.difficulty : 0.3f, rod.catchBarSize);
                        SetPhase(FishingPhase.Reeling);
                        GameEvents.RaiseReelStarted();
                        anim.Pose("fish", player.Facing, 3);
                    }
                    else if (_timer <= 0f)
                    {
                        Cancel("Cá sẩy mất rồi...");
                    }
                    break;

                case FishingPhase.Reeling:
                    int result = Minigame.Tick(Time.deltaTime, ReelPressed());
                    if (result == 1) Succeed();
                    else if (result == -1) Cancel("Đứt dây! Cá thoát mất.");
                    break;
            }
        }

        /// <summary>Stands in for the reel key so the automated smoke test can play a cast through.</summary>
        public bool SimulatedReel { get; set; }

        bool _simulatedReelWasDown;

        /// <summary>Rising edge only — the minigame is timing-based, so a held key must not auto-fire.</summary>
        bool ReelPressed()
        {
            bool simulatedEdge = SimulatedReel && !_simulatedReelWasDown;
            _simulatedReelWasDown = SimulatedReel;
            return simulatedEdge || GameInput.CastDown;
        }
        static bool CancelPressed() => GameInput.CancelCastDown;

        /// <summary>Casts if the player is facing reachable water. Returns false with a reason otherwise.</summary>
        public bool TryCast()
        {
            if (Phase != FishingPhase.Idle) return false;
            // The Space that reeled the line in (or landed the fish) must not also cast again:
            // script order between this and PlayerInteraction is not guaranteed.
            if (Time.frameCount == _finishedFrame) return false;

            var progress = GameManager.Instance.Progress;
            if (progress.HoldFull)
            {
                Message?.Invoke("Giỏ đầy rồi — bán cá ở quán đã!");
                return false;
            }

            var grid = WorldGrid.Instance;
            var zones = ZoneManager.Instance;
            var catalog = GameManager.Instance.Catalog;
            var rod = catalog.Rod(progress.RodLevel);
            // The line only reaches water the player is allowed to be in, so a raft parked on a
            // zone boundary cannot fish the next island's pool.
            var reach = catalog.Boat(progress.BoatLevel).maxZone;
            var step = PlayerController.StepFor(player.Facing);
            var origin = grid.CellOf(player.transform.position);

            Vector3Int? target = null;
            for (int i = 1; i <= rod.castRange; i++)
            {
                var cell = origin + new Vector3Int(step.x * i, step.y * i, 0);
                if (!grid.IsWater(cell)) break;   // stop at the first thing that is not open water
                if (zones != null && !zones.CanSailTo(grid.CellCenter(cell), reach)) break;
                target = cell;
            }

            if (target == null)
            {
                Message?.Invoke("Phải đứng quay mặt ra nước mới quăng cần được.");
                return false;
            }

            var to = grid.CellCenter(target.Value);
            CurrentZone = ZoneManager.Instance.ZoneAt(to);
            bobber.Cast(player.rodTip != null ? player.rodTip.position : player.transform.position, to);

            _stateBeforeCast = player.State;
            player.SetState(PlayerState.Fishing);
            _timer = 0f;
            SetPhase(FishingPhase.Casting);
            GameEvents.RaiseCastStarted();
            return true;
        }

        void OnBite()
        {
            var gm = GameManager.Instance;
            var bait = gm.Catalog.Bait(gm.Progress.BaitLevel);
            HookedSpecies = gm.FishDatabase.Roll(CurrentZone, gm.Time.Phase, bait.luck);

            if (HookedSpecies == null)
            {
                Cancel("Chỗ này chẳng có con nào...");
                return;
            }

            _timer = biteWindow;
            SetPhase(FishingPhase.Bite);
            GameEvents.RaiseBiteStarted();
            anim.Pose("fish", player.Facing, 3);
        }

        void Succeed()
        {
            float size = UnityEngine.Random.Range(HookedSpecies.sizeRange.x, HookedSpecies.sizeRange.y);
            bool added = GameManager.Instance.Progress.TryAddFish(HookedSpecies, size);
            Landed?.Invoke(HookedSpecies, size, added);
            Finish();
        }

        void Cancel(string reason)
        {
            Minigame.Cancel();
            if (!string.IsNullOrEmpty(reason)) Message?.Invoke(reason);
            GameEvents.RaiseCastFailed(reason ?? "");
            Finish();
        }

        void Finish()
        {
            _finishedFrame = Time.frameCount;
            // The simulated reel is edge-triggered; forget the last edge so the next cast can strike.
            SimulatedReel = false;
            _simulatedReelWasDown = false;
            HookedSpecies = null;
            bobber.Hide();
            player.SetState(_stateBeforeCast == PlayerState.Boating ? PlayerState.Boating : PlayerState.Free);
            SetPhase(FishingPhase.Idle);
        }

        /// <summary>Aborts a cast from outside, e.g. when a menu opens.</summary>
        public void Abort()
        {
            if (Phase != FishingPhase.Idle) Cancel(null);
        }

        void SetPhase(FishingPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
