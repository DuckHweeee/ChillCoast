using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Installs the "juice" layer into the gameplay scene: camera shake on the camera, the foam and
    /// ripple particle systems for the bobber, and the HUD motions (card pop, coin count-up, flash).
    /// Everything is built here so Rebuild Scenes reproduces it.
    /// </summary>
    [InitializeOnLoad]
    public static class FxSetup
    {
        /// <summary>Particles sit above the water tiles but under the HUD.</summary>
        const int ParticleSortingOrder = 6;

        static FxSetup()
        {
            SceneHooks.Register("fx", game: InstallGame, order: 51);
        }

        static void InstallGame(GameSceneContext ctx)
        {
            // Camera shake rides on the camera, after CameraFollow (execution order 100).
            if (ctx.Camera != null && ctx.Camera.GetComponent<CameraShake>() == null)
                ctx.Camera.gameObject.AddComponent<CameraShake>();

            // Water particles.
            var fxRoot = new GameObject("WaterFX");
            var water = fxRoot.AddComponent<WaterFX>();
            water.bobber = ctx.Bobber;
            water.fishing = ctx.Fishing;
            water.splash = BuildSplash(fxRoot.transform);
            water.ripple = BuildRipple(fxRoot.transform);

            // HUD juice.
            if (ctx.Canvas != null)
            {
                var juice = ctx.Canvas.gameObject.AddComponent<UIJuice>();
                juice.flash = BuildFlash(ctx.Canvas);
                juice.catchCard = ctx.Canvas.Find("CatchCard") as RectTransform;
                juice.biteAlert = ctx.Canvas.Find("BiteAlert") as RectTransform;
                var coins = ctx.Canvas.Find("HUD/CoinsLabel");
                if (coins != null) juice.coinsLabel = coins.GetComponent<Text>();
            }
        }

        static Material ParticleMaterial() =>
            AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

        /// <summary>White foam pixels thrown up and pulled back down.</summary>
        static ParticleSystem BuildSplash(Transform parent)
        {
            var go = new GameObject("Splash");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(1f / 16f, 2f / 16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.98f, 1f), new Color(0.75f, 0.92f, 1f));
            main.gravityModifier = 2.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;
            main.startRotation = 0f;

            var emission = ps.emission;
            emission.enabled = false;   // WaterFX calls Emit()

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.06f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // cone axis up

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ConfigureRenderer(ps);
            return ps;
        }

        /// <summary>A single ring that grows and fades.</summary>
        static ParticleSystem BuildRipple(Transform parent)
        {
            var go = new GameObject("Ripple");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 0f;
            main.startSize = 1f;          // scaled by size-over-lifetime below
            main.startColor = new Color(0.95f, 1f, 1f, 0.8f);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 16;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.18f, 1f, 0.9f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ConfigureRenderer(ps);
            return ps;
        }

        static void ConfigureRenderer(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = ParticleMaterial();
            r.sortingLayerName = "Default";
            r.sortingOrder = ParticleSortingOrder;
            r.alignment = ParticleSystemRenderSpace.View;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Full-screen image, transparent until a rare catch flashes it.</summary>
        static Image BuildFlash(RectTransform canvas)
        {
            var img = UIBuilder.MakeImage("ScreenFlash", canvas, new Color(1f, 1f, 1f, 0f));
            UIBuilder.Stretch(img.rectTransform);
            img.raycastTarget = false;
            img.transform.SetAsLastSibling();
            return img;
        }
    }
}
