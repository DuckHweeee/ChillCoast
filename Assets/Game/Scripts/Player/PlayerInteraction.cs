using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>Single place that reads world input: cast, interact, board, and the panel hotkeys.</summary>
    public class PlayerInteraction : MonoBehaviour
    {
        public PlayerController player;
        public FishingController fishing;
        public BoatController boat;

        readonly List<Interactable> _interactables = new List<Interactable>();

        public Interactable Nearest { get; private set; }
        public string Prompt { get; private set; }

        void Start()
        {
            _interactables.AddRange(FindObjectsByType<Interactable>(FindObjectsSortMode.None));
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;   // first/last frame of a play session

            TrackZone();

            if (GameInput.PauseDown)
            {
                UIManager.Instance?.TogglePause();
                return;
            }

            if (gm.UIBlocking) { Nearest = null; Prompt = null; return; }

            if (GameInput.JournalDown)
            {
                UIManager.Instance?.ToggleJournal();
                return;
            }

            if (GameInput.InventoryDown)
            {
                UIManager.Instance?.ToggleInventory();
                return;
            }

            RefreshPrompt();

            if (fishing.Phase == FishingPhase.Idle && GameInput.InteractDown)
            {
                if (boat.Aboard) { boat.Disembark(); return; }
                if (Nearest != null) { Nearest.Interact(); return; }
                if (boat.CanBoard(player.transform.position)) { boat.Board(); return; }
                if (boat.CanCall(player.transform.position)) { boat.CallTo(player.transform.position); return; }
            }

            if (GameInput.CastDown && fishing.Phase == FishingPhase.Idle)
                fishing.TryCast();
        }

        Zone _lastZone = (Zone)(-1);

        void TrackZone()
        {
            if (ZoneManager.Instance == null) return;
            var z = ZoneManager.Instance.ZoneAt(player.transform.position);
            if (z == _lastZone) return;
            _lastZone = z;
            GameEvents.RaiseZoneEntered(z);
        }

        void RefreshPrompt()
        {
            Nearest = null;
            float best = float.MaxValue;
            int bestPriority = int.MinValue;
            var from = player.transform.position;

            foreach (var it in _interactables)
            {
                // A villager who has gone inside for the night disables their Interactable.
                if (it == null || !it.isActiveAndEnabled || !it.InRange(from)) continue;
                float d = Vector2.Distance(from, it.transform.position);

                // Priority first: a villager standing on their doorstep should hear you, not the door.
                if (it.priority < bestPriority) continue;
                if (it.priority > bestPriority) { bestPriority = it.priority; best = d; Nearest = it; continue; }
                if (d < best) { best = d; Nearest = it; }
            }

            if (fishing.Phase != FishingPhase.Idle) Prompt = null;
            else if (boat.Aboard) Prompt = "E — xuống thuyền   ·   Space — quăng cần   ·   I — kho đồ";
            else if (Nearest != null) Prompt = $"E — {Nearest.prompt}";
            else if (boat.CanBoard(from)) Prompt = "E — lên thuyền";
            else if (boat.CanCall(from)) Prompt = "E — gọi thuyền về đây";
            else Prompt = "Space — quăng cần   ·   I — kho đồ   ·   Tab — sổ tay";
        }
    }
}
