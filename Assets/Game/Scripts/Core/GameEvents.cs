using System;

namespace ChillCoast
{
    /// <summary>
    /// Static event bus for the moments features care about (audio, VFX, quests, tutorial…).
    /// Producers are the core systems; feature modules only subscribe. Cleared on scene load so a
    /// listener from a dead scene never fires again.
    /// </summary>
    public static class GameEvents
    {
        // --- fishing -----------------------------------------------------------------------------
        /// <summary>The bobber has left the rod (a cast started).</summary>
        public static event Action CastStarted;
        /// <summary>The bobber just hit the water.</summary>
        public static event Action BobberLanded;
        /// <summary>A fish is on — the '!' window opened.</summary>
        public static event Action BiteStarted;
        /// <summary>Player reacted in time; the reeling minigame began.</summary>
        public static event Action ReelStarted;
        /// <summary>One tap resolved inside the minigame: (hit, perfect).</summary>
        public static event Action<bool, bool> TapResolved;
        /// <summary>Cast ended without a catch (missed bite, line snapped, cancelled).</summary>
        public static event Action<string> CastFailed;
        /// <summary>Cast ended with a catch: (species, sizeCm, addedToHold).</summary>
        public static event Action<FishSpecies, float, bool> FishLanded;

        // --- economy -----------------------------------------------------------------------------
        /// <summary>Hold sold at the shop: (coinsEarned, fishCount).</summary>
        public static event Action<int, int> FishSold;
        /// <summary>An upgrade tier was bought: ("rod"|"bait"|"boat", newLevel).</summary>
        public static event Action<string, int> UpgradePurchased;
        /// <summary>Purchase refused for lack of coins.</summary>
        public static event Action PurchaseDenied;

        // --- world -------------------------------------------------------------------------------
        public static event Action Boarded;
        public static event Action Disembarked;
        /// <summary>Player walked into a different island's waters/land.</summary>
        public static event Action<Zone> ZoneEntered;

        // --- UI ----------------------------------------------------------------------------------
        /// <summary>A full-screen panel opened: "shop", "journal", "inventory", "pause", or a feature's own id.</summary>
        public static event Action<string> PanelOpened;
        public static event Action PanelClosed;

        // --- save ----------------------------------------------------------------------------------
        public static event Action GameSaved;
        public static event Action GameLoaded;
        /// <summary>A fresh run started (no save restored).</summary>
        public static event Action NewGameStarted;

        // --- raise helpers (only core systems call these) -----------------------------------------
        public static void RaiseCastStarted() => CastStarted?.Invoke();
        public static void RaiseBobberLanded() => BobberLanded?.Invoke();
        public static void RaiseBiteStarted() => BiteStarted?.Invoke();
        public static void RaiseReelStarted() => ReelStarted?.Invoke();
        public static void RaiseTapResolved(bool hit, bool perfect) => TapResolved?.Invoke(hit, perfect);
        public static void RaiseCastFailed(string reason) => CastFailed?.Invoke(reason);
        public static void RaiseFishLanded(FishSpecies s, float size, bool added) => FishLanded?.Invoke(s, size, added);
        public static void RaiseFishSold(int coins, int count) => FishSold?.Invoke(coins, count);
        public static void RaiseUpgradePurchased(string kind, int level) => UpgradePurchased?.Invoke(kind, level);
        public static void RaisePurchaseDenied() => PurchaseDenied?.Invoke();
        public static void RaiseBoarded() => Boarded?.Invoke();
        public static void RaiseDisembarked() => Disembarked?.Invoke();
        public static void RaiseZoneEntered(Zone z) => ZoneEntered?.Invoke(z);
        public static void RaisePanelOpened(string id) => PanelOpened?.Invoke(id);
        public static void RaisePanelClosed() => PanelClosed?.Invoke();
        public static void RaiseGameSaved() => GameSaved?.Invoke();
        public static void RaiseGameLoaded() => GameLoaded?.Invoke();
        public static void RaiseNewGameStarted() => NewGameStarted?.Invoke();

        /// <summary>Drops every subscriber. Called by GameManager.Awake so stale scene objects never receive events.</summary>
        public static void ClearAll()
        {
            CastStarted = null; BobberLanded = null; BiteStarted = null; ReelStarted = null;
            TapResolved = null; CastFailed = null; FishLanded = null;
            FishSold = null; UpgradePurchased = null; PurchaseDenied = null;
            Boarded = null; Disembarked = null; ZoneEntered = null;
            PanelOpened = null; PanelClosed = null;
            GameSaved = null; GameLoaded = null; NewGameStarted = null;
        }
    }
}
