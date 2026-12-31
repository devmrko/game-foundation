#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    public enum WebGameScreen
    {
        Title = 0,
        CharacterSelect = 1,
        Playing = 2,
        Paused = 3,
        Result = 4,
        Help = 5,
        Story = 6,
        Settings = 7,
        Friends = 8,
        Lobby = 9,
    }

    /// <summary>
    /// Reusable WebGL & casual game lifecycle manager: screen deck transitions,
    /// focus-loss auto-pause/audio-mute, fullscreen toggle, and PlayerPrefs (browser localStorage) persistence.
    /// </summary>
    public sealed class WebGameLifecycle2D
    {
        private readonly string _prefix;

        public WebGameScreen CurrentScreen { get; private set; } = WebGameScreen.Title;
        public WebGameScreen PreviousScreen { get; private set; } = WebGameScreen.Title;

        public string SelectedCharacter { get; private set; }
        public bool Muted { get; private set; }
        public bool ReplaceSlotMode { get; private set; }

        /// <summary>Practice rival: 0 = easy, 1 = normal, 2 = hard.</summary>
        public int RivalLevel { get; private set; }
        public string RivalLabel => RivalLevel == 0 ? "쉬움" : (RivalLevel == 1 ? "보통" : "어려움");

        /// <summary>The rival to play against; empty means a different one every race.</summary>
        public string RivalKind { get; private set; } = string.Empty;

        public void CycleRivalKind(string[] kinds)
        {
            int next = System.Array.IndexOf(kinds, RivalKind) + 1;
            RivalKind = next < kinds.Length ? kinds[next] : string.Empty;
            Save();
        }

        public void CycleRivalLevel()
        {
            RivalLevel = (RivalLevel + 1) % 3;
            Save();
        }

        /// <summary>0 = Auto (mobile/touch), 1 = Always On, 2 = Always Off</summary>
        public int TouchMode { get; private set; }
        public float BestWinSeconds { get; private set; }
        public int WinCount { get; private set; }
        public int PlayCount { get; private set; }
        public bool LastRunWasNewBest { get; private set; }
        public bool AudioUnlocked { get; private set; }
        private bool _hasFocus = true;
        public bool MusicEnabled { get; private set; } = true;
        public float MusicVolume { get; private set; } = 0.3f;

        public void ToggleMusic()
        {
            MarkUserInteracted();
            MusicEnabled = !MusicEnabled;
            Save();
        }

        public void CycleMusicVolume()
        {
            MarkUserInteracted();
            MusicVolume =
                MusicVolume < 0.29f ? 0.3f
                : MusicVolume < 0.49f ? 0.5f
                : MusicVolume < 0.74f ? 0.75f
                : MusicVolume < 0.99f ? 1f
                : 0.15f;
            Save();
        }

        public float TextScale { get; private set; } = 1f;
        public bool ReducedMotion { get; private set; }
        public bool ShowHints { get; private set; } = true;

        public void CycleTextScale()
        {
            TextScale =
                TextScale < 1.24f ? 1.25f
                : TextScale < 1.49f ? 1.5f
                : TextScale < 1.99f ? 2f
                : 1f;
            Save();
        }

        public void ToggleReducedMotion()
        {
            ReducedMotion = !ReducedMotion;
            Save();
        }

        public void ToggleHints()
        {
            ShowHints = !ShowHints;
            Save();
        }

        public WebGameLifecycle2D(string storagePrefix = "gf_game_")
        {
            _prefix = string.IsNullOrEmpty(storagePrefix) ? "gf_game_" : storagePrefix;
            Load();
            AudioListener.pause = true;
        }

        public bool IsPausedOrMenu => CurrentScreen != WebGameScreen.Playing;

        public bool ShouldShowTouchControls
        {
            get
            {
                if (TouchMode == 1)
                    return true;
                if (TouchMode == 2)
                    return false;
                return Application.isMobilePlatform || Input.touchSupported;
            }
        }

        public string TouchModeLabel => TouchMode == 0 ? "자동" : (TouchMode == 1 ? "켜짐" : "꺼짐");

        public void MarkUserInteracted()
        {
            if (AudioUnlocked)
                return;
            AudioUnlocked = true;
            AudioListener.pause = !AudioUnlocked || !_hasFocus;
        }

        public void NavigateTo(WebGameScreen next)
        {
            if (next == CurrentScreen)
                return;
            PreviousScreen = CurrentScreen;
            CurrentScreen = next;
        }

        public void NavigateBack()
        {
            if (
                CurrentScreen == WebGameScreen.Settings
                || CurrentScreen == WebGameScreen.Help
                || CurrentScreen == WebGameScreen.Story
                || CurrentScreen == WebGameScreen.CharacterSelect
            )
            {
                CurrentScreen = PreviousScreen == WebGameScreen.Paused ? WebGameScreen.Paused : WebGameScreen.Title;
            }
            else if (CurrentScreen == WebGameScreen.Paused)
            {
                CurrentScreen = WebGameScreen.Playing;
            }
        }

        public void HandleFocusChanged(bool hasFocus)
        {
            _hasFocus = hasFocus;
            if (!hasFocus)
            {
                if (CurrentScreen == WebGameScreen.Playing)
                {
                    PreviousScreen = WebGameScreen.Playing;
                    CurrentScreen = WebGameScreen.Paused;
                }
                AudioListener.pause = true;
            }
            else
            {
                AudioListener.pause = !AudioUnlocked || !_hasFocus;
            }
        }

        public void SetSelectedCharacter(string kind)
        {
            if (string.IsNullOrEmpty(kind))
                return;
            SelectedCharacter = kind;
            Save();
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            AudioListener.pause = !AudioUnlocked || !_hasFocus;
            Save();
        }

        public void ToggleReplaceSlotMode()
        {
            ReplaceSlotMode = !ReplaceSlotMode;
            Save();
        }

        public void CycleTouchMode()
        {
            TouchMode = (TouchMode + 1) % 3;
            Save();
        }

        public void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
        }

        public void RecordRaceFinished(bool won, float finishSeconds)
        {
            PlayCount += 1;
            LastRunWasNewBest = false;
            if (won && finishSeconds > 0f)
            {
                WinCount += 1;
                if (BestWinSeconds <= 0f || finishSeconds < BestWinSeconds)
                {
                    BestWinSeconds = finishSeconds;
                    LastRunWasNewBest = true;
                }
            }
            CurrentScreen = WebGameScreen.Result;
            Save();
        }

        private void Load()
        {
            MusicEnabled = PlayerPrefs.GetInt(_prefix + "music_enabled", 1) == 1;
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(_prefix + "music_volume", 0.3f));
            TextScale = Mathf.Clamp(PlayerPrefs.GetFloat(_prefix + "text_scale", 1f), 1f, 2f);
            ReducedMotion = PlayerPrefs.GetInt(_prefix + "reduced_motion", 0) == 1;
            ShowHints = PlayerPrefs.GetInt(_prefix + "hints", 1) == 1;
            SelectedCharacter = PlayerPrefs.GetString(_prefix + "char", "stretch");
            RivalLevel = Mathf.Clamp(PlayerPrefs.GetInt(_prefix + "rival", 0), 0, 2);
            RivalKind = PlayerPrefs.GetString(_prefix + "rival_kind", string.Empty);
            Muted = PlayerPrefs.GetInt(_prefix + "muted", 0) == 1;
            ReplaceSlotMode = PlayerPrefs.GetInt(_prefix + "replace_slot", 0) == 1;
            TouchMode = Mathf.Clamp(PlayerPrefs.GetInt(_prefix + "touch_mode", 0), 0, 2);
            BestWinSeconds = PlayerPrefs.GetFloat(_prefix + "best_win", 0f);
            WinCount = PlayerPrefs.GetInt(_prefix + "wins", 0);
            PlayCount = PlayerPrefs.GetInt(_prefix + "plays", 0);
        }

        private void Save()
        {
            PlayerPrefs.SetInt(_prefix + "music_enabled", MusicEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(_prefix + "music_volume", MusicVolume);
            PlayerPrefs.SetFloat(_prefix + "text_scale", TextScale);
            PlayerPrefs.SetInt(_prefix + "reduced_motion", ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt(_prefix + "hints", ShowHints ? 1 : 0);
            PlayerPrefs.SetString(_prefix + "char", SelectedCharacter);
            PlayerPrefs.SetInt(_prefix + "rival", RivalLevel);
            PlayerPrefs.SetString(_prefix + "rival_kind", RivalKind);
            PlayerPrefs.SetInt(_prefix + "muted", Muted ? 1 : 0);
            PlayerPrefs.SetInt(_prefix + "replace_slot", ReplaceSlotMode ? 1 : 0);
            PlayerPrefs.SetInt(_prefix + "touch_mode", TouchMode);
            PlayerPrefs.SetFloat(_prefix + "best_win", BestWinSeconds);
            PlayerPrefs.SetInt(_prefix + "wins", WinCount);
            PlayerPrefs.SetInt(_prefix + "plays", PlayCount);
            PlayerPrefs.Save();
        }
    }
}
#endif
