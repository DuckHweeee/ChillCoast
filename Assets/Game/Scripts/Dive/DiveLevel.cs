using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The pool's geometry (world units = tiles, surface at y = 0, floor below) plus the pieces the
    /// zone changes at runtime: the depth-tint bands, a sand or abyss floor, and how hard the
    /// emission layers glow down in the dark. Built once by DiveSceneBuilder; DiveManager calls
    /// <see cref="ApplyZone"/> when the dive starts.
    /// </summary>
    public class DiveLevel : MonoBehaviour
    {
        [Header("Bounds (tiles)")]
        public float halfWidth = 20f;
        public float surfaceY = 0f;
        public float floorY = -26f;

        [Header("Zone dressing")]
        public List<SpriteRenderer> tintBands = new List<SpriteRenderer>();
        public List<SpriteRenderer> decor = new List<SpriteRenderer>();
        [Tooltip("Emission layers built over the decor and the floor; ApplyZone sets how hard they glow.")]
        public List<DiveGlow> glows = new List<DiveGlow>();
        public GameObject sandFloor;
        public GameObject abyssFloor;
        public SpriteRenderer surfaceLine;
        public SpriteRenderer sky;

        /// <summary>How hard emission layers glow in this zone; runtime-spawned glows copy it.</summary>
        public float GlowScale { get; private set; } = 1f;

        public float Depth => surfaceY - floorY;
        public float MinX => -halfWidth + 0.6f;
        public float MaxX => halfWidth - 0.6f;
        public float MinY => floorY + 0.6f;
        public float MaxY => surfaceY + 0.4f;

        /// <summary>The y the diver counts as "at the surface".</summary>
        public float SurfaceBand => surfaceY - 1f;

        public Vector2 Clamp(Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, MinX, MaxX), Mathf.Clamp(p.y, MinY, MaxY));

        /// <summary>0 at the surface, 1 at the floor.</summary>
        public float DepthT(float y) => Mathf.Clamp01((surfaceY - y) / Depth);

        /// <summary>Tint the water for the zone and time of day; deep-sea islands get the abyss floor.</summary>
        public void ApplyZone(Zone zone, DayPhase phase)
        {
            Color top, bottom;
            switch (zone)
            {
                case Zone.Shallows: top = new Color(0.30f, 0.78f, 0.86f); bottom = new Color(0.08f, 0.36f, 0.55f); break;
                case Zone.Reef:     top = new Color(0.16f, 0.58f, 0.80f); bottom = new Color(0.04f, 0.18f, 0.40f); break;
                case Zone.DeepSea:  top = new Color(0.10f, 0.36f, 0.62f); bottom = new Color(0.02f, 0.05f, 0.16f); break;
                default:            top = new Color(0.36f, 0.80f, 0.84f); bottom = new Color(0.10f, 0.42f, 0.60f); break;
            }
            float night = phase == DayPhase.Night ? 0.55f : phase == DayPhase.Dusk || phase == DayPhase.Dawn ? 0.8f : 1f;

            int n = tintBands.Count;
            for (int i = 0; i < n; i++)
            {
                var band = tintBands[i];
                if (band == null) continue;
                float t = n <= 1 ? 0f : i / (float)(n - 1);
                band.color = Color.Lerp(top, bottom, t) * night;
            }
            if (sky != null) sky.color = Color.Lerp(new Color(0.16f, 0.20f, 0.36f), new Color(0.72f, 0.90f, 0.98f), night);
            if (surfaceLine != null) surfaceLine.color = new Color(0.9f, 1f, 1f, 0.85f) * night;

            bool abyss = zone == Zone.DeepSea;
            if (sandFloor != null) sandFloor.SetActive(!abyss);
            if (abyssFloor != null) abyssFloor.SetActive(abyss);

            // Decor darkens with the water, so what light there is down deep comes from the emission
            // layers rather than from art that never dims.
            foreach (var d in decor)
                if (d != null) d.color = Color.white * Mathf.Lerp(1f, 0.38f, DepthT(d.transform.position.y)) * night;

            // The glow is the other half of that trade: brighter the darker the zone and the hour.
            float glow = zone switch
            {
                Zone.DeepSea => 1.25f,
                Zone.Reef => 0.9f,
                _ => 0.6f,
            } * (phase == DayPhase.Night ? 1.35f : phase == DayPhase.Dusk || phase == DayPhase.Dawn ? 1.15f : 1f);
            GlowScale = glow;
            foreach (var g in glows)
            {
                if (g == null) continue;
                g.zoneScale = glow;
                g.Apply();
            }
        }
    }
}
