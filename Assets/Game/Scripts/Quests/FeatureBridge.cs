using System;
using System.Reflection;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Loose coupling to modules other teams own (audio for now). Everything is resolved by name
    /// and guarded, so this code compiles and runs whether or not those classes exist yet.
    /// </summary>
    public static class FeatureBridge
    {
        static bool _audioResolved;
        static MethodInfo _audioPlay;

        /// <summary>Plays a one-shot through ChillCoast.AudioManager.Play(string) when that class exists.</summary>
        public static void PlaySfx(string id)
        {
            if (!_audioResolved)
            {
                _audioResolved = true;
                try
                {
                    var type = Type.GetType("ChillCoast.AudioManager");
                    if (type == null)
                    {
                        // Different assembly (asmdef) — scan what is loaded.
                        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                        {
                            type = asm.GetType("ChillCoast.AudioManager");
                            if (type != null) break;
                        }
                    }
                    if (type != null)
                        _audioPlay = type.GetMethod("Play", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                }
                catch (Exception e) { Debug.LogWarning($"[FeatureBridge] audio lookup failed: {e.Message}"); }
            }

            if (_audioPlay == null) return;
            try { _audioPlay.Invoke(null, new object[] { id }); }
            catch (Exception e) { Debug.LogWarning($"[FeatureBridge] sfx '{id}' failed: {e.Message}"); }
        }
    }
}
