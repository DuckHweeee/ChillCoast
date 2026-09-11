using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Renders the bite alert and the power-timing bar used to reel a fish in.</summary>
    public class FishingHUD : MonoBehaviour
    {
        public FishingController fishing;
        public Camera worldCamera;

        [Header("Bite alert")]
        public RectTransform biteAlert;
        public Text biteAlertLabel;

        [Header("Minigame")]
        public GameObject minigameRoot;
        public RectTransform track;        // the bar the power marker sweeps
        public RectTransform zoneBar;      // the band to land the marker in
        public Image powerMarker;          // the sweeping marker itself
        public Image progressFill;
        public Text hintLabel;

        static readonly Color ZoneIdle = new Color(0.98f, 0.65f, 0.36f, 0.55f);
        static readonly Color ZoneHit = new Color(0.45f, 0.90f, 0.48f, 0.85f);
        static readonly Color ZonePerfect = new Color(1f, 0.93f, 0.45f, 0.95f);
        static readonly Color ZoneMiss = new Color(0.92f, 0.32f, 0.32f, 0.80f);

        void Update()
        {
            if (fishing == null) return;

            bool biting = fishing.Phase == FishingPhase.Bite;
            if (biteAlert != null)
            {
                biteAlert.gameObject.SetActive(biting);
                if (biting)
                {
                    var head = fishing.player.transform.position + Vector3.up * 1.2f;
                    biteAlert.position = worldCamera.WorldToScreenPoint(head);
                    if (biteAlertLabel != null)
                        biteAlertLabel.color = Color.Lerp(Color.white, Color.red, Mathf.PingPong(Time.time * 6f, 1f));
                }
            }

            bool reeling = fishing.Phase == FishingPhase.Reeling;
            if (minigameRoot != null) minigameRoot.SetActive(reeling);
            if (!reeling || track == null) return;

            var mg = fishing.Minigame;
            float h = track.rect.height;

            if (zoneBar != null)
            {
                zoneBar.sizeDelta = new Vector2(zoneBar.sizeDelta.x, h * mg.ZoneSize);
                zoneBar.anchoredPosition = new Vector2(0f, mg.ZoneCenter * h);

                var image = zoneBar.GetComponent<Image>();
                if (image != null)
                {
                    // Flash the band briefly so a tap reads as a hit, a perfect, or a miss.
                    if (mg.FlashTimer > 0f)
                        image.color = mg.LastTapHit ? (mg.LastTapPerfect ? ZonePerfect : ZoneHit) : ZoneMiss;
                    else
                        image.color = ZoneIdle;
                }
            }

            if (powerMarker != null)
                powerMarker.rectTransform.anchoredPosition = new Vector2(0f, mg.PowerPosition * h);

            if (progressFill != null) progressFill.fillAmount = mg.Progress;

            if (hintLabel != null)
                hintLabel.text = mg.Hits == 0 ? "Space — canh lực!" : $"Trúng {mg.Hits}";
        }
    }
}
