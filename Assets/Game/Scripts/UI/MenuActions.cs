using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChillCoast
{
    /// <summary>Button targets for the main menu and the pause panel.</summary>
    public class MenuActions : MonoBehaviour
    {
        public const string GameScene = "Game";
        public const string MenuScene = "MainMenu";

        public void NewGame()
        {
            GameManager.PendingLoad = false;
            SaveSystem.Delete();
            SceneManager.LoadScene(GameScene);
        }

        public void Continue()
        {
            if (!SaveSystem.HasSave) return;
            GameManager.PendingLoad = true;
            SceneManager.LoadScene(GameScene);
        }

        public void Resume() => UIManager.Instance.CloseAllAndResume();

        public void Save() => GameManager.Instance.SaveGame();

        public void BackToMenu()
        {
            GameManager.Instance.SaveGame();
            SceneManager.LoadScene(MenuScene);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
