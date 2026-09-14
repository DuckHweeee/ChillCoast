using UnityEngine;
using UnityEngine.Events;

namespace ChillCoast
{
    /// <summary>Anything the player can walk up to and press E on.</summary>
    public class Interactable : MonoBehaviour
    {
        public string prompt = "Tương tác";
        public float radius = 1.6f;

        [Tooltip("Higher wins when several are in range. People are 10, buildings 0, so standing at " +
                 "someone's door still talks to them rather than knocking.")]
        public int priority;
        // Initialised here because AddComponent leaves a bare UnityEvent field null,
        // and the scene builder needs a real instance to attach a persistent listener to.
        public UnityEvent onInteract = new UnityEvent();

        public bool InRange(Vector3 from) => Vector2.Distance(from, transform.position) <= radius;

        public void Interact() => onInteract?.Invoke();
    }
}
