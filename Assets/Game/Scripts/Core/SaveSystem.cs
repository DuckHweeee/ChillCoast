using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChillCoast
{
    [Serializable]
    public class SaveData
    {
        /// <summary>Bump when fields are added. v1: no boat state (the boat stays at its spawn).</summary>
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int coins;
        public int rodLevel, boatLevel, baitLevel;
        public int day;
        public float timeOfDay;
        public float playerX, playerY;

        // v2 — the boat is wherever it was left, and the player may still be sitting in it.
        public bool aboard;
        public float boatX, boatY;
        public int boatHeading;

        /// <summary>True when the file carries boat state worth restoring.</summary>
        public bool HasBoatState => version >= 2;
        public List<CaughtFish> hold = new List<CaughtFish>();
        public List<string> discovered = new List<string>();

        /// <summary>Per-feature state, keyed by ISaveModule.SaveKey.</summary>
        public List<SaveBlob> modules = new List<SaveBlob>();

        public string GetBlob(string key)
        {
            foreach (var b in modules) if (b.key == key) return b.json;
            return null;
        }

        public void SetBlob(string key, string json)
        {
            for (int i = 0; i < modules.Count; i++)
                if (modules[i].key == key) { modules[i] = new SaveBlob { key = key, json = json }; return; }
            modules.Add(new SaveBlob { key = key, json = json });
        }
    }

    [Serializable]
    public struct SaveBlob
    {
        public string key;
        public string json;
    }

    public static class SaveSystem
    {
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "chillcoast.save.json");

        public static bool HasSave => File.Exists(Path);

        public static void Write(SaveData data)
        {
            try
            {
                File.WriteAllText(Path, JsonUtility.ToJson(data, true));
                Debug.Log($"[SaveSystem] Saved to {Path}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Save failed: {e.Message}");
            }
        }

        public static SaveData Read()
        {
            if (!HasSave) return null;
            try
            {
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(Path));
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Load failed: {e.Message}");
                return null;
            }
        }

        public static void Delete()
        {
            if (HasSave) File.Delete(Path);
        }
    }
}
