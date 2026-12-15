using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Keeps the window an even number of pixels across. The pixel-perfect camera fills the window
    /// rather than letterboxing it, and an odd width or height leaves it blitting on a half pixel —
    /// which shows up as thin vertical or horizontal stripes across the water and the grass. Rounding
    /// down to the nearest even size costs at most one pixel and keeps the picture clean.
    /// Editor-only preview windows (the Game view at a free aspect) cannot be fixed from here; set
    /// that to a fixed resolution instead.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PixelResolutionGuard : MonoBehaviour
    {
        Vector2Int _lastSeen;

        void Start() => Check();

        void Update() => Check();

        void Check()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == _lastSeen) return;
            _lastSeen = size;

#if !UNITY_EDITOR
            int w = size.x & ~1;
            int h = size.y & ~1;
            if (w == size.x && h == size.y) return;
            if (w < 2 || h < 2) return;

            _lastSeen = new Vector2Int(w, h);
            Screen.SetResolution(w, h, Screen.fullScreenMode);
#endif
        }
    }
}
