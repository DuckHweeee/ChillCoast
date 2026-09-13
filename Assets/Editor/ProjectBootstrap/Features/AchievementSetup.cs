using System.Collections.Generic;
using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Installs achievements: the manager, the "Thành tựu" overlay (plus its pause-menu button)
    /// and the slide-in toast.
    /// </summary>
    [InitializeOnLoad]
    static class AchievementSetup
    {
        static AchievementSetup() { SceneHooks.Register("achievements", game: Install, order: 210); }

        static void Install(GameSceneContext ctx)
        {
            ctx.Systems.AddComponent<AchievementManager>();

            var canvas = ctx.Canvas;
            var holder = UIBuilder.NewRect("AchievementUI", canvas);
            UIBuilder.Place(holder, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, Vector2.zero, Vector2.zero);

            var panel = BuildPanel(ctx, holder);
            BuildPauseButton(ctx, panel);
            BuildToast(canvas, holder);
        }

        static AchievementPanel BuildPanel(GameSceneContext ctx, RectTransform holder)
        {
            var panel = holder.gameObject.AddComponent<AchievementPanel>();

            var scrim = UIBuilder.MakeOverlay("AchievementPanel", ctx.Canvas, new Vector2(900f, 470f), "Thành tựu", out var card);
            panel.root = scrim;

            panel.counter = UIBuilder.MakeText("Counter", card, "Đã mở 0/0", 23, UIBuilder.Sand, TextAnchor.MiddleCenter);
            UIBuilder.Place(panel.counter.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, -50f), new Vector2(640f, 24f));

            // Three columns of compact two-line rows: up to 27 entries fit a 900x470 card
            // (8 lines of 38px from y -78 end at -382, above the close button).
            const int columns = 3;
            int count = AchievementManager.Table.Length;
            int perColumn = Mathf.CeilToInt(count / (float)columns);
            const float rowH = 38f, top = -78f, colW = 280f;
            var rows = new List<AchievementPanel.Row>();

            for (int i = 0; i < count; i++)
            {
                int col = i / perColumn, line = i % perColumn;
                float x = 20f + col * (colW + 10f);
                float y = top - line * rowH;
                var row = new AchievementPanel.Row();

                row.marker = UIBuilder.MakeImage($"Mark{i}", card, new Color(1f, 1f, 1f, 0.12f));
                UIBuilder.Place(row.marker.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(x, y - 4f), new Vector2(10f, 26f));
                row.marker.raycastTarget = false;

                row.title = UIBuilder.MakeText($"Title{i}", card, "", 20, Color.white, TextAnchor.UpperLeft);
                UIBuilder.Place(row.title.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(x + 16f, y), new Vector2(colW - 90f, 20f));

                row.reward = UIBuilder.MakeText($"Reward{i}", card, "", 18, UIBuilder.Sand, TextAnchor.UpperRight);
                UIBuilder.Place(row.reward.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(x + colW - 90f, y), new Vector2(90f, 20f));

                row.description = UIBuilder.MakeText($"Desc{i}", card, "", 15, UIBuilder.Foam, TextAnchor.UpperLeft);
                UIBuilder.Place(row.description.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(x + 16f, y - 18f), new Vector2(colW - 16f, 18f));

                rows.Add(row);
            }
            panel.rows = rows.ToArray();

            var close = UIBuilder.MakeButton("CloseButton", card, "Đóng", out _);
            UIBuilder.Place(close.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(120f, 30f));
            UIBuilder.AddPersistentListener(close, ctx.UI.CloseAllAndResume);

            scrim.SetActive(false);
            return panel;
        }

        static void BuildPauseButton(GameSceneContext ctx, AchievementPanel panel)
        {
            var card = ctx.PausePanelCard;
            if (card == null) { Debug.LogWarning("[AchievementSetup] No pause card — skipping the Thành tựu button."); return; }

            // The stock card is 320 tall with buttons down to y -256; one more row needs ~60px more.
            if (card.sizeDelta.y < 380f) card.sizeDelta = new Vector2(card.sizeDelta.x, 380f);

            var button = UIBuilder.MakeButton("AchievementsButton", card, "Thành tựu", out _);
            UIBuilder.Place(button.GetComponent<RectTransform>(), UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, -288f), new Vector2(220f, 40f));
            UIBuilder.AddPersistentListener(button, panel.Open);
        }

        static void BuildToast(RectTransform canvas, RectTransform holder)
        {
            var toast = holder.gameObject.AddComponent<AchievementToast>();

            // Built last so it draws above every overlay.
            var card = UIBuilder.MakeFrame("AchievementToast", canvas, "panel_slim");
            UIBuilder.Place(card.rectTransform, UIBuilder.TopCenter, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0f, 70f), new Vector2(360f, 56f));
            card.raycastTarget = false;
            toast.card = card.rectTransform;

            var stripe = UIBuilder.MakeImage("Stripe", card.transform, UIBuilder.Sand);
            UIBuilder.Place(stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 0f));
            stripe.raycastTarget = false;

            toast.title = UIBuilder.MakeText("Title", card.transform, "", 22, UIBuilder.Sand, TextAnchor.UpperLeft);
            UIBuilder.Place(toast.title.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(16f, -6f), new Vector2(336f, 24f));
            UIBuilder.AddShadow(toast.title);

            toast.detail = UIBuilder.MakeText("Detail", card.transform, "", 17, UIBuilder.Cream, TextAnchor.UpperLeft);
            UIBuilder.Place(toast.detail.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(16f, -30f), new Vector2(336f, 20f));

            card.gameObject.SetActive(false);
        }
    }
}
