using System;
using System.Collections.Generic;
using ChillCoast;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>Everything a feature needs to attach itself to the freshly built gameplay scene.</summary>
    public sealed class GameSceneContext
    {
        public WorldLayout World;
        public GameObject Systems;          // holds GameManager, TimeOfDay, SmokeTest — add feature managers here
        public GameManager GameManager;
        public TimeOfDay Time;
        public Camera Camera;
        public PlayerController Player;
        public PlayerInteraction Interaction;
        public FishingController Fishing;
        public BoatController Boat;
        public Bobber Bobber;
        public UIManager UI;
        public RectTransform Canvas;        // the HUD canvas — feature panels go under here
        public GameObject UIRoot;           // "UI" root object
        public MenuActions MenuActions;
        public RectTransform PausePanelCard;   // the card inside PausePanel — add buttons here
    }

    /// <summary>Everything a feature needs to attach itself to the main-menu scene.</summary>
    public sealed class MenuSceneContext
    {
        public Camera Camera;
        public RectTransform Canvas;
        public GameObject UIRoot;
        public MenuActions MenuActions;
        public MainMenuController Controller;
    }

    /// <summary>
    /// Feature modules subscribe from a static constructor marked [InitializeOnLoad]; SceneBuilder
    /// fires these once each scene is assembled and before it is saved. Keeps SceneBuilder free of
    /// per-feature wiring so features can be added or removed without touching it.
    ///
    /// <code>
    /// [InitializeOnLoad]
    /// static class AudioSceneSetup
    /// {
    ///     static AudioSceneSetup() { SceneHooks.Register("audio", game: Install, menu: InstallMenu); }
    /// }
    /// </code>
    /// </summary>
    public static class SceneHooks
    {
        sealed class Hook
        {
            public string Id;
            public int Order;
            public Action<GameSceneContext> Game;
            public Action<MenuSceneContext> Menu;
        }

        static readonly List<Hook> _hooks = new List<Hook>();

        /// <summary>Register (or replace, by id) a feature's scene installers. Lower order runs first.</summary>
        public static void Register(string id, Action<GameSceneContext> game = null, Action<MenuSceneContext> menu = null, int order = 100)
        {
            _hooks.RemoveAll(h => h.Id == id);
            _hooks.Add(new Hook { Id = id, Order = order, Game = game, Menu = menu });
            _hooks.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        public static IEnumerable<string> Registered { get { foreach (var h in _hooks) yield return h.Id; } }

        public static void RunGame(GameSceneContext ctx)
        {
            foreach (var h in _hooks)
            {
                if (h.Game == null) continue;
                try { h.Game(ctx); Debug.Log($"[SceneHooks] game: {h.Id} installed"); }
                catch (Exception e) { Debug.LogError($"[SceneHooks] game hook '{h.Id}' failed: {e}"); }
            }
        }

        public static void RunMenu(MenuSceneContext ctx)
        {
            foreach (var h in _hooks)
            {
                if (h.Menu == null) continue;
                try { h.Menu(ctx); Debug.Log($"[SceneHooks] menu: {h.Id} installed"); }
                catch (Exception e) { Debug.LogError($"[SceneHooks] menu hook '{h.Id}' failed: {e}"); }
            }
        }
    }
}
