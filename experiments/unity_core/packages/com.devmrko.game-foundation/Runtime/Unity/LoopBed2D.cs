#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Endless background sound (crowd, hooves, wind) without a gap at the loop point. The clip must rise from and fall back
    /// to silence over its whole length (a half sine). Two players run half a length apart, so one is loudest while the
    /// other passes its loop point, where web browsers leave a short silence.
    /// </summary>
    public sealed class LoopBed2D
    {
        private readonly AudioSource[] _sources = new AudioSource[2];
        private bool _started, _second;
        private float _played;

        public LoopBed2D(Transform parent, AudioClip clip)
        {
            for (var i = 0; i < 2; i++)
            {
                var host = new GameObject("LoopBed");
                host.transform.SetParent(parent, false);
                var s = _sources[i] = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.loop = true;
                s.clip = clip;
                s.volume = 0f;
            }
            if (clip == null) Debug.LogError("Loop bed clip is missing; check the consumer audio assets.");
        }

        /// <summary>Call every frame. Starts on the first call after the player has touched the page.</summary>
        public void Sync(bool unlocked, float volume, float pitch = 1f)
        {
            foreach (var s in _sources) { s.volume = Mathf.Clamp01(volume); s.pitch = Mathf.Max(0.1f, pitch); }
            if (_second || !unlocked || AudioListener.pause || _sources[0].clip == null) return;
            if (!_started) { _started = true; _sources[0].Play(); return; }
            // The second player waits for half a length. Setting AudioSource.time instead has no effect in web builds.
            // Capped: the first frame after a hidden tab reports the whole absence, during which nothing was playing.
            _played += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * _sources[0].pitch;
            if (_played < _sources[0].clip.length * 0.5f) return;
            _second = true;
            _sources[1].Play();
        }
    }
}
#endif
