using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChillCoast
{
    /// <summary>
    /// Frame-by-frame sprite animation with one row of frames per facing. Simpler to drive from
    /// gameplay state than an AnimatorController, and every clip is assembled from the sliced sheets.
    /// </summary>
    public class DirectionalSpriteAnimator : MonoBehaviour
    {
        [Serializable]
        public class Clip
        {
            public string name;
            /// <summary>Frames per facing, indexed by <see cref="Facing"/>.</summary>
            public Sprite[] down, left, up, right;
            public float fps = 8f;
            public bool loop = true;
            [Tooltip("Renderer offset while this clip plays, to line up sheets drawn at different cell sizes.")]
            public Vector2 offset;

            public Sprite[] For(Facing f) => f switch
            {
                Facing.Down => down,
                Facing.Left => left,
                Facing.Up => up,
                _ => right,
            };
        }

        public SpriteRenderer target;
        public List<Clip> clips = new List<Clip>();

        Clip _current;
        Facing _facing = Facing.Down;
        float _timer;
        int _frame;

        public bool Finished { get; private set; }
        public string CurrentClip => _current?.name;
        public Facing Facing => _facing;

        public void Play(string clipName, Facing facing, bool restart = false)
        {
            var clip = Find(clipName);
            if (clip == null) return;

            bool changed = restart || clip != _current || facing != _facing;
            _current = clip;
            _facing = facing;

            if (changed)
            {
                _frame = 0;
                _timer = 0f;
                Finished = false;
                ApplyOffset();
            }
            Render();
        }

        /// <summary>Hold one specific frame — used for the cast / waiting / reeling poses.</summary>
        public void Pose(string clipName, Facing facing, int frame)
        {
            var clip = Find(clipName);
            if (clip == null) return;

            _current = clip;
            _facing = facing;
            _frame = frame;
            _timer = 0f;
            Finished = true;
            ApplyOffset();
            Render();
        }

        void Update()
        {
            if (_current == null) return;
            var frames = _current.For(_facing);
            if (frames == null || frames.Length <= 1) return;
            if (Finished && !_current.loop) return;

            _timer += Time.deltaTime;
            float step = 1f / Mathf.Max(0.01f, _current.fps);
            while (_timer >= step)
            {
                _timer -= step;
                _frame++;
                if (_frame >= frames.Length)
                {
                    if (_current.loop) _frame = 0;
                    else { _frame = frames.Length - 1; Finished = true; }
                }
            }
            Render();
        }

        void Render()
        {
            if (target == null || _current == null) return;
            var frames = _current.For(_facing);
            if (frames == null || frames.Length == 0) return;
            target.sprite = frames[Mathf.Clamp(_frame, 0, frames.Length - 1)];
        }

        void ApplyOffset()
        {
            if (target != null) target.transform.localPosition = _current.offset;
        }

        Clip Find(string clipName)
        {
            foreach (var c in clips)
                if (c.name == clipName) return c;
            return null;
        }
    }
}
