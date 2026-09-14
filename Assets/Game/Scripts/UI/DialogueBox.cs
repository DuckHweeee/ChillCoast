using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// The box the world talks through. Villagers get their name on a tab above the frame; the
    /// game's own notices ("Đã lưu.", "Giỏ đầy rồi") use the same box without one. Text wraps and
    /// the box stays up long enough to read what is actually in it, so a long line is never clipped.
    /// </summary>
    public class DialogueBox : MonoBehaviour
    {
        public GameObject root;
        public Image frame;
        public Text body;
        public GameObject namePlate;
        public Text nameLabel;

        [Tooltip("Seconds the box stays up before the reading time is added.")]
        public float baseDuration = 1.6f;

        [Tooltip("Extra seconds per character, so long lines get the time they need.")]
        public float perCharacter = 0.045f;

        [Tooltip("Never longer than this, however much was said.")]
        public float maxDuration = 9f;

        float _timer;

        void Awake()
        {
            if (root != null) root.SetActive(false);
        }

        /// <summary>A line from the game itself — no speaker.</summary>
        public void Show(string text) => Show(null, text);

        /// <summary>A line from someone, with their name on the tab.</summary>
        public void Show(string speaker, string text)
        {
            if (root == null || body == null) return;
            if (string.IsNullOrEmpty(text)) { Hide(); return; }

            body.text = text;
            bool named = !string.IsNullOrEmpty(speaker);
            if (namePlate != null) namePlate.SetActive(named);
            if (named && nameLabel != null) nameLabel.text = speaker;

            root.SetActive(true);
            _timer = Mathf.Min(maxDuration, baseDuration + text.Length * perCharacter);
        }

        public void Hide()
        {
            _timer = 0f;
            if (root != null) root.SetActive(false);
        }

        void Update()
        {
            if (_timer <= 0f) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f) Hide();
        }
    }
}
