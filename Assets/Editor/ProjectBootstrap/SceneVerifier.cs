using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChillCoast;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Walks the open scene and reports anything that would null-reference at runtime:
    /// unassigned public object fields, missing scripts, and the singletons the game expects.
    ///   ProjectBootstrap.SceneVerifier.Verify()
    /// </summary>
    public static class SceneVerifier
    {
        // Fields that are legitimately left empty for the game to fill in at runtime.
        static readonly HashSet<string> Optional = new HashSet<string>
        {
            "BoatController.seat",              // assigned, but guard anyway
            "Interactable.onInteract",
        };

        const string GameScenePath = "Assets/Scenes/Game.unity";

        public static void Verify()
        {
            int problems = 0;
            var report = new List<string>();

            // BuildAll leaves MainMenu open; the checks below are about the gameplay scene.
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!Application.isPlaying && active.path != GameScenePath)
            {
                if (System.IO.File.Exists(GameScenePath))
                {
                    EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                    report.Add($"INFO opened {GameScenePath} (was '{active.name}')");
                }
                else
                {
                    report.Add($"MISSING {GameScenePath} — run SceneBuilder.BuildAll first");
                    problems++;
                }
            }

            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                    {
                        report.Add($"MISSING SCRIPT on {Path(root.transform)}");
                        problems++;
                        continue;
                    }

                    var type = component.GetType();
                    if (type.Namespace != "ChillCoast") continue;

                    foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (!typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType)) continue;
                        if (Optional.Contains($"{type.Name}.{field.Name}")) continue;

                        var value = field.GetValue(component) as UnityEngine.Object;
                        if (value == null)
                        {
                            report.Add($"UNASSIGNED  {Path(component.transform)} :: {type.Name}.{field.Name}");
                            problems++;
                        }
                    }

                    // Sprite arrays are the other common way this scene breaks.
                    foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (field.FieldType != typeof(Sprite[])) continue;
                        var array = field.GetValue(component) as Sprite[];
                        if (array == null || array.Length == 0 || array.Any(s => s == null))
                        {
                            report.Add($"EMPTY ARRAY {Path(component.transform)} :: {type.Name}.{field.Name}");
                            problems++;
                        }
                    }
                }
            }

            problems += RequireOne<GameManager>(report);
            problems += RequireOne<PlayerController>(report);
            problems += RequireOne<WorldGrid>(report);
            problems += RequireOne<ZoneManager>(report);
            problems += RequireOne<UIManager>(report);
            problems += RequireOne<BoatController>(report);
            problems += RequireOne<FishingController>(report);
            problems += RequireOne<TimeOfDay>(report);
            problems += RequireOne<UnityEngine.EventSystems.EventSystem>(report);

            // One complete HullArt per level of the catalog. A short array means a boat upgrade the
            // player pays for that leaves the hull looking exactly the same.
            var boat = UnityEngine.Object.FindFirstObjectByType<BoatController>(FindObjectsInactive.Include);
            var catalog = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include)?.Catalog;
            if (boat != null && catalog != null)
            {
                if (boat.hulls.Length != catalog.boats.Length)
                {
                    report.Add($"BOAT {boat.hulls.Length} hull sheets for {catalog.boats.Length} boat tiers " +
                               "— run Tools/gen_boats.py, then Chill Coast/Reimport Sprites");
                    problems++;
                }
                for (int i = 0; i < boat.hulls.Length; i++)
                    if (boat.hulls[i] == null || !boat.hulls[i].Complete)
                    {
                        report.Add($"BOAT hull tier {i} is missing a side, bow-up or bow-down frame");
                        problems++;
                    }
            }

            // The animator clips are built by name; a typo there is silent until you press play.
            // Check the player's animator specifically — the fish buyer's only has "idle".
            var playerController = UnityEngine.Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            var animator = playerController != null ? playerController.anim : null;
            if (animator == null) { report.Add("ANIM the player has no DirectionalSpriteAnimator"); problems++; }
            else
            {
                // FishingController.Pose("fish", …, 0..3) needs four frames per row.
                var required = new Dictionary<string, int> { { "idle", 1 }, { "walk", 2 }, { "fish", 4 } };
                foreach (var pair in required)
                {
                    var clip = animator.clips.FirstOrDefault(c => c.name == pair.Key);
                    if (clip == null) { report.Add($"ANIM missing clip '{pair.Key}'"); problems++; continue; }
                    foreach (var facing in new[] { Facing.Down, Facing.Left, Facing.Up, Facing.Right })
                    {
                        var frames = clip.For(facing);
                        if (frames == null || frames.Length == 0 || frames.Any(f => f == null))
                        {
                            report.Add($"ANIM clip '{pair.Key}' has no frames for {facing}");
                            problems++;
                        }
                        else if (frames.Length < pair.Value)
                        {
                            report.Add($"ANIM clip '{pair.Key}' has {frames.Length} frames for {facing}, needs {pair.Value}");
                            problems++;
                        }
                    }
                }
            }

            problems += CheckGridFits(report, "InventoryPanel", InventoryPanel.MaxSlots, "hold slots");
            var db = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include)?.FishDatabase;
            if (db != null)
                problems += CheckGridFits(report, "JournalPanel", db.species.Count(s => s != null && !s.isJunk), "journal entries");

            var grid = UnityEngine.Object.FindFirstObjectByType<WorldGrid>();
            if (grid != null && grid.landTilemap != null)
            {
                int land = 0;
                foreach (var cell in grid.landTilemap.cellBounds.allPositionsWithin)
                    if (grid.landTilemap.HasTile(cell)) land++;
                report.Add($"INFO land tiles painted: {land}");
                if (land < 200) { report.Add("ISLAND looks too small or empty"); problems++; }
            }

            foreach (var line in report) Debug.Log($"[Verify] {line}");
            Debug.Log(problems == 0
                ? "[Verify] PASS — no unassigned references found."
                : $"[Verify] FAIL — {problems} problem(s).");
        }

        /// <summary>
        /// A panel's GridLayoutGroup must fit every cell it can ever show inside its container,
        /// otherwise the last rows spill over the hint and the close button.
        /// </summary>
        static int CheckGridFits(List<string> report, string panelName, int cells, string what)
        {
            var panels = UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var panel = panels.FirstOrDefault(r => r.name == panelName);
            var layout = panel != null ? panel.GetComponentInChildren<GridLayoutGroup>(true) : null;
            if (layout == null) { report.Add($"GRID {panelName} has no GridLayoutGroup"); return 1; }

            var container = layout.transform.parent as RectTransform;
            if (container == null) { report.Add($"GRID {panelName} grid has no container"); return 1; }

            int columns = layout.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                ? Mathf.Max(1, layout.constraintCount)
                : Mathf.Max(1, Mathf.FloorToInt((container.rect.width + layout.spacing.x) / (layout.cellSize.x + layout.spacing.x)));
            int rows = Mathf.CeilToInt(cells / (float)columns);
            float width = columns * layout.cellSize.x + (columns - 1) * layout.spacing.x;
            float height = rows * layout.cellSize.y + (rows - 1) * layout.spacing.y;

            report.Add($"INFO {panelName}: {cells} {what} -> {columns}x{rows} cells = {width:0}x{height:0} in {container.rect.width:0}x{container.rect.height:0}");
            if (width > container.rect.width + 0.5f || height > container.rect.height + 0.5f)
            {
                report.Add($"GRID {panelName} overflows its container for {cells} {what}");
                return 1;
            }
            return 0;
        }

        static int RequireOne<T>(List<string> report) where T : Component
        {
            var found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length == 1) return 0;
            report.Add($"EXPECTED exactly one {typeof(T).Name}, found {found.Length}");
            return 1;
        }

        static string Path(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
