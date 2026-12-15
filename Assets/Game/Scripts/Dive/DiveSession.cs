using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChillCoast
{
    /// <summary>One fish (or creature) speared during a dive, before it is banked into the hold.</summary>
    [Serializable]
    public struct DiveCatch
    {
        public string speciesId;
        public float sizeCm;
    }

    /// <summary>
    /// The bridge between the overworld and the dive minigame. The overworld calls <see cref="Begin"/>
    /// from a dive spot; the minigame scene reads <see cref="Island"/>/<see cref="Zone"/> to decide
    /// what swims by, records loot in <see cref="Caught"/>/<see cref="CoinsFound"/>, and calls
    /// <see cref="End"/> when the diver surfaces (or runs out of air). End banks everything into
    /// PlayerProgress, raises the usual events so quests/achievements/audio react, and unloads the scene.
    /// </summary>
    public static class DiveSession
    {
        public const string SceneName = "Dive";

        public static bool Active { get; private set; }
        public static bool Loading { get; private set; }

        /// <summary>Where the dive started. Set by Begin.</summary>
        public static IslandDefinition Island { get; private set; }
        public static Zone Zone { get; private set; }
        public static DayPhase Phase { get; private set; }

        // --- results, written by the minigame ------------------------------------------------------
        public static readonly List<DiveCatch> Caught = new List<DiveCatch>();
        public static int CoinsFound;
        public static int TreasuresOpened;
        /// <summary>True when the air ran out: half of the catch is dropped on the way up.</summary>
        public static bool Drowned;
        public static float SecondsUnderwater;

        /// <summary>When set, the minigame plays itself (auto-aim, auto-surface) so the smoke test can run a dive.</summary>
        public static bool DebugAutoPlay;

        /// <summary>Raised on the overworld side after loot is banked: (fish banked, fish dropped, coins).</summary>
        public static event Action<int, int, int> Finished;

        // --- lifecycle -------------------------------------------------------------------------------

        /// <summary>Loads the dive scene on top of the overworld and hands control to it.</summary>
        public static void Begin(IslandDefinition island)
        {
            if (Active || Loading) return;
            var gm = GameManager.Instance;
            if (gm == null) { Debug.LogWarning("[Dive] Begin() without a GameManager."); return; }

            Island = island;
            Zone = island != null ? island.zone : Zone.Shore;
            Phase = gm.Time != null ? gm.Time.Phase : DayPhase.Day;
            Caught.Clear();
            CoinsFound = 0;
            TreasuresOpened = 0;
            Drowned = false;
            SecondsUnderwater = 0f;

            gm.SetUIBlocking(true);            // freezes the overworld, aborts any cast
            gm.StartCoroutine(Load());
        }

        static IEnumerator Load()
        {
            Loading = true;
            var op = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            if (op == null)
            {
                Debug.LogError("[Dive] Scene 'Dive' is not in the build — run Chill Coast/Rebuild Scenes.");
                Loading = false;
                GameManager.Instance.SetUIBlocking(false);
                yield break;
            }
            yield return op;
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            OverworldVisible(false);
            Loading = false;
            Active = true;
            GameEvents.RaisePanelOpened("dive");
        }

        /// <summary>Called by the minigame when the dive is over. Banks loot and returns to the overworld.</summary>
        public static void End()
        {
            if (!Active) return;
            Active = false;
            var gm = GameManager.Instance;
            gm.StartCoroutine(Unload());
        }

        static IEnumerator Unload()
        {
            var gm = GameManager.Instance;
            int banked = 0, dropped = 0;

            // Running out of air costs half the catch, biggest first — a gentle penalty.
            var keep = new List<DiveCatch>(Caught);
            if (Drowned && keep.Count > 0)
            {
                keep.Sort((a, b) => b.sizeCm.CompareTo(a.sizeCm));
                dropped = keep.Count / 2;
                keep.RemoveRange(0, dropped);
            }

            foreach (var c in keep)
            {
                var species = gm.FishDatabase.GetById(c.speciesId);
                if (species == null) continue;
                bool added = gm.Progress.TryAddFish(species, c.sizeCm);
                if (added) banked++; else dropped++;
                GameEvents.RaiseFishLanded(species, c.sizeCm, added);
            }
            if (CoinsFound > 0) gm.Progress.GrantCoins(CoinsFound);

            var op = SceneManager.UnloadSceneAsync(SceneName);
            if (op != null) yield return op;
            OverworldVisible(true);

            gm.SetUIBlocking(false);
            GameEvents.RaisePanelClosed();
            Finished?.Invoke(banked, dropped, CoinsFound);

            string summary = Drowned
                ? $"Hết hơi! Nổi lên với {banked} con, rơi mất {dropped}."
                : $"Nổi lên với {banked} con" + (CoinsFound > 0 ? $" và {CoinsFound} xu." : ".");
            gm.ShowMessage(summary);
        }

        /// <summary>Hides the overworld camera and HUD while the dive scene owns the screen.</summary>
        static void OverworldVisible(bool visible)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var scene = gm.gameObject.scene;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Main Camera" || root.name == "UI") root.SetActive(visible);
            }
        }
    }
}
