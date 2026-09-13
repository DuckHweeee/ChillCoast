using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// The dive scene's own uGUI overlay: oxygen bar, catch and coin counters, depth, the bottom
    /// prompt, the black fade and a small pool of floating "+ Tên cá" labels. Built by DiveSceneBuilder,
    /// driven by DiveManager.
    /// </summary>
    public class DiveHUD : MonoBehaviour
    {
        public Camera worldCamera;
        public RectTransform oxygenTrack;
        public RectTransform oxygenFill;
        public Image oxygenFillImage;
        public Text oxygenLabel;
        public Text catchLabel;
        public Text coinLabel;
        public Text depthLabel;
        public Text promptLabel;
        public Image fade;
        public RectTransform coinIcon;
        public GameObject pausePanel;
        public List<Text> floatingLabels = new List<Text>();

        float _shownOxygen = 1f;
        int _nextLabel;

        public void SetOxygen(float t)
        {
            t = Mathf.Clamp01(t);
            _shownOxygen = Mathf.MoveTowards(_shownOxygen, t, Time.unscaledDeltaTime * 2f);
            if (oxygenFill != null && oxygenTrack != null)
                oxygenFill.sizeDelta = new Vector2(Mathf.Round((oxygenTrack.rect.width - 4f) * _shownOxygen), oxygenFill.sizeDelta.y);
            if (oxygenLabel != null) oxygenLabel.text = $"Oxy {Mathf.CeilToInt(t * 100f)}%";
            if (oxygenFillImage != null)
            {
                bool low = t < 0.25f;
                oxygenFillImage.color = low && Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f ? new Color(1f, 0.6f, 0.6f) : Color.white;
            }
        }

        public void SetCounts(int fish, int coins)
        {
            if (catchLabel != null) catchLabel.text = $"Cá: {fish}";
            if (coinLabel != null) coinLabel.text = $"+{coins} xu";
        }

        public void SetDepth(float metres)
        {
            if (depthLabel != null) depthLabel.text = $"Độ sâu {Mathf.Max(0, Mathf.RoundToInt(metres))} m";
        }

        public void SetPrompt(string text)
        {
            if (promptLabel != null) promptLabel.text = text;
        }

        /// <summary>World position of the coin counter — where popped coins fly to.</summary>
        public Vector3 CoinTargetWorld(float z = 0f)
        {
            if (coinIcon == null || worldCamera == null) return Vector3.zero;
            var screen = RectTransformUtility.WorldToScreenPoint(null, coinIcon.position);
            var world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -worldCamera.transform.position.z));
            world.z = z;
            return world;
        }

        public void ShowFloating(string text, Vector3 worldPos, Color color)
        {
            if (floatingLabels.Count == 0 || worldCamera == null) return;
            var label = floatingLabels[_nextLabel % floatingLabels.Count];
            _nextLabel++;
            if (label == null) return;
            label.text = text;
            label.color = color;
            label.gameObject.SetActive(true);
            StartCoroutine(Float(label, worldPos));
        }

        IEnumerator Float(Text label, Vector3 worldPos)
        {
            var canvas = GetComponentInParent<Canvas>();
            var canvasRect = canvas != null ? canvas.transform as RectTransform : null;
            float t = 0f;
            while (t < 1.2f && label != null && label.gameObject.activeSelf)
            {
                t += Time.deltaTime;
                var p = worldPos + Vector3.up * (0.6f + t * 1.2f);
                var screen = worldCamera.WorldToScreenPoint(p);
                if (canvasRect != null &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local))
                    label.rectTransform.anchoredPosition = local;
                var c = label.color; c.a = t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.4f;
                label.color = c;
                yield return null;
            }
            if (label != null) label.gameObject.SetActive(false);
        }

        public IEnumerator Fade(float from, float to, float seconds)
        {
            if (fade == null) yield break;
            fade.gameObject.SetActive(true);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            fade.color = new Color(0f, 0f, 0f, to);
            if (to <= 0f) fade.gameObject.SetActive(false);
        }
    }
}
