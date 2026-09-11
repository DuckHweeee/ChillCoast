using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Main-menu glue added on top of the generated menu: New Game asks before wiping a save,
    /// the first button is focused so arrows / D-pad + Enter / A navigate, and the extra
    /// buttons ("Cài đặt", "Thoát") route to the right places. Wired by MenuSetup.
    /// </summary>
    public class MainMenuExtras : MonoBehaviour
    {
        public MenuActions menuActions;
        public ConfirmDialog confirm;
        public SettingsPanel settingsPanel;
        public Button newGameButton;
        public Button continueButton;

        static MainMenuExtras _instance;

        void Awake() => _instance = this;
        void OnDestroy() { if (_instance == this) _instance = null; }

        void Start()
        {
            RefreshButtons();
            ReselectMenu();
        }

        /// <summary>Continue is only worth pressing with a save on disk; focus lands there if so.</summary>
        public void RefreshButtons()
        {
            if (continueButton != null) continueButton.interactable = SaveSystem.HasSave;
        }

        /// <summary>Puts keyboard/gamepad focus back on the menu (Continue if it exists, else New Game).</summary>
        public static void ReselectMenu()
        {
            if (_instance == null) return;
            var es = EventSystem.current;
            if (es == null) return;
            var target = SaveSystem.HasSave && _instance.continueButton != null && _instance.continueButton.interactable
                ? _instance.continueButton
                : _instance.newGameButton;
            if (target != null) es.SetSelectedGameObject(target.gameObject);
        }

        /// <summary>"Chơi mới": a fresh run, but never silently over an existing save.</summary>
        public void OnNewGamePressed()
        {
            if (menuActions == null) return;
            if (SaveSystem.HasSave && confirm != null)
                confirm.Show("Xoá tiến trình cũ và chơi mới?", menuActions.NewGame);
            else
                menuActions.NewGame();
        }

        public void OpenSettings()
        {
            if (settingsPanel != null) settingsPanel.Open();
        }

        void Update()
        {
            // Mouse users click; pad/keyboard users may have lost focus (e.g. after a click on empty space).
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject != null) return;
            bool overlayOpen = (confirm != null && confirm.IsOpen) || (settingsPanel != null && settingsPanel.gameObject.activeSelf);
            if (!overlayOpen && GameInput.Move.sqrMagnitude > 0.25f) ReselectMenu();
        }
    }
}
