using System.Collections.Generic;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Generates Assets/Scenes/Dive.unity — the side-view spear-fishing minigame — entirely from the
    /// SpearFishing pack and the UI pack. Like the other scenes it is never hand-edited: change this
    /// builder and run Chill Coast/Rebuild Dive Scene. Live-Editor entry point: DiveSceneBuilder.Build().
    /// </summary>
    public static class DiveSceneBuilder
    {
        const string Pack = "Assets/Art/SpearFishing Assets Pack/Sprites/";
        const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // Pool geometry (tiles). Camera shows 30x16.9 tiles at 1x zoom.
        const float HalfWidth = 20f;
        const float SurfaceY = 0f;
        const float FloorY = -26f;
        const float FloorRows = 5;
        const float WallCols = 4;

        // One spear, on one line — the gun has to reel it back before it can fire again.
        const int SpearCount = 1;

        // Sorting orders: background < decor < loot < creatures < diver < harpoon < bubbles.
        const int OrderSky = -110, OrderBands = -100, OrderSurface = -95, OrderTiles = -50, OrderDecor = -40,
                  OrderGun = -1, OrderDiver = 0, OrderRope = 9, OrderHarpoon = 10, OrderBubbles = 20;

        // Emission layers sit one step in front of whatever they light.
        const int GlowOffset = 1;

        static Material _unlit;
        static System.Random _rng;

        [MenuItem("Chill Coast/Rebuild Dive Scene")]
        public static void Build()
        {
            _rng = new System.Random(20260913);   // fixed seed: the decor layout is identical on every rebuild
            _unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            if (_unlit == null) Debug.LogWarning("[DiveSceneBuilder] Sprite-Unlit-Default not found; sprites will use the lit default.");

            var previous = SceneManager_ActiveScenePath();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = BuildCamera();
            var level = BuildLevel();
            var harpoons = BuildHarpoons();
            var diverBubbles = BuildBubbles("DiverBubbles", null, Vector3.zero, loop: false);
            var catchBubbles = BuildBubbles("CatchBubbles", null, Vector3.zero, loop: false);
            var diver = BuildDiver(level, harpoons, diverBubbles);

            var follow = camera.gameObject.AddComponent<DiveCameraFollow>();
            follow.target = diver.transform;
            follow.level = level;

            var spawner = BuildSpawner(level);

            // Systems + HUD.
            var systems = new GameObject("DiveSystems");
            var manager = systems.AddComponent<DiveManager>();
            manager.diver = diver;
            manager.spawner = spawner;
            manager.level = level;
            manager.worldCamera = camera;
            manager.catchBubbles = catchBubbles;
            manager.spriteMaterial = _unlit;
            manager.standaloneLight = BuildStandaloneLight();
            manager.hud = BuildHUD(camera, manager);
            manager.eventSystem = GameObject.Find("EventSystem");

            // The dive shares world space with the overworld, which stays loaded underneath: without
            // its own layer the island's tilemaps would draw over the sea floor and its colliders
            // would stop the diver. Everything here goes on "Dive" and the camera renders only that.
            IsolateOnDiveLayer(scene, camera);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, SceneBuilder.DiveScenePath);
            RegisterScene();
            Debug.Log($"[DiveSceneBuilder] Saved {SceneBuilder.DiveScenePath}");

            // Put the editor back where it was so a rebuild never leaves the dive scene open.
            if (!string.IsNullOrEmpty(previous) && previous != SceneBuilder.DiveScenePath && System.IO.File.Exists(previous))
                EditorSceneManager.OpenScene(previous);
        }

        static string SceneManager_ActiveScenePath()
        {
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            return active.IsValid() ? active.path : null;
        }

        /// <summary>Adds the dive scene to the build list without disturbing the others (SceneBuilder does the same on a full rebuild).</summary>
        static void RegisterScene()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == SceneBuilder.DiveScenePath)) return;
            scenes.Add(new EditorBuildSettingsScene(SceneBuilder.DiveScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ sprites

        static readonly Dictionary<string, Dictionary<string, Sprite>> _sheets = new Dictionary<string, Dictionary<string, Sprite>>();

        static Dictionary<string, Sprite> Sheet(string relPath)
        {
            if (_sheets.TryGetValue(relPath, out var cached) && cached.Count > 0) return cached;
            var dict = AssetDatabase.LoadAllAssetsAtPath(Pack + relPath).OfType<Sprite>()
                .GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First());
            if (dict.Count == 0) Debug.LogError($"[DiveSceneBuilder] No sprites in {Pack + relPath}");
            _sheets[relPath] = dict;
            return dict;
        }

        static string Prefix(string relPath) => System.IO.Path.GetFileNameWithoutExtension(relPath);

        static Sprite Cell(string relPath, int row, int col)
        {
            Sheet(relPath).TryGetValue($"{Prefix(relPath)}_{row}_{col}", out var s);
            if (s == null) Debug.LogWarning($"[DiveSceneBuilder] Missing {Prefix(relPath)}_{row}_{col}");
            return s;
        }

        static Sprite[] Row(string relPath, int row, int count, int startCol = 0)
        {
            var list = new List<Sprite>();
            for (int c = startCol; c < startCol + count; c++)
            {
                if (Sheet(relPath).TryGetValue($"{Prefix(relPath)}_{row}_{c}", out var s)) list.Add(s);
            }
            if (list.Count == 0) Debug.LogWarning($"[DiveSceneBuilder] {relPath} row {row} produced no frames.");
            return list.ToArray();
        }

        /// <summary>Like <see cref="Cell"/> but silent — emission sheets are full of unlit cells.</summary>
        static Sprite CellOrNull(string relPath, int row, int col)
        {
            Sheet(relPath).TryGetValue($"{Prefix(relPath)}_{row}_{col}", out var s);
            return s;
        }

        /// <summary>A row of emission cells, keeping nulls so the frames stay aligned with the art.</summary>
        static Sprite[] GlowRow(string relPath, int row, int count, int startCol = 0)
        {
            var list = new Sprite[count];
            for (int c = 0; c < count; c++) list[c] = CellOrNull(relPath, row, startCol + c);
            return list;
        }

        static Sprite[] Cells(string relPath, params (int row, int col)[] cells) =>
            cells.Select(c => Cell(relPath, c.row, c.col)).Where(s => s != null).ToArray();

        static float Rand(float min, float max) => (float)(_rng.NextDouble() * (max - min) + min);
        static int RandInt(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);

        static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, Vector3 pos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (_unlit != null) sr.sharedMaterial = _unlit;
            return sr;
        }

        /// <summary>A flat colour rectangle from the UI pack's white sprite, sized in world units.</summary>
        static SpriteRenderer Quad(string name, Transform parent, Vector2 center, Vector2 size, Color color, int order)
        {
            var sr = MakeSprite(name, parent, UIBuilder.WhiteSprite(), center, order);
            var b = sr.sprite != null ? sr.sprite.bounds.size : Vector3.one;
            sr.transform.localScale = new Vector3(size.x / Mathf.Max(0.001f, b.x), size.y / Mathf.Max(0.001f, b.y), 1f);
            sr.color = color;
            return sr;
        }

        // ------------------------------------------------------------------ emission layers

        const string CoralGlowSheet  = "Corals - 16x16/Emission Maps/Corals - EM.png";
        const string WeedGlowSheet   = "SeaWeed - 16x32/Emission Maps/SeaWeed - EM.png";
        const string AbyssGlowSheet  = "Tiles - 16x16/Emission Maps/Abyss - EM.png";
        const string JellyGlowSheet  = "JellyFish - 32x16/Emission Maps/JellyFish - EM.png";
        const string AnglerGlowSheet = "Sea angler - 32x32/Emission Maps/SeaAngler - EM.png";

        /// <summary>
        /// Hangs the pack's emission map over a sprite as a second renderer. The map is imported with
        /// its alpha read from the luminance, so the black background disappears and only the lit
        /// pixels remain; <see cref="DiveGlow"/> then fades those in with depth. Pass frame arrays for
        /// something animated, or a single sprite for decor that never changes frame — a static glow
        /// keeps its component disabled and is refreshed by DiveLevel.ApplyZone alone.
        /// </summary>
        static DiveGlow AddGlow(SpriteRenderer source, DiveLevel level, Color color, float depthStart, float pulse,
                                Sprite still = null, Sprite[] sourceFrames = null, Sprite[] glowFrames = null)
        {
            if (source == null) return null;
            bool animated = sourceFrames != null && glowFrames != null;
            if (!animated && still == null) return null;

            var go = new GameObject("Glow");
            go.transform.SetParent(source.transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = still != null ? still : (glowFrames != null && glowFrames.Length > 0 ? glowFrames[0] : null);
            sr.flipX = source.flipX;
            sr.sortingOrder = source.sortingOrder + GlowOffset;
            if (_unlit != null) sr.sharedMaterial = _unlit;

            var glow = go.AddComponent<DiveGlow>();
            glow.target = sr;
            glow.source = animated ? source : null;
            glow.level = level;
            glow.sourceFrames = sourceFrames;
            glow.glowFrames = glowFrames;
            glow.color = color;
            glow.depthStart = depthStart;
            glow.depthFull = Mathf.Max(depthStart + 0.05f, 0.75f);
            glow.pulseAmplitude = pulse;
            glow.enabled = animated;          // statics are driven by ApplyZone, not by LateUpdate
            level.glows.Add(glow);
            return glow;
        }

        // ------------------------------------------------------------------ camera

        public const string DiveLayerName = "Dive";

        // UI cropped from the SpearFishing pack's own UI sheet, so the dive reads as part of that set.
        const string DiveUiDir = "Assets/Game/UI/DivePack";

        static Sprite DiveUi(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DiveUiDir}/{name}.png");
            if (sprite == null) Debug.LogWarning($"[DiveSceneBuilder] Dive UI sprite '{name}' missing — run the DivePack import.");
            return sprite;
        }

        /// <summary>9-sliced frame from the dive UI set, drawn at 2x so it matches the world's pixel size.</summary>
        static Image DiveFrame(string name, Transform parent, string sprite)
        {
            var image = UIBuilder.MakeImage(name, parent, Color.white);
            var s = DiveUi(sprite);
            if (s != null)
            {
                image.sprite = s;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = UIBuilder.PackScale;
            }
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Puts every object in the dive scene on the Dive layer and limits the camera to it.</summary>
        static void IsolateOnDiveLayer(UnityEngine.SceneManagement.Scene scene, Camera camera)
        {
            int layer = LayerMask.NameToLayer(DiveLayerName);
            if (layer < 0)
            {
                Debug.LogError($"[DiveSceneBuilder] Layer '{DiveLayerName}' is missing — add it in Tags & Layers, the dive will draw over the island.");
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
                SetLayerRecursively(root, layer);

            // Screen-space overlay UI draws without a camera, so the mask can be the dive layer alone.
            camera.cullingMask = 1 << layer;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }

        static Camera BuildCamera()
        {
            var go = new GameObject("Dive Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, -6f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.10f, 0.25f);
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
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;

            go.AddComponent<AudioListener>();
            return camera;
        }

        static GameObject BuildStandaloneLight()
        {
            // Only switched on when the scene runs without the overworld (DiveManager decides).
            var go = new GameObject("Global Light 2D (standalone)");
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------------------------ level

        static DiveLevel BuildLevel()
        {
            var root = new GameObject("Level");
            var level = root.AddComponent<DiveLevel>();
            level.halfWidth = HalfWidth;
            level.surfaceY = SurfaceY;
            level.floorY = FloorY;

            float wide = HalfWidth * 2f + 60f;   // generous: wide windows see past the walls

            // Sky and the water column as horizontal bands (tinted per zone at runtime).
            var bg = new GameObject("Background").transform;
            bg.SetParent(root.transform, false);
            level.sky = Quad("Sky", bg, new Vector2(0f, SurfaceY + 8f), new Vector2(wide, 16f), new Color(0.72f, 0.90f, 0.98f), OrderSky);

            const int bandCount = 9;
            float bandH = (SurfaceY - FloorY + 6f) / bandCount;
            for (int i = 0; i < bandCount; i++)
            {
                float top = SurfaceY - i * bandH;
                var band = Quad($"Band{i}", bg, new Vector2(0f, top - bandH * 0.5f), new Vector2(wide, bandH + 0.02f),
                                Color.Lerp(new Color(0.30f, 0.78f, 0.86f), new Color(0.08f, 0.36f, 0.55f), i / (float)(bandCount - 1)), OrderBands);
                level.tintBands.Add(band);
            }
            Quad("Deep", bg, new Vector2(0f, FloorY - 6f - 20f), new Vector2(wide, 40f), new Color(0.02f, 0.05f, 0.14f), OrderBands);

            // Surface: a bright bobbing line and a faint foam band under it.
            level.surfaceLine = Quad("SurfaceLine", bg, new Vector2(0f, SurfaceY), new Vector2(wide, 2f / 16f), new Color(0.9f, 1f, 1f, 0.85f), OrderSurface);
            var bob = level.surfaceLine.gameObject.AddComponent<DiveBob>();
            bob.amplitude = 0.06f; bob.period = 2.4f;
            var foam = Quad("Foam", bg, new Vector2(0f, SurfaceY - 0.3f), new Vector2(wide, 0.6f), new Color(1f, 1f, 1f, 0.16f), OrderSurface - 1);
            var foamBob = foam.gameObject.AddComponent<DiveBob>();
            foamBob.amplitude = 0.05f; foamBob.period = 3.1f; foamBob.phase = 1f;

            // Floors: sand for most islands, abyss for the deep sea. Walls are cliff either way.
            level.sandFloor = BuildFloor("Floor_Sand", root.transform, "Tiles - 16x16/Sand.png", level);
            level.abyssFloor = BuildFloor("Floor_Abyss", root.transform, "Tiles - 16x16/Abyss.png", level, AbyssGlowSheet);
            level.abyssFloor.SetActive(false);
            BuildWalls(root.transform, "Tiles - 16x16/Cliff.png");

            // Physics: static boxes the diver's body cannot leave.
            AddBox(root, "FloorCollider", new Vector2(0f, FloorY - 2f), new Vector2(HalfWidth * 2f + 20f, 4f));
            AddBox(root, "LeftWallCollider", new Vector2(-HalfWidth - 1f, -14f), new Vector2(2f, 44f));
            AddBox(root, "RightWallCollider", new Vector2(HalfWidth + 1f, -14f), new Vector2(2f, 44f));
            AddBox(root, "CeilingCollider", new Vector2(0f, SurfaceY + 2.2f), new Vector2(HalfWidth * 2f + 20f, 2f));

            BuildDecor(root.transform, level);

            // Ambient bubble vents along the floor.
            var vents = new GameObject("BubbleVents").transform;
            vents.SetParent(root.transform, false);
            foreach (var x in new[] { -13f, -2f, 9f, 16f })
                BuildBubbles("Vent", vents, new Vector3(x + Rand(-1f, 1f), FloorY + 0.3f, 0f), loop: true);

            return level;
        }

        static void AddBox(GameObject root, string name, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
        }

        /// <summary>
        /// The floor: a top-edge row with a sandy lip, filler rows below. Runs under the walls too.
        /// With an emission sheet the exposed lip also gets its glow layer — that is where the abyss
        /// tiles keep their crystals, and it is what lights the bottom of a deep-sea dive.
        /// </summary>
        static GameObject BuildFloor(string name, Transform parent, string sheet, DiveLevel level, string glowSheet = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var top = Cell(sheet, 0, 1);
            var fill = Cell(sheet, 1, 1);
            var topGlow = glowSheet != null ? CellOrNull(glowSheet, 0, 1) : null;
            int half = Mathf.RoundToInt(HalfWidth) + Mathf.RoundToInt(WallCols) + 6;
            for (int x = -half; x < half; x++)
            {
                float cx = x + 0.5f;
                bool insidePool = cx > -HalfWidth && cx < HalfWidth;
                var lip = MakeSprite(insidePool ? "Top" : "Fill", root.transform, insidePool ? top : fill, new Vector3(cx, FloorY - 0.5f, 0f), OrderTiles);
                // One lip tile is repeated the whole way across, so lighting every one of them would
                // read as a neat dotted border. Skipping some and varying the strength scatters it.
                if (insidePool && topGlow != null && _rng.NextDouble() < 0.6)
                {
                    var glow = AddGlow(lip, level, new Color(0.72f, 0.88f, 1f), 0.45f, Rand(0.08f, 0.2f), still: topGlow);
                    if (glow != null) glow.strength = Rand(0.6f, 1.05f);
                }
                for (int r = 1; r < FloorRows; r++)
                    MakeSprite("Fill", root.transform, fill, new Vector3(cx, FloorY - 0.5f - r, 0f), OrderTiles);
            }
            StaticBatch(root);
            return root;
        }

        /// <summary>Cliff walls on both sides from the surface to the floor, with the exposed face tiles inward.</summary>
        static void BuildWalls(Transform parent, string sheet)
        {
            var root = new GameObject("Walls");
            root.transform.SetParent(parent, false);
            var fill = Cell(sheet, 1, 1);
            var faceRight = Cell(sheet, 1, 2);   // exposed edge on its right (the left wall)
            var faceLeft = Cell(sheet, 1, 0);    // exposed edge on its left (the right wall)
            var topRight = Cell(sheet, 0, 2);
            var topLeft = Cell(sheet, 0, 0);
            var topFill = Cell(sheet, 0, 1);

            int rows = Mathf.RoundToInt(SurfaceY - FloorY) + 1;   // one tile above the surface too
            for (int c = 0; c < WallCols; c++)
            {
                float lx = -HalfWidth - 0.5f - c;
                float rx = HalfWidth + 0.5f + c;
                for (int r = 0; r < rows; r++)
                {
                    float y = SurfaceY + 0.5f - r;
                    bool topRow = r == 0;
                    var l = topRow ? (c == 0 ? topRight : topFill) : (c == 0 ? faceRight : fill);
                    var rr = topRow ? (c == 0 ? topLeft : topFill) : (c == 0 ? faceLeft : fill);
                    MakeSprite("L", root.transform, l, new Vector3(lx, y, 0f), OrderTiles + 1);
                    MakeSprite("R", root.transform, rr, new Vector3(rx, y, 0f), OrderTiles + 1);
                }
            }
            StaticBatch(root);
        }

        static void StaticBatch(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        static readonly string[] SeaweedSheets = { "SeaWeed - 16x32/Blue.png", "SeaWeed - 16x32/Light.png", "SeaWeed - 16x32/Medium.png", "SeaWeed - 16x32/Dark.png", "SeaWeed - 16x32/Pink.png" };

        static void BuildDecor(Transform parent, DiveLevel level)
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(parent, false);
            float floorTop = FloorY;

            // Corals: 7 colour rows x 4 shapes, one tile each. Only the last two colour rows have an
            // emission map in the pack, so half of them are drawn from those and light the floor.
            for (int i = 0; i < 16; i++)
            {
                float x = Mathf.Round(Rand(-HalfWidth + 1.5f, HalfWidth - 1.5f) * 2f) / 2f;
                bool glowing = i % 2 == 0;
                int colour = glowing ? RandInt(5, 7) : RandInt(0, 5);
                int shape = RandInt(0, 4);
                var sprite = Cell("Corals - 16x16/Corals.png", colour, shape);
                var sr = MakeSprite("Coral", root, sprite, new Vector3(x, floorTop + 0.5f, 0f), OrderDecor + (i % 2));
                sr.flipX = _rng.NextDouble() < 0.5;
                level.decor.Add(sr);
                if (glowing)
                    AddGlow(sr, level, new Color(0.62f, 1f, 0.94f), 0.35f, 0.22f, still: CellOrNull(CoralGlowSheet, colour, shape));
            }

            // Seaweed: 12-frame sway rows, 16x32 so they stand two tiles tall.
            for (int i = 0; i < 12; i++)
            {
                float x = Mathf.Round(Rand(-HalfWidth + 1f, HalfWidth - 1f) * 2f) / 2f;
                var sheet = SeaweedSheets[RandInt(0, SeaweedSheets.Length)];
                int row = RandInt(0, 8);
                var frames = Row(sheet, row, 12);
                if (frames.Length == 0) continue;
                var sr = MakeSprite("Seaweed", root, frames[0], new Vector3(x, floorTop + 1f, 0f), OrderDecor - 1 + (i % 2) * 2);
                var anim = sr.gameObject.AddComponent<SideAnimator>();
                anim.target = sr;
                anim.AddClip("sway", frames, Rand(5f, 8f), true);
                anim.autoPlay = "sway";
                anim.randomStart = true;
                level.decor.Add(sr);
                // One shared emission sheet covers every weed colour, frame for frame.
                AddGlow(sr, level, new Color(0.55f, 0.92f, 1f), 0.4f, 0.2f,
                        sourceFrames: frames, glowFrames: GlowRow(WeedGlowSheet, row, frames.Length));
            }

            // Rocks: the small cliff lumps from row 4.
            for (int i = 0; i < 7; i++)
            {
                float x = Mathf.Round(Rand(-HalfWidth + 1f, HalfWidth - 1f) * 2f) / 2f;
                var sr = MakeSprite("Rock", root, Cell("Tiles - 16x16/Cliff.png", 4, RandInt(0, 4)), new Vector3(x, floorTop + 0.5f, 0f), OrderDecor - 2);
                level.decor.Add(sr);
            }

            // A few empty shells and starfish just for colour (loot shells are spawned at runtime).
            for (int i = 0; i < 5; i++)
            {
                float x = Mathf.Round(Rand(-HalfWidth + 1f, HalfWidth - 1f) * 2f) / 2f;
                var sr = MakeSprite("ShellDecor", root, Cell("Shells - 16x16.png", 4, RandInt(0, 6)), new Vector3(x, floorTop + 0.5f, 0f), OrderDecor - 3);
                sr.color = new Color(1f, 1f, 1f, 0.9f);
                level.decor.Add(sr);
            }

            // Wall-hugging seaweed higher up the cliffs, for the vertical journey.
            for (int i = 0; i < 6; i++)
            {
                float y = Mathf.Round(Rand(FloorY + 4f, SurfaceY - 5f));
                bool left = i % 2 == 0;
                int row = RandInt(0, 4);
                var frames = Row(SeaweedSheets[RandInt(0, SeaweedSheets.Length)], row, 12);
                if (frames.Length == 0) continue;
                var sr = MakeSprite("WallWeed", root, frames[0], new Vector3(left ? -HalfWidth + 0.5f : HalfWidth - 0.5f, y, 0f), OrderDecor);
                var anim = sr.gameObject.AddComponent<SideAnimator>();
                anim.target = sr;
                anim.AddClip("sway", frames, Rand(4f, 6f), true);
                anim.autoPlay = "sway";
                anim.randomStart = true;
                level.decor.Add(sr);
                AddGlow(sr, level, new Color(0.55f, 0.92f, 1f), 0.45f, 0.2f,
                        sourceFrames: frames, glowFrames: GlowRow(WeedGlowSheet, row, frames.Length));
            }
        }

        // ------------------------------------------------------------------ particles

        static Material ParticleMaterial() => AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

        /// <summary>Bubbles that grow, wobble upward and pop. Looping vents emit on their own; the others via Emit().</summary>
        static ParticleSystem BuildBubbles(string name, Transform parent, Vector3 pos, bool loop)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 2f;
            main.loop = loop;
            main.playOnAwake = loop;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = loop;
            emission.rateOverTime = 0.7f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // up

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.4f;

            // Grow, then pop over the last frames of life.
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Sprites;
            tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            foreach (var cell in new[] { 2, 3, 3, 4, 4, 4, 5, 6 })
            {
                var s = Cell("Bubble - 8x8.png", 0, cell);
                if (s != null) tsa.AddSprite(s);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.9f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = ParticleMaterial();
            r.sortingOrder = OrderBubbles;
            return ps;
        }

        // ------------------------------------------------------------------ diver + harpoons

        static DiverController BuildDiver(DiveLevel level, Harpoon[] harpoons, ParticleSystem bubbles)
        {
            const string sheet = "Diver-32x32/Diver 1.png";
            var go = new GameObject("Diver");
            go.transform.position = new Vector3(0f, -1.6f, 0f);

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0.15f;
            body.freezeRotation = true;
            body.linearDamping = 2.5f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.45f;

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var renderer = spriteGo.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = OrderDiver;
            if (_unlit != null) renderer.sharedMaterial = _unlit;

            var mouth = new GameObject("Mouth").transform;
            mouth.SetParent(go.transform, false);
            mouth.localPosition = new Vector3(0.2f, 0.3f, 0f);

            // Sheet: 7 columns x 4 rows. Rows: 0 arms down, 1 gun at the hip, 2 arm extended (shot),
            // 3 arm raised. Columns 0-5 are the float bob; column 6 is the knocked-back pose.
            var anim = go.AddComponent<SideAnimator>();
            anim.target = renderer;
            anim.AddClip("idle", Row(sheet, 0, 6), 5f, true);
            anim.AddClip("swim", Row(sheet, 1, 6), 8f, true);
            anim.AddClip("shoot", Row(sheet, 2, 6), 16f, false);
            anim.AddClip("hurt", Cells(sheet, (1, 6), (0, 6)), 6f, true);
            renderer.sprite = Cell(sheet, 1, 0);

            var gun = BuildGun(go.transform);

            var diver = go.AddComponent<DiverController>();
            diver.anim = anim;
            diver.sprite = renderer;
            diver.level = level;
            diver.gun = gun;
            diver.harpoons = harpoons;
            diver.bubbles = bubbles;
            diver.mouth = mouth;

            gun.diver = diver;
            gun.diverAnim = anim;
            return diver;
        }

        /// <summary>
        /// The speargun in the diver's hand: its own sprite drawn just behind him so the hand reads as
        /// gripping it, parked on whichever hand the current pose offers. Harpoon.png holds three
        /// pieces — the loose spear, the emptied gun and the loaded gun — and the two gun frames swap
        /// as the line goes out and comes home.
        /// </summary>
        static HarpoonGun BuildGun(Transform diver)
        {
            var go = new GameObject("Speargun");
            go.transform.SetParent(diver, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = OrderGun;
            if (_unlit != null) sr.sharedMaterial = _unlit;

            var gun = go.AddComponent<HarpoonGun>();
            gun.target = sr;
            gun.loaded = GunSprite(loaded: true);
            gun.empty = GunSprite(loaded: false);
            sr.sprite = gun.loaded;

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(go.transform, false);
            gun.muzzle = muzzle;
            return gun;
        }

        /// <summary>
        /// One of Harpoon.png's three hand-cut pieces. The sheet is not a grid — SpriteImportSetup
        /// cuts it by name — so a missing piece means the art has not been reimported yet.
        /// </summary>
        static Sprite GunPiece(string name)
        {
            if (Sheet("Harpoon.png").TryGetValue(name, out var sprite)) return sprite;
            Debug.LogError($"[DiveSceneBuilder] Harpoon.png has no '{name}' — run SpriteImportSetup over Assets/Art first.");
            return null;
        }

        static Sprite GunSprite(bool loaded) => GunPiece(loaded ? "Harpoon_gun_loaded" : "Harpoon_gun_empty");
        static Sprite SpearSprite() => GunPiece("Harpoon_spear");

        /// <summary>
        /// The spear on the end of the line. There is exactly one: it is tied to the gun, so it has to
        /// come home before the next shot, and the empty gun frame is what tells the player so.
        /// </summary>
        static Harpoon[] BuildHarpoons()
        {
            var root = new GameObject("Harpoons");
            var spear = SpearSprite();
            var list = new List<Harpoon>();
            for (int i = 0; i < SpearCount; i++)
            {
                var go = new GameObject($"Harpoon{i}");
                go.transform.SetParent(root.transform, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spear;
                sr.sortingOrder = OrderHarpoon;
                if (_unlit != null) sr.sharedMaterial = _unlit;

                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.gravityScale = 0f;

                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(1.4f, 0.35f);

                var rope = go.AddComponent<LineRenderer>();
                rope.useWorldSpace = true;
                rope.positionCount = 2;
                rope.widthMultiplier = 1f / SpriteImportSetup.PixelsPerUnit;
                rope.sharedMaterial = ParticleMaterial();
                rope.startColor = rope.endColor = new Color(0.85f, 0.75f, 0.55f, 0.9f);
                rope.sortingOrder = OrderRope;
                rope.numCapVertices = 0;
                rope.textureMode = LineTextureMode.Stretch;

                var h = go.AddComponent<Harpoon>();
                h.sprite = sr;
                h.rope = rope;
                go.SetActive(false);
                list.Add(h);
            }
            return list.ToArray();
        }

        // ------------------------------------------------------------------ spawner

        static DiveSpawner BuildSpawner(DiveLevel level)
        {
            var go = new GameObject("Spawner");
            var spawner = go.AddComponent<DiveSpawner>();
            spawner.level = level;
            spawner.spriteMaterial = _unlit;

            // Placeholders until the data agent's dive species exist: 8-frame swim rows, facing right.
            spawner.placeholderFish = new List<DiveSpawner.SpriteSet>
            {
                new DiveSpawner.SpriteSet { name = "Cá cam", frames = Row("Fish1 - 16x16/Orange.png", 0, 8), fps = 8f },
                new DiveSpawner.SpriteSet { name = "Cá hồng", frames = Row("Fish1 - 16x16/Pink.png", 0, 8), fps = 8f },
                new DiveSpawner.SpriteSet { name = "Cá xanh", frames = Row("Fish2 - 32x16/Blue.png", 0, 8), fps = 7f },
                new DiveSpawner.SpriteSet { name = "Cá xám", frames = Row("Fish3 - 32x16/Grey.png", 0, 8), fps = 7f },
            };

            spawner.sharkSwim = Row("Shark - 32x32/Shark.png", 0, 8);
            spawner.sharkBite = Row("Shark - 32x32/Shark.png", 1, 8);
            spawner.jellyPink = Row("JellyFish - 32x16/JellyFish.png", 0, 4);
            spawner.jellyTeal = Row("JellyFish - 32x16/JellyFish.png", 1, 4);
            spawner.anglerSwim = Row("Sea angler - 32x32/SeaAngler.png", 0, 8);

            // Emission maps, cell for cell with the art above: the jellies' bells and the angler's lure.
            spawner.jellyPinkGlow = GlowRow(JellyGlowSheet, 0, 4);
            spawner.jellyTealGlow = GlowRow(JellyGlowSheet, 1, 4);
            spawner.anglerGlow = GlowRow(AnglerGlowSheet, 0, 8);

            spawner.clamFrames = Cells("Clam - 16x16.png", (0, 0), (0, 0), (1, 0));          // closed -> open with pearl
            spawner.chestFrames = Cells("Chests-16x32.png", (1, 0), (1, 0), (1, 1));         // closed -> open, gold trim
            spawner.shellSprites = Enumerable.Range(0, 4).SelectMany(r => Enumerable.Range(0, 6).Select(c => Cell("Shells - 16x16.png", r, c)))
                                             .Where(s => s != null).ToArray();
            spawner.coinFrames = Row("Coin Small - 16x16.png", 0, 6);
            return spawner;
        }

        // ------------------------------------------------------------------ HUD

        static DiveHUD BuildHUD(Camera camera, DiveManager manager)
        {
            UIBuilder.EnsureEventSystem();
            var root = new GameObject("DiveUI");
            var canvasGo = UIBuilder.NewCanvas("DiveCanvas", root.transform);
            var canvas = (RectTransform)canvasGo.transform;
            var hud = canvasGo.AddComponent<DiveHUD>();
            hud.worldCamera = camera;

            var panel = UIBuilder.NewRect("HUD", canvas);
            UIBuilder.Stretch(panel);

            // Oxygen gauge, top-left: the pack's air tank, then a bar built from its own rounded
            // pill — the sheet's bar is drawn as separate pieces, so a 9-sliced pill stretches
            // cleanly where the assembled strip would tear apart.
            var tank = DiveFrame("AirTank", panel, "dive_air_tank");
            tank.type = Image.Type.Simple;
            UIBuilder.Place(tank.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(12f, -12f), new Vector2(48f, 32f));

            const float BarWidth = 208f;
            var track = DiveFrame("OxygenTrack", panel, "dive_air_fill");
            track.color = new Color(0.10f, 0.16f, 0.32f, 0.92f);
            UIBuilder.Place(track.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(62f, -16f), new Vector2(BarWidth, 24f));
            hud.oxygenTrack = track.rectTransform;

            var fill = DiveFrame("OxygenFill", track.transform, "dive_air_fill");
            UIBuilder.Place(fill.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                            new Vector2(2f, 0f), new Vector2(BarWidth - 4f, 24f));
            hud.oxygenFill = fill.rectTransform;
            hud.oxygenFillImage = fill;

            var airLabel = UIBuilder.MakeText("OxygenLabel", panel, "Oxy 100%", 23, UIBuilder.Foam, TextAnchor.UpperLeft);
            UIBuilder.Place(airLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(280f, -14f), new Vector2(160f, 24f));
            UIBuilder.AddShadow(airLabel);
            hud.oxygenLabel = airLabel;

            // Catch + coins on one of the pack's framed plates.
            var counters = DiveFrame("Counters", panel, "dive_panel");
            UIBuilder.Place(counters.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(14f, -50f), new Vector2(196f, 72f));

            var fishIcon = UIBuilder.MakeIcon("FishIcon", counters.transform, "icon_fish", 24f);
            UIBuilder.Place(fishIcon.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(14f, -10f), new Vector2(24f, 24f));
            var catchLabel = UIBuilder.MakeText("CatchLabel", counters.transform, "Cá: 0", 23, UIBuilder.Cream, TextAnchor.UpperLeft);
            UIBuilder.Place(catchLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(44f, -10f), new Vector2(140f, 24f));
            UIBuilder.AddShadow(catchLabel);
            hud.catchLabel = catchLabel;

            var coinIcon = UIBuilder.MakeIcon("CoinIcon", counters.transform, "icon_coin", 24f);
            UIBuilder.Place(coinIcon.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(14f, -38f), new Vector2(24f, 24f));
            hud.coinIcon = coinIcon.rectTransform;
            var coinLabel = UIBuilder.MakeText("CoinLabel", counters.transform, "+0 xu", 23, UIBuilder.Sand, TextAnchor.UpperLeft);
            UIBuilder.Place(coinLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(44f, -38f), new Vector2(140f, 24f));
            UIBuilder.AddShadow(coinLabel);
            hud.coinLabel = coinLabel;

            // Depth, top-right, on its own plate.
            var depthPlate = DiveFrame("DepthPlate", panel, "dive_panel_pale");
            UIBuilder.Place(depthPlate.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-14f, -12f), new Vector2(196f, 44f));
            var depth = UIBuilder.MakeText("DepthLabel", depthPlate.transform, "Độ sâu 0 m", 26, UIBuilder.Foam, TextAnchor.MiddleCenter);
            UIBuilder.Stretch(depth.rectTransform);
            UIBuilder.AddShadow(depth);
            hud.depthLabel = depth;

            // Controls prompt, bottom, on a wide plate.
            var promptPlate = DiveFrame("PromptPlate", panel, "dive_panel_pale");
            UIBuilder.Place(promptPlate.rectTransform, UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter, new Vector2(0f, 14f), new Vector2(720f, 44f));
            var prompt = UIBuilder.MakeText("PromptLabel", promptPlate.transform, "WASD bơi · Space phóng lao · E ở mặt nước: nổi lên", 23, UIBuilder.Cream, TextAnchor.MiddleCenter);
            UIBuilder.Stretch(prompt.rectTransform);
            UIBuilder.AddShadow(prompt);
            hud.promptLabel = prompt;

            // Floating "+ Tên cá" labels (pooled).
            for (int i = 0; i < 4; i++)
            {
                var label = UIBuilder.MakeText($"Floating{i}", canvas, "", 23, UIBuilder.Foam, TextAnchor.MiddleCenter);
                UIBuilder.Place(label.rectTransform, UIBuilder.Center, UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(320f, 28f));
                UIBuilder.AddShadow(label);
                label.gameObject.SetActive(false);
                hud.floatingLabels.Add(label);
            }

            // Pause overlay.
            var pause = UIBuilder.MakeOverlay("PausePanel", canvas, new Vector2(360f, 210f), "Tạm nghỉ", out var card);
            var resume = UIBuilder.MakeButton("ResumeButton", card, "Tiếp tục", out _);
            UIBuilder.Place(resume.GetComponent<RectTransform>(), UIBuilder.Center, UIBuilder.Center, UIBuilder.Center, new Vector2(0f, 6f), new Vector2(240f, 44f));
            UIBuilder.AddPersistentListener(resume, new UnityEngine.Events.UnityAction(manager.Resume));
            var surface = UIBuilder.MakeButton("SurfaceButton", card, "Nổi lên ngay", out _);
            UIBuilder.StyleButton(surface, "button_accent");
            UIBuilder.Place(surface.GetComponent<RectTransform>(), UIBuilder.Center, UIBuilder.Center, UIBuilder.Center, new Vector2(0f, -48f), new Vector2(240f, 44f));
            UIBuilder.AddPersistentListener(surface, new UnityEngine.Events.UnityAction(manager.SurfaceNow));
            pause.SetActive(false);
            hud.pausePanel = pause;

            // Fade: last sibling so it covers everything; starts opaque and DiveManager fades it out.
            var fade = UIBuilder.MakePanel("Fade", canvas, Color.black);
            fade.raycastTarget = false;
            hud.fade = fade;

            return hud;
        }
    }
}
