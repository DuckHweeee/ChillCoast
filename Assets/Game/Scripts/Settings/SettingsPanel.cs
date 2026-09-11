using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// "Cài đặt" overlay: volume sliders, screen-shake and fullscreen toggles, delete-save, and a
    /// controls reference. Works in both scenes — in the game it registers with UIManager so
    /// Escape and CloseAll treat it like the built-in panels; in the menu it simply toggles itself.
    /// All widget references are wired by the scene installer.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Header("Volume")]
        public Slider masterSlider;
        public Slider musicSlider;
        public Slider sfxSlider;
        public Text masterValue;
        public Text musicValue;
        public Text sfxValue;

        [Header("Toggles")]
        public Button shakeButton;
        public Text shakeLabel;
        public Button fullscreenButton;
        public Text fullscreenLabel;

        [Header("Other")]
        public Button deleteSaveButton;
        public Button closeButton;
        public ConfirmDialog confirm;

        [Tooltip("True in the main menu: no UIManager, no gameplay to block.")]
        public bool menuMode;

        bool _refreshing;

        void Awake()
        {
            if (!menuMode && UIManager.Instance != null) UIManager.Instance.RegisterPanel(gameObject);

            if (masterSlider != null) masterSlider.onValueChanged.AddListener(v => { if (!_refreshing) { SettingsStore.Master = v; ApplyLive(); } });
            if (musicSlider != null) musicSlider.onValueChanged.AddListener(v => { if (!_refreshing) { SettingsStore.Music = v; ApplyLive(); } });
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(v => { if (!_refreshing) { SettingsStore.Sfx = v; ApplyLive(); } });
            if (shakeButton != null) shakeButton.onClick.AddListener(ToggleShake);
            if (fullscreenButton != null) fullscreenButton.onClick.AddListener(ToggleFullscreen);
            if (deleteSaveButton != null) deleteSaveButton.onClick.AddListener(AskDeleteSave);
        }

        void OnEnable()
        {
            Refresh();
            var es = EventSystem.current;
            if (es != null && masterSlider != null) es.SetSelectedGameObject(masterSlider.gameObject);
        }

        void OnDisable() => PlayerPrefs.Save();

        /// <summary>Game scene: open exclusively through UIManager. Menu scene: just show.</summary>
        public void Open()
        {
            if (!menuMode && UIManager.Instance != null) UIManager.Instance.OpenPanel(gameObject, "settings");
            else { transform.SetAsLastSibling(); gameObject.SetActive(true); }
        }

        /// <summary>Menu-scene close (the game scene's Close button targets UIManager.CloseAllAndResume).</summary>
        public void Close()
        {
            gameObject.SetActive(false);
            if (menuMode) MainMenuExtras.ReselectMenu();
        }

        public void Toggle()
        {
            if (gameObject.activeSelf) Close(); else Open();
        }

        void Refresh()
        {
            _refreshing = true;
            SetSlider(masterSlider, masterValue, SettingsStore.Master);
            SetSlider(musicSlider, musicValue, SettingsStore.Music);
            SetSlider(sfxSlider, sfxValue, SettingsStore.Sfx);
            _refreshing = false;

            if (shakeLabel != null) shakeLabel.text = SettingsStore.ScreenShake ? "Bật" : "Tắt";
            if (fullscreenLabel != null) fullscreenLabel.text = SettingsStore.Fullscreen ? "Bật" : "Tắt";
            if (deleteSaveButton != null) deleteSaveButton.interactable = SaveSystem.HasSave;
        }

        static void SetSlider(Slider s, Text label, float value)
        {
            if (s != null) s.SetValueWithoutNotify(value);
            if (label != null) label.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        void ApplyLive()
        {
            if (masterValue != null) masterValue.text = $"{Mathf.RoundToInt(SettingsStore.Master * 100f)}%";
            if (musicValue != null) musicValue.text = $"{Mathf.RoundToInt(SettingsStore.Music * 100f)}%";
            if (sfxValue != null) sfxValue.text = $"{Mathf.RoundToInt(SettingsStore.Sfx * 100f)}%";
            SettingsStore.Apply();
        }

        void ToggleShake()
        {
            SettingsStore.ScreenShake = !SettingsStore.ScreenShake;
            Refresh();
        }

        void ToggleFullscreen()
        {
            SettingsStore.Fullscreen = !SettingsStore.Fullscreen;
            SettingsStore.Apply();
            Refresh();
        }

        void AskDeleteSave()
        {
            if (confirm == null) { DeleteSave(); return; }
            confirm.Show("Xoá tiến trình đã lưu? Không hoàn tác được đâu.", DeleteSave);
        }

        void DeleteSave()
        {
            SaveSystem.Delete();
            SettingsStore.TutorialDone = false;
            Refresh();
            if (!menuMode && UIManager.Instance != null) UIManager.Instance.ShowMessage("Đã xoá tiến trình.");
            var extras = FindFirstObjectByType<MainMenuExtras>();
            if (extras != null) extras.RefreshButtons();
        }
    }
}
