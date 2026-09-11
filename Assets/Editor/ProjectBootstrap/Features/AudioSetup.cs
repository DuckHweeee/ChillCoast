using System;
using System.Collections.Generic;
using System.IO;
using ChillCoast;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Synthesises every sound the game uses (cozy chiptune, deterministic) into Assets/Game/Audio and
    /// installs the AudioManager into both scenes. There are no audio assets in the art packs, so the
    /// clips are generated: 16-bit mono 44.1 kHz WAV, all from a fixed seed.
    ///
    /// Live-Editor entry point: ProjectBootstrap.AudioSetup.GenerateClips()
    /// </summary>
    [InitializeOnLoad]
    public static class AudioSetup
    {
        public const string AudioFolder = "Assets/Game/Audio";
        const int SR = 44100;

        /// <summary>Runtime id → generated file names (without extension). Several files = random variants.</summary>
        public static readonly (string id, string[] files)[] Registry =
        {
            ("sfx_cast",         new[] { "sfx_cast" }),
            ("sfx_splash",       new[] { "sfx_splash" }),
            ("sfx_bite",         new[] { "sfx_bite" }),
            ("sfx_tap_hit",      new[] { "sfx_tap_hit" }),
            ("sfx_tap_perfect",  new[] { "sfx_tap_perfect" }),
            ("sfx_tap_miss",     new[] { "sfx_tap_miss" }),
            ("sfx_catch",        new[] { "sfx_catch" }),
            ("sfx_catch_rare",   new[] { "sfx_catch_rare" }),
            ("sfx_fail",         new[] { "sfx_fail" }),
            ("sfx_coin",         new[] { "sfx_coin" }),
            ("sfx_buy",          new[] { "sfx_buy" }),
            ("sfx_denied",       new[] { "sfx_denied" }),
            ("sfx_ui_open",      new[] { "sfx_ui_open" }),
            ("sfx_ui_close",     new[] { "sfx_ui_close" }),
            ("sfx_board",        new[] { "sfx_board" }),
            ("sfx_step",         new[] { "sfx_step_1", "sfx_step_2", "sfx_step_3" }),
            ("sfx_quest_done",   new[] { "sfx_quest_done" }),
            ("sfx_achievement",  new[] { "sfx_achievement" }),
            ("sfx_page",         new[] { "sfx_page" }),
            ("amb_waves",        new[] { "amb_waves" }),
            ("amb_night",        new[] { "amb_night" }),
            ("mus_day",          new[] { "mus_day" }),
            ("mus_night",        new[] { "mus_night" }),
        };

        static AudioSetup()
        {
            SceneHooks.Register("audio", game: InstallGame, menu: InstallMenu, order: 50);
        }

        // ================================================================== installers

        static void InstallGame(GameSceneContext ctx)
        {
            EnsureClips();
            var manager = BuildManager();
            manager.transform.SetParent(null, false);
            manager.musicCrossfade = 2.5f;
        }

        static void InstallMenu(MenuSceneContext ctx)
        {
            EnsureClips();
            BuildManager();
        }

        static AudioManager BuildManager()
        {
            var go = new GameObject("AudioManager");
            var manager = go.AddComponent<AudioManager>();
            manager.clips = new List<AudioManager.Entry>();
            foreach (var (id, files) in Registry)
            {
                var variants = new List<AudioClip>();
                foreach (var f in files)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{f}.wav");
                    if (clip != null) variants.Add(clip);
                    else Debug.LogWarning($"[AudioSetup] clip missing: {f}.wav");
                }
                manager.clips.Add(new AudioManager.Entry { id = id, variants = variants.ToArray() });
            }
            return manager;
        }

        /// <summary>Generates the clips if any are absent so a fresh Rebuild never ends up silent.</summary>
        public static void EnsureClips()
        {
            foreach (var (_, files) in Registry)
                foreach (var f in files)
                    if (AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{f}.wav") == null)
                    {
                        GenerateClips();
                        return;
                    }
        }

        // ================================================================== generation

        [MenuItem("Chill Coast/Generate Audio")]
        public static void GenerateClips()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(AudioFolder)) AssetDatabase.CreateFolder("Assets/Game", "Audio");

            var made = new List<(string name, bool loop)>();
            void Sfx(string name, Buf b, float peakDb = -6f) { b.Normalize(peakDb); Save(name, b); made.Add((name, false)); }
            void Loop(string name, Buf b, float peakDb) { b.Normalize(peakDb); Save(name, b); made.Add((name, true)); }

            try
            {
                AssetDatabase.StartAssetEditing();

                Sfx("sfx_cast", Cast());
                Sfx("sfx_splash", Splash());
                Sfx("sfx_bite", Bite());
                Sfx("sfx_tap_hit", TapHit());
                Sfx("sfx_tap_perfect", TapPerfect());
                Sfx("sfx_tap_miss", TapMiss());
                Sfx("sfx_catch", Catch());
                Sfx("sfx_catch_rare", CatchRare());
                Sfx("sfx_fail", Fail(), -9f);
                Sfx("sfx_coin", Coin());
                Sfx("sfx_buy", Buy());
                Sfx("sfx_denied", Denied(), -10f);
                Sfx("sfx_ui_open", UiPop(true));
                Sfx("sfx_ui_close", UiPop(false));
                Sfx("sfx_board", Board());
                Sfx("sfx_step_1", Step(1), -12f);
                Sfx("sfx_step_2", Step(2), -12f);
                Sfx("sfx_step_3", Step(3), -12f);
                Sfx("sfx_quest_done", QuestDone());
                Sfx("sfx_achievement", Achievement());
                Sfx("sfx_page", Page(), -9f);

                Loop("amb_waves", Waves(), -15f);
                Loop("amb_night", Night(), -22f);
                Loop("mus_day", MusicDay(), -12f);
                Loop("mus_night", MusicNight(), -12f);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            foreach (var (name, loop) in made) ConfigureImport(name, loop);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AudioSetup] Generated {made.Count} clips in {AudioFolder}.");
        }

        static void Save(string name, Buf b)
        {
            var path = Path.Combine(Application.dataPath, "Game/Audio", name + ".wav");
            WriteWav(path, b.d, b.n);
        }

        static void ConfigureImport(string name, bool loop)
        {
            string path = $"{AudioFolder}/{name}.wav";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogWarning($"[AudioSetup] no importer for {path}"); return; }

            var s = importer.defaultSampleSettings;
            bool music = name.StartsWith("mus_");
            s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = 0.7f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.ambisonic = false;
            importer.SaveAndReimport();
        }

        // ================================================================== SFX recipes

        // Note numbers are MIDI (69 = A4 = 440 Hz).
        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        static Buf Cast()
        {
            var b = new Buf(0.3f);
            // A short whoosh: noise whose brightness rises then falls, with a hint of pitch.
            b.Noise(0f, 0.25f, 0.9f, lpfStart: 500f, lpfEnd: 3200f, attack: 0.06f, curve: 1.6f);
            b.Tone(Wave.Triangle, 300f, 0f, 0.2f, 0.12f, attack: 0.04f, release: 0.06f, freqEnd: 900f, lpf: 1500f);
            return b;
        }

        static Buf Splash()
        {
            var b = new Buf(0.5f);
            b.Tone(Wave.Sine, 170f, 0f, 0.12f, 0.6f, attack: 0.004f, release: 0.08f, freqEnd: 55f);
            b.Noise(0.01f, 0.36f, 0.7f, lpfStart: 2800f, lpfEnd: 900f, attack: 0.008f, curve: 2.2f);
            b.Noise(0.05f, 0.2f, 0.25f, lpfStart: 5000f, lpfEnd: 2000f, attack: 0.01f, curve: 1.5f);
            return b;
        }

        static Buf Bite()
        {
            var b = new Buf(0.45f);
            b.Tone(Wave.Square, Hz(88), 0f, 0.07f, 0.35f, attack: 0.003f, release: 0.05f, decay: 6f, lpf: 6000f);
            b.Tone(Wave.Square, Hz(95), 0.09f, 0.16f, 0.35f, attack: 0.003f, release: 0.12f, decay: 5f, lpf: 6000f);
            b.Tone(Wave.Sine, Hz(107), 0.09f, 0.1f, 0.12f, attack: 0.003f, release: 0.1f, decay: 8f);
            return b;
        }

        static Buf TapHit()
        {
            var b = new Buf(0.12f);
            b.Tone(Wave.Triangle, 880f, 0f, 0.035f, 0.5f, attack: 0.002f, release: 0.04f, decay: 20f);
            return b;
        }

        static Buf TapPerfect()
        {
            var b = new Buf(0.18f);
            b.Tone(Wave.Triangle, 1320f, 0f, 0.03f, 0.45f, attack: 0.002f, release: 0.03f, decay: 18f);
            b.Tone(Wave.Triangle, 1760f, 0.04f, 0.05f, 0.45f, attack: 0.002f, release: 0.06f, decay: 14f);
            b.Tone(Wave.Sine, 2640f, 0.04f, 0.04f, 0.15f, attack: 0.002f, release: 0.05f, decay: 20f);
            return b;
        }

        static Buf TapMiss()
        {
            var b = new Buf(0.2f);
            b.Tone(Wave.Sine, 130f, 0f, 0.1f, 0.6f, attack: 0.003f, release: 0.06f, freqEnd: 65f, decay: 12f);
            b.Noise(0f, 0.06f, 0.2f, lpfStart: 700f, lpfEnd: 250f, attack: 0.002f, curve: 2.5f);
            return b;
        }

        static Buf Catch()
        {
            var b = new Buf(0.75f);
            int[] notes = { 72, 76, 79, 84 };
            float t = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                float dur = last ? 0.3f : 0.09f;
                b.Tone(Wave.Pulse25, Hz(notes[i]), t, dur, 0.3f, attack: 0.004f, release: last ? 0.2f : 0.03f, decay: last ? 3f : 5f, lpf: 4500f, vibrato: last ? 0.006f : 0f);
                b.Tone(Wave.Triangle, Hz(notes[i] - 12), t, dur, 0.18f, attack: 0.004f, release: last ? 0.2f : 0.03f, decay: 4f, lpf: 2500f);
                t += 0.1f;
            }
            return b;
        }

        static Buf CatchRare()
        {
            var b = new Buf(1.6f);
            int[] notes = { 72, 76, 79, 84, 83, 84, 88 };
            float[] lens = { 0.09f, 0.09f, 0.09f, 0.18f, 0.09f, 0.09f, 0.5f };
            float t = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                b.Tone(Wave.Pulse25, Hz(notes[i]), t, lens[i], 0.28f, attack: 0.004f, release: last ? 0.35f : 0.04f, decay: last ? 2f : 4f, lpf: 5000f, vibrato: last ? 0.007f : 0f);
                b.Tone(Wave.Triangle, Hz(notes[i] - 12), t, lens[i], 0.16f, attack: 0.004f, release: last ? 0.35f : 0.04f, decay: 3f, lpf: 2500f);
                t += lens[i] + 0.02f;
            }
            // Closing chord shimmer under the held note.
            float chordAt = t - 0.52f;
            foreach (var n in new[] { 60, 64, 67 })
                b.Tone(Wave.Sine, Hz(n), chordAt, 0.5f, 0.12f, attack: 0.05f, release: 0.35f, decay: 1.5f);
            b.Noise(chordAt, 0.25f, 0.06f, lpfStart: 6000f, lpfEnd: 1500f, attack: 0.02f, curve: 1.5f);
            return b;
        }

        static Buf Fail()
        {
            var b = new Buf(0.75f);
            // Two sagging "wah"s, the second lower — the classic disappointed slide.
            b.Tone(Wave.Square, Hz(69), 0f, 0.22f, 0.3f, attack: 0.01f, release: 0.05f, freqEnd: Hz(65), lpf: 1400f, vibrato: 0.012f);
            b.Tone(Wave.Square, Hz(65), 0.26f, 0.32f, 0.3f, attack: 0.01f, release: 0.12f, freqEnd: Hz(57), lpf: 1200f, vibrato: 0.015f, decay: 2f);
            return b;
        }

        static Buf Coin()
        {
            var b = new Buf(0.6f);
            float t = 0f;
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Pow(2f, i * 2f / 12f);   // each clink a whole tone higher
                b.Tone(Wave.Square, 1976f * k, t, 0.05f, 0.22f, attack: 0.002f, release: 0.02f, decay: 6f, lpf: 7000f);
                b.Tone(Wave.Square, 2637f * k, t + 0.05f, 0.14f, 0.22f, attack: 0.002f, release: 0.1f, decay: 8f, lpf: 7000f);
                t += 0.13f;
            }
            return b;
        }

        static Buf Buy()
        {
            var b = new Buf(0.7f);
            int[] notes = { 79, 84, 88 };
            float t = 0f;
            foreach (var n in notes)
            {
                b.Tone(Wave.Triangle, Hz(n), t, 0.12f, 0.35f, attack: 0.003f, release: 0.1f, decay: 5f);
                b.Tone(Wave.Sine, Hz(n + 12), t, 0.1f, 0.1f, attack: 0.003f, release: 0.1f, decay: 8f);
                t += 0.07f;
            }
            b.Tone(Wave.Sine, Hz(96), 0.24f, 0.3f, 0.12f, attack: 0.01f, release: 0.2f, decay: 4f, vibrato: 0.01f);
            return b;
        }

        static Buf Denied()
        {
            var b = new Buf(0.32f);
            b.Tone(Wave.Square, 110f, 0f, 0.09f, 0.3f, attack: 0.004f, release: 0.02f, lpf: 900f);
            b.Tone(Wave.Square, 104f, 0.13f, 0.12f, 0.3f, attack: 0.004f, release: 0.04f, lpf: 900f);
            return b;
        }

        static Buf UiPop(bool open)
        {
            var b = new Buf(0.14f);
            float from = open ? 320f : 640f, to = open ? 640f : 320f;
            b.Tone(Wave.Sine, from, 0f, 0.05f, 0.5f, attack: 0.003f, release: 0.05f, freqEnd: to, decay: 10f);
            b.Noise(0f, 0.02f, 0.08f, lpfStart: 3000f, lpfEnd: 800f, attack: 0.002f, curve: 2f);
            return b;
        }

        static Buf Board()
        {
            var b = new Buf(0.55f);
            // Wood creak: a low buzzy tone bending upward with a wobble, under a soft knock.
            b.Tone(Wave.Saw, 82f, 0.02f, 0.3f, 0.35f, attack: 0.05f, release: 0.12f, freqEnd: 128f, lpf: 700f, vibrato: 0.05f, vibratoHz: 11f);
            b.Tone(Wave.Sine, 120f, 0f, 0.08f, 0.35f, attack: 0.003f, release: 0.06f, freqEnd: 60f, decay: 14f);
            b.Noise(0f, 0.12f, 0.15f, lpfStart: 1200f, lpfEnd: 300f, attack: 0.003f, curve: 2.5f);
            return b;
        }

        static Buf Step(int variant)
        {
            var b = new Buf(0.12f);
            float cutoff = 650f + variant * 120f;
            float thump = 95f + variant * 12f;
            b.Noise(0f, 0.06f, 0.5f, lpfStart: cutoff, lpfEnd: cutoff * 0.4f, attack: 0.003f, curve: 2.5f);
            b.Tone(Wave.Sine, thump, 0f, 0.05f, 0.3f, attack: 0.003f, release: 0.03f, freqEnd: thump * 0.6f, decay: 25f);
            return b;
        }

        static Buf QuestDone()
        {
            var b = new Buf(1.1f);
            int[] notes = { 79, 84, 88, 91 };
            float[] lens = { 0.1f, 0.1f, 0.1f, 0.45f };
            float t = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                b.Tone(Wave.Square, Hz(notes[i]), t, lens[i], 0.24f, attack: 0.004f, release: last ? 0.3f : 0.03f, decay: last ? 2f : 4f, lpf: 4000f, vibrato: last ? 0.006f : 0f);
                b.Tone(Wave.Pulse25, Hz(notes[i] - 5), t, lens[i], 0.14f, attack: 0.004f, release: last ? 0.3f : 0.03f, decay: 3f, lpf: 3000f);
                t += lens[i] + 0.02f;
            }
            return b;
        }

        static Buf Achievement()
        {
            var b = new Buf(1.4f);
            int[] notes = { 72, 77, 81, 84, 81, 84 };
            float[] lens = { 0.12f, 0.12f, 0.12f, 0.2f, 0.08f, 0.5f };
            float t = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                b.Tone(Wave.Pulse25, Hz(notes[i]), t, lens[i], 0.26f, attack: 0.004f, release: last ? 0.35f : 0.03f, decay: last ? 2f : 4f, lpf: 4500f, vibrato: last ? 0.007f : 0f);
                b.Tone(Wave.Triangle, Hz(notes[i] - 12), t, lens[i], 0.16f, attack: 0.004f, release: last ? 0.35f : 0.03f, decay: 3f, lpf: 2500f);
                t += lens[i] + 0.01f;
            }
            foreach (var n in new[] { 65, 69, 72 })
                b.Tone(Wave.Sine, Hz(n), t - 0.5f, 0.5f, 0.1f, attack: 0.05f, release: 0.35f, decay: 1.5f);
            return b;
        }

        static Buf Page()
        {
            var b = new Buf(0.2f);
            b.Noise(0f, 0.14f, 0.8f, lpfStart: 4500f, lpfEnd: 900f, attack: 0.03f, curve: 1.8f);
            b.Noise(0.06f, 0.06f, 0.3f, lpfStart: 2500f, lpfEnd: 1200f, attack: 0.01f, curve: 2f);
            return b;
        }

        // ================================================================== ambience

        static Buf Waves()
        {
            const float len = 6f, tail = 0.6f;
            var raw = new Buf(len + tail);
            var rng = new System.Random(7);
            int n = raw.n;

            // Two noise beds: a constant low rumble and a brighter wash that swells with the surf.
            float rumble = 0f, wash = 0f;
            float aRumble = Buf.LpfCoef(260f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                rumble += aRumble * (white - rumble);

                // Swell periods divide the loop length so the envelope itself is seamless.
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / len) * 0.7f
                              + 0.3f * Mathf.Sin(2f * Mathf.PI * 2f * t / len + 1.3f);
                swell = Mathf.Clamp01(swell);
                float cutoff = Mathf.Lerp(500f, 1900f, swell);
                wash += Buf.LpfCoef(cutoff) * (white - wash);

                raw.d[i] = rumble * 0.9f + wash * (0.15f + 0.85f * swell) * 0.55f;
            }
            return raw.FoldTail(len, tail);
        }

        static Buf Night()
        {
            const float len = 8f, tail = 0.4f;
            var raw = new Buf(len + tail);
            var rng = new System.Random(11);

            // A few crickets, each with its own pitch, trill rate and rhythm.
            (float hz, float trillHz, float period, float chirpLen, float phase, float amp)[] crickets =
            {
                (4200f, 38f, 0.62f, 0.16f, 0.00f, 0.55f),
                (3850f, 31f, 0.91f, 0.22f, 0.37f, 0.40f),
                (4600f, 44f, 1.37f, 0.12f, 0.80f, 0.30f),
            };
            foreach (var c in crickets)
            {
                for (float t = c.phase; t < len + tail; t += c.period)
                {
                    // Occasionally skip a chirp so the rhythm breathes.
                    if (rng.NextDouble() < 0.18) continue;
                    raw.Chirp(c.hz * (1f + (float)(rng.NextDouble() - 0.5) * 0.02f), c.trillHz, t, c.chirpLen, c.amp);
                }
            }
            // Barely-there night air.
            raw.Noise(0f, len + tail, 0.05f, lpfStart: 400f, lpfEnd: 400f, attack: 0.5f, curve: 0f);
            return raw.FoldTail(len, tail);
        }

        // ================================================================== music

        static readonly int[][] DayMelody =
        {
            new[] { 76, 0, 79, 0, 81, 79, 76, 0 },   // C
            new[] { 74, 0, 71, 0, 74, 0, 79, 0 },    // G
            new[] { 76, 0, 72, 0, 69, 0, 72, 74 },   // Am
            new[] { 76, 0, 77, 0, 81, 0, 79, 0 },    // F
            new[] { 79, 0, 76, 0, 72, 0, 76, 79 },   // C
            new[] { 81, 0, 79, 0, 74, 0, 71, 74 },   // G
            new[] { 72, 0, 76, 0, 81, 0, 79, 76 },   // Am
            new[] { 77, 0, 76, 0, 74, 0, 72, 0 },    // F
        };

        static readonly int[][] DayChords =
        {
            new[] { 60, 64, 67 }, new[] { 59, 62, 67 }, new[] { 60, 64, 69 }, new[] { 60, 65, 69 },
            new[] { 60, 64, 67 }, new[] { 59, 62, 67 }, new[] { 60, 64, 69 }, new[] { 60, 65, 69 },
        };
        static readonly int[] DayRoots = { 48, 43, 45, 41, 48, 43, 45, 41 };

        static Buf MusicDay()
        {
            const float bpm = 76f;
            const int bars = 8;
            float beat = 60f / bpm, bar = beat * 4f;
            var b = new Buf(bar * bars, exactSamples: Mathf.RoundToInt(bar * bars * SR));
            b.Wrap = true;   // note tails spill into the loop start so the seam is inaudible
            var rng = new System.Random(3);

            for (int i = 0; i < bars; i++)
            {
                float t0 = i * bar;
                int[] mel = DayMelody[i];

                // Lead + a soft dotted-eighth echo.
                for (int s = 0; s < 8; s++)
                {
                    if (mel[s] == 0) continue;
                    int hold = 1;
                    while (s + hold < 8 && mel[s + hold] == 0 && hold < 3) hold++;
                    float start = t0 + s * beat * 0.5f;
                    float dur = hold * beat * 0.5f - 0.03f;
                    float f = Hz(mel[s]);
                    b.Tone(Wave.Pulse25, f, start, dur, 0.17f, attack: 0.006f, release: 0.08f, decay: 1.8f, lpf: 2300f, vibrato: 0.004f);
                    b.Tone(Wave.Triangle, f, start + beat * 0.75f, dur * 0.8f, 0.05f, attack: 0.01f, release: 0.1f, decay: 2.5f, lpf: 1600f);
                }

                // Chord pad: soft narrow pulse, slow swell.
                foreach (var n in DayChords[i])
                    b.Tone(Wave.Pulse12, Hz(n), t0 + 0.02f, bar - 0.35f, 0.05f, attack: 0.3f, release: 0.35f, lpf: 1100f);

                // Bass: root, root, fifth, root, octave.
                int root = DayRoots[i];
                b.Tone(Wave.Triangle, Hz(root), t0, beat * 0.9f, 0.24f, attack: 0.005f, release: 0.05f, lpf: 600f);
                b.Tone(Wave.Triangle, Hz(root), t0 + beat * 1.5f, beat * 0.4f, 0.2f, attack: 0.005f, release: 0.05f, lpf: 600f);
                b.Tone(Wave.Triangle, Hz(root + 7), t0 + beat * 2f, beat * 0.9f, 0.22f, attack: 0.005f, release: 0.05f, lpf: 600f);
                b.Tone(Wave.Triangle, Hz(root), t0 + beat * 3f, beat * 0.4f, 0.2f, attack: 0.005f, release: 0.05f, lpf: 600f);
                b.Tone(Wave.Triangle, Hz(root + 12), t0 + beat * 3.5f, beat * 0.4f, 0.16f, attack: 0.005f, release: 0.05f, lpf: 700f);

                // Lo-fi drums: kick 1 & 3 (+ the odd "and"), soft snare 2 & 4, quiet hats.
                b.Kick(t0, 0.5f);
                b.Kick(t0 + beat * 2f, 0.45f);
                if (i % 2 == 1) b.Kick(t0 + beat * 2.5f, 0.3f);
                b.Snare(t0 + beat, 0.16f);
                b.Snare(t0 + beat * 3f, 0.16f);
                for (int e = 0; e < 8; e++)
                {
                    float amp = (e % 2 == 1) ? 0.07f : 0.045f;
                    amp *= 0.9f + (float)rng.NextDouble() * 0.2f;
                    b.Hat(t0 + e * beat * 0.5f, e == 7 && i % 4 == 3 ? 0.09f : 0.03f, amp);
                }
            }

            b.Lowpass(6500f);
            return b;
        }

        static readonly int[][] NightChords =
        {
            new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 60, 64, 67 }, new[] { 55, 59, 62 },
            new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 60, 64, 67 }, new[] { 55, 59, 62 },
        };
        static readonly int[] NightRoots = { 45, 41, 48, 43, 45, 41, 48, 43 };

        // (bar, beat, midi, beats)
        static readonly (int bar, float beat, int midi, float len)[] NightMelody =
        {
            (0, 0f, 76, 2f), (0, 2.5f, 72, 1.5f),
            (1, 0.5f, 69, 2f),
            (2, 0f, 79, 1f), (2, 1.5f, 76, 1.5f), (2, 3f, 74, 1f),
            (3, 0f, 74, 2.5f),
            (4, 0f, 81, 1.5f), (4, 2f, 79, 0.75f), (4, 3f, 76, 1f),
            (5, 0.5f, 72, 2f), (5, 3f, 69, 1f),
            (6, 0f, 76, 1f), (6, 1f, 79, 2f),
            (7, 0f, 74, 2f), (7, 2.5f, 71, 1.5f),
        };

        static Buf MusicNight()
        {
            const float bpm = 64f;
            const int bars = 8;
            float beat = 60f / bpm, bar = beat * 4f;
            var b = new Buf(bar * bars, exactSamples: Mathf.RoundToInt(bar * bars * SR));
            b.Wrap = true;

            for (int i = 0; i < bars; i++)
            {
                float t0 = i * bar;

                // Sine pads with a gentle detuned shimmer.
                foreach (var n in NightChords[i])
                {
                    float f = Hz(n);
                    b.Tone(Wave.Sine, f, t0, bar - 0.4f, 0.11f, attack: 1.1f, release: 1.2f);
                    b.Tone(Wave.Sine, f * 1.003f, t0 + 0.1f, bar - 0.5f, 0.06f, attack: 1.3f, release: 1.2f);
                }
                b.Tone(Wave.Triangle, Hz(NightRoots[i]), t0, bar * 0.75f, 0.2f, attack: 0.05f, release: 0.6f, lpf: 420f);

                // Heartbeat-soft kick and a tick on beat three.
                b.Kick(t0, 0.28f, low: true);
                b.Hat(t0 + beat * 2f, 0.02f, 0.035f);
            }

            foreach (var (barIdx, beatPos, midi, len) in NightMelody)
            {
                float start = barIdx * bar + beatPos * beat;
                b.Tone(Wave.Triangle, Hz(midi), start, len * beat - 0.05f, 0.13f, attack: 0.03f, release: 0.45f, decay: 0.6f, lpf: 1800f, vibrato: 0.008f, vibratoHz: 4.5f);
                b.Tone(Wave.Sine, Hz(midi + 12), start, len * beat - 0.05f, 0.03f, attack: 0.05f, release: 0.45f, decay: 0.8f);
            }

            b.Lowpass(5000f);
            return b;
        }

        // ================================================================== tiny synth

        enum Wave { Sine, Square, Pulse25, Pulse12, Triangle, Saw }

        /// <summary>A float sample buffer with additive drawing helpers. Deterministic: one seeded RNG.</summary>
        sealed class Buf
        {
            public readonly float[] d;
            public readonly int n;
            public bool Wrap;
            readonly System.Random _rng = new System.Random(1234);

            public Buf(float seconds, int exactSamples = -1)
            {
                n = exactSamples > 0 ? exactSamples : Mathf.CeilToInt(seconds * SR);
                d = new float[n];
            }

            public static float LpfCoef(float cutoff) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SR);

            void Add(int i, float v)
            {
                if (Wrap) { i %= n; if (i < 0) i += n; d[i] += v; }
                else if (i >= 0 && i < n) d[i] += v;
            }

            static float Osc(Wave w, float phase)
            {
                switch (w)
                {
                    case Wave.Sine: return Mathf.Sin(phase * 2f * Mathf.PI);
                    case Wave.Square: return phase < 0.5f ? 1f : -1f;
                    case Wave.Pulse25: return phase < 0.25f ? 1f : -1f;
                    case Wave.Pulse12: return phase < 0.125f ? 1f : -1f;
                    case Wave.Triangle: return 4f * Mathf.Abs(phase - 0.5f) - 1f;
                    default: return 2f * phase - 1f;
                }
            }

            /// <summary>Adds one note. Envelope: linear attack, optional exponential decay, linear release after dur.</summary>
            public void Tone(Wave w, float freq, float start, float dur, float amp,
                             float attack = 0.005f, float release = 0.05f, float freqEnd = 0f, float decay = 0f,
                             float lpf = 0f, float vibrato = 0f, float vibratoHz = 5.5f)
            {
                int i0 = Mathf.RoundToInt(start * SR);
                int count = Mathf.CeilToInt((dur + release) * SR);
                float phase = 0f, y = 0f;
                float a = lpf > 0f ? LpfCoef(lpf) : 1f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)SR;
                    float env = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
                    if (t > dur) env *= Mathf.Clamp01(1f - (t - dur) / Mathf.Max(0.001f, release));
                    if (decay > 0f) env *= Mathf.Exp(-decay * t);

                    float f = freqEnd > 0f ? Mathf.Lerp(freq, freqEnd, Mathf.Clamp01(t / Mathf.Max(0.001f, dur))) : freq;
                    if (vibrato > 0f) f *= 1f + vibrato * Mathf.Sin(2f * Mathf.PI * vibratoHz * t);
                    phase += f / SR;
                    if (phase >= 1f) phase -= 1f;

                    float x = Osc(w, phase) * env * amp;
                    if (lpf > 0f) { y += a * (x - y); x = y; }
                    Add(i0 + i, x);
                }
            }

            /// <summary>Filtered noise burst. curve 0 = flat, larger = faster fade-out.</summary>
            public void Noise(float start, float dur, float amp, float lpfStart, float lpfEnd, float attack, float curve)
            {
                int i0 = Mathf.RoundToInt(start * SR);
                int count = Mathf.CeilToInt(dur * SR);
                float y = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)SR;
                    float k = t / dur;
                    float env = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
                    if (curve > 0f) env *= Mathf.Pow(1f - k, curve);
                    float white = (float)(_rng.NextDouble() * 2.0 - 1.0);
                    y += LpfCoef(Mathf.Lerp(lpfStart, lpfEnd, k)) * (white - y);
                    Add(i0 + i, y * env * amp);
                }
            }

            /// <summary>Cricket chirp: a high tone pulsed at the trill rate, fading in and out.</summary>
            public void Chirp(float hz, float trillHz, float start, float dur, float amp)
            {
                int i0 = Mathf.RoundToInt(start * SR);
                int count = Mathf.CeilToInt(dur * SR);
                float phase = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Sin(Mathf.PI * t / dur);
                    float trill = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * trillHz * t));
                    phase += hz / SR; if (phase >= 1f) phase -= 1f;
                    Add(i0 + i, Mathf.Sin(phase * 2f * Mathf.PI) * env * trill * amp);
                }
            }

            public void Kick(float start, float amp, bool low = false)
            {
                Tone(Wave.Sine, low ? 105f : 150f, start, 0.1f, amp, attack: 0.002f, release: 0.06f, freqEnd: low ? 38f : 45f, decay: 16f);
            }

            public void Snare(float start, float amp)
            {
                Noise(start, 0.14f, amp, lpfStart: 3800f, lpfEnd: 1500f, attack: 0.002f, curve: 2.4f);
                Tone(Wave.Sine, 190f, start, 0.06f, amp * 0.8f, attack: 0.002f, release: 0.04f, freqEnd: 120f, decay: 20f);
            }

            public void Hat(float start, float dur, float amp)
            {
                Noise(start, dur, amp, lpfStart: 9000f, lpfEnd: 6000f, attack: 0.001f, curve: 2f);
            }

            public void Lowpass(float cutoff)
            {
                float a = LpfCoef(cutoff), y = 0f;
                for (int i = 0; i < n; i++) { y += a * (d[i] - y); d[i] = y; }
            }

            /// <summary>Scales so the loudest sample sits at peakDb (dBFS).</summary>
            public void Normalize(float peakDb)
            {
                float peak = 0f;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
                if (peak < 1e-6f) return;
                float g = Mathf.Pow(10f, peakDb / 20f) / peak;
                for (int i = 0; i < n; i++) d[i] *= g;
            }

            /// <summary>
            /// Makes a seamless loop of length <paramref name="loopSeconds"/>: the extra tail after
            /// the loop point is equal-power crossfaded onto the head, then the buffer is truncated.
            /// </summary>
            public Buf FoldTail(float loopSeconds, float tailSeconds)
            {
                int loopN = Mathf.RoundToInt(loopSeconds * SR);
                int tailN = Mathf.Min(Mathf.RoundToInt(tailSeconds * SR), n - loopN);
                var outBuf = new Buf(loopSeconds, exactSamples: loopN);
                Array.Copy(d, outBuf.d, loopN);
                for (int i = 0; i < tailN; i++)
                {
                    float k = i / (float)tailN;               // 0 at loop start → 1
                    float head = Mathf.Sin(k * Mathf.PI * 0.5f);
                    float tail = Mathf.Cos(k * Mathf.PI * 0.5f);
                    outBuf.d[i] = d[i] * head + d[loopN + i] * tail;
                }
                return outBuf;
            }
        }

        // ================================================================== WAV

        static void WriteWav(string path, float[] samples, int count)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(fs))
            {
                int dataBytes = count * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                w.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);          // PCM
                w.Write((short)1);          // mono
                w.Write(SR);
                w.Write(SR * 2);            // byte rate
                w.Write((short)2);          // block align
                w.Write((short)16);         // bits
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);
                for (int i = 0; i < count; i++)
                {
                    float v = Mathf.Clamp(samples[i], -1f, 1f);
                    w.Write((short)Mathf.RoundToInt(v * 32767f));
                }
            }
        }
    }
}
