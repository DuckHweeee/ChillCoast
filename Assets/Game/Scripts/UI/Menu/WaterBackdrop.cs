using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Tiled water Image that drifts slowly and cycles its sparkle frames — the menu's sea.
    /// Wraps its position every tile so the drift never runs out of image.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class WaterBackdrop : MonoBehaviour
    {
        public Sprite[] frames;
        public float frameRate = 2.5f;
        public Vector2 drift = new Vector2(6f, -3f);   // canvas units per second
        [Tooltip("Size of one tile in canvas units; drift wraps on this.")]
        public float tileSize = 24f;

        Image _image;
        RectTransform _rt;
        Vector2 _origin;
        Vector2 _offset;
        float _frameTimer;
        int _frame;

        void Awake()
        {
            _image = GetComponent<Image>();
            _rt = (RectTransform)transform;
            _origin = _rt.anchoredPosition;
        }

        void Update()
        {
            _offset += drift * Time.unscaledDeltaTime;
            _offset.x = Mathf.Repeat(_offset.x, tileSize);
            _offset.y = Mathf.Repeat(_offset.y, tileSize);
            _rt.anchoredPosition = _origin + new Vector2(Mathf.Round(_offset.x), Mathf.Round(_offset.y));

            if (frames == null || frames.Length < 2) return;
            _frameTimer += Time.unscaledDeltaTime;
            if (_frameTimer < 1f / frameRate) return;
            _frameTimer = 0f;
            _frame = (_frame + 1) % frames.Length;
            _image.sprite = frames[_frame];
        }
    }
}
