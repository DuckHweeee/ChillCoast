using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>Owns the run: progress, catalogs, the clock, saving, and whether a panel is eating input.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Data")]
        public FishDatabase FishDatabase;
        public UpgradeCatalog Catalog;

        [Header("Scene refs")]
        public TimeOfDay Time;
        public PlayerController Player;
        public FishingController Fishing;
        public BoatController Boat;

        public PlayerProgress Progress { get; } = new PlayerProgress();

        /// <summary>True while a full-screen panel (shop, journal, pause) is open.</summary>
        public bool UIBlocking { get; private set; }

        public event Action<string> MessagePosted;
        public event Action<FishSpecies, float, bool> FishLanded;
        public event Action UIBlockingChanged;

        readonly List<ISaveModule> _modules = new List<ISaveModule>();

        /// <summary>The save modules this run will write, in registration order.</summary>
        public IReadOnlyList<ISaveModule> SaveModules => _modules;

        /// <summary>Features with persistent state register here (Awake/OnEnable). Safe to call before Start.</summary>
        public void RegisterSaveModule(ISaveModule module)
        {
            if (module == null || _modules.Contains(module)) return;
            _modules.Add(module);
        }

        void Awake()
        {
            Instance = this;
            GameEvents.ClearAll();
            Application.targetFrameRate = 60;
            UnityEngine.Time.fixedDeltaTime = 1f / 60f;   // keeps physics in step with the frame rate
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (Fishing != null)
            {
                Fishing.Message += ShowMessage;
                Fishing.Landed += OnFishLanded;
            }
            AdoptSaveModules();

            bool loaded = false;
            if (PendingLoad) { PendingLoad = false; loaded = LoadGame(); }
            if (!loaded)
            {
                // Fresh run — also the fallback when "Continue" finds no usable file.
                foreach (var m in _modules) m.ResetState();
                Progress.Raise();
                GameEvents.RaiseNewGameStarted();
            }
        }

        /// <summary>Set by the main menu so the gameplay scene knows to restore a save on load.</summary>
        public static bool PendingLoad;

        /// <summary>
        /// Picks up every ISaveModule in the scene, including any that failed to register itself.
        /// Component Awake order on a shared GameObject is not guaranteed, so a module that asked
        /// for GameManager.Instance too early would otherwise drop out of the save file in silence —
        /// which is exactly how the villagers' errands stopped being remembered.
        /// </summary>
        void AdoptSaveModules()
        {
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour is ISaveModule module) RegisterSaveModule(module);
        }

        void OnFishLanded(FishSpecies species, float size, bool added)
        {
            FishLanded?.Invoke(species, size, added);
            GameEvents.RaiseFishLanded(species, size, added);
            if (!added) ShowMessage("Giỏ đầy — con này phải thả lại.");
        }

        public void ShowMessage(string message)
        {
            if (!string.IsNullOrEmpty(message)) MessagePosted?.Invoke(message);
        }

        /// <summary>Someone in the world says something — shown with their name on the box.</summary>
        public void ShowDialogue(string speaker, string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            var ui = UIManager.Instance;
            if (ui != null) ui.ShowDialogue(speaker, message);
            else MessagePosted?.Invoke($"{speaker}: {message}");
        }

        public void SetUIBlocking(bool blocking)
        {
            if (UIBlocking == blocking) return;
            UIBlocking = blocking;
            if (blocking) Fishing?.Abort();
            Player?.SetState(blocking
                ? PlayerState.Blocked
                : (Player.Aboard ? PlayerState.Boating : PlayerState.Free));
            UIBlockingChanged?.Invoke();
        }

        public void SaveGame()
        {
            var data = new SaveData
            {
                coins = Progress.Coins,
                rodLevel = Progress.RodLevel,
                boatLevel = Progress.BoatLevel,
                baitLevel = Progress.BaitLevel,
                day = Time != null ? Time.day : 1,
                timeOfDay = Time != null ? Time.normalizedTime : 0.25f,
                playerX = Player != null ? Player.transform.position.x : 0f,
                playerY = Player != null ? Player.transform.position.y : 0f,
                aboard = Boat != null && Boat.Aboard,
                boatX = Boat != null ? Boat.transform.position.x : 0f,
                boatY = Boat != null ? Boat.transform.position.y : 0f,
                boatHeading = Boat != null ? (int)Boat.Heading : (int)Facing.Down,
            };
            data.hold.AddRange(Progress.Hold);
            data.discovered.AddRange(Progress.Discovered);
            foreach (var m in _modules)
            {
                try { data.SetBlob(m.SaveKey, m.SaveToJson()); }
                catch (Exception e) { Debug.LogError($"[Save] module '{m.SaveKey}' failed: {e.Message}"); }
            }
            SaveSystem.Write(data);
            GameEvents.RaiseGameSaved();
            ShowMessage("Đã lưu.");
        }

        /// <summary>Restores the save file into this scene. Returns false when there is nothing to load.</summary>
        public bool LoadGame()
        {
            var data = SaveSystem.Read();
            if (data == null) { ShowMessage("Không có file save."); return false; }

            Progress.Reset();
            Progress.GrantCoins(data.coins);
            Progress.SetLevels(data.rodLevel, data.boatLevel, data.baitLevel);
            foreach (var f in data.hold) Progress.Hold.Add(f);
            foreach (var id in data.discovered) Progress.Discovered.Add(id);
            Progress.Raise();

            if (Time != null) { Time.day = data.day; Time.normalizedTime = data.timeOfDay; }
            RestorePositions(data);

            foreach (var m in _modules)
            {
                try
                {
                    var blob = data.GetBlob(m.SaveKey);
                    if (blob == null) m.ResetState(); else m.LoadFromJson(blob);
                }
                catch (Exception e) { Debug.LogError($"[Load] module '{m.SaveKey}' failed: {e.Message}"); m.ResetState(); }
            }

            GameEvents.RaiseGameLoaded();
            ShowMessage("Đã tải save.");
            return true;
        }

        /// <summary>
        /// Puts the boat back where it was left and the player either in it or on their own two
        /// feet. Without the boat state (v1 saves) the hull stays at its spawn, and a player who
        /// was saved sitting in it is put ashore next to it rather than left standing on water.
        /// </summary>
        void RestorePositions(SaveData data)
        {
            if (Player == null) return;

            if (Boat != null && Boat.Aboard) Boat.Unseat();

            if (Boat != null && data.HasBoatState)
            {
                Boat.Place(new Vector2(data.boatX, data.boatY), (Facing)Mathf.Clamp(data.boatHeading, 0, 3));
                if (data.aboard) { Boat.Board(announce: false); return; }
            }

            var spot = new Vector2(data.playerX, data.playerY);
            var grid = WorldGrid.Instance;
            if (grid != null && !grid.IsLand(spot))
            {
                // Saved mid-water (v1 aboard, or a stale file): find dry ground near the boat or the spot.
                var landing = BoatController.FindLanding(grid, Boat != null ? Boat.transform.position : (Vector3)spot);
                if (landing.HasValue) spot = grid.CellCenter(landing.Value);
            }
            Player.Teleport(spot);
        }
    }
}
