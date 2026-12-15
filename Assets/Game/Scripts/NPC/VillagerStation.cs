using System;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>What a villager is doing during one phase of the day.</summary>
    public enum VillagerActivity
    {
        Idle,       // stand about near the spot
        Wander,     // stroll around the spot
        Work,       // stay put, facing the thing they work on
        Home,       // go inside the house
    }

    /// <summary>
    /// One entry in a villager's day: where they are, how far they roam from it, and what they say
    /// about it. Four of these (dawn, day, dusk, night) make up a routine.
    /// </summary>
    [Serializable]
    public class VillagerStation
    {
        [Tooltip("Where this part of the day happens, in world space.")]
        public Vector2 position;

        [Tooltip("How far they stray from that spot.")]
        public float radius = 3f;

        public VillagerActivity activity = VillagerActivity.Wander;

        [Tooltip("Which way they face while working. Ignored for the other activities.")]
        public Facing workFacing = Facing.Down;

        [TextArea, Tooltip("Said when the player talks to them during this part of the day.")]
        public string line;
    }
}
