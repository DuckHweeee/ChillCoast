using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>Builds the first-run hint card on the HUD canvas and wires a TutorialController to it.</summary>
    [InitializeOnLoad]
    static class TutorialSetup
    {
        static TutorialSetup() { SceneHooks.Register("tutorial", game: Install, order: 55); }

        static void Install(GameSceneContext ctx)
        {
            var tutorial = ctx.Canvas.gameObject.AddComponent<TutorialController>();

            // Card sits just above the message/prompt lines (y 48 / 18) and under every overlay.
            var card = UIBuilder.MakeImage("TutorialCard", ctx.Canvas, UIBuilder.PanelFill);
            UIBuilder.Place(card.rectTransform, UIBuilder.BottomCenter, UIBuilder.BottomCenter, UIBuilder.BottomCenter,
                            new Vector2(0f, 82f), new Vector2(440f, 70f));
            card.raycastTarget = false;
            card.transform.SetSiblingIndex(1);   // right after "HUD": panels and popups draw over it

            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            tutorial.card = group;

            // Sea-blue accent stripe down the left edge.
            var accent = UIBuilder.MakeImage("Accent", card.transform, UIBuilder.Sea);
            UIBuilder.Place(accent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 0f));
            accent.raycastTarget = false;

            tutorial.stepLabel = UIBuilder.MakeText("Step", card.transform, "1/7", 20, UIBuilder.Sea, TextAnchor.UpperLeft);
            UIBuilder.Place(tutorial.stepLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(16f, -8f), new Vector2(40f, 22f));

            tutorial.titleLabel = UIBuilder.MakeText("Title", card.transform, "Di chuyển", 26, UIBuilder.Sand, TextAnchor.UpperLeft);
            UIBuilder.Place(tutorial.titleLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(52f, -6f), new Vector2(260f, 26f));
            UIBuilder.AddShadow(tutorial.titleLabel);

            tutorial.bodyLabel = UIBuilder.MakeText("Body", card.transform, "", 20, UIBuilder.Cream, TextAnchor.UpperLeft);
            UIBuilder.Place(tutorial.bodyLabel.rectTransform, UIBuilder.TopLeft, UIBuilder.TopLeft, UIBuilder.TopLeft, new Vector2(52f, -34f), new Vector2(376f, 30f));

            tutorial.skipLabel = UIBuilder.MakeText("SkipHint", card.transform, "giữ H — bỏ qua", 16, new Color(0.91f, 0.96f, 0.88f, 0.65f), TextAnchor.UpperRight);
            UIBuilder.Place(tutorial.skipLabel.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-12f, -8f), new Vector2(140f, 18f));

            // Thin bar under the skip hint that fills while H is held.
            var skipTrack = UIBuilder.MakeImage("SkipTrack", card.transform, UIBuilder.SlotFill);
            UIBuilder.Place(skipTrack.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-12f, -27f), new Vector2(100f, 3f));
            skipTrack.raycastTarget = false;

            var skipFill = UIBuilder.MakeImage("SkipFill", skipTrack.transform, UIBuilder.Sand);
            UIBuilder.Stretch(skipFill.rectTransform);
            skipFill.type = Image.Type.Filled;
            skipFill.fillMethod = Image.FillMethod.Horizontal;
            skipFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            skipFill.fillAmount = 0f;
            skipFill.raycastTarget = false;
            tutorial.skipFill = skipFill;
        }
    }
}
