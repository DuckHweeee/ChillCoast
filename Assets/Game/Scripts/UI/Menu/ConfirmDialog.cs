using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// Small "are you sure?" overlay shared by the menu and the game scene. Sits above whatever
    /// opened it; Escape / pad B or "Huỷ" dismiss it, "Đồng ý" runs the callback.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        public Text messageLabel;
        public Button yesButton;
        public Button noButton;

        Action _onYes;
        GameObject _previousSelection;
        bool _openedThisFrame;

        void Awake()
        {
            if (yesButton != null) yesButton.onClick.AddListener(Yes);
            if (noButton != null) noButton.onClick.AddListener(Hide);
        }

        public bool IsOpen => gameObject.activeSelf;

        public void Show(string message, Action onYes)
        {
            _onYes = onYes;
            if (messageLabel != null) messageLabel.text = message;

            var es = EventSystem.current;
            _previousSelection = es != null ? es.currentSelectedGameObject : null;

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _openedThisFrame = true;

            // Default focus on "no" so a stray Enter/A never wipes anything.
            if (es != null && noButton != null) es.SetSelectedGameObject(noButton.gameObject);
        }

        public void Hide()
        {
            _onYes = null;
            gameObject.SetActive(false);

            var es = EventSystem.current;
            if (es != null && _previousSelection != null && _previousSelection.activeInHierarchy)
                es.SetSelectedGameObject(_previousSelection);
        }

        void Yes()
        {
            var cb = _onYes;
            Hide();
            cb?.Invoke();
        }

        void Update()
        {
            // The frame we opened on may carry the key press that opened us; ignore it.
            if (_openedThisFrame) { _openedThisFrame = false; return; }
            if (GameInput.BackDown) Hide();
        }
    }
}
