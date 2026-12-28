#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;
using GameFoundation.Core;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable event-driven SFX observer for 2D Unity games.
    /// Generates lightweight procedural PCM AudioClips by default (zero external asset setup)
    /// while allowing any game to override individual event keys with custom AudioClips.
    /// </summary>
    public sealed class ProceduralSfx2D
    {
        private const int SampleRate = 22050;

        private readonly AudioSource _source;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        public bool Muted { get; set; }
        public float Volume { get => _source.volume; set => _source.volume = Mathf.Clamp01(value); }

        public ProceduralSfx2D(Transform parent)
        {
            var host = new GameObject("ArcadeSfxPlayer");
            host.transform.SetParent(parent, false);
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.35f;

            _clips["countdown_tick"] = MakeTone("sfx_tick", 520f, 520f, 0.09f, 0.45f);
            _clips["race_go"] = MakeTwoNote("sfx_go", 660f, 990f, 0.24f, 0.55f);
            _clips["pickup_accepted"] = MakeTone("sfx_pick", 480f, 760f, 0.11f, 0.42f);
            _clips["pickup_opened"] = MakeTwoNote("sfx_open", 587f, 880f, 0.20f, 0.50f);
            _clips["pickup_rejected"] = MakeTone("sfx_reject", 190f, 140f, 0.11f, 0.32f);
            _clips["boost_pad_triggered"] = MakeTone("sfx_boost_pad", 380f, 960f, 0.22f, 0.50f);
            _clips["slipstream_triggered"] = MakeTone("sfx_slip", 440f, 1040f, 0.24f, 0.46f);
            _clips["ability_used"] = MakeTone("sfx_ability", 340f, 720f, 0.18f, 0.44f);
            _clips["item_consumed"] = MakeTone("sfx_item", 540f, 680f, 0.12f, 0.40f);
            _clips["water_collected"] = MakeTone("sfx_water", 360f, 640f, 0.14f, 0.42f);
            _clips["trap_blocked"] = MakeTwoNote("sfx_block", 740f, 1110f, 0.15f, 0.45f);
            _clips["trap_hit"] = MakeTone("sfx_hit", 220f, 85f, 0.24f, 0.55f);
            _clips["slow_zone_hit"] = MakeTone("sfx_slow", 200f, 110f, 0.18f, 0.42f);
            _clips["win"] = MakeThreeNote("sfx_win", 523f, 659f, 1046f, 0.42f, 0.55f);
            _clips["lose"] = MakeTwoNote("sfx_lose", 392f, 261f, 0.36f, 0.45f);
        }

        public void RegisterClip(string key, AudioClip clip)
        {
            if (!string.IsNullOrEmpty(key) && clip != null) _clips[key] = clip;
        }

        public void HandleEvent(GameEvent ev, string localPlayerId)
        {
            if (Muted || _source == null) return;

            if (ev.Type == "countdown_tick" || ev.Type == "race_go")
            {
                Play(ev.Type);
                return;
            }
            if (ev.Type == "race_finished")
            {
                var winner = ev.Payload.TryGetValue("winner", out var w) ? w?.ToString() : string.Empty;
                Play(winner == localPlayerId ? "win" : "lose");
                return;
            }

            bool isLocal = ev.Payload.TryGetValue("player_id", out var pid) && Equals(pid, localPlayerId);
            if (!isLocal) return;
            Play(ev.Type);
        }

        public void Play(string key, float volume = 1f)
        {
            if (Muted || _source == null) return;
            if (_clips.TryGetValue(key, out var clip) && clip != null)
            {
                _source.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip MakeTone(string name, float startHz, float endHz, float seconds, float gain)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds));
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * gain;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeTwoNote(string name, float hz1, float hz2, float seconds, float gain)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds));
            int half = count / 2;
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float freq = i < half ? hz1 : hz2;
                float localT = i < half ? (float)i / Mathf.Max(1, half) : (float)(i - half) / Mathf.Max(1, count - half);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(localT * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * gain;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeThreeNote(string name, float hz1, float hz2, float hz3, float seconds, float gain)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds));
            int third = Mathf.Max(1, count / 3);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                int seg = Mathf.Min(2, i / third);
                float freq = seg == 0 ? hz1 : (seg == 1 ? hz2 : hz3);
                float localT = (float)(i - seg * third) / third;
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(localT) * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * gain;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
#endif
