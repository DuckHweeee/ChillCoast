using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    public class MainMenuController : MonoBehaviour
    {
        public Button continueButton;

        void Start()
        {
            if (continueButton != null) continueButton.interactable = SaveSystem.HasSave;

            // Launching the player with -smoketest (or setting SmokeTest.ForceRun in the Editor)
            // skips straight into the game so the automated run can drive a whole fishing loop
            // without a human at the keyboard.
            if (SmokeTest.Requested) StartCoroutine(SmokeThrough());
        }

        /// <summary>Lets the menu draw for a moment (and be photographed) before the smoke run moves on.</summary>
        System.Collections.IEnumerator SmokeThrough()
        {
            for (int i = 0; i < 20; i++) yield return null;
            yield return SmokeTest.Shot("00_menu");
            GameManager.PendingLoad = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(MenuActions.GameScene);
        }
    }
}
