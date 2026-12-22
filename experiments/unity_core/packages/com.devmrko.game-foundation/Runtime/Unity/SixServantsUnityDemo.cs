#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using GameFoundation.Core;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Thin Unity MonoBehaviour host (Adapter/Controller) composing reusable starter components:
    /// WebGameLifecycle2D, TitleAndMenuHud2D, TouchControlsHud2D, CameraRig2D, ScrollingBackdrop2D,
    /// TrackWorldRenderer2D, RacerVisual2D, InteractionFeedback2D, ProceduralSfx2D, and RaceHud2D.
    /// Owns zero game rules — delegates all simulation to GameSession(SixServantsRaceKit).
    /// </summary>
    public sealed partial class SixServantsUnityDemo : MonoBehaviour
    {
        private const float WorldScale = 0.02f;
        private const float LaneVisualScale = 0.026f;
        private const float RoadHalfWidth = 3.2f;

        private GameSession _session;
        private SixServantsRaceKit _kit;
        private int _playerSeq;
        private int _botSeq;
        private float _stepClock;
        private float _animClock;
        private float _finishClock;
        private const float FinishPresentationSeconds = 1.2f;
        private bool _skillQueued;
        private bool _itemQueued;

        private Transform _worldRoot;
        private Transform _dynamicRoot;
        private WebGameLifecycle2D _lifecycle;
        private CameraRig2D _cameraRig;
        private ScrollingBackdrop2D _backdrop;
        private TrackWorldRenderer2D _trackWorld;
        private RacerVisual2D _playerVisual;
        private RacerVisual2D _botVisual;
        private InteractionFeedback2D _feedback;
        private ProceduralSfx2D _sfx;
        private MusicPlayer2D _music;
        private RaceHud2D _hud;
        private TitleAndMenuHud2D _menuHud;
        private TouchControlsHud2D _touchHud;
        private PickupRevealHud2D _pickupHud;
        private RaceHudActions _hudActions;
        private WebMenuActions _menuActions;

        private readonly Dictionary<string, Texture2D> _charTextures = new Dictionary<string, Texture2D>();

        private void Start()
        {
            _lifecycle = new WebGameLifecycle2D("gf_six_servants_");
            _cameraRig = new CameraRig2D(7.2f, SeasonSideColor("spring"));

            var square = ProceduralSprites2D.CreateSolid(Color.white);
            var circle = ProceduralSprites2D.CreateDisc(64, filled: true);
            var streak = ProceduralSprites2D.CreateStreak();
            var checker = ProceduralSprites2D.CreateChecker(16, 2);
            var ring = ProceduralSprites2D.CreateDisc(64, filled: false);

            LoadArtResources();
            BuildWorldRoot(square, checker);

            _trackWorld = new TrackWorldRenderer2D(
                _dynamicRoot, ToWorld, ring,
                ProceduralSprites2D.CreateTreasureBox(),
                ProceduralSprites2D.CreateWaterPuddle(),
                ProceduralSprites2D.CreateTrap(),
                ProceduralSprites2D.CreateBoostPad(),
                ProceduralSprites2D.CreateSlowZone());

            var font = Resources.Load<Font>("SixServants/GameFoundationKR") ?? Resources.Load<Font>("SixServants/NotoSansKR");
            _playerVisual = new RacerVisual2D("Player_Black", _worldRoot, isPlayer: true, circle, ring, streak);
            _botVisual = new RacerVisual2D("Bot_White", _worldRoot, isPlayer: false, circle, ring, streak);
            _feedback = new InteractionFeedback2D(_dynamicRoot, ring, ItemDisplayName) { OnCameraShake = (intensity, duration) => { if (!_lifecycle.ReducedMotion) _cameraRig.TriggerShake(intensity, duration); } };
            _sfx = new ProceduralSfx2D(_worldRoot) { Muted = _lifecycle.Muted };
            _music = new MusicPlayer2D(_worldRoot, Resources.Load<AudioClip>("SixServants/race-theme"));
            _hud = new RaceHud2D(font);
            _menuHud = new TitleAndMenuHud2D(font);
            _touchHud = new TouchControlsHud2D(font);
            _pickupHud = new PickupRevealHud2D(font, ServantsItemArt.Get(""));

            InitializeOnline(font);
            BindActions();
            PrepareRaceSession(_lifecycle.SelectedCharacter, enterPlaying: false);
            if(_transport.OnlineStartRequested)OpenOnlineFriends();
        }

        private void BuildWorldRoot(Sprite square, Sprite checker)
        {
            _worldRoot = new GameObject("SixServantsWorld").transform;
            _dynamicRoot = new GameObject("TrackObjects").transform;
            _dynamicRoot.SetParent(_worldRoot, false);

            _backdrop = new ScrollingBackdrop2D(_worldRoot, square);
            var seasonAtlas = Resources.Load<Texture2D>("SixServants/seasons-vertical-v1");
            if (seasonAtlas != null)
            {
                seasonAtlas.filterMode = FilterMode.Bilinear;
                seasonAtlas.wrapMode = TextureWrapMode.Clamp;
                _backdrop.RegisterRegion(seasonAtlas, "spring", 0.70f, 0.30f);
                _backdrop.RegisterRegion(seasonAtlas, "summer", 0.40f, 0.24f);
                _backdrop.RegisterRegion(seasonAtlas, "autumn", 0.18f, 0.23f);
                _backdrop.RegisterRegion(seasonAtlas, "winter", 0.00f, 0.17f);
                _backdrop.RegisterRegion(seasonAtlas, "finish", 0.62f, 0.38f);
            }

            var finishLine = new GameObject("FinishLine");
            finishLine.transform.SetParent(_worldRoot, false);
            var finishSr = finishLine.AddComponent<SpriteRenderer>();
            finishSr.sprite = checker;
            finishSr.sortingOrder = -2;
            finishLine.transform.localScale = new Vector3(RoadHalfWidth * 2.15f, 0.65f, 1f);
            finishLine.transform.position = ToWorld(14400.0, 0.0);
        }

        private void BindActions()
        {
            _hudActions = new RaceHudActions
            {
                OnSelectCharacter = StartPlayWithCharacter,
                OnRestart = () => StartPlayWithCharacter(_lifecycle.SelectedCharacter),
                OnSkillPressed = () => { _lifecycle.MarkUserInteracted(); _skillQueued = true; },
                OnItemPressed = () => { _lifecycle.MarkUserInteracted(); _itemQueued = true; },
                OnToggleSlotPolicy = () => { _lifecycle.ToggleReplaceSlotMode(); StartPlayWithCharacter(_lifecycle.SelectedCharacter); },
                OnToggleMute = ToggleMute,
                OnPausePressed = () => _lifecycle.NavigateTo(WebGameScreen.Paused)
            };

            _menuActions = new WebMenuActions
            {
                OnOpenMultiplayer = OpenOnlineFriends,
                OnQuickStart = () => StartPlayWithCharacter(_lifecycle.SelectedCharacter),
                OnStartWithCharacter = StartPlayWithCharacter,
                OnResume = () => { _lifecycle.MarkUserInteracted(); _lifecycle.NavigateTo(WebGameScreen.Playing); },
                OnRestart = () => StartPlayWithCharacter(_lifecycle.SelectedCharacter),
                OnOpenSelect = () => { _lifecycle.MarkUserInteracted(); _lifecycle.NavigateTo(WebGameScreen.CharacterSelect); },
                OnOpenStory = () => { _lifecycle.MarkUserInteracted(); _lifecycle.NavigateTo(WebGameScreen.Story); },
                OnOpenSettings = () => { _lifecycle.MarkUserInteracted(); _lifecycle.NavigateTo(WebGameScreen.Settings); },
                OnOpenHelp = () => { _lifecycle.MarkUserInteracted(); _lifecycle.NavigateTo(WebGameScreen.Help); },
                OnBackToTitle = () => { _lifecycle.NavigateTo(WebGameScreen.Title); PrepareRaceSession(_lifecycle.SelectedCharacter, enterPlaying: false); },
                OnBack = () => _lifecycle.NavigateBack(),
                OnToggleMute = ToggleMute,
                OnToggleSlotPolicy = () => _lifecycle.ToggleReplaceSlotMode(),
                OnCycleTouchMode = () => _lifecycle.CycleTouchMode(),
                OnToggleFullscreen = () => { _lifecycle.MarkUserInteracted(); _lifecycle.ToggleFullscreen(); }
            };
        }

        private void ToggleMute()
        {
            _lifecycle.MarkUserInteracted();
            _lifecycle.ToggleMute();
            _sfx.Muted = _lifecycle.Muted;
        }

        private void StartPlayWithCharacter(string kind)
        {
            _lifecycle.MarkUserInteracted();
            _lifecycle.SetSelectedCharacter(kind);
            PrepareRaceSession(kind, enterPlaying: true);
        }

        private void LoadArtResources()
        {
            LoadSheet("stretch", "SixServants/stretch-run-up-v1");
            LoadSheet("stout", "SixServants/stout-run-up-v1");
            LoadSheet("listener", "SixServants/listener-run-up-v2");
            LoadSheet("frost", "SixServants/frost-run-up-v1");
        }

        private void LoadSheet(string kind, string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            _charTextures[kind] = tex;
        }

        private void PrepareRaceSession(string kind, bool enterPlaying)
        {
            _playerSeq = 0;
            _botSeq = 0;
            _stepClock = 0f;
            _animClock = 0f;
            _finishClock = 0f;
            _skillQueued = false;
            _itemQueued = false;

            _pickupHud?.Reset();
            _cameraRig.ResetEffects();
            _feedback.Reset("방향키 이동 · Z 능력 · X 아이템");

            IPickupSlotPolicy policy = _lifecycle.ReplaceSlotMode
                ? (IPickupSlotPolicy)new SingleSlotReplacePolicy()
                : new SingleSlotRejectPolicy();

            _kit = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: Environment.TickCount, slotPolicy: policy);
            _session = new GameSession(_kit);
            _session.Occurred += HandleSessionEvent;

            _session.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = kind });
            _session.Dispatch("white", new Dictionary<string, object> { ["type"] = "select", ["kind"] = kind == "stout" ? "stretch" : "stout" });
            _session.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });

            _trackWorld.Rebuild(_kit.TrackBoxes, _kit.WaterSources, _kit.TrackZones);
            if (enterPlaying) _lifecycle.NavigateTo(WebGameScreen.Playing);
            RenderView();
        }

        private void HandleSessionEvent(GameEvent ev)
        {
            bool local=ev.Payload.TryGetValue("player_id",out var player)&&Equals(player,"black");
            if(local && ev.Type=="pickup_accepted")_pickupHud.BeginOpening((float)_kit.Config.BoxOpenSeconds);
            else if(local && ev.Type=="pickup_opened" && ev.Payload.TryGetValue("item_id",out var value)) {
                string item=value?.ToString()??"";bool buff=_kit.Config.Items.TryGetValue(item,out var def)&&def.Polarity=="buff";
                _pickupHud.Reveal(ServantsMenuContent.Item(item),ServantsItemArt.Get(item),buff?"강화 아이템":"견제 아이템",buff?new Color(.40f,.95f,.74f):new Color(1,.60f,.51f));
            }
            else if(local && ev.Type=="item_consumed")_pickupHud.Consume();
            _feedback.HandleEvent(ev, "black", _playerVisual.Root.transform.position);
            _sfx.HandleEvent(ev, "black");
            if (ev.Type == "race_finished")
            {
                _finishClock = 0f;
                ClearQueuedActions();
            }
        }

        private void ClearQueuedActions()
        {
            _skillQueued = false;
            _itemQueued = false;
            _touchHud?.ReleaseAll();
            _stepClock = 0f;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) { ClearQueuedActions(); OnlineFocusLost(); } else OnlineFocusGained();
            _lifecycle?.HandleFocusChanged(hasFocus);
        }
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            ClearQueuedActions();
            _lifecycle?.HandleFocusChanged(false);
        }

        private void Update()
        {
            if (_session == null) return;
            if (Input.anyKeyDown || Input.touchCount > 0) _lifecycle.MarkUserInteracted();
            _music.Sync(_lifecycle.AudioUnlocked, _lifecycle.MusicEnabled, _lifecycle.MusicVolume);
            _animClock += Time.deltaTime;
            if(UpdateOnlineMode())return;
            if(!_lifecycle.IsPausedOrMenu)_pickupHud.Tick(Time.deltaTime);

            if (Input.GetKeyDown(KeyCode.M)) ToggleMute();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_lifecycle.CurrentScreen == WebGameScreen.Playing) _lifecycle.NavigateTo(WebGameScreen.Paused);
                else if (_lifecycle.CurrentScreen == WebGameScreen.Paused) _lifecycle.NavigateTo(WebGameScreen.Playing);
                else if (_lifecycle.CurrentScreen != WebGameScreen.Title) _lifecycle.NavigateBack();
                ClearQueuedActions();
                return;
            }

            if (_lifecycle.IsPausedOrMenu)
            {
                ClearQueuedActions();
                if (Input.GetKeyDown(KeyCode.R) && _lifecycle.CurrentScreen == WebGameScreen.Result)
                    StartPlayWithCharacter(_lifecycle.SelectedCharacter);
                return;
            }

            if (RaceFinished)
            {
                _finishClock += Time.deltaTime;
                _feedback.Tick(Time.deltaTime);
                RenderView();
                if (_finishClock >= FinishPresentationSeconds)
                    _lifecycle.RecordRaceFinished(RaceWinner == "black", (float)RaceTime);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.A)) { _lifecycle.MarkUserInteracted(); _skillQueued = true; }
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.S)) { _lifecycle.MarkUserInteracted(); _itemQueued = true; }
            if (Input.GetKeyDown(KeyCode.R)) { _lifecycle.NavigateTo(WebGameScreen.Paused); ClearQueuedActions(); return; }

            var touchInput = _lifecycle.ShouldShowTouchControls ? _touchHud.PollInput() : default;
            if (touchInput.SkillPressed) { _lifecycle.MarkUserInteracted(); _skillQueued = true; }
            if (touchInput.ItemPressed) { _lifecycle.MarkUserInteracted(); _itemQueued = true; }

            _stepClock += Time.deltaTime;
            if (_stepClock >= 0.05f)
            {
                var dt = Mathf.Min(_stepClock, 0.1f);
                _stepClock = 0f;

                double forward = (Input.GetKey(KeyCode.UpArrow) ? 1.0 : 0.0) - (Input.GetKey(KeyCode.DownArrow) ? 1.0 : 0.0);
                double lateral = (Input.GetKey(KeyCode.RightArrow) ? 1.0 : 0.0) - (Input.GetKey(KeyCode.LeftArrow) ? 1.0 : 0.0);
                if (Math.Abs(touchInput.Forward) > 0.01) forward = touchInput.Forward;
                if (Math.Abs(touchInput.Lateral) > 0.01) lateral = touchInput.Lateral;

                _playerSeq += 1;
                _session.Dispatch("black", new Dictionary<string, object>
                {
                    ["type"] = "input", ["seq"] = _playerSeq, ["x"] = forward, ["y"] = lateral,
                    ["skill"] = _skillQueued, ["item"] = _itemQueued
                });
                _skillQueued = false;
                _itemQueued = false;

                _botSeq += 1;
                _session.Dispatch("white", SixServantsRaceKit.PracticeBotCommand(_kit.Racers["white"], _botSeq, _kit.Racers["black"]));
                _session.Advance(dt);
            }

            _feedback.Tick(Time.deltaTime);
            RenderView();
        }

        private void RenderView()
        {
            var state = CurrentRaceState;
            var racers = (Dictionary<string, object>)state["racers"];
            var me = (Dictionary<string, object>)racers["black"];
            var bot = (Dictionary<string, object>)racers["white"];
            var seasonId = (string)state["season"];

            var myPos = ToWorld(Convert.ToDouble(me["x"]), Convert.ToDouble(me["y"]));
            var botPos = ToWorld(Convert.ToDouble(bot["x"]), Convert.ToDouble(bot["y"]));

            // Freeze gait at the authoritative finish positions; poses never alter game coordinates.
            if (RaceFinished) { me["vx"] = 0.0; bot["vx"] = 0.0; }
            _playerVisual.Sync(me, myPos, _charTextures, seasonId, _animClock, Time.deltaTime);
            _botVisual.Sync(bot, botPos, _charTextures, seasonId, _animClock, Time.deltaTime);

            _playerVisual.SetFinishPose(RaceFinished, RaceWinner == "black", RaceWinner == "", _finishClock);
            _botVisual.SetFinishPose(RaceFinished, RaceWinner == "white", RaceWinner == "", _finishClock);

            float speedRatio = Mathf.Clamp01(((float)Convert.ToDouble(me["vx"]) - 170f) / 210f);
            var focus = RaceFinished && RaceWinner == "white" ? bot : me;
            var focusPos = RaceFinished && RaceWinner == "white" ? botPos : myPos;
            UpdateSeasonCameraAndBackdrop(Convert.ToDouble(focus["x"]), focusPos.y + 3.0f, speedRatio);
            _trackWorld.Sync((List<object>)state["pickups"], (List<object>)state["water_sources"], (List<object>)state["traps"], _animClock);
        }

        private void UpdateSeasonCameraAndBackdrop(double progressX, float camY, float speedRatio)
        {
            var seasons = _kit.Config.Seasons;
            int activeIdx = 0;
            for (int i = 0; i < seasons.Count; i++) if (progressX >= seasons[i].From) activeIdx = i;
            string currId = seasons[activeIdx].Id;
            string prevId = activeIdx > 0 ? seasons[activeIdx - 1].Id : currId;
            float transDist = currId == "finish" ? 900f : 550f;
            float blend = activeIdx == 0 ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(progressX - seasons[activeIdx].From) / transDist));

            _cameraRig.FollowY(camY, Color.Lerp(SeasonSideColor(prevId), SeasonSideColor(currId), blend), speedRatio, Time.deltaTime);
            float targetWidth = Mathf.Max(RoadHalfWidth * 3.1f, Mathf.Min(_cameraRig.WorldWidth, 14.5f));
            _backdrop.UpdateScroll(prevId, currId, blend, camY, targetWidth);
        }

        private void LateUpdate()
        {
            if (_session == null) return;
            if(DrawRoomScreen())return;
            bool menu = _lifecycle.CurrentScreen != WebGameScreen.Playing;
            _menuHud.SetVisible(menu);
            _hud.SetVisible(!menu);
            _touchHud.SetVisible(!menu && _lifecycle.ShouldShowTouchControls);
            _hud.TouchControlsVisible = _lifecycle.ShouldShowTouchControls;
            _hud.ItemPulse=_touchHud.ItemPulse=_pickupHud.InventoryPulse;
            _pickupHud.Draw(!menu&&!RaceFinished,_lifecycle.ShouldShowTouchControls?_touchHud.InventoryAnchor:_hud.InventoryAnchor,_lifecycle.ReducedMotion);
            if (menu) _menuHud.Draw(_lifecycle, CurrentRaceState, _charTextures, _menuActions);
            else RefreshRaceUi();
        }

        private void RefreshRaceUi()
        {
            if (_session == null) return;
            var state = CurrentRaceState;

            if (_lifecycle.CurrentScreen == WebGameScreen.Playing)
            {
                _hud.Draw(
                    state, _lifecycle.SelectedCharacter, _lifecycle.ReplaceSlotMode, _sfx.Muted,
                    _kit.Config.BoxOpenSeconds, _feedback, _cameraRig.Camera,
                    _playerVisual.Root.transform.position, _botVisual.Root.transform.position,
                    _animClock, ToWorld, SeasonDisplayName, ItemDisplayName, _hudActions);

                if (_lifecycle.ShouldShowTouchControls)
                {
                    var me = (Dictionary<string, object>)((Dictionary<string, object>)state["racers"])["black"];
                    double cd = Convert.ToDouble(me["cooldown"]);
                    bool needsWater = _lifecycle.SelectedCharacter == "stout" && !(bool)me["water"];
                    string item = (string)me["item"];
                    _touchHud.Draw(!RaceFinished && Convert.ToDouble(state["countdown"]) <= 0 && !needsWater && cd <= 0.0, cd, !RaceFinished && Convert.ToDouble(state["countdown"]) <= 0 && Convert.ToDouble(me["opening"]) <= 0 && !string.IsNullOrEmpty(item), ItemDisplayName(item), needsWater, item);
                }
            }

        }

        private static Vector3 ToWorld(double trackX, double laneY) => new Vector3((float)(laneY * LaneVisualScale), (float)(trackX * WorldScale), 0f);

        private static Color SeasonSideColor(string season)
        {
            switch (season)
            {
                case "summer": return new Color(0.68f, 0.50f, 0.28f);
                case "autumn": return new Color(0.54f, 0.35f, 0.22f);
                case "winter": return new Color(0.56f, 0.72f, 0.78f);
                default: return new Color(0.45f, 0.58f, 0.32f);
            }
        }

        private static string SeasonDisplayName(string season)
        {
            switch (season)
            {
                case "summer": return "여름 · 불의 회랑";
                case "autumn": return "가을 · 바람길";
                case "winter": return "겨울 · 얼음 정원";
                case "finish": return "봄 · 결승";
                default: return "봄 · 정원";
            }
        }

        private static string ItemDisplayName(string id)
        {
            switch (id)
            {
                case "boost": return "질주 (강화)";
                case "shield": return "보호막 (강화)";
                case "sleep": return "잠의 마법 (함정)";
                case "shrink": return "축소 마법 (함정)";
                case "water": return "물웅덩이 (함정)";
                default: return id;
            }
        }
    }
}
#endif
