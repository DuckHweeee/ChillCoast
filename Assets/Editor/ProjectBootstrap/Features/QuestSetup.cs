using System.Collections.Generic;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Installs the daily-quest feature into the gameplay scene: the QuestManager, cô Tư and her
    /// sign on the home island, the "Bảng nhiệm vụ" overlay and the HUD hint.
    /// </summary>
    [InitializeOnLoad]
    static class QuestSetup
    {
        const string NpcIdle = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Character v2/Char3/Char3_idle_16px.png";
        const string SignSprite = "Assets/Art/TinyCoastPack/Tiny Adventure Pack/Other/Misc/Sign.png";

        static QuestSetup() { SceneHooks.Register("quests", game: Install, order: 200); }

        static void Install(GameSceneContext ctx)
        {
            ctx.Systems.AddComponent<QuestManager>();

            var panel = BuildPanel(ctx);
            BuildNpc(ctx, panel);
        }

        // ----------------------------------------------------------------- UI

        static QuestPanel BuildPanel(GameSceneContext ctx)
        {
            var canvas = ctx.Canvas;
            var hud = canvas.Find("HUD") as RectTransform ?? canvas;

            // Always-active holder: the Q hotkey and the HUD hint keep working while the overlay is hidden.
            var holder = UIBuilder.NewRect("QuestUI", canvas);
            UIBuilder.Place(holder, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, Vector2.zero, Vector2.zero);
            var panel = holder.gameObject.AddComponent<QuestPanel>();

            var hint = UIBuilder.MakeText("QuestHint", hud, "Nhiệm vụ: 0/3", 20, UIBuilder.Cream, TextAnchor.UpperRight);
            UIBuilder.Place(hint.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16f, -68f), new Vector2(260f, 22f));
            UIBuilder.AddShadow(hint);
            panel.hudHint = hint;

            var scrim = UIBuilder.MakeOverlay("QuestPanel", canvas, new Vector2(560f, 500f), "Bảng nhiệm vụ — Ngày 1", out var card);
            panel.root = scrim;
            panel.title = card.Find("Title").GetComponent<Text>();

            var rows = new List<QuestPanel.Row>();
            float[] ys = { -56f, -150f, -244f };
            for (int i = 0; i < ys.Length; i++)
            {
                float y = ys[i];
                var row = new QuestPanel.Row();

                var back = UIBuilder.MakeImage($"Row{i}", card, UIBuilder.SlotFill);
                UIBuilder.Place(back.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, y + 4f), new Vector2(524f, 86f));
                back.raycastTarget = false;

                row.title = UIBuilder.MakeText("Title", card, "", 23, Color.white, TextAnchor.UpperLeft);
                UIBuilder.Place(row.title.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(28f, y), new Vector2(380f, 26f));

                row.reward = UIBuilder.MakeText("Reward", card, "", 23, UIBuilder.Sand, TextAnchor.UpperRight);
                UIBuilder.Place(row.reward.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-28f, y), new Vector2(130f, 26f));

                row.description = UIBuilder.MakeText("Description", card, "", 18, UIBuilder.Foam, TextAnchor.UpperLeft);
                UIBuilder.Place(row.description.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(28f, y - 26f), new Vector2(504f, 22f));
                row.description.horizontalOverflow = HorizontalWrapMode.Wrap;

                var track = UIBuilder.MakeImage("Track", card, UIBuilder.TrackFill);
                UIBuilder.Place(track.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(28f, y - 54f), new Vector2(300f, 10f));
                track.raycastTarget = false;

                row.fill = UIBuilder.MakeImage("Fill", track.transform, new Color(0.95f, 0.87f, 0.55f));
                UIBuilder.Stretch(row.fill.rectTransform);
                row.fill.type = Image.Type.Filled;
                row.fill.fillMethod = Image.FillMethod.Horizontal;
                row.fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                row.fill.fillAmount = 0f;
                row.fill.raycastTarget = false;

                row.progressText = UIBuilder.MakeText("Progress", card, "0/0", 18, UIBuilder.Cream, TextAnchor.MiddleLeft);
                UIBuilder.Place(row.progressText.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(336f, y - 48f), new Vector2(90f, 22f));

                row.state = UIBuilder.MakeText("State", card, "", 20, new Color(0.55f, 0.85f, 0.45f), TextAnchor.MiddleRight);
                UIBuilder.Place(row.state.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-28f, y - 48f), new Vector2(100f, 22f));

                rows.Add(row);
            }
            panel.rows = rows.ToArray();

            // The villagers' own errands sit under the daily board — same panel, different rhythm.
            var divider = UIBuilder.MakeImage("Divider", card, UIBuilder.TrackFill);
            UIBuilder.Place(divider.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, -338f), new Vector2(504f, 2f));
            divider.raycastTarget = false;

            var heading = UIBuilder.MakeText("VillagerHeading", card, "Nhiệm vụ dân làng", 22, UIBuilder.Sand, TextAnchor.UpperLeft);
            UIBuilder.Place(heading.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(28f, -348f), new Vector2(504f, 24f));
            panel.villagerHeading = heading;

            var errands = new List<Text>();
            for (int i = 0; i < 4; i++)
            {
                var line = UIBuilder.MakeText($"Errand{i}", card, "", 19, UIBuilder.Cream, TextAnchor.UpperLeft);
                UIBuilder.Place(line.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft,
                                new Vector2(28f, -376f - i * 24f), new Vector2(504f, 22f));
                errands.Add(line);
            }
            panel.villagerRows = errands.ToArray();

            var close = UIBuilder.MakeButton("CloseButton", card, "Đóng", out _);
            UIBuilder.Place(close.GetComponent<RectTransform>(), UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter, new Vector2(0f, 12f), new Vector2(140f, 34f));
            UIBuilder.AddPersistentListener(close, ctx.UI.CloseAllAndResume);

            scrim.SetActive(false);
            return panel;
        }

        // ----------------------------------------------------------------- NPC

        /// <summary>Cô Tư stands by her board a few steps from the shop, always on land.</summary>
        static void BuildNpc(GameSceneContext ctx, QuestPanel panel)
        {
            var world = ctx.World;
            var wanted = world.ShopPosition + new Vector2(-3.5f, -2.0f);
            var pos = FindLand(world.Grid, wanted);

            var go = new GameObject("QuestGiver");
            go.transform.SetParent(world.Root != null ? world.Root.transform : null, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var renderer = spriteGo.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 0;

            var animator = go.AddComponent<DirectionalSpriteAnimator>();
            animator.target = renderer;
            animator.clips = new List<DirectionalSpriteAnimator.Clip>
            {
                DirectionalClip("idle", NpcIdle, "Char3_idle_16px", 4, fps: 3.5f, loop: true),
            };
            animator.Play("idle", Facing.Down, true);

            var body = go.AddComponent<CircleCollider2D>();
            body.radius = 0.34f;
            body.offset = new Vector2(0f, -0.15f);

            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = "xem bảng nhiệm vụ của cô Tư";
            interactable.priority = 10;
            interactable.radius = 2.2f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(interactable.onInteract, new UnityAction(panel.Open));

            // Her board, one tile to the right.
            var sign = AssetDatabase.LoadAssetAtPath<Sprite>(SignSprite);
            if (sign != null)
            {
                var signGo = new GameObject("QuestBoard");
                signGo.transform.SetParent(go.transform.parent, false);
                signGo.transform.position = new Vector3(pos.x + 1.0f, pos.y + 0.05f, 0f);
                var sr = signGo.AddComponent<SpriteRenderer>();
                sr.sprite = sign;
                sr.sortingOrder = 0;
            }
            else Debug.LogWarning($"[QuestSetup] {SignSprite} not found — no sign placed.");
        }

        /// <summary>The wanted spot if it is land, else the nearest land cell within a few tiles.</summary>
        static Vector2 FindLand(WorldGrid grid, Vector2 wanted)
        {
            if (grid == null || grid.grid == null) return wanted;
            if (grid.IsLand(wanted)) return wanted;

            var origin = grid.CellOf(wanted);
            for (int r = 1; r <= 6; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        var c = origin + new Vector3Int(dx, dy, 0);
                        if (grid.IsLand(c)) { var w = grid.CellCenter(c); return new Vector2(w.x, w.y); }
                    }

            Debug.LogWarning("[QuestSetup] No land near the wanted NPC spot; using it anyway.");
            return wanted;
        }

        /// <summary>One clip from a 4-row sheet (rows: Down, Left, Up, Right). Mirrors SceneBuilder's helper.</summary>
        internal static DirectionalSpriteAnimator.Clip DirectionalClip(string name, string sheetPath, string prefix, int frames, float fps, bool loop)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) Debug.LogError($"[QuestSetup] No sprites in {sheetPath}");

            Sprite[] Row(int row)
            {
                var list = new List<Sprite>();
                for (int col = 0; col < frames; col++)
                    if (sprites.TryGetValue($"{prefix}_{row}_{col}", out var s)) list.Add(s);
                if (list.Count == 0) Debug.LogWarning($"[QuestSetup] {prefix} row {row} produced no frames.");
                return list.ToArray();
            }

            return new DirectionalSpriteAnimator.Clip
            {
                name = name, down = Row(0), left = Row(1), up = Row(2), right = Row(3),
                fps = fps, loop = loop, offset = Vector2.zero,
            };
        }
    }
}
