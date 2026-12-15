using System.Collections;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Floor pickups: clams and shells worth a few xu, chests worth a lot (and counted as treasures).
    /// Touching one opens it, pops a few spinning coins that fly to the HUD, and credits the session.
    /// </summary>
    public class DiveLoot : MonoBehaviour
    {
        public enum Kind { Clam, Shell, Chest }

        public Kind kind = Kind.Clam;
        public int value = 8;
        public SideAnimator anim;
        public SpriteRenderer sprite;
        public Sprite[] coinFrames;

        public bool Opened { get; private set; }

        public void Collect(DiverController diver)
        {
            if (Opened) return;
            Opened = true;
            var collider = GetComponent<Collider2D>();
            if (collider != null) collider.enabled = false;
            if (anim != null && anim.Has("open")) anim.Play("open", true);

            int coins = kind == Kind.Chest ? 6 : 3;
            StartCoroutine(PopCoins(coins));

            DiveManager.Instance?.OnLootCollected(this);
            DiveAudio.Play("sfx_coin");
            if (kind == Kind.Chest) StartCoroutine(FadeOut(2.5f));
            else StartCoroutine(FadeOut(1.2f));
        }

        IEnumerator PopCoins(int count)
        {
            var target = DiveManager.Instance != null ? DiveManager.Instance.CoinFlyTarget() : transform.position + Vector3.up * 3f;
            for (int i = 0; i < count; i++)
            {
                DiveCoinPop.Spawn(transform.position + Vector3.up * 0.4f, target, coinFrames, sprite != null ? sprite.sortingOrder + 25 : 20);
                yield return new WaitForSeconds(0.07f);
            }
        }

        IEnumerator FadeOut(float delay)
        {
            yield return new WaitForSeconds(delay);
            float t = 0f;
            var c = sprite != null ? sprite.color : Color.white;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.5f;
                if (sprite != null) sprite.color = new Color(c.r, c.g, c.b, 1f - t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
