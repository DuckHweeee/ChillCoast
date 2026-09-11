using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectBootstrap
{
    /// <summary>
    /// Installs the daily weather: the manager and light modifier on Systems, the rain particle
    /// system on the camera and the small HUD label under the clock.
    /// </summary>
    [InitializeOnLoad]
    static class WeatherSetup
    {
        const string ParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
        const string FallbackMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        static WeatherSetup() { SceneHooks.Register("weather", game: Install, order: 220); }

        static void Install(GameSceneContext ctx)
        {
            var weather = ctx.Systems.AddComponent<WeatherManager>();
            weather.rain = BuildRain(ctx.Camera);

            var modifier = ctx.Systems.AddComponent<WeatherLightModifier>();
            modifier.globalLight = ctx.Time != null ? ctx.Time.globalLight : null;
            modifier.weather = weather;
            if (modifier.globalLight == null) Debug.LogWarning("[WeatherSetup] TimeOfDay has no global light; weather dimming disabled.");

            BuildHudLabel(ctx);
        }

        /// <summary>Thin light-blue streaks spawned in a strip above the view, falling straight down in world space.</summary>
        static ParticleSystem BuildRain(Camera camera)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(camera.transform, false);
            // Above the top of the 480x270 view (8.4 units), in front of the world sprites.
            go.transform.localPosition = new Vector3(0f, 11f, 9f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = 1.7f;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = 1f / 16f;
            main.startSizeY = 3f / 16f;
            main.startSizeZ = 1f / 16f;
            main.startColor = new Color(0.78f, 0.9f, 1f, 0.55f);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 0.5f, 0.1f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-14f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = 100;
            var material = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterial)
                        ?? AssetDatabase.LoadAssetAtPath<Material>(FallbackMaterial);
            if (material != null) renderer.sharedMaterial = material;
            else Debug.LogWarning("[WeatherSetup] URP particle material not found; rain uses the renderer default.");

            return ps;
        }

        static void BuildHudLabel(GameSceneContext ctx)
        {
            var hud = ctx.Canvas.Find("HUD") as RectTransform ?? ctx.Canvas;
            var label = UIBuilder.MakeText("WeatherLabel", hud, "Trời: Nắng", 20, UIBuilder.Foam, TextAnchor.UpperRight);
            UIBuilder.Place(label.rectTransform, UIBuilder.TopRight, UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16f, -90f), new Vector2(260f, 22f));
            UIBuilder.AddShadow(label);

            var hudLabel = label.gameObject.AddComponent<WeatherHudLabel>();
            hudLabel.label = label;
        }
    }
}
