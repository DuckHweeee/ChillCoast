using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Scales the canvas by whole numbers only. A fractional factor resamples the pixel font and
    /// every UI sprite off the pixel grid, which is exactly the blur a pixel-art game must avoid.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class PixelCanvasScaler : MonoBehaviour
    {
        public Vector2Int referenceResolution = new Vector2Int(960, 540);   // smallest canvas every panel fits in

        CanvasScaler _scaler;
        Vector2Int _lastScreen;

        void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Apply();
        }

        void Update()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (screen == _lastScreen) return;
            _lastScreen = screen;
            Apply();
        }

        void Apply()
        {
            if (_scaler == null) return;

            float fit = Mathf.Min(
                Screen.width / (float)Mathf.Max(1, referenceResolution.x),
                Screen.height / (float)Mathf.Max(1, referenceResolution.y));

            _scaler.scaleFactor = Mathf.Max(1f, Mathf.Floor(fit));
        }
    }
}
