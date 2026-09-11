using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>
    /// A small card that slides in from the top-centre for a few seconds whenever an achievement
    /// unlocks. Several unlocks in a row queue up and show one after another.
    /// </summary>
    public class AchievementToast : MonoBehaviour
    {
        public RectTransform card;
        public Text title;
        public Text detail;

        public float slideSeconds = 0.3f;
        public float holdSeconds = 2.4f;
        public float hiddenY = 70f;
        public float shownY = -36f;

        readonly Queue<AchievementDef> _queue = new Queue<AchievementDef>();
        AchievementDef _current;
        float _t;
        int _stage;   // 0 idle, 1 in, 2 hold, 3 out

        void Start()
        {
            if (AchievementManager.Instance != null) AchievementManager.Instance.Unlocked += Enqueue;
            if (card != null)
            {
                card.anchoredPosition = new Vector2(0f, hiddenY);
                card.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (AchievementManager.Instance != null) AchievementManager.Instance.Unlocked -= Enqueue;
        }

        public void Enqueue(AchievementDef def)
        {
            if (def == null) return;
            _queue.Enqueue(def);
        }

        void Update()
        {
            if (card == null) return;

            if (_stage == 0)
            {
                if (_queue.Count == 0) return;
                _current = _queue.Dequeue();
                if (title != null) title.text = $"Thành tựu: {_current.Title}";
                if (detail != null) detail.text = $"{_current.Description}  +{_current.Reward} xu";
                card.gameObject.SetActive(true);
                _stage = 1; _t = 0f;
            }

            _t += Time.unscaledDeltaTime;
            switch (_stage)
            {
                case 1:
                    SetY(Mathf.Lerp(hiddenY, shownY, Ease(_t / slideSeconds)));
                    if (_t >= slideSeconds) { _stage = 2; _t = 0f; }
                    break;
                case 2:
                    SetY(shownY);
                    if (_t >= holdSeconds) { _stage = 3; _t = 0f; }
                    break;
                case 3:
                    SetY(Mathf.Lerp(shownY, hiddenY, Ease(_t / slideSeconds)));
                    if (_t >= slideSeconds)
                    {
                        card.gameObject.SetActive(false);
                        _stage = 0; _t = 0f;
                    }
                    break;
            }
        }

        void SetY(float y)
        {
            var p = card.anchoredPosition;
            p.y = y;
            card.anchoredPosition = p;
        }

        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }
    }
}
