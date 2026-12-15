using System;
using System.Collections.Generic;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ProjectBootstrap
{
    /// <summary>
    /// Assembles both scenes from the art, tiles and data the other bootstrap steps produced.
    /// Live-Editor entry point: ProjectBootstrap.SceneBuilder.BuildAll()
    /// </summary>
    public static class SceneBuilder
    {
        const string GameScenePath = "Assets/Scenes/Game.unity";
        const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string DiveScenePath = "Assets/Scenes/Dive.unity";   // built by DiveSceneBuilder, loaded additively

        const string CharIdle = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Character v2/Char1/Char1_idle_16px.png";
        const string CharWalk = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Character v2/Char1/Char1_walk_16px.png";
        const string CharFish = "Assets/Art/TinyCoastPack/Characters/char1_fishingrod_animation_32x32.png";
        // One sheet per boat tier, composed from the pack by Tools/gen_boats.py.
        const string BoatSheetFormat = "Assets/Game/Art/Boat/boat_tier{0}.png";
        const string BobberSprite = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Other/Red_orb.png";

        [MenuItem("Chill Coast/Rebuild Scenes")]
        public static void BuildAll()
        {
            ConfigureRendering();
            BuildGameScene();
            BuildMenuScene();
            RegisterScenes();
            Debug.Log("[SceneBuilder] Both scenes rebuilt.");
        }

        // ------------------------------------------------------------------ rendering

        /// <summary>Sorts 2D sprites back-to-front by their Y position, which is what a top-down scene needs.</summary>
        static void ConfigureRendering()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/Renderer2D.asset");
            if (rendererData != null)
            {
                var so = new SerializedObject(rendererData);
                var mode = so.FindProperty("m_TransparencySortMode");
                var axis = so.FindProperty("m_TransparencySortAxis");
                if (mode != null) mode.enumValueIndex = (int)TransparencySortMode.CustomAxis;
                if (axis != null) axis.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rendererData);
            }
            else
            {
                Debug.LogWarning("[SceneBuilder] Renderer2D.asset not found; Y-sorting not configured.");
            }
        }

        // ------------------------------------------------------------------ game scene

        public static void BuildGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var world = WorldBuilder.Build();

            var lightGo = new GameObject("Global Light 2D");
            var globalLight = lightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 1f;

            var camera = BuildCamera();

            var player = BuildPlayer(world.PlayerSpawn, out var animator, out var rodTip);
            var bobber = BuildBobber();
            var boat = BuildBoat(world.BoatSpawn);

            // --- systems -------------------------------------------------------------
            var systems = new GameObject("Systems");
            var time = systems.AddComponent<TimeOfDay>();
            time.globalLight = globalLight;
            time.normalizedTime = 0.27f;      // start just after sunrise
            time.day = 1;

            var fishing = player.gameObject.AddComponent<FishingController>();
            fishing.player = player;
            fishing.anim = animator;
            fishing.bobber = bobber;

            var interaction = player.gameObject.AddComponent<PlayerInteraction>();
            interaction.player = player;
            interaction.fishing = fishing;
            interaction.boat = boat;

            var gm = systems.AddComponent<GameManager>();
            gm.FishDatabase = AssetDatabase.LoadAssetAtPath<FishDatabase>("Assets/Game/Data/FishDatabase.asset");
            gm.Catalog = AssetDatabase.LoadAssetAtPath<UpgradeCatalog>("Assets/Game/Data/UpgradeCatalog.asset");
            gm.Time = time;
            gm.Player = player;
            gm.Fishing = fishing;
            gm.Boat = boat;

            if (gm.FishDatabase == null || gm.Catalog == null)
                Debug.LogError("[SceneBuilder] FishDatabase or UpgradeCatalog missing — run DataSetup first.");

            // Dormant unless the player is launched with -smoketest.
            systems.AddComponent<SmokeTest>();

            var follow = camera.gameObject.AddComponent<CameraFollow>();
            follow.player = player.transform;
            follow.boat = boat;

            // --- UI ------------------------------------------------------------------
            var ui = UIBuilder.BuildGameplayUI(camera, interaction, fishing);

            // The buyer lives beside their shack; talking to them is what opens the shop.
            BuildFishBuyer(world.Root.transform, world.ShopPosition, ui);

            // Feature modules (audio, quests, settings…) attach themselves here.
            var pauseCard = ui.pausePanel != null ? ui.pausePanel.transform.Find("Card") as RectTransform : null;
            SceneHooks.RunGame(new GameSceneContext
            {
                World = world,
                Systems = systems,
                GameManager = gm,
                Time = time,
                Camera = camera,
                Player = player,
                Interaction = interaction,
                Fishing = fishing,
                Boat = boat,
                Bobber = bobber,
                UI = ui,
                Canvas = (RectTransform)ui.transform,
                UIRoot = ui.transform.parent.gameObject,
                MenuActions = ui.GetComponent<MenuActions>(),
                PausePanelCard = pauseCard,
            });

            EditorSceneManager.MarkSceneDirty(scene);
            EnsureFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, GameScenePath);
            Debug.Log($"[SceneBuilder] Saved {GameScenePath}");
        }

        const string BuyerIdle = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Character v2/Char5/Char5_idle_16px.png";

        /// <summary>Ông Bảy Râu — the fish buyer. He stands outside his shack all day.</summary>
        static void BuildFishBuyer(Transform parent, Vector2 shopPosition, UIManager ui)
        {
            var go = new GameObject("FishBuyer");
            go.transform.SetParent(parent, false);
            // A step in front of the shack's door, so he is never hidden behind the roof.
            go.transform.position = new Vector3(shopPosition.x + 0.9f, shopPosition.y - 2.1f, 0f);

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var renderer = spriteGo.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 0;

            var animator = go.AddComponent<DirectionalSpriteAnimator>();
            animator.target = renderer;
            animator.clips = new List<DirectionalSpriteAnimator.Clip>
            {
                DirectionalClip("idle", BuyerIdle, "Char5_idle_16px", 4, fps: 3.5f, loop: true, offset: Vector2.zero),
            };
            animator.Play("idle", Facing.Down, true);

            var body = go.AddComponent<CircleCollider2D>();
            body.radius = 0.34f;
            body.offset = new Vector2(0f, -0.15f);

            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = "nói chuyện với ông Bảy Râu";
            interactable.priority = 10;   // a person outranks the building behind them
            interactable.radius = 2.2f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(
                interactable.onInteract, new UnityEngine.Events.UnityAction(ui.OpenShop));
        }

        static Camera BuildCamera()
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, 0f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.35f, 0.55f);
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.allowDynamicResolution = false;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;

            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;

            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = SpriteImportSetup.PixelsPerUnit;
            pixelPerfect.refResolutionX = 480;
            pixelPerfect.refResolutionY = 270;
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            // No crop: the view keeps whole-number zoom but fills the window, so a wider screen simply
            // sees a little more coast instead of black bars. Fullscreen toggling lives in Settings.
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;

            go.AddComponent<AudioListener>();
            // An odd window size makes the pixel-perfect blit land on a half pixel, which reads as
            // stripes across the water and the grass; this keeps the size even in a built player.
            go.AddComponent<PixelResolutionGuard>();
            return camera;
        }

        // ------------------------------------------------------------------ actors

        static PlayerController BuildPlayer(Vector2 spawn, out DirectionalSpriteAnimator animator, out Transform rodTip)
        {
            var go = new GameObject("Player");
            go.transform.position = spawn;

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.3f;
            collider.offset = new Vector2(0f, -0.2f);

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var renderer = spriteGo.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 0;

            rodTip = new GameObject("RodTip").transform;
            rodTip.SetParent(go.transform, false);
            rodTip.localPosition = new Vector3(0f, 0.3f, 0f);

            animator = go.AddComponent<DirectionalSpriteAnimator>();
            animator.target = renderer;
            animator.clips = new List<DirectionalSpriteAnimator.Clip>
            {
                DirectionalClip("idle", CharIdle, "Char1_idle_16px", 4, fps: 4f,  loop: true,  offset: Vector2.zero),
                DirectionalClip("walk", CharWalk, "Char1_walk_16px", 4, fps: 9f,  loop: true,  offset: Vector2.zero),
                // The fishing sheet is drawn in 32x32 cells with the body sitting high in the cell,
                // so the renderer drops by ~3.5px to keep the character's feet on the same spot.
                DirectionalClip("fish", CharFish, "char1_fishingrod_animation_32x32", 4, fps: 8f, loop: false,
                                offset: new Vector2(0f, -3.5f / SpriteImportSetup.PixelsPerUnit)),
            };

            var player = go.AddComponent<PlayerController>();
            player.anim = animator;
            player.spriteRenderer = renderer;
            player.rodTip = rodTip;
            player.moveSpeed = 4.5f;

            animator.Play("idle", Facing.Down, true);
            return player;
        }

        /// <summary>Builds one clip from a 4-row sheet. Row order in every pack sheet is Down, Left, Up, Right.</summary>
        static DirectionalSpriteAnimator.Clip DirectionalClip(
            string name, string sheetPath, string spritePrefix, int frames, float fps, bool loop, Vector2 offset)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) Debug.LogError($"[SceneBuilder] No sprites in {sheetPath}");

            Sprite[] Row(int row)
            {
                var list = new List<Sprite>();
                for (int col = 0; col < frames; col++)
                    if (sprites.TryGetValue($"{spritePrefix}_{row}_{col}", out var s)) list.Add(s);
                if (list.Count == 0) Debug.LogWarning($"[SceneBuilder] {spritePrefix} row {row} produced no frames.");
                return list.ToArray();
            }

            return new DirectionalSpriteAnimator.Clip
            {
                name = name,
                down = Row(0),
                left = Row(1),
                up = Row(2),
                right = Row(3),
                fps = fps,
                loop = loop,
                offset = offset,
            };
        }

        static Bobber BuildBobber()
        {
            var go = new GameObject("Bobber");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BobberSprite);
            renderer.sortingOrder = 5;

            var bobber = go.AddComponent<Bobber>();
            bobber.sprite = renderer;
            return bobber;
        }

        static BoatController BuildBoat(Vector2 spawn)
        {
            var go = new GameObject("Boat");
            go.transform.position = spawn;

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = -1;   // the player sits on top of the hull

            var seat = new GameObject("Seat").transform;
            seat.SetParent(go.transform, false);
            seat.localPosition = new Vector3(0f, 0.35f, 0f);

            var boat = go.AddComponent<BoatController>();
            boat.sprite = renderer;
            boat.seat = seat;
            boat.dockPosition = spawn;
            boat.hulls = LoadHulls();

            if (boat.hulls.Length == 0)
                Debug.LogError("[SceneBuilder] Boat sprites missing — run Tools/gen_boats.py, then Chill Coast/Reimport Sprites.");

            return boat;
        }

        /// <summary>
        /// One HullArt per tier sheet: three columns (side, bow-up, bow-down) x two bob frames.
        /// Stops at the first missing tier so a half-generated folder fails loudly instead of
        /// silently giving every upgrade the same boat.
        /// </summary>
        static BoatController.HullArt[] LoadHulls()
        {
            var hulls = new List<BoatController.HullArt>();
            for (int level = 0; ; level++)
            {
                string path = string.Format(BoatSheetFormat, level);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
                if (sprites.Count == 0) break;

                string prefix = $"boat_tier{level}";
                var art = new BoatController.HullArt
                {
                    side = Frames(sprites, prefix, new[] { (0, 0), (1, 0) }),
                    bowUp = Frames(sprites, prefix, new[] { (0, 1), (1, 1) }),
                    bowDown = Frames(sprites, prefix, new[] { (0, 2), (1, 2) }),
                };
                if (!art.Complete)
                {
                    Debug.LogError($"[SceneBuilder] {path} is missing frames — re-run Tools/gen_boats.py.");
                    break;
                }
                hulls.Add(art);
            }
            Debug.Log($"[SceneBuilder] {hulls.Count} boat hulls loaded.");
            return hulls.ToArray();
        }

        static Sprite[] Frames(Dictionary<string, Sprite> sheet, string prefix, (int row, int col)[] cells)
        {
            var list = new List<Sprite>();
            foreach (var (row, col) in cells)
                if (sheet.TryGetValue($"{prefix}_{row}_{col}", out var s)) list.Add(s);
            return list.ToArray();
        }

        // ------------------------------------------------------------------ menu scene

        public static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.17f, 0.27f);
            cameraGo.AddComponent<UniversalAdditionalCameraData>();
            cameraGo.AddComponent<AudioListener>();

            var menuRoot = UIBuilder.BuildMainMenuUI();
            var menuCanvas = menuRoot.GetComponentInChildren<Canvas>();

            SceneHooks.RunMenu(new MenuSceneContext
            {
                Camera = camera,
                Canvas = (RectTransform)menuCanvas.transform,
                UIRoot = menuRoot,
                MenuActions = menuCanvas.GetComponent<MenuActions>(),
                Controller = menuCanvas.GetComponent<MainMenuController>(),
            });

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
            Debug.Log($"[SceneBuilder] Saved {MenuScenePath}");
        }

        static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
            // The dive minigame scene is optional until its builder has produced it.
            if (System.IO.File.Exists(DiveScenePath)) list.Add(new EditorBuildSettingsScene(DiveScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
