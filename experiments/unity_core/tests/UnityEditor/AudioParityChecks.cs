using System;
using UnityEngine;
using UnityEditor;
using GameFoundation.Unity;

public static class AudioParityChecks
{
    public static void Run()
    {
        var prefix = "gf_audio_check_" + Guid.NewGuid().ToString("N") + "_";
        var originalPause = AudioListener.pause;
        try
        {
            var clip = Resources.Load<AudioClip>("SixServants/race-theme");
            Require(clip != null && clip.length > 70f && clip.channels > 0, "game-owned music imported");
            var life = new WebGameLifecycle2D(prefix);
            Require(life.MusicEnabled && Mathf.Approximately(life.MusicVolume, .3f) && AudioListener.pause, "default music and gesture gate");
            life.MarkUserInteracted();
            Require(!AudioListener.pause, "user gesture unlocks audio");
            life.ToggleMute();
            Require(life.Muted && !AudioListener.pause, "effect mute does not pause music");
            life.HandleFocusChanged(false);
            Require(AudioListener.pause, "focus loss pauses audio");
            life.HandleFocusChanged(true);
            Require(!AudioListener.pause, "focus return resumes despite effect mute");
            life.ToggleMusic(); life.CycleMusicVolume();
            var restored = new WebGameLifecycle2D(prefix);
            Require(!restored.MusicEnabled && Mathf.Approximately(restored.MusicVolume,.5f) && restored.Muted, "independent preferences persist");
            Debug.Log("AUDIO_PARITY_CHECKS PASSED; clip=" + clip.name + "; duration=" + clip.length);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
        finally
        {
            foreach(var key in new[]{"music_enabled","music_volume","text_scale","reduced_motion","hints","char","muted","replace_slot","touch_mode","best_win","wins","plays"}) PlayerPrefs.DeleteKey(prefix + key);
            PlayerPrefs.Save(); AudioListener.pause = originalPause;
        }
        EditorApplication.Exit(0);
    }
    private static void Require(bool ok,string name) { if(!ok) throw new Exception("AUDIO CHECK FAILED: " + name); Debug.Log("AUDIO CHECK PASS: " + name); }
}
