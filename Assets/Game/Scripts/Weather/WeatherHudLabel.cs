using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Small HUD line under the clock: "Trời: Mưa".</summary>
    public class WeatherHudLabel : MonoBehaviour
    {
        public Text label;

        void Start()
        {
            if (WeatherManager.Instance != null) WeatherManager.Instance.Changed += OnChanged;
            Refresh();
        }

        void OnDestroy()
        {
            if (WeatherManager.Instance != null) WeatherManager.Instance.Changed -= OnChanged;
        }

        void OnChanged(WeatherKind kind) => Refresh();

        void Refresh()
        {
            if (label == null) return;
            label.text = WeatherManager.Instance != null ? $"Trời: {WeatherManager.Instance.Name}" : "";
        }
    }
}
