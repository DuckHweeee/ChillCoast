using System.Collections.Generic;
using ChillCoast;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Builds the whole legacy-uGUI interface for Chill Coast from code: the gameplay HUD,
    /// the fishing minigame overlay, the catch popup, the shop / journal / pause panels and
    /// the main menu. Every public field of every UI component is wired here — the runtime
    /// scripts assume their references are never null.
    /// </summary>
    public static class UIBuilder
    {
        // ---------------------------------------------------------------- palette

        public static readonly Color Navy = new Color32(0x2B, 0x2D, 0x45, 0xFF);   // #2B2D45
        public static readonly Color Cream = new Color32(0xF2, 0xE9, 0xDC, 0xFF);  // #F2E9DC
        public static readonly Color Sand = new Color32(0xF2, 0xA6, 0x5A, 0xFF);   // #F2A65A
        public static readonly Color Sea = new Color32(0x1A, 0x9F, 0xE0, 0xFF);    // #1A9FE0
        public static readonly Color Foam = new Color32(0xE8, 0xF5, 0xE0, 0xFF);   // #E8F5E0

        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.72f);                 // full-screen scrim
        public static readonly Color PanelFill = new Color32(0x22, 0x24, 0x38, 0xFF);    // solid navy card
        public static readonly Color SlotFill = new Color(1f, 1f, 1f, 0.10f);            // faint inner slot
        public static readonly Color TrackFill = new Color(0f, 0f, 0f, 0.45f);
        public static readonly Color ButtonFill = new Color32(0x1A, 0x9F, 0xE0, 0xFF);
        public static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.75f);

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        public static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);

        const string PixelFontPath = "Assets/Game/UI/Fonts/VT323-Regular.ttf";

        static Font _font;
        static Sprite _white;

        // ---------------------------------------------------------------- pixel UI pack
        // Sprites live in Assets/Game/UI/Pack (generated 9-slices, PPU 100). The pack is drawn at
        // native pixels; PackScale renders each art pixel as 2 canvas px so frames read as chunky
        // as the world tiles. Thin bars keep 1:1 so their borders still fit.
        // Journal grid shape, shared with LogicTests so the roster can never outgrow it unnoticed.
        public const int JournalColumns = 11;
        public const int JournalRows = 5;
        public const int JournalCells = JournalColumns * JournalRows;

        const string PackDir = "Assets/Game/UI/Pack";
        public const float PackScale = 0.5f;   // Image.pixelsPerUnitMultiplier — 0.5 = 2x

        static readonly Dictionary<string, Sprite> _pack = new Dictionary<string, Sprite>();

        public static Sprite PackSprite(string name)
        {
            if (_pack.TryGetValue(name, out var cached) && cached != null) return cached;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{PackDir}/{name}.png");
            if (sprite == null) Debug.LogWarning($"[UIBuilder] UI pack sprite '{name}' missing — falling back to flat colour.");
            _pack[name] = sprite;
            return sprite;
        }

        /// <summary>Turns an Image into a 9-sliced frame from the pack. Returns false (and leaves it flat) if the sprite is missing.</summary>
        public static bool Skin(Image image, string spriteName, float scale = PackScale)
        {
            var sprite = PackSprite(spriteName);
            if (sprite == null) return false;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            image.color = Color.white;
            return true;
        }

        /// <summary>A 9-sliced frame from the pack (panel_wood, panel_slim, panel_paper, slot…).</summary>
        public static Image MakeFrame(string name, Transform parent, string spriteName, float scale = PackScale)
        {
            var image = MakeImage(name, parent, Color.white);
            Skin(image, spriteName, scale);
            return image;
        }

        /// <summary>A pack icon (icon_coin, icon_fish…) drawn Simple at the given canvas size.</summary>
        public static Image MakeIcon(string name, Transform parent, string spriteName, float size = 32f)
        {
            var image = MakeImage(name, parent, Color.white);
            var sprite = PackSprite(spriteName);
            if (sprite != null) image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        /// <summary>Swap a button to another pack family: "button" (blue), "button_accent" (orange), "button_danger" (red).</summary>
        public static void StyleButton(Button button, string family)
        {
            var image = button.targetGraphic as Image;
            if (image == null || !Skin(image, family)) return;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = PackSprite(family + "_hover"),
                pressedSprite = PackSprite(family + "_pressed"),
                selectedSprite = PackSprite(family + "_hover"),
                disabledSprite = PackSprite("button_disabled"),
            };
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Builds the full gameplay Canvas under a new root GameObject and returns the wired UIManager.</summary>
        public static UIManager BuildGameplayUI(Camera worldCamera, PlayerInteraction interaction, FishingController fishing)
        {
            EnsureEventSystem();

            var root = new GameObject("UI");
            var canvasGo = NewCanvas("HUDCanvas", root.transform);
            var canvas = (RectTransform)canvasGo.transform;

            // ---- 1. always-on HUD ------------------------------------------------
            var hud = NewRect("HUD", canvas);
            Stretch(hud);

            var coinIcon = MakeIcon("CoinIcon", hud, "icon_coin", 32f);
            Place(coinIcon.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(12f, -10f), new Vector2(32f, 32f));
            var coinsLabel = MakeText("CoinsLabel", hud, "0 xu", 32, Sand, TextAnchor.UpperLeft);
            Place(coinsLabel.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(48f, -12f), new Vector2(240f, 30f));
            AddShadow(coinsLabel);

            var holdIcon = MakeIcon("HoldIcon", hud, "icon_basket", 24f);
            Place(holdIcon.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(16f, -44f), new Vector2(24f, 24f));
            var holdLabel = MakeText("HoldLabel", hud, "Giỏ 0/12", 23, Cream, TextAnchor.UpperLeft);
            Place(holdLabel.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(48f, -44f), new Vector2(240f, 24f));
            AddShadow(holdLabel);

            var clockLabel = MakeText("ClockLabel", hud, "Ngày 1   06:00", 26, Foam, TextAnchor.UpperRight);
            Place(clockLabel.rectTransform, TopRight, TopRight, TopRight, new Vector2(-16f, -12f), new Vector2(260f, 26f));
            AddShadow(clockLabel);

            var zoneLabel = MakeText("ZoneLabel", hud, "Bờ biển", 23, Sea, TextAnchor.UpperRight);
            Place(zoneLabel.rectTransform, TopRight, TopRight, TopRight, new Vector2(-16f, -42f), new Vector2(260f, 24f));
            AddShadow(zoneLabel);

            // Kept for older saves and the smoke test; the dialogue box below does the talking now.
            var messageLabel = MakeText("MessageLabel", hud, "", 26, Sand, TextAnchor.LowerCenter);
            Place(messageLabel.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 48f), new Vector2(600f, 28f));
            AddShadow(messageLabel);
            messageLabel.gameObject.SetActive(false);

            var dialogue = BuildDialogueBox(canvas);

            var promptLabel = MakeText("PromptLabel", hud, "", 23, Cream, TextAnchor.LowerCenter);
            Place(promptLabel.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 18f), new Vector2(600f, 26f));
            AddShadow(promptLabel);

            // ---- 2. fishing HUD --------------------------------------------------
            var fishingHud = canvasGo.AddComponent<FishingHUD>();
            fishingHud.fishing = fishing;
            fishingHud.worldCamera = worldCamera;

            // Bite alert: free-floating, centre pivot — FishingHUD writes its screen position each frame.
            var biteAlert = NewRect("BiteAlert", canvas);
            Place(biteAlert, Center, Center, Center, Vector2.zero, new Vector2(64f, 64f));
            var biteAlertLabel = biteAlert.gameObject.AddComponent<Text>();
            StyleText(biteAlertLabel, "!", 40, Color.white, TextAnchor.MiddleCenter);
            biteAlertLabel.fontStyle = FontStyle.Bold;
            AddShadow(biteAlertLabel);
            fishingHud.biteAlert = biteAlert;
            fishingHud.biteAlertLabel = biteAlertLabel;
            biteAlert.gameObject.SetActive(false);

            // Minigame column on the right edge.
            var minigame = MakeFrame("MinigameRoot", canvas, "panel_slim");
            Place(minigame.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Center,
                  new Vector2(-76f, 0f), new Vector2(52f, 268f));
            fishingHud.minigameRoot = minigame.gameObject;

            // track: fixed sizeDelta so rect.height is concrete without waiting on a layout pass.
            var trackImg = MakeImage("Track", minigame.transform, TrackFill);
            var track = trackImg.rectTransform;
            Place(track, Center, Center, Center, new Vector2(7f, 0f), new Vector2(40f, 240f));
            fishingHud.track = track;

            // zoneBar / powerMarker: children of track, anchored to its bottom edge with a centre
            // pivot, because FishingHUD sets anchoredPosition = (0, normalized * track.rect.height).
            var zoneBar = MakeImage("ZoneBar", track, new Color(0.98f, 0.65f, 0.36f, 0.55f));
            Place(zoneBar.rectTransform, BottomCenter, BottomCenter, Center, Vector2.zero, new Vector2(40f, 60f));
            zoneBar.raycastTarget = false;
            fishingHud.zoneBar = zoneBar.rectTransform;

            // A hard bright line, not a fish: the player is timing the rod, not watching the water.
            var powerMarker = MakeImage("PowerMarker", track, Foam);
            Place(powerMarker.rectTransform, BottomCenter, BottomCenter, Center, Vector2.zero, new Vector2(48f, 5f));
            powerMarker.raycastTarget = false;
            fishingHud.powerMarker = powerMarker;

            // Thin vertical progress bar to the left of the track.
            var progressBack = MakeImage("ProgressBack", minigame.transform, TrackFill);
            Place(progressBack.rectTransform, Center, Center, Center, new Vector2(-20f, 0f), new Vector2(10f, 240f));
            progressBack.raycastTarget = false;

            var progressFill = MakeImage("ProgressFill", progressBack.transform, Foam);
            Stretch(progressFill.rectTransform);
            if (PackSprite("bar_fill") != null) { progressFill.sprite = PackSprite("bar_fill"); progressFill.color = Color.white; }
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Vertical;
            progressFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            progressFill.fillAmount = 0f;
            progressFill.raycastTarget = false;
            fishingHud.progressFill = progressFill;

            var hint = MakeText("MinigameHint", minigame.transform, "Space — canh lực!", 20, Sand, TextAnchor.UpperCenter);
            Place(hint.rectTransform, BottomCenter, BottomCenter, TopCenter, new Vector2(0f, -4f), new Vector2(220f, 28f));
            AddShadow(hint);
            fishingHud.hintLabel = hint;

            minigame.gameObject.SetActive(false);

            // ---- 3. catch popup --------------------------------------------------
            var catchPopup = canvasGo.AddComponent<CatchPopup>();
            catchPopup.duration = 2.4f;

            var card = MakeFrame("CatchCard", canvas, "panel_slim");
            Place(card.rectTransform, Center, Center, Center, new Vector2(0f, 70f), new Vector2(280f, 90f));
            catchPopup.root = card.gameObject;
            card.raycastTarget = false;

            var catchIcon = MakeImage("Icon", card.transform, Color.white);
            catchIcon.raycastTarget = false;
            Place(catchIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(12f, 0f), new Vector2(64f, 64f));
            catchIcon.preserveAspect = true;
            catchPopup.icon = catchIcon;

            var catchTitle = MakeText("Title", card.transform, "", 29, Sand, TextAnchor.LowerLeft);
            Place(catchTitle.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(88f, -18f), new Vector2(180f, 26f));
            catchPopup.title = catchTitle;

            var catchDetail = MakeText("Detail", card.transform, "", 20, Cream, TextAnchor.UpperLeft);
            Place(catchDetail.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(88f, -46f), new Vector2(180f, 34f));
            catchPopup.detail = catchDetail;

            card.gameObject.SetActive(false);

            // ---- 4/5/6. panels + menu actions ------------------------------------
            var uiManager = canvasGo.AddComponent<UIManager>();
            var menuActions = canvasGo.AddComponent<MenuActions>();

            var shopGo = BuildShopPanel(canvas, uiManager, out var shop);
            var journalGo = BuildJournalPanel(canvas, uiManager, out var journal);
            var inventoryGo = BuildInventoryPanel(canvas, uiManager, out var inventory);
            var pauseGo = BuildPausePanel(canvas, menuActions);

            // ---- 7. UIManager wiring ---------------------------------------------
            uiManager.coinsLabel = coinsLabel;
            uiManager.clockLabel = clockLabel;
            uiManager.zoneLabel = zoneLabel;
            uiManager.holdLabel = holdLabel;
            uiManager.promptLabel = promptLabel;
            uiManager.messageLabel = messageLabel;
            uiManager.dialogue = dialogue;
            uiManager.shopPanel = shopGo;
            uiManager.journalPanel = journalGo;
            uiManager.pausePanel = pauseGo;
            uiManager.interaction = interaction;
            uiManager.shop = shop;
            uiManager.journal = journal;
            uiManager.inventoryPanel = inventoryGo;
            uiManager.inventory = inventory;

            return uiManager;
        }

        /// <summary>
        /// The box the world talks through: a framed card above the prompt line, with a name tab for
        /// whoever is speaking. Text wraps, so a villager's whole sentence fits.
        /// </summary>
        static DialogueBox BuildDialogueBox(RectTransform canvas)
        {
            var box = MakeFrame("DialogueBox", canvas, "panel_slim");
            // Sits above the prompt line at y 18, so both are readable at once.
            Place(box.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 54f), new Vector2(660f, 92f));
            box.raycastTarget = false;

            var body = MakeText("Body", box.transform, "", 24, Cream, TextAnchor.UpperLeft);
            Place(body.rectTransform, Center, Center, Center, new Vector2(0f, -2f), new Vector2(612f, 64f));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.lineSpacing = 1.05f;
            AddShadow(body);

            // Name tab, hanging over the top-left corner of the frame.
            var plate = MakeFrame("NamePlate", box.transform, "ribbon");
            Place(plate.rectTransform, TopLeft, TopLeft, new Vector2(0f, 0.5f), new Vector2(18f, 2f), new Vector2(220f, 34f));
            plate.raycastTarget = false;

            var nameLabel = MakeText("Name", plate.transform, "", 23, Cream, TextAnchor.MiddleCenter);
            Stretch(nameLabel.rectTransform);
            nameLabel.rectTransform.offsetMin = new Vector2(16f, 0f);
            nameLabel.rectTransform.offsetMax = new Vector2(-16f, 0f);
            AddShadow(nameLabel);

            var dialogue = box.gameObject.AddComponent<DialogueBox>();
            dialogue.root = box.gameObject;
            dialogue.frame = box;
            dialogue.body = body;
            dialogue.namePlate = plate.gameObject;
            dialogue.nameLabel = nameLabel;

            box.gameObject.SetActive(false);
            return dialogue;
        }

        /// <summary>Builds the main-menu Canvas. Returns the root GameObject.</summary>
        public static GameObject BuildMainMenuUI()
        {
            EnsureEventSystem();

            var root = new GameObject("UI");
            var canvasGo = NewCanvas("MenuCanvas", root.transform);
            var canvas = (RectTransform)canvasGo.transform;

            var menuActions = canvasGo.AddComponent<MenuActions>();
            var controller = canvasGo.AddComponent<MainMenuController>();

            MakePanel("Background", canvas, Navy);

            var title = MakeText("Title", canvas, "CHILL COAST", 70, Sand, TextAnchor.MiddleCenter);
            Place(title.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -62f), new Vector2(560f, 60f));
            title.fontStyle = FontStyle.Bold;
            AddShadow(title);

            var subtitle = MakeText("Subtitle", canvas, "một buổi chiều câu cá", 26, Foam, TextAnchor.MiddleCenter);
            Place(subtitle.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -122f), new Vector2(560f, 28f));
            AddShadow(subtitle);

            var newGame = MakeButton("NewGameButton", canvas, "Chơi mới", out _);
            StyleButton(newGame, "button_accent");
            Place(newGame.GetComponent<RectTransform>(), Center, Center, Center, new Vector2(0f, 6f), new Vector2(220f, 42f));
            AddPersistentListener(newGame, menuActions.NewGame);

            var continueButton = MakeButton("ContinueButton", canvas, "Chơi tiếp", out _);
            Place(continueButton.GetComponent<RectTransform>(), Center, Center, Center, new Vector2(0f, -44f), new Vector2(220f, 42f));
            AddPersistentListener(continueButton, menuActions.Continue);
            controller.continueButton = continueButton;

            var quit = MakeButton("QuitButton", canvas, "Thoát", out _);
            Place(quit.GetComponent<RectTransform>(), Center, Center, Center, new Vector2(0f, -94f), new Vector2(220f, 42f));
            AddPersistentListener(quit, menuActions.Quit);

            return root;
        }

        // ---------------------------------------------------------------- panels

        static GameObject BuildShopPanel(RectTransform canvas, UIManager uiManager, out ShopPanel shop)
        {
            var panel = MakeOverlay("ShopPanel", canvas, new Vector2(860f, 520f), "Quán cá Bảy Râu", out var card);
            shop = panel.AddComponent<ShopPanel>();

            // ---- left: the hold, one fish per line with a tick box ----------------
            shop.holdSummary = MakeText("HoldSummary", card, "Trong giỏ: 0 con  —  0 xu", 22, Cream, TextAnchor.MiddleLeft);
            Place(shop.holdSummary.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(28f, -54f), new Vector2(420f, 24f));

            var listFrame = MakeFrame("HoldList", card, "slot");
            Place(listFrame.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(26f, -82f), new Vector2(470f, 296f));

            // Viewport + content: a plain ScrollRect, dragged with the mouse or the bar on the right.
            var viewport = NewRect("Viewport", listFrame.transform);
            Place(viewport, TopLeft, TopLeft, TopLeft, new Vector2(8f, -8f), new Vector2(438f, 280f));
            // RectMask2D clips by rectangle, so the viewport needs no stencil graphic — a plain
            // transparent image is enough to catch drags for scrolling.
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.sprite = WhiteSprite();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 280f);
            shop.listContent = content;

            var scroll = listFrame.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            var barTrack = MakeImage("ScrollBar", listFrame.transform, TrackFill);
            Place(barTrack.rectTransform, TopRight, TopRight, TopRight, new Vector2(-8f, -8f), new Vector2(12f, 280f));
            var bar = barTrack.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            var handle = MakeImage("Handle", barTrack.transform, Sea);
            Stretch(handle.rectTransform);
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            shop.scrollbar = bar;

            // One row per hold slot, built once and hidden when the hold is shorter.
            const float RowHeight = 34f;
            var rows = new List<ShopPanel.Row>();
            for (int i = 0; i < InventoryPanel.MaxSlots; i++)
            {
                var row = new ShopPanel.Row();

                var rowRect = NewRect($"Row{i}", content);
                rowRect.anchorMin = new Vector2(0f, 1f);
                rowRect.anchorMax = new Vector2(1f, 1f);
                rowRect.pivot = new Vector2(0.5f, 1f);
                rowRect.anchoredPosition = new Vector2(0f, -i * RowHeight);
                rowRect.sizeDelta = new Vector2(0f, RowHeight);
                row.root = rowRect.gameObject;

                // The whole row is the button, so the tick box is not a pixel-hunt.
                var hit = rowRect.gameObject.AddComponent<Image>();
                hit.sprite = WhiteSprite();
                hit.color = new Color(1f, 1f, 1f, 0.05f);
                row.pick = rowRect.gameObject.AddComponent<Button>();
                row.pick.targetGraphic = hit;

                row.box = MakeFrame("Box", rowRect, "slot");
                Place(row.box.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                      new Vector2(6f, 0f), new Vector2(22f, 22f));

                row.tick = MakeIcon("Tick", row.box.transform, "icon_check", 18f);
                Place(row.tick.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(18f, 18f));
                row.tick.enabled = false;

                row.icon = MakeImage("Icon", rowRect, Color.white);
                Place(row.icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                      new Vector2(34f, 0f), new Vector2(26f, 26f));
                row.icon.preserveAspect = true;
                row.icon.raycastTarget = false;

                row.label = MakeText("Label", rowRect, "", 20, Color.white, TextAnchor.MiddleLeft);
                Place(row.label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                      new Vector2(66f, 0f), new Vector2(258f, 26f));
                row.label.raycastTarget = false;

                row.price = MakeText("Price", rowRect, "", 20, Sand, TextAnchor.MiddleRight);
                Place(row.price.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                      new Vector2(-10f, 0f), new Vector2(96f, 26f));
                row.price.raycastTarget = false;

                rowRect.gameObject.SetActive(false);
                rows.Add(row);
            }
            shop.rows = rows.ToArray();

            shop.emptyHint = MakeText("EmptyHint", listFrame.transform, "Giỏ trống — đi câu đã!", 20, Foam, TextAnchor.MiddleCenter);
            Stretch(shop.emptyHint.rectTransform);
            shop.emptyHint.raycastTarget = false;

            // Sell buttons under the list.
            shop.pickAllButton = MakeButton("PickAllButton", card, "Chọn hết", out var pickAllLabel);
            Place(shop.pickAllButton.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, new Vector2(26f, -386f), new Vector2(140f, 36f));
            shop.pickAllLabel = pickAllLabel;

            shop.sellPickedButton = MakeButton("SellPickedButton", card, "Bán đã chọn", out var sellPickedLabel);
            StyleButton(shop.sellPickedButton, "button_accent");
            Place(shop.sellPickedButton.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, new Vector2(174f, -386f), new Vector2(196f, 36f));
            shop.sellPickedLabel = sellPickedLabel;
            sellPickedLabel.fontSize = 19;

            shop.sellButton = MakeButton("SellButton", card, "Bán tất cả", out _);
            Place(shop.sellButton.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, new Vector2(378f, -386f), new Vector2(118f, 36f));

            // ---- right: upgrades, each with its own icon --------------------------
            var upgradesTitle = MakeText("UpgradesTitle", card, "Nâng cấp", 24, Sand, TextAnchor.MiddleLeft);
            Place(upgradesTitle.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(528f, -54f), new Vector2(300f, 26f));

            shop.rodIcon = UpgradeRow(card, "Rod", "icon_rod", -92f, out var rodLabel, out var rodButton, out var rodButtonLabel);
            shop.baitIcon = UpgradeRow(card, "Bait", "icon_bait", -190f, out var baitLabel, out var baitButton, out var baitButtonLabel);
            shop.boatIcon = UpgradeRow(card, "Boat", "icon_boat", -288f, out var boatLabel, out var boatButton, out var boatButtonLabel);

            shop.rodLabel = rodLabel;
            shop.baitLabel = baitLabel;
            shop.boatLabel = boatLabel;
            shop.rodButton = rodButton;
            shop.baitButton = baitButton;
            shop.boatButton = boatButton;
            shop.rodButtonLabel = rodButtonLabel;
            shop.baitButtonLabel = baitButtonLabel;
            shop.boatButtonLabel = boatButtonLabel;

            // sell/pick/buy clicks are hooked up at runtime by ShopPanel.Awake — only the
            // close button needs a persistent listener.
            var close = MakeButton("CloseButton", card, "Đóng", out _);
            Place(close.GetComponent<RectTransform>(), BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 16f), new Vector2(140f, 34f));
            AddPersistentListener(close, uiManager.CloseAllAndResume);

            panel.SetActive(false);
            return panel;
        }

        /// <summary>
        /// One upgrade block in the shop's right column: icon, what you have, what's next.
        /// Returns the icon so ShopPanel can swap it for the tier the player actually owns —
        /// the pack icon passed in is only the placeholder for a catalog with no art yet.
        /// </summary>
        static Image UpgradeRow(RectTransform card, string name, string iconName, float y,
                                out Text label, out Button button, out Text buttonLabel)
        {
            var icon = MakeIcon(name + "Icon", card, iconName, 32f);
            Place(icon.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(530f, y), new Vector2(32f, 32f));

            label = MakeText(name + "Label", card, "Đang dùng: —", 20, Foam, TextAnchor.MiddleLeft);
            Place(label.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(568f, y), new Vector2(268f, 30f));

            button = MakeButton(name + "Button", card, "—", out buttonLabel);
            Place(button.GetComponent<RectTransform>(), TopLeft, TopLeft, TopLeft, new Vector2(530f, y - 36f), new Vector2(306f, 36f));
            buttonLabel.fontSize = 19;
            return icon;
        }

        static GameObject BuildJournalPanel(RectTransform canvas, UIManager uiManager, out JournalPanel journal)
        {
            var panel = MakeOverlay("JournalPanel", canvas, new Vector2(840f, 500f), "Sổ tay cá", out var card);
            journal = panel.AddComponent<JournalPanel>();

            journal.counter = MakeText("Counter", card, "Đã sưu tầm 0/0 loài", 23, Sand, TextAnchor.MiddleCenter);
            Place(journal.counter.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -52f), new Vector2(800f, 24f));

            // 11 x 5 = 55 entries at 70x68 (+4 gaps) = 810x356, inside an 820x360 container — room for
            // the 46 non-junk species (rod + dive) with spare rows. SceneVerifier checks the fit
            // against the live roster, so adding fish will fail the build before it reaches a player.
            var container = NewRect("GridContainer", card);
            Place(container, TopCenter, TopCenter, TopCenter, new Vector2(0f, -80f), new Vector2(820f, 360f));

            var grid = NewRect("Grid", container);
            Stretch(grid);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(70f, 68f);
            layout.spacing = new Vector2(4f, 4f);
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = JournalColumns;
            journal.grid = grid;

            // Template must stay a child of grid and stay active: JournalPanel.Refresh()
            // instantiates copies of it and reads GetChild(0) = Image, GetChild(1) = Text.
            var entry = MakeImage("EntryTemplate", grid, SlotFill);
            var entryIcon = MakeImage("Icon", entry.transform, new Color(0f, 0f, 0f, 0.55f));   // child 0
            Place(entryIcon.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -5f), new Vector2(38f, 38f));
            entryIcon.preserveAspect = true;
            var entryLabel = MakeText("Label", entry.transform, "???", 15, new Color(1f, 1f, 1f, 0.4f), TextAnchor.UpperCenter); // child 1
            Place(entryLabel.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 2f), new Vector2(68f, 22f));
            journal.entryTemplate = entry.gameObject;

            var close = MakeButton("CloseButton", card, "Đóng", out _);
            Place(close.GetComponent<RectTransform>(), BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 16f), new Vector2(140f, 34f));
            AddPersistentListener(close, uiManager.CloseAllAndResume);

            panel.SetActive(false);
            return panel;
        }

        static GameObject BuildInventoryPanel(RectTransform canvas, UIManager uiManager, out InventoryPanel inventory)
        {
            var panel = MakeOverlay("InventoryPanel", canvas, new Vector2(840f, 500f), "Kho đồ", out var card);
            inventory = panel.AddComponent<InventoryPanel>();

            var headerIcon = MakeIcon("HeaderIcon", card, "icon_basket", 28f);
            Place(headerIcon.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(-190f, -50f), new Vector2(28f, 28f));

            inventory.header = MakeText("Header", card, "Kho đồ 0/12 ô", 23, Sand, TextAnchor.MiddleCenter);
            Place(inventory.header.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -52f), new Vector2(640f, 26f));

            // 6 columns x 4 rows covers all 24 slots: 6*130+5*4 = 800 wide, 4*86+3*4 = 356 tall,
            // inside an 820x360 container that ends above the hint. SceneVerifier checks the fit.
            var container = NewRect("GridContainer", card);
            Place(container, TopCenter, TopCenter, TopCenter, new Vector2(0f, -80f), new Vector2(820f, 360f));

            var grid = NewRect("Grid", container);
            Stretch(grid);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(130f, 86f);
            layout.spacing = new Vector2(4f, 4f);
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6;
            inventory.grid = grid;

            // InventoryPanel.Refresh reads GetChild(0) = Image icon, GetChild(1) = Text label.
            var slot = MakeImage("Slot0", grid, SlotFill);
            var slotIcon = MakeImage("Icon", slot.transform, Color.white);
            Place(slotIcon.rectTransform, TopCenter, TopCenter, TopCenter, new Vector2(0f, -5f), new Vector2(44f, 44f));
            slotIcon.preserveAspect = true;
            var slotLabel = MakeText("Label", slot.transform, "trống", 15, Cream, TextAnchor.UpperCenter);
            Place(slotLabel.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 2f), new Vector2(126f, 34f));
            inventory.slotTemplate = slot.gameObject;

            inventory.emptyFrame = PackSprite("slot");
            inventory.junkFrame = PackSprite("slot_junk");
            inventory.rarityFrames = new[]
            {
                PackSprite("slot_common"), PackSprite("slot_uncommon"),
                PackSprite("slot_rare"), PackSprite("slot_legendary"),
            };

            inventory.hint = MakeText("Hint", card, "", 17, Foam, TextAnchor.MiddleCenter);
            Place(inventory.hint.rectTransform, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 56f), new Vector2(640f, 24f));

            var close = MakeButton("CloseButton", card, "Đóng", out _);
            Place(close.GetComponent<RectTransform>(), BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 16f), new Vector2(140f, 34f));
            AddPersistentListener(close, uiManager.CloseAllAndResume);

            panel.SetActive(false);
            return panel;
        }

        static GameObject BuildPausePanel(RectTransform canvas, MenuActions menuActions)
        {
            var panel = MakeOverlay("PausePanel", canvas, new Vector2(320f, 320f), "Tạm dừng", out var card);

            var resume = MakeButton("ResumeButton", card, "Tiếp tục", out _);
            Place(resume.GetComponent<RectTransform>(), TopCenter, TopCenter, TopCenter, new Vector2(0f, -80f), new Vector2(220f, 40f));
            AddPersistentListener(resume, menuActions.Resume);

            var save = MakeButton("SaveButton", card, "Lưu game", out _);
            Place(save.GetComponent<RectTransform>(), TopCenter, TopCenter, TopCenter, new Vector2(0f, -132f), new Vector2(220f, 40f));
            AddPersistentListener(save, menuActions.Save);

            var menu = MakeButton("MenuButton", card, "Về menu chính", out _);
            Place(menu.GetComponent<RectTransform>(), TopCenter, TopCenter, TopCenter, new Vector2(0f, -184f), new Vector2(220f, 40f));
            AddPersistentListener(menu, menuActions.BackToMenu);

            var quit = MakeButton("QuitButton", card, "Thoát", out _);
            StyleButton(quit, "button_danger");
            Place(quit.GetComponent<RectTransform>(), TopCenter, TopCenter, TopCenter, new Vector2(0f, -236f), new Vector2(220f, 40f));
            AddPersistentListener(quit, menuActions.Quit);

            panel.SetActive(false);
            return panel;
        }

        // ---------------------------------------------------------------- helpers

        public static GameObject NewCanvas(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Snaps the scale to whole numbers so the pixel font never lands off the pixel grid.
            // 960x540 is the smallest canvas the 700x470 panels fit in, so a 1080p window scales x2
            // (960x540 canvas) instead of x3 (640x360, which would crop the journal and the hold).
            var pixelScaler = go.AddComponent<PixelCanvasScaler>();
            pixelScaler.referenceResolution = new Vector2Int(960, 540);

            return go;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            // InputSystemUIInputModule, not StandaloneInputModule: the new input backend is active.
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static Font UiFont()
        {
            if (_font != null) return _font;

            // VT323 (SIL OFL) is a pixel terminal face and, unusually for one, it carries the full
            // Vietnamese diacritic set the UI needs. Falling back keeps the build alive if it is missing.
            _font = AssetDatabase.LoadAssetAtPath<Font>(PixelFontPath);
            if (_font == null)
            {
                Debug.LogWarning($"[UIBuilder] {PixelFontPath} not found — falling back to the built-in font.");
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _font;
        }

        /// <summary>A plain white sprite shared by every Image. Prefers the built-in UI sprite so the
        /// reference survives being serialised into a saved scene; falls back to a generated 1x1.</summary>
        const string WhiteSpritePath = "Assets/Game/UI/white.png";

        /// <summary>
        /// A flat, fully opaque white sprite. It has to be a real asset: a sprite made with
        /// Sprite.Create at edit time serialises as a null reference once the scene is saved.
        /// Unity's built-in UI skin sprites are soft-edged and partly transparent, which washes
        /// every panel out, so this uses a plain 8x8 white PNG instead.
        /// </summary>
        public static Sprite WhiteSprite()
        {
            if (_white != null) return _white;

            _white = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            if (_white == null)
                Debug.LogError($"[UIBuilder] {WhiteSpritePath} is missing — UI panels will not render.");
            return _white;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void StyleText(Text text, string content, int fontSize, Color color, TextAnchor anchor)
        {
            text.font = UiFont();
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.resizeTextForBestFit = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        public static Text MakeText(string name, Transform parent, string content, int fontSize, Color color, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            StyleText(text, content, fontSize, color, anchor);
            return text;
        }

        public static Image MakeImage(string name, Transform parent, Color color)
        {
            var rt = NewRect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = WhiteSprite();
            image.type = Image.Type.Simple;
            image.color = color;

            // The role colours double as skin requests, so every caller (feature panels included)
            // picks up the pixel pack without knowing about it.
            if (color == PanelFill) Skin(image, "panel_wood");
            else if (color == SlotFill) Skin(image, "slot");
            else if (color == TrackFill) Skin(image, "bar_track", 1f);
            return image;
        }

        /// <summary>A full-rect image filling its parent.</summary>
        public static Image MakePanel(string name, Transform parent, Color color)
        {
            var image = MakeImage(name, parent, color);
            Stretch(image.rectTransform);
            return image;
        }

        public static Button MakeButton(string name, Transform parent, string label, out Text labelText)
        {
            var image = MakeImage(name, parent, ButtonFill);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            StyleButton(button, "button");

            bool skinned = image.sprite != WhiteSprite();
            labelText = MakeText("Label", image.transform, label, 23, skinned ? Cream : Navy, TextAnchor.MiddleCenter);
            Stretch(labelText.rectTransform);
            // Sit the label on the button face, above the 2px bottom lip.
            if (skinned) { labelText.rectTransform.offsetMin = new Vector2(0f, 3f); AddShadow(labelText); }
            return button;
        }

        /// <summary>A full-screen scrim with a centred, titled card.</summary>
        public static GameObject MakeOverlay(string name, Transform parent, Vector2 cardSize, string title, out RectTransform card)
        {
            var scrim = MakePanel(name, parent, Dim);
            scrim.raycastTarget = true;

            var cardImage = MakeImage("Card", scrim.transform, PanelFill);
            Place(cardImage.rectTransform, Center, Center, Center, Vector2.zero, cardSize);
            card = cardImage.rectTransform;

            // Title on a ribbon that hangs over the top edge of the frame.
            bool ribbon = PackSprite("ribbon") != null;
            if (ribbon)
            {
                var band = MakeFrame("TitleRibbon", card, "ribbon");
                band.raycastTarget = false;
                float width = Mathf.Clamp(title.Length * 18f + 96f, 200f, cardSize.x - 40f);
                Place(band.rectTransform, TopCenter, TopCenter, Center, new Vector2(0f, -6f), new Vector2(width, 40f));
            }

            var titleText = MakeText("Title", card, title, 35, ribbon ? Cream : Sand, TextAnchor.MiddleCenter);
            Place(titleText.rectTransform, TopCenter, TopCenter, Center, new Vector2(0f, ribbon ? -6f : -30f), new Vector2(cardSize.x - 40f, 32f));
            titleText.fontStyle = FontStyle.Bold;
            AddShadow(titleText);

            return scrim.gameObject;
        }

        public static void AddShadow(Graphic graphic)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(1f, -1f);
            shadow.useGraphicAlpha = true;
        }

        /// <summary>Persistent (serialised) click wiring — plain AddListener would not survive a scene save.</summary>
        public static void AddPersistentListener(Button button, UnityAction action)
        {
            UnityEventTools.AddPersistentListener(button.onClick, action);
        }
    }
}
