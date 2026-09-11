namespace ChillCoast
{
    /// <summary>
    /// A feature that owns some persistent state (quests, achievements, weather…). Register with
    /// <see cref="GameManager.RegisterSaveModule"/> in Awake/OnEnable; the manager stores each
    /// module's JSON under its key inside the single save file.
    /// </summary>
    public interface ISaveModule
    {
        /// <summary>Stable id, e.g. "quests". Must be unique across modules.</summary>
        string SaveKey { get; }

        /// <summary>Serialize the module's state (JsonUtility-friendly).</summary>
        string SaveToJson();

        /// <summary>Restore from a blob written by <see cref="SaveToJson"/>. Called after core progress is restored.</summary>
        void LoadFromJson(string json);

        /// <summary>Reset to a fresh run. Called on New Game and when a save has no blob for this key.</summary>
        void ResetState();
    }
}
