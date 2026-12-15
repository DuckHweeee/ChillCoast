using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// The dive scene's frame animator: one row of frames per clip, no facings. Side-view art only
    /// ever needs a horizontal flip, which is <see cref="FlipX"/>. Every clip is assembled by the
    /// DiveSceneBuilder (or the spawner at runtime) from the sliced SpearFishing sheets.
    /// </summary>
    public class SideAnimator : MonoBehaviour
    {
        [Serializable]
        public class Clip
        {
            public string name;
            public Sprite[] frames;
            public float fps = 8f;
            public bool loop = true;
        }

        public SpriteRenderer target;
        public List<Clip> clips = new List<Clip>();
        [Tooltip("Clip to start on when the scene loads (decor); empty leaves it to the owner.")]
        public string autoPlay;
        [Tooltip("Start on a random frame so a row of seaweed does not sway in lockstep.")]
        public bool randomStart;

        Clip _current;
        float _timer;
        int _frame;

        public bool Finished { get; private set; }
        public string CurrentClip => _current?.name;
        public int Frame => _frame;

        /// <summary>Mirror the sprite — frames in every pack sheet face right.</summary>
        public bool FlipX
        {
            get => target != null && target.flipX;
            set { if (target != null) target.flipX = value; }
        }

        public Clip AddClip(string name, Sprite[] frames, float fps, bool loop)
        {
            var clip = new Clip { name = name, frames = frames, fps = fps, loop = loop };
            clips.Add(clip);
            return clip;
        }

        public bool Has(string clipName) => Find(clipName) != null;

        public void Play(string clipName, bool restart = false)
        {
            var clip = Find(clipName);
            if (clip == null) return;
            bool changed = restart || clip != _current;
            _current = clip;
            if (changed)
            {
                _frame = 0;
                _timer = 0f;
                Finished = false;
            }
            Render();
        }

        /// <summary>Hold a single frame of a clip (loot lids, the hurt pose).</summary>
        public void Pose(string clipName, int frame)
        {
            var clip = Find(clipName);
            if (clip == null) return;
            _current = clip;
            _frame = frame;
            _timer = 0f;
            Finished = true;
            Render();
        }

        void Start()
        {
            if (_current == null && !string.IsNullOrEmpty(autoPlay)) Play(autoPlay, true);
            if (randomStart && _current != null && _current.frames != null && _current.frames.Length > 1)
            {
                _frame = UnityEngine.Random.Range(0, _current.frames.Length);
                _timer = UnityEngine.Random.value / Mathf.Max(0.01f, _current.fps);
                Render();
            }
        }

        void Update()
        {
            if (_current == null || _current.frames == null || _current.frames.Length <= 1) return;
            if (Finished && !_current.loop) return;

            _timer += Time.deltaTime;
            float step = 1f / Mathf.Max(0.01f, _current.fps);
            while (_timer >= step)
            {
                _timer -= step;
                _frame++;
                if (_frame >= _current.frames.Length)
                {
                    if (_current.loop) _frame = 0;
                    else { _frame = _current.frames.Length - 1; Finished = true; }
                }
            }
            Render();
        }

        void Render()
        {
            if (target == null || _current == null) return;
            var frames = _current.frames;
            if (frames == null || frames.Length == 0) return;
            target.sprite = frames[Mathf.Clamp(_frame, 0, frames.Length - 1)];
        }

        Clip Find(string clipName)
        {
            foreach (var c in clips)
                if (c.name == clipName) return c;
            return null;
        }
    }
}
