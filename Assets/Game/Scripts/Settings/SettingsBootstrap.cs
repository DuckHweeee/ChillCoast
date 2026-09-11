using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Lives on the canvas of both scenes. Applies the stored settings the moment the scene wakes
    /// and, in the game scene, hands the settings/confirm overlays to UIManager so they close with
    /// Escape like everything else.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class SettingsBootstrap : MonoBehaviour
    {
        public SettingsPanel settingsPanel;
        public ConfirmDialog confirmDialog;

        void Awake() => SettingsStore.Apply();

        void Start()
        {
            var ui = UIManager.Instance;
            if (ui == null) return;
            if (settingsPanel != null) ui.RegisterPanel(settingsPanel.gameObject);
            if (confirmDialog != null) ui.RegisterPanel(confirmDialog.gameObject);
        }
    }
}
