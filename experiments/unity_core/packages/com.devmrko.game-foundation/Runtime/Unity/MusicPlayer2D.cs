#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>Reusable 2D music transport. The consuming game owns and supplies its licensed AudioClip.</summary>
    public sealed class MusicPlayer2D
    {
        private readonly AudioSource _source;
        private bool _started;
        public MusicPlayer2D(Transform parent, AudioClip clip)
        {
            var host = new GameObject("GameMusicPlayer");
            host.transform.SetParent(parent, false);
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.loop = true;
            _source.clip = clip;
            _source.volume = 0.3f;
            if (clip == null) Debug.LogError("Game music clip is missing; check the consumer audio assets.");
        }
        /// <summary>Stops; the next <see cref="Sync"/> starts from the beginning.</summary>
        public void Stop() { _source.Stop(); _started = false; }
        public void Sync(bool unlocked, bool enabled, float volume)
        {
            _source.volume = Mathf.Clamp01(volume);
            _source.mute = !enabled;
            // Listener pause preserves playback position across browser focus changes.
            if (!_started && unlocked && enabled && !AudioListener.pause && _source.clip != null)
            {
                _source.Play();
                _started = true;
                Debug.Log("Game music started: " + _source.clip.name);
            }
        }
    }
}
#endif
