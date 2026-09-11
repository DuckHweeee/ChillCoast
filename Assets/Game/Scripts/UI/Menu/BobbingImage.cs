using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Gently rocks a UI Image up and down and flips between two frames — the menu's boat.</summary>
    public class BobbingImage : MonoBehaviour
    {
        public Sprite[] frames;
        public float frameRate = 2.6f;
        public float amplitude = 4f;      // canvas units
        public float period = 2.4f;       // seconds per bob
        public float tilt = 2.5f;         // degrees

        Image _image;
        RectTransform _rt;
        Vector2 _origin;
        float _t, _frameTimer;
        int _frame;

        void Awake()
        {
            _image = GetComponent<Image>();
            _rt = (RectTransform)transform;
            _origin = _rt.anchoredPosition;
        }

        void Update()
        {
            _t += Time.unscaledDeltaTime;
            float phase = _t / Mathf.Max(0.1f, period) * Mathf.PI * 2f;
            _rt.anchoredPosition = _origin + new Vector2(0f, Mathf.Round(Mathf.Sin(phase) * amplitude));
            _rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(phase + 0.8f) * tilt);

            if (_image == null || frames == null || frames.Length < 2) return;
            _frameTimer += Time.unscaledDeltaTime;
            if (_frameTimer < 1f / frameRate) return;
            _frameTimer = 0f;
            _frame = (_frame + 1) % frames.Length;
            _image.sprite = frames[_frame];
        }
    }
}
