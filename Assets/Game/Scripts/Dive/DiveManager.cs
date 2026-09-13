using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Runs one dive: oxygen, the surface/drown end conditions, the pause overlay, the fades, and the
    /// bookkeeping the creatures and loot report into <see cref="DiveSession"/>. One per dive scene.
    /// </summary>
    public class DiveManager : MonoBehaviour
    {
        public static DiveManager Instance { get; private set; }

        [Header("Wiring")]
        public DiverController diver;
        public DiveSpawner spawner;
        public DiveLevel level;
        public DiveHUD hud;
        public Camera worldCamera;
        public ParticleSystem catchBubbles;
        public Material spriteMaterial;
        public GameObject standaloneLight;
        public GameObject eventSystem;

        [Header("Oxygen")]
        public float shallowsSeconds = 75f;
        public float reefSeconds = 65f;
        public float deepSeaSeconds = 55f;
        public float refillPerSecond = 0.25f;
        public float hurtOxygenLoss = 0.15f;
        public float surfaceHoldSeconds = 1f;

        public float Oxygen { get; private set; } = 1f;
        public bool Paused { get; private set; }
        public bool Ending { get; private set; }
        public int FishCaught => DiveSession.Caught.Count;

        float _drainSeconds = 70f;
        float _holdUp;
        Zone _zone;

        void Awake()
        {
            Instance = this;
            IsolatePhysics();
            // The overworld already has an EventSystem; two of them only produce warnings.
            if (eventSystem != null)
            {
                foreach (var es in FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
                    if (es.gameObject != eventSystem && es.gameObject.scene != gameObject.scene) { eventSystem.SetActive(false); break; }
            }
        }

        /// <summary>
        /// The overworld stays loaded under the dive and occupies the same coordinates, so its
        /// blocker tilemap would shove the diver around. Dive objects collide with each other only.
        /// </summary>
        void IsolatePhysics()
        {
            int layer = gameObject.layer;
            if (LayerMask.LayerToName(layer) != "Dive") return;   // scene built before the layer existed
            for (int other = 0; other < 32; other++)
                Physics2D.IgnoreLayerCollision(layer, other, other != layer);
        }

        void Start()
        {
            if (!DiveSession.Active && !DiveSession.Loading)
                Debug.LogWarning("[Dive] Dive scene running without DiveSession.Begin — loot will not be banked.");

            _zone = DiveSession.Zone;
            _drainSeconds = _zone switch
            {
                Zone.DeepSea => deepSeaSeconds,
                Zone.Reef => reefSeconds,
                _ => shallowsSeconds,
            };

            if (level != null) level.ApplyZone(_zone, DiveSession.Phase);
            if (spawner != null) spawner.Populate(_zone, DiveSession.Phase);

            // The overworld usually supplies the global light; only light the scene ourselves when alone.
            if (standaloneLight != null) standaloneLight.SetActive(!OtherGlobalLightExists());

            if (diver != null)
            {
                diver.InputEnabled = true;
                if (DiveSession.DebugAutoPlay)
                {
                    var auto = diver.GetComponent<DiveAutoPlay>() ?? diver.gameObject.AddComponent<DiveAutoPlay>();
                    auto.enabled = true;
                    diver.autoPilot = true;
                }
            }

            if (hud != null)
            {
                hud.SetCounts(0, 0);
                hud.SetOxygen(1f);
                hud.SetPrompt(GameInput.UsingGamepad
                    ? "Cần trái bơi · A phóng lao · X ở mặt nước: nổi lên"
                    : "WASD bơi · Space phóng lao · E ở mặt nước: nổi lên");
                if (hud.pausePanel != null) hud.pausePanel.SetActive(false);
                StartCoroutine(hud.Fade(1f, 0f, 0.4f));
            }

            DiveAudio.Play("sfx_splash");
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (Ending) return;

            if (GameInput.PauseDown) { TogglePause(); return; }
            if (Paused) return;

            float dt = Time.deltaTime;
            bool atSurface = diver != null && diver.AtSurface;

            if (atSurface)
            {
                Oxygen = Mathf.Min(1f, Oxygen + refillPerSecond * dt);
                // Hold Up for a second, or press interact, to climb out.
                _holdUp = diver.MoveInput.y > 0.5f ? _holdUp + dt : 0f;
                if (_holdUp >= surfaceHoldSeconds || GameInput.InteractDown) { Surface(); return; }
            }
            else
            {
                _holdUp = 0f;
                DiveSession.SecondsUnderwater += dt;
                Oxygen -= dt / _drainSeconds;
                if (Oxygen <= 0f)
                {
                    Oxygen = 0f;
                    DiveSession.Drowned = true;
                    EndDive();
                    return;
                }
            }

            if (hud != null)
            {
                hud.SetOxygen(Oxygen);
                if (diver != null && level != null) hud.SetDepth(level.surfaceY - diver.transform.position.y);
                if (atSurface) hud.SetPrompt("Giữ W / nhấn E để nổi lên");
            }
        }

        // ------------------------------------------------------------------ pause

        public void TogglePause()
        {
            if (Ending) return;
            Paused = !Paused;
            Time.timeScale = Paused ? 0f : 1f;
            if (hud != null && hud.pausePanel != null) hud.pausePanel.SetActive(Paused);
            DiveAudio.Play(Paused ? "sfx_ui_open" : "sfx_ui_close");
        }

        /// <summary>"Tiếp tục" button.</summary>
        public void Resume()
        {
            if (Paused) TogglePause();
        }

        /// <summary>"Nổi lên ngay" button — ends the dive from the pause overlay.</summary>
        public void SurfaceNow()
        {
            if (Paused) TogglePause();
            Surface();
        }

        // ------------------------------------------------------------------ end

        /// <summary>Climb out normally (from the surface, the pause overlay, or the autopilot).</summary>
        public void Surface()
        {
            if (Ending) return;
            EndDive();
        }

        void EndDive()
        {
            if (Ending) return;
            Ending = true;
            Time.timeScale = 1f;
            if (diver != null) diver.InputEnabled = false;
            if (hud != null && hud.pausePanel != null) hud.pausePanel.SetActive(false);
            StartCoroutine(EndRoutine());
        }

        IEnumerator EndRoutine()
        {
            DiveAudio.Play("sfx_splash");
            if (hud != null) yield return hud.Fade(0f, 1f, 0.4f);
            else yield return new WaitForSeconds(0.4f);
            if (DiveSession.Active) DiveSession.End();
            else Debug.Log($"[Dive] Ended standalone: {FishCaught} fish, {DiveSession.CoinsFound} xu.");
        }

        // ------------------------------------------------------------------ reports from the scene

        public void RegisterCatch(DiveCreature creature, float sizeCm)
        {
            DiveSession.Caught.Add(new DiveCatch { speciesId = creature.speciesId, sizeCm = sizeCm });
            if (hud != null)
            {
                hud.SetCounts(FishCaught, DiveSession.CoinsFound);
                hud.ShowFloating("+ " + creature.displayName, creature.transform.position, new Color(0.95f, 0.98f, 0.85f));
            }
            if (catchBubbles != null)
                catchBubbles.Emit(new ParticleSystem.EmitParams { position = creature.transform.position }, 8);
            DiveAudio.Play("sfx_catch");
        }

        public void OnLootCollected(DiveLoot loot)
        {
            DiveSession.CoinsFound += loot.value;
            if (loot.kind == DiveLoot.Kind.Chest) DiveSession.TreasuresOpened++;
            if (hud != null)
            {
                hud.SetCounts(FishCaught, DiveSession.CoinsFound);
                hud.ShowFloating($"+{loot.value} xu", loot.transform.position, new Color(1f, 0.85f, 0.45f));
            }
            if (catchBubbles != null && loot.kind == DiveLoot.Kind.Chest)
                catchBubbles.Emit(new ParticleSystem.EmitParams { position = loot.transform.position }, 6);
        }

        public void OnDiverHurt()
        {
            Oxygen = Mathf.Max(0f, Oxygen - hurtOxygenLoss);
            if (catchBubbles != null && diver != null)
                catchBubbles.Emit(new ParticleSystem.EmitParams { position = diver.transform.position }, 5);
        }

        public Vector3 CoinFlyTarget() => hud != null ? hud.CoinTargetWorld() : (diver != null ? diver.transform.position : Vector3.zero);

        static bool OtherGlobalLightExists()
        {
            var lights = FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(FindObjectsSortMode.None);
            foreach (var l in lights)
                if (l.lightType == UnityEngine.Rendering.Universal.Light2D.LightType.Global && l.gameObject.scene.name != DiveSession.SceneName && l.isActiveAndEnabled)
                    return true;
            return false;
        }
    }

    /// <summary>Plays overworld sound effects through the audio module without a compile-time reference to it.</summary>
    public static class DiveAudio
    {
        static MethodInfo _play;
        static bool _resolved;

        public static void Play(string id)
        {
            if (!_resolved)
            {
                _resolved = true;
                _play = Type.GetType("ChillCoast.AudioManager, Assembly-CSharp")?.GetMethod("Play", new[] { typeof(string) });
            }
            try { _play?.Invoke(null, new object[] { id }); }
            catch (Exception e) { Debug.LogWarning($"[Dive] sfx '{id}' failed: {e.Message}"); }
        }
    }
}
