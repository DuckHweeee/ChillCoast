using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Installs the settings overlay and the shared confirm dialog into both scenes, plus a
    /// SettingsBootstrap that applies stored prefs on scene start. In the game scene it also adds
    /// a "Cài đặt" button to the pause card.
    /// </summary>
    [InitializeOnLoad]
    static class SettingsSetup
    {
        static SettingsSetup() { SceneHooks.Register("settings", game: InstallGame, menu: InstallMenu, order: 50); }

        // ---------------------------------------------------------------- game scene

        static void InstallGame(GameSceneContext ctx)
        {
            var confirm = BuildConfirmDialog(ctx.Canvas);
            var panel = BuildSettingsPanel(ctx.Canvas, confirm, menuMode: false);

            // Close returns straight to gameplay, like every other panel.
            UIBuilder.AddPersistentListener(panel.closeButton, ctx.UI.CloseAllAndResume);

            var bootstrap = ctx.Canvas.gameObject.AddComponent<SettingsBootstrap>();
            bootstrap.settingsPanel = panel;
            bootstrap.confirmDialog = confirm;

            // Pause card: one more row under the stock four (Achievements may add y -288 — ours sits below).
            if (ctx.PausePanelCard != null)
            {
                var size = ctx.PausePanelCard.sizeDelta;
                ctx.PausePanelCard.sizeDelta = new Vector2(size.x, Mathf.Max(size.y, 440f));

                var settingsButton = UIBuilder.MakeButton("SettingsButton", ctx.PausePanelCard, "Cài đặt", out _);
                UIBuilder.Place(settingsButton.GetComponent<RectTransform>(), UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter,
                                new Vector2(0f, -340f), new Vector2(220f, 40f));
                UIBuilder.AddPersistentListener(settingsButton, panel.Open);
            }

            // Overlays must draw above every stock panel; the confirm above the settings.
            panel.transform.SetAsLastSibling();
            confirm.transform.SetAsLastSibling();
        }

        // ---------------------------------------------------------------- menu scene

        static void InstallMenu(MenuSceneContext ctx)
        {
            var confirm = BuildConfirmDialog(ctx.Canvas);
            var panel = BuildSettingsPanel(ctx.Canvas, confirm, menuMode: true);
            UIBuilder.AddPersistentListener(panel.closeButton, panel.Close);

            var bootstrap = ctx.Canvas.gameObject.AddComponent<SettingsBootstrap>();
            bootstrap.settingsPanel = panel;
            bootstrap.confirmDialog = confirm;

            panel.transform.SetAsLastSibling();
            confirm.transform.SetAsLastSibling();
        }

        // ---------------------------------------------------------------- builders

        public static ConfirmDialog BuildConfirmDialog(RectTransform canvas)
        {
            var go = UIBuilder.MakeOverlay("ConfirmDialog", canvas, new Vector2(420f, 180f), "Chắc chưa?", out var card);
            var dialog = go.AddComponent<ConfirmDialog>();

            dialog.messageLabel = UIBuilder.MakeText("Message", card, "…", 23, UIBuilder.Cream, TextAnchor.MiddleCenter);
            UIBuilder.Place(dialog.messageLabel.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter,
                            new Vector2(0f, -56f), new Vector2(380f, 60f));
            dialog.messageLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            dialog.yesButton = UIBuilder.MakeButton("YesButton", card, "Đồng ý", out _);
            UIBuilder.Place(dialog.yesButton.GetComponent<RectTransform>(), UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter,
                            new Vector2(-80f, 18f), new Vector2(140f, 36f));
            Focusable(dialog.yesButton);

            dialog.noButton = UIBuilder.MakeButton("NoButton", card, "Huỷ", out _);
            UIBuilder.Place(dialog.noButton.GetComponent<RectTransform>(), UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter,
                            new Vector2(80f, 18f), new Vector2(140f, 36f));
            Focusable(dialog.noButton);

            go.SetActive(false);
            return dialog;
        }

        public static SettingsPanel BuildSettingsPanel(RectTransform canvas, ConfirmDialog confirm, bool menuMode)
        {
            var go = UIBuilder.MakeOverlay("SettingsPanel", canvas, new Vector2(520f, 420f), "Cài đặt", out var card);
            var panel = go.AddComponent<SettingsPanel>();
            panel.menuMode = menuMode;
            panel.confirm = confirm;

            panel.masterSlider = SliderRow(card, "Master", "Âm lượng chung", -62f, out panel.masterValue);
            panel.musicSlider = SliderRow(card, "Music", "Nhạc nền", -96f, out panel.musicValue);
            panel.sfxSlider = SliderRow(card, "Sfx", "Hiệu ứng", -130f, out panel.sfxValue);

            panel.shakeButton = ToggleRow(card, "Shake", "Rung màn hình", -170f, out panel.shakeLabel);
            panel.fullscreenButton = ToggleRow(card, "Fullscreen", "Toàn màn hình", -206f, out panel.fullscreenLabel);

            // Controls reference — plain text, keyboard on the left of each dot, pad on the right.
            var keysTitle = UIBuilder.MakeText("KeysTitle", card, "Điều khiển", 20, UIBuilder.Sand, TextAnchor.UpperLeft);
            UIBuilder.Place(keysTitle.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(26f, -246f), new Vector2(200f, 22f));

            var keys = UIBuilder.MakeText("Keys", card,
                "Di chuyển  WASD / Mũi tên · Cần trái, D-pad\n" +
                "Quăng cần  Space · A        Tương tác  E · X\n" +
                "Kho đồ  I · B     Sổ tay  Tab · Y     Tạm dừng  Esc · Start\n" +
                "Nhiệm vụ  Q · LB     Thành tựu  J · RB     Bỏ qua HD  giữ H · Back",
                17, UIBuilder.Foam, TextAnchor.UpperLeft);
            UIBuilder.Place(keys.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(26f, -268f), new Vector2(470f, 76f));
            keys.lineSpacing = 1.05f;

            panel.deleteSaveButton = UIBuilder.MakeButton("DeleteSaveButton", card, "Xoá tiến trình", out var deleteLabel);
            UIBuilder.StyleButton(panel.deleteSaveButton, "button_danger");
            UIBuilder.Place(panel.deleteSaveButton.GetComponent<RectTransform>(), UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter,
                            new Vector2(-100f, 16f), new Vector2(170f, 34f));
            deleteLabel.fontSize = 20;
            panel.deleteSaveButton.GetComponent<Image>().color = new Color32(0xE0, 0x5A, 0x4A, 0xFF);
            Focusable(panel.deleteSaveButton);

            panel.closeButton = UIBuilder.MakeButton("CloseButton", card, "Đóng", out _);
            UIBuilder.Place(panel.closeButton.GetComponent<RectTransform>(), UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter,
                            new Vector2(100f, 16f), new Vector2(140f, 34f));
            Focusable(panel.closeButton);

            go.SetActive(false);
            return panel;
        }

        /// <summary>Label on the left, a code-built uGUI Slider in the middle, percentage on the right.</summary>
        static Slider SliderRow(RectTransform card, string name, string label, float y, out Text valueLabel)
        {
            var text = UIBuilder.MakeText(name + "Label", card, label, 23, UIBuilder.Cream, TextAnchor.MiddleLeft);
            UIBuilder.Place(text.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(26f, y), new Vector2(170f, 30f));

            var slider = MakeSlider(name + "Slider", card);
            UIBuilder.Place((RectTransform)slider.transform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(200f, y - 6f), new Vector2(220f, 18f));

            valueLabel = UIBuilder.MakeText(name + "Value", card, "100%", 23, UIBuilder.Sand, TextAnchor.MiddleRight);
            UIBuilder.Place(valueLabel.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-26f, y), new Vector2(64f, 30f));
            return slider;
        }

        static Button ToggleRow(RectTransform card, string name, string label, float y, out Text stateLabel)
        {
            var text = UIBuilder.MakeText(name + "Label", card, label, 23, UIBuilder.Cream, TextAnchor.MiddleLeft);
            UIBuilder.Place(text.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(26f, y), new Vector2(240f, 30f));

            var button = UIBuilder.MakeButton(name + "Button", card, "Bật", out stateLabel);
            UIBuilder.Place(button.GetComponent<RectTransform>(), UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-26f, y), new Vector2(110f, 30f));
            stateLabel.fontSize = 20;
            Focusable(button);
            return button;
        }

        /// <summary>A horizontal uGUI Slider from plain Images: dark track, sea-blue fill, cream handle.</summary>
        public static Slider MakeSlider(string name, Transform parent)
        {
            var root = UIBuilder.NewRect(name, parent);
            var slider = root.gameObject.AddComponent<Slider>();

            var background = UIBuilder.MakeImage("Background", root, UIBuilder.TrackFill);
            UIBuilder.Stretch(background.rectTransform);

            var fillArea = UIBuilder.NewRect("Fill Area", root);
            UIBuilder.Stretch(fillArea);
            fillArea.offsetMin = new Vector2(3f, 3f);
            fillArea.offsetMax = new Vector2(-3f, -3f);

            var fill = UIBuilder.MakeImage("Fill", fillArea, UIBuilder.Sea);
            fill.raycastTarget = false;
            UIBuilder.Stretch(fill.rectTransform);

            var handleArea = UIBuilder.NewRect("Handle Slide Area", root);
            UIBuilder.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(5f, 0f);
            handleArea.offsetMax = new Vector2(-5f, 0f);

            var handle = UIBuilder.MakeImage("Handle", handleArea, UIBuilder.Cream);
            handle.rectTransform.sizeDelta = new Vector2(10f, 6f);   // widened by the slider on both axes

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.value = 1f;
            Focusable(slider);
            return slider;
        }

        /// <summary>Makes keyboard/pad focus visible: the stock tint is nearly white on white.</summary>
        public static void Focusable(Selectable s)
        {
            var c = s.colors;
            c.highlightedColor = new Color(1f, 0.86f, 0.62f);
            c.selectedColor = new Color(1f, 0.86f, 0.62f);
            c.pressedColor = new Color(0.85f, 0.7f, 0.45f);
            c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            c.fadeDuration = 0.05f;
            s.colors = c;
        }
    }
}
