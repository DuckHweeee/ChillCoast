using UnityEngine;

namespace ChillCoast
{
    /// <summary>A spinning coin that pops up, then flies to the HUD counter and vanishes.</summary>
    public class DiveCoinPop : MonoBehaviour
    {
        static int _counter;

        public static void Spawn(Vector3 from, Vector3 to, Sprite[] frames, int sortingOrder)
        {
            var go = new GameObject("Coin" + (_counter++ % 100));
            if (DiveManager.Instance != null) go.layer = DiveManager.Instance.gameObject.layer;   // dive camera culls the rest
            go.transform.position = from;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            sr.sharedMaterial = DiveManager.Instance != null ? DiveManager.Instance.spriteMaterial : sr.sharedMaterial;
            var anim = go.AddComponent<SideAnimator>();
            anim.target = sr;
            if (frames != null && frames.Length > 0) anim.AddClip("spin", frames, 12f, true);
            anim.Play("spin", true);
            var pop = go.AddComponent<DiveCoinPop>();
            pop._to = to;
            pop._from = from;
            pop._kick = new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.5f, 2.6f));
        }

        Vector3 _from, _to, _arcEnd;
        Vector2 _kick;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            if (_t < 0.45f)
            {
                // little arc
                float u = _t;
                transform.position = _from + new Vector3(_kick.x * u, _kick.y * u - 4f * u * u, 0f);
                _arcEnd = transform.position;
                return;
            }
            float f = Mathf.Clamp01((_t - 0.45f) / 0.5f);
            transform.position = Vector3.Lerp(_arcEnd, _to, f * f);
            if (f >= 1f) Destroy(gameObject);
        }
    }
}
