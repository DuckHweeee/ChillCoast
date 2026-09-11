using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// PlayerPrefs-backed options. Every key has one accessor here so the settings panel, the
    /// audio manager and the camera shake all agree on names and defaults.
    /// </summary>
    public static class SettingsStore
    {
        public const string KeyMaster = "vol_master";
        public const string KeyMusic = "vol_music";
        public const string KeySfx = "vol_sfx";
        public const string KeyScreenShake = "screen_shake";
        public const string KeyFullscreen = "fullscreen";
        public const string KeyTutorialDone = "tutorial_done";

        public static float Master
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 1f));
            set => PlayerPrefs.SetFloat(KeyMaster, Mathf.Clamp01(value));
        }

        public static float Music
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.7f));
            set => PlayerPrefs.SetFloat(KeyMusic, Mathf.Clamp01(value));
        }

        public static float Sfx
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 1f));
            set => PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(value));
        }

        public static bool ScreenShake
        {
            get => PlayerPrefs.GetInt(KeyScreenShake, 1) != 0;
            set => PlayerPrefs.SetInt(KeyScreenShake, value ? 1 : 0);
        }

        /// <summary>First read seeds the pref from the window's actual state so the toggle never lies.</summary>
        public static bool Fullscreen
        {
            get
            {
                if (!PlayerPrefs.HasKey(KeyFullscreen)) PlayerPrefs.SetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0);
                return PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) != 0;
            }
            set => PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0);
        }

        public static bool TutorialDone
        {
            get => PlayerPrefs.GetInt(KeyTutorialDone, 0) != 0;
            set => PlayerPrefs.SetInt(KeyTutorialDone, value ? 1 : 0);
        }

        /// <summary>Pushes the stored values into the running game: window mode and mixer levels.</summary>
        public static void Apply()
        {
            bool wantFullscreen = Fullscreen;
            if (Screen.fullScreen != wantFullscreen) Screen.fullScreen = wantFullscreen;

            // AudioManager belongs to another module and may not be compiled in; reach it by name.
            System.Type.GetType("ChillCoast.AudioManager, Assembly-CSharp")
                ?.GetMethod("ApplyVolumes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                ?.Invoke(null, null);

            PlayerPrefs.Save();
        }
    }
}
