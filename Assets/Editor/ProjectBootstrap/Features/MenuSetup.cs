using System.Collections.Generic;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Dresses up the generated main menu: drifting sea backdrop, a bobbing boat, a palm on a
    /// strip of sand, a dark band behind the buttons, "Cài đặt", a credits line, and a
    /// MainMenuExtras that guards New Game behind a confirm and gives pad/keyboard focus.
    /// Runs after SettingsSetup so the settings panel already exists on the canvas.
    /// </summary>
    [InitializeOnLoad]
    static class MenuSetup
    {
        const string WaterMiscSheet = "Assets/Art/TinyCoastPack/Water/water_misc_16x16.png";
        const string TsWaterSheet = "Assets/Art/TinyCoastPack/Water/TS_Water.png";
        const string ShoreSheet = "Assets/Art/TinyCoastPack/Water/Shore_TS_Animated_16x16.png";
        const string BoatSheet = "Assets/Art/TinyCoastPack/Boat/boat_base_64x64.png";
        const string PalmSheet = "Assets/Art/TinyCoastPack/Other/Palmtree_n_fruits.png";

        const float TileUnits = 24f;                    // one 16px tile → 24 canvas units (3 screen px per art px at 2x)
        const float TileMultiplier = 100f / TileUnits;   // Image.pixelsPerUnitMultiplier for that size

        const string Version = "v0.2 — Tiny Coast Pack by Sunnyside Games · FishingFree · VT323";

        static MenuSetup() { SceneHooks.Register("menu", menu: Install, order: 60); }

        static void Install(MenuSceneContext ctx)
        {
            var canvas = ctx.Canvas;

            // ---- existing pieces ---------------------------------------------------------
            var background = canvas.Find("Background");
            var title = canvas.Find("Title");
            var subtitle = canvas.Find("Subtitle");
            var newGame = canvas.Find("NewGameButton")?.GetComponent<Button>();
            var continueButton = canvas.Find("ContinueButton")?.GetComponent<Button>();
            var quit = canvas.Find("QuitButton")?.GetComponent<Button>();
            var settingsPanel = canvas.Find("SettingsPanel")?.GetComponent<SettingsPanel>();
            var confirm = canvas.Find("ConfirmDialog")?.GetComponent<ConfirmDialog>();

            if (background != null) background.gameObject.SetActive(false);

            // ---- backdrop (built last, then moved to the front of the sibling list) ------
            var backdrop = UIBuilder.NewRect("Backdrop", canvas);
            UIBuilder.Stretch(backdrop);
            backdrop.SetAsFirstSibling();
            BuildSea(backdrop);
            BuildShore(backdrop);
            BuildBoat(backdrop);

            // Dark band so the title and buttons stay readable over the water.
            var band = UIBuilder.MakeImage("ButtonBand", canvas, new Color(0f, 0f, 0f, 0.55f));
            UIBuilder.Place(band.rectTransform, UIBuilder.Center, UIBuilder.Center, UIBuilder.Center, new Vector2(0f, -57f), new Vector2(300f, 192f));
            band.raycastTarget = false;
            band.transform.SetSiblingIndex(1);

            var titleBand = UIBuilder.MakeImage("TitleBand", canvas, new Color(0f, 0f, 0f, 0.35f));
            UIBuilder.Place(titleBand.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, -28f), new Vector2(1200f, 124f));
            titleBand.raycastTarget = false;
            titleBand.transform.SetSiblingIndex(1);

            // ---- buttons: four rows, 46 apart --------------------------------------------
            var extras = canvas.gameObject.AddComponent<MainMenuExtras>();
            extras.menuActions = ctx.MenuActions;
            extras.confirm = confirm;
            extras.settingsPanel = settingsPanel;
            extras.newGameButton = newGame;
            extras.continueButton = continueButton;

            Row(newGame, 12f);
            Row(continueButton, -34f);

            var settingsButton = UIBuilder.MakeButton("SettingsButton", canvas, "Cài đặt", out _);
            Row(settingsButton, -80f);
            if (settingsPanel != null) UIBuilder.AddPersistentListener(settingsButton, settingsPanel.Open);
            settingsButton.transform.SetSiblingIndex(quit != null ? quit.transform.GetSiblingIndex() : canvas.childCount - 1);

            Row(quit, -126f);

            // New Game must ask first when a save exists: swap the direct MenuActions call for ours.
            if (newGame != null)
            {
                while (newGame.onClick.GetPersistentEventCount() > 0)
                    UnityEventTools.RemovePersistentListener(newGame.onClick, 0);
                UIBuilder.AddPersistentListener(newGame, extras.OnNewGamePressed);
            }

            // ---- credits line ------------------------------------------------------------
            var creditsStrip = UIBuilder.MakeImage("CreditsStrip", canvas, new Color(0f, 0f, 0f, 0.45f));
            UIBuilder.Place(creditsStrip.rectTransform, UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter, Vector2.zero, new Vector2(1200f, 20f));
            creditsStrip.raycastTarget = false;
            creditsStrip.transform.SetSiblingIndex(1);

            var credits = UIBuilder.MakeText("Credits", canvas, Version, 16, new Color(0.95f, 0.91f, 0.86f, 0.7f), TextAnchor.MiddleCenter);
            UIBuilder.Place(credits.rectTransform, UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter, new Vector2(0f, 1f), new Vector2(620f, 18f));
            UIBuilder.AddShadow(credits);

            // Keep the overlays on top of everything we just added.
            if (settingsPanel != null) settingsPanel.transform.SetAsLastSibling();
            if (confirm != null) confirm.transform.SetAsLastSibling();
        }

        static void Row(Button button, float y)
        {
            if (button == null) return;
            UIBuilder.Place(button.GetComponent<RectTransform>(), UIBuilder.Center, UIBuilder.Center, UIBuilder.Center, new Vector2(0f, y), new Vector2(220f, 42f));
            SettingsSetup.Focusable(button);
        }

        // ---------------------------------------------------------------- backdrop pieces

        static void BuildSea(RectTransform parent)
        {
            var misc = LoadSheet(WaterMiscSheet);
            var frames = new List<Sprite>();
            for (int i = 0; i < 4; i++)
                if (misc.TryGetValue($"water_misc_16x16_1_{i}", out var s)) frames.Add(s);

            if (frames.Count == 0 && LoadSheet(TsWaterSheet).TryGetValue("TS_Water_0_1", out var flat)) frames.Add(flat);
            if (frames.Count == 0) { Debug.LogWarning("[MenuSetup] No water sprite found; menu keeps a flat backdrop."); return; }

            var sea = UIBuilder.MakeImage("Sea", parent, Color.white);
            sea.sprite = frames[0];
            sea.type = Image.Type.Tiled;
            sea.pixelsPerUnitMultiplier = TileMultiplier;
            sea.raycastTarget = false;
            // Oversized by two tiles on every side so the drift never exposes an edge.
            UIBuilder.Stretch(sea.rectTransform);
            sea.rectTransform.offsetMin = new Vector2(-2f * TileUnits, -2f * TileUnits);
            sea.rectTransform.offsetMax = new Vector2(2f * TileUnits, 2f * TileUnits);

            var drift = sea.gameObject.AddComponent<WaterBackdrop>();
            drift.frames = frames.ToArray();
            drift.tileSize = TileUnits;
            drift.drift = new Vector2(5f, -2.5f);
        }

        static void BuildShore(RectTransform parent)
        {
            var shore = LoadSheet(ShoreSheet);
            var palm = LoadSheet(PalmSheet);

            // Wet-sand line then dry sand along the bottom edge.
            Strip(parent, "WetSand", shore, "Shore_TS_Animated_16x16_0_2", 24f, 12f);
            Strip(parent, "Sand", shore, "Shore_TS_Animated_16x16_0_1", 0f, 24f);

            // One palm (3x3 slices of 16px, shown at 2x) standing on the sand, bottom-left.
            var palmRoot = UIBuilder.NewRect("Palm", parent);
            UIBuilder.Place(palmRoot, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(72f, 20f), new Vector2(96f, 96f));
            const float slice = 32f;
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                if (!palm.TryGetValue($"Palmtree_n_fruits_{r}_{c}", out var sprite)) continue;
                var img = UIBuilder.MakeImage($"{r}_{c}", palmRoot, Color.white);
                img.sprite = sprite;
                img.raycastTarget = false;
                UIBuilder.Place(img.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft,
                                new Vector2(c * slice, -r * slice), new Vector2(slice, slice));
            }
        }

        static void Strip(RectTransform parent, string name, Dictionary<string, Sprite> sheet, string spriteName, float bottom, float height)
        {
            if (!sheet.TryGetValue(spriteName, out var sprite)) return;
            var img = UIBuilder.MakeImage(name, parent, Color.white);
            img.sprite = sprite;
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = TileMultiplier;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(-TileUnits, bottom);
            rt.offsetMax = new Vector2(TileUnits, bottom + height);
        }

        static void BuildBoat(RectTransform parent)
        {
            var sheet = LoadSheet(BoatSheet);
            var frames = new List<Sprite>();
            if (sheet.TryGetValue("boat_base_64x64_0_0", out var a)) frames.Add(a);
            if (sheet.TryGetValue("boat_base_64x64_1_0", out var b)) frames.Add(b);
            if (frames.Count == 0) { Debug.LogWarning("[MenuSetup] Boat sprite missing."); return; }

            var boat = UIBuilder.MakeImage("Boat", parent, Color.white);
            boat.sprite = frames[0];
            boat.preserveAspect = true;
            boat.raycastTarget = false;
            UIBuilder.Place(boat.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), UIBuilder.Center, new Vector2(-104f, -46f), new Vector2(128f, 128f));

            var bob = boat.gameObject.AddComponent<BobbingImage>();
            bob.frames = frames.ToArray();
        }

        static Dictionary<string, Sprite> LoadSheet(string path)
        {
            var dict = new Dictionary<string, Sprite>();
            foreach (var s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()) dict[s.name] = s;
            if (dict.Count == 0) Debug.LogWarning($"[MenuSetup] No sprites at {path}");
            return dict;
        }
    }
}
