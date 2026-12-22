using System;
using System.Collections.Generic;
using GameFoundation.Core;
using GameFoundation.Core.HorseRace;
using GameFoundation.Core.View;
using UnityEngine;

/// <summary>
/// Solo game loop: title → paddock and prediction → countdown → auto race → settlement → next race.
/// All race results come from HorseRaceKit through GameSession; this class only shows them.
/// Alone, three computer friends bet too; in a friend room (DerbyGame.Room.cs) the server holds the bets, the clock and the points.
/// </summary>
public sealed partial class DerbyGame : MonoBehaviour
{
    public enum Phase { Title, Paddock, Countdown, Racing, Result }

    private const string Me = "me";
    private const string WalletKey = "derby.wallet";
    private const string NameKey = "derby.name";

    /// <summary>One person's prediction for the current race, with the payout once settled.</summary>
    public sealed class Bet
    {
        public string Player;
        public string Name;
        public int Number;
        public int Points;
        public int Payout = -1;
        public bool Me;
    }

    public Phase Current { get; private set; }

    private DerbyTrack _track;
    private DerbyCamera _camera;
    private DerbyUi _ui;
    private readonly List<DerbyHorse> _horses = new List<DerbyHorse>();
    private Transform _horseRoot;

    private RaceCard _card;
    private HorseRaceKit _kit;
    private GameSession _session;
    private int _raceNo;
    private int _wallet;
    private int _pick = -1;
    private int _stake;
    private bool _bet;
    private int _paid;
    private int _winner;
    private string _photo = string.Empty;
    private readonly List<Bet> _bets = new List<Bet>();
    private string _name;

    private float _countdown;
    private float _speedMul = 1f;
    /// <summary>Time of the last fall this race (0 = none), for the capture driver.</summary>
    public float FellAt { get; private set; }
    private int _lastSteps;
    private float _sinceStep;
    private float[] _lane, _runout, _outSpeed;
    private float _finishedAt = -1f;
    private float _nextCloseup;
    private string _lastOrder = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (DerbyPhysicsLab.Requested) return;
        if (FindAnyObjectByType<DerbyGame>() == null) new GameObject("DerbyGame").AddComponent<DerbyGame>();
    }

    private void Start()
    {
        Application.targetFrameRate = 60;
        SetupWorld();
        _track = new DerbyTrack();
        _track.Build();
        _horseRoot = new GameObject("Horses").transform;
        var font = Resources.Load<Font>("Derby/GameFoundationKR");
        DerbyHorse.KoreanFont = font;
        _ui = new DerbyUi(font);
        _ui.OnName = UiName;
        _ui.OnStart = UiStart;
        _ui.OnPick = UiPick;
        _ui.OnStake = UiStake;
        _ui.OnConfirm = UiConfirm;
        _ui.OnSkip = UiSkip;
        _ui.OnNext = UiNext;
        _ui.OnSpeed = UiSpeed;
        _ui.OnCreateRoom = UiCreateRoom;
        _ui.OnJoinRoom = UiJoinRoom;
        _wallet = PlayerPrefs.GetInt(WalletKey, 1000);
        _name = PlayerPrefs.GetString(NameKey, "나");
        NewRace();
        Current = Phase.Title;
        ShowTitleScreen();
    }

    private void SetupWorld()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.Skybox;
        _camera = cam.gameObject.AddComponent<DerbyCamera>();
        _camera.Init(cam);

        var light = FindAnyObjectByType<Light>();
        if (light == null) light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        light.intensity = 1.15f;
        light.color = new Color(1f, 0.96f, 0.88f);
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.7f;
        QualitySettings.shadowDistance = 140f;

        // Physics horses: 100 steps a second, simulated automatically.
        Time.fixedDeltaTime = 0.01f;
        Time.maximumDeltaTime = 0.1f;
        Physics.simulationMode = SimulationMode.FixedUpdate;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.78f, 0.86f, 0.92f);
        RenderSettings.fogStartDistance = 260f;
        RenderSettings.fogEndDistance = 1500f;
    }

    /// <summary>Test switch ("derby-incidents" in the URL): every race has a fall, a bump and several stumbles.</summary>
    private static bool IncidentTest =>
        Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("derby-incidents");

    private static HorseRaceTuning IncidentTuning()
    {
        var t = HorseRaceTuning.CreateDefault();
        t.StumbleRate = 4.0;
        t.BumpRate = 1.0;
        t.FallRate = 1.0;
        return t;
    }

    // ---------- race setup ----------
    /// <summary>New race. In a room the server gives the race number, id and both seeds, so every browser builds the same race.</summary>
    private void NewRace(int roomRaceNo = 0, string roomRaceId = null, long roomCardSeed = 0, long roomRaceSeed = 0)
    {
        long seed;
        if (roomRaceId != null)
        {
            _raceNo = roomRaceNo;
            seed = roomCardSeed;
            _card = HorseRaceCatalog.CreateCard(roomRaceId, roomCardSeed);
            _kit = new HorseRaceKit(_card, roomRaceSeed);
        }
        else
        {
            _raceNo += 1;
            if (_wallet < 100)
            {
                _wallet += 500;
                PlayerPrefs.SetInt(WalletKey, _wallet);
            }
            seed = (DateTime.Now.Ticks & 0x7FFFFFFF) ^ (_raceNo * 7919L);
            _card = HorseRaceCatalog.CreateCard($"R{_raceNo}-{seed}", seed);
            _kit = new HorseRaceKit(_card, seed * 31 + 7, IncidentTest ? IncidentTuning() : null);
        }
        FellAt = 0f;
        _session = new GameSession(_kit);
        _pick = -1;
        _bet = false;
        _paid = 0;
        _winner = 0;
        _photo = string.Empty;
        _finishedAt = -1f;
        _lastSteps = 0;
        _speedMul = 1f;
        _lastOrder = string.Empty;
        _stake = Mathf.Min(300, Budget());
        // Solo play has no made-up bettors (they read like real people); rooms fill _bets from the server.
        _bets.Clear();

        foreach (var h in _horses) Destroy(h.gameObject);
        _horses.Clear();
        var n = _card.Horses.Count;
        _lane = new float[n];
        _runout = new float[n];
        _outSpeed = new float[n];
        for (var i = 0; i < n; i++)
        {
            var horse = DerbyHorse.Create(_horseRoot, _card.Horses[i].Number, _card.Horses[i].Number - 1, false);
            _lane[i] = i;
            horse.Pose(0f, i, 0f, 0f);
            _horses.Add(horse);
        }
        _track.Gate.SetActive(true);
        foreach (Transform t in _track.Gate.transform) t.gameObject.SetActive(true);
        _camera.SetShot(DerbyCamera.Shot.Paddock, true);
    }

    private List<Dictionary<string, object>> HorseView()
    {
        var state = (Dictionary<string, object>)_session.View(Me)["state"];
        var list = new List<Dictionary<string, object>>();
        foreach (var o in (List<object>)state["horses"])
        {
            var row = (Dictionary<string, object>)o;
            if (InRoom && _roomOdds.TryGetValue(Convert.ToInt32(row["number"]), out var odds)) row["odds"] = odds;
            list.Add(row);
        }
        return list;
    }

    private int Budget()
    {
        var state = (Dictionary<string, object>)_session.View(Me)["state"];
        return Mathf.Min(_wallet, Convert.ToInt32(state["budget_left"]));
    }

    private string NameOf(int number)
    {
        // Parody stable names (HorseCostume); the core keeps its own names and ids.
        return _card.Find(number) != null ? HorseCostume.NameOf(number) : number.ToString();
    }

    private void ShowPaddock()
    {
        var rows = new List<DerbyUi.HorseRow>();
        foreach (var r in HorseView())
        {
            var n = Convert.ToInt32(r["number"]);
            var p = _card.Find(n);
            rows.Add(new DerbyUi.HorseRow
            {
                Number = n,
                Name = HorseCostume.NameOf(n),
                Prop = HorseCostume.Props[n],
                Style = DerbyText.Style((string)r["style"]),
                Jockey = $"{r["jockey"]} 기수({DerbyText.Jockey((string)r["jockey_style"])})",
                Paddock = DerbyText.Paddock((string)r["paddock"]),
                Odds = Convert.ToDouble(r["odds"]),
                Speed = Mathf.InverseLerp(0.96f, 1.02f, (float)p.Speed),
                Stamina = Mathf.InverseLerp(0.85f, 1.08f, (float)p.Stamina),
                Kick = (float)p.Kick,
                Break = (float)p.Break,
                Bettors = BettorNames(n)
            });
        }
        _ui.ShowPaddock(_raceNo, _wallet, rows, _pick, _stake, Budget(), _bets, InRoom ? RoomLine() : null, InRoom ? RoomWaiting() : null);
    }

    /// <summary>"도토리·밤톨" for the people who bet on a horse; the player's own name comes first.</summary>
    private string BettorNames(int number)
    {
        var names = new List<string>();
        foreach (var b in _bets) if (b.Number == number && b.Me) names.Add(b.Name);
        foreach (var b in _bets) if (b.Number == number && !b.Me) names.Add(b.Name);
        return string.Join("·", names);
    }

    private void TagHorses()
    {
        foreach (var h in _horses)
        {
            var mine = false;
            foreach (var b in _bets) if (b.Me && b.Number == h.Number) mine = true;
            // "Horse name(bettors)" under the number; my own bet shows as 나 and turns the label gold.
            var names = new List<string>();
            if (mine) names.Add("나");
            foreach (var b in _bets) if (b.Number == h.Number && !b.Me) names.Add(b.Name);
            var who = string.Join("·", names);
            h.SetBettors(NameOf(h.Number) + (string.IsNullOrEmpty(who) ? "" : $"({who})"), mine);
            h.SetMine(mine);
        }
    }

    // ---------- UI actions (also used by the capture script) ----------
    public void UiName(string name)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) name = "나";
        if (name.Length > 8) name = name.Substring(0, 8);
        _name = name;
        PlayerPrefs.SetString(NameKey, _name);
        PlayerPrefs.Save();
    }

    public void UiStart()
    {
        if (Current != Phase.Title) return;
        Current = Phase.Paddock;
        ShowPaddock();
    }

    public void UiPick(int number)
    {
        if (Current != Phase.Paddock || (InRoom && _roomDecided)) return;
        _pick = number;
        ShowPaddock();
    }

    public void UiStake(int delta)
    {
        if (Current != Phase.Paddock) return;
        var max = Budget();
        _stake = Mathf.Clamp(_stake + delta, Mathf.Min(100, max), max);
        _stake -= _stake % 10;
        ShowPaddock();
    }

    public void UiConfirm()
    {
        if (Current != Phase.Paddock || _pick < 1 || _stake <= 0) return;
        if (InRoom) { RoomSend("bet", ("number", _pick), ("points", _stake)); return; }
        var outcome = _session.Dispatch(Me, new Dictionary<string, object> { ["type"] = "predict", ["number"] = _pick, ["points"] = _stake });
        if (!string.IsNullOrEmpty(outcome.Error)) { ShowPaddock(); return; }
        _wallet -= _stake;
        PlayerPrefs.SetInt(WalletKey, _wallet);
        _bet = true;
        _bets.Insert(0, new Bet { Player = Me, Name = _name, Number = _pick, Points = _stake, Me = true });
        BeginCountdown();
    }

    public void UiSkip()
    {
        if (Current != Phase.Paddock) return;
        if (InRoom) { RoomSend("skip"); return; }
        _pick = -1;
        _bet = false;
        BeginCountdown();
    }

    public void UiNext()
    {
        if (Current != Phase.Result) return;
        if (InRoom) { RoomSend("next"); _roomReady = true; ShowResult(); return; }
        NewRace();
        Current = Phase.Paddock;
        ShowPaddock();
    }

    public void UiSpeed()
    {
        if (InRoom) return; // everyone in a room watches at the same pace
        _speedMul = _speedMul > 1f ? 1f : 2f;
    }

    private void BeginCountdown()
    {
        TagHorses();
        Current = Phase.Countdown;
        _countdown = 3.2f;
        _ui.ShowRace(_raceNo);
        _ui.ShowCountdown("3");
    }

    // ---------- frame loop ----------
    private readonly List<DerbyHorse> _tagOrder = new List<DerbyHorse>();
    private readonly List<ScreenBox> _tagBoxes = new List<ScreenBox>();
    private bool[] _tagVisible = new bool[0];

    /// <summary>
    /// Name tags that would overlap on screen (Foundation <see cref="LabelDeclutter"/>): keep my horse's, then the ones
    /// nearest the camera; the rest show only their number until the field spreads out again.
    /// </summary>
    private void DeclutterTags()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var camPos = cam.transform.position;
        _tagOrder.Clear();
        _tagOrder.AddRange(_horses);
        _tagOrder.Sort((a, b) =>
        {
            if (a.TagMine != b.TagMine) return a.TagMine ? -1 : 1;
            return (a.transform.position - camPos).sqrMagnitude.CompareTo((b.transform.position - camPos).sqrMagnitude);
        });
        _tagBoxes.Clear();
        foreach (var h in _tagOrder)
            _tagBoxes.Add(h.TagRect(cam, out var r) ? new ScreenBox(r.x, r.y, r.width, r.height) : default);
        if (_tagVisible.Length != _tagBoxes.Count) _tagVisible = new bool[_tagBoxes.Count];
        LabelDeclutter.Resolve(_tagBoxes, _tagVisible, 2f);
        for (var i = 0; i < _tagOrder.Count; i++) _tagOrder[i].TagAllowed = _tagVisible[i];
    }

    private void LateUpdate()
    {
        if (_horses.Count > 0) DeclutterTags();
    }

    private void Update()
    {
        var dt = Time.deltaTime;
        if (InRoom) _ui.SetRoomLine(RoomLine());
        switch (Current)
        {
            case Phase.Title:
            case Phase.Paddock:
                foreach (var h in _horses) h.Pose(0f, h.Lane, 0f, dt);
                _camera.Tick(_horses, _horses[0], null, false, dt);
                break;
            case Phase.Countdown:
                _countdown -= dt;
                foreach (var h in _horses) h.Pose(0f, h.Lane, 0f, dt);
                _camera.Tick(_horses, _horses[0], null, false, dt);
                if (_countdown > 0f) _ui.ShowCountdown(Mathf.CeilToInt(_countdown).ToString());
                else StartRace();
                break;
            case Phase.Racing:
                RaceFrame(dt);
                break;
            case Phase.Result:
                RunOut(dt);
                _camera.Tick(_horses, Leader(), WinnerHorse(), true, dt);
                break;
        }
    }

    private void StartRace()
    {
        _ui.HideCountdown();
        var outcome = _session.Dispatch(HorseRaceKit.RoomPlayer, new Dictionary<string, object> { ["type"] = "close" });
        foreach (var e in outcome.Events) Handle(e);
        foreach (Transform t in _track.Gate.transform) if (t.name.StartsWith("Door")) t.gameObject.SetActive(false);
        Current = Phase.Racing;
        ResetWatch();
        _camera.SetShot(DerbyCamera.Shot.Start, true);
    }

    private void RaceFrame(float dt)
    {
        var remaining = dt * _speedMul;
        while (remaining > 1e-4f && _kit.Phase == RacePhase.Running)
        {
            var step = Mathf.Min(remaining, 0.9f);
            foreach (var e in _session.Advance(step).Events) Handle(e);
            remaining -= step;
        }
        var sim = _kit.Simulator;
        if (sim.Steps != _lastSteps) { _lastSteps = sim.Steps; _sinceStep = 0f; }
        else _sinceStep += dt * _speedMul;
        if (sim.Time > 6.0 && _track.Gate.activeSelf) _track.Gate.SetActive(false);

        var playback = (float)sim.Tuning.PlaybackSpeed;
        for (var i = 0; i < _horses.Count; i++)
        {
            var r = sim.Runners[i];
            float d;
            if (!r.Finished)
            {
                var ahead = Mathf.Min(_sinceStep * playback, (float)sim.Tuning.StepSeconds);
                d = Mathf.Min((float)(r.Distance + r.Velocity * ahead), DerbyTrackMath.Lap - 0.01f);
                _outSpeed[i] = (float)r.Velocity * playback;
            }
            else d = DerbyTrackMath.Lap + _runout[i];
            _lane[i] = Mathf.MoveTowards(_lane[i], r.Lane, dt * _speedMul * 2.5f);
            var speed = r.Finished ? _outSpeed[i] : (float)r.Velocity * playback * _speedMul;
            _horses[i].Pose(d, _lane[i], speed, dt);
        }
        RunOut(dt);

        var leader = Leader();
        if (_winner > 0 && _finishedAt < 0f) _finishedAt = Time.time;
        if (_finishedAt > 0f && Time.time - _finishedAt > 1.2f) _camera.SetShot(DerbyCamera.Shot.Winner);
        var order = Order();
        string watching = null;
        if (_finishedAt > 0f) ResetWatch();
        else watching = WatchInput(order);
        _camera.Tick(_horses, leader, WinnerHorse(), true, dt);
        var hint = _kit.Simulator.Time < 7.0 && watching == null ? "화면을 좌우로 끌면 다른 말을 볼 수 있습니다" : null;
        _ui.SetCaption(watching ?? hint ?? _camera.Caption);

        var key = string.Join(",", order);
        if (key != _lastOrder || Time.frameCount % 6 == 0)
        {
            _ui.UpdateRace((float)(sim.Time / playback), DerbyTrackMath.Lap - leader.Distance, order, _bet ? _pick : 0, InRoom ? "다 같이 보는 중" : _speedMul > 1f ? "보통 속도" : "2배속", _bets);
            _lastOrder = key;
        }
        // In a room the result waits for the server's settlement.
        if (_kit.Phase == RacePhase.Finished && Time.time - _finishedAt > 4.5f && (!InRoom || RoomPhase == "result")) ShowResult();
    }

    private void RunOut(float dt)
    {
        if (_kit?.Simulator == null) return;
        for (var i = 0; i < _horses.Count; i++)
        {
            var r = _kit.Simulator.Runners[i];
            if (!r.Finished) continue;
            _outSpeed[i] = Mathf.Max(0f, _outSpeed[i] - 3.5f * dt);
            _runout[i] += _outSpeed[i] * dt;
            if (Current == Phase.Result) _horses[i].Pose(DerbyTrackMath.Lap + _runout[i], _lane[i], _outSpeed[i], dt);
        }
    }

    private List<int> Order()
    {
        var runners = new List<RunnerState>(_kit.Simulator.Runners);
        runners.Sort((a, b) =>
        {
            if (a.Finished && b.Finished) return a.Place.CompareTo(b.Place);
            if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
            return b.Distance.CompareTo(a.Distance);
        });
        var list = new List<int>();
        foreach (var r in runners) list.Add(r.Number);
        return list;
    }

    private DerbyHorse Leader()
    {
        DerbyHorse best = _horses[0];
        foreach (var h in _horses) if (h.Distance > best.Distance) best = h;
        return best;
    }

    private DerbyHorse WinnerHorse()
    {
        foreach (var h in _horses) if (h.Number == _winner) return h;
        return null;
    }

    private DerbyHorse HorseOf(int number)
    {
        foreach (var h in _horses) if (h.Number == number) return h;
        return null;
    }

    private void Handle(GameEvent e)
    {
        var line = DerbyText.Line(e, NameOf, out var hot);
        if (line != null) _ui.Say(line, hot);
        var p = e.Payload;
        switch (e.Type)
        {
            case "blocked":
            case "gap_opened":
            case "slow_start":
                Closeup(Convert.ToInt32(p["number"]), 0, line);
                break;
            case "stumble":
            {
                var n = Convert.ToInt32(p["number"]);
                HorseOf(n)?.Stumble();
                Closeup(n, 0, line);
                break;
            }
            case "bump":
            {
                var a = HorseOf(Convert.ToInt32(p["number"]));
                var b = HorseOf(Convert.ToInt32(p["other"]));
                if (a != null && b != null)
                {
                    a.Bump(b);
                    b.Bump(a);
                }
                Closeup(Convert.ToInt32(p["number"]), Convert.ToInt32(p["other"]), line);
                break;
            }
            case "fall":
            {
                var n = Convert.ToInt32(p["number"]);
                HorseOf(n)?.Fall();
                FellAt = Time.time;
                _nextCloseup = 0f;
                Closeup(n, 0, line);
                break;
            }
            case "lead_change":
                if (Convert.ToInt32(p["tension"]) >= 75) Closeup(Convert.ToInt32(p["number"]), Convert.ToInt32(p["previous"]), line);
                break;
            case "duel":
            {
                var nums = (List<object>)p["numbers"];
                Closeup(Convert.ToInt32(nums[0]), Convert.ToInt32(nums[1]), line);
                break;
            }
            case "photo_finish":
                _photo = line;
                break;
            case "finish":
                if (Convert.ToInt32(p["place"]) == 1) _winner = Convert.ToInt32(p["number"]);
                break;
            case "settled":
                if (InRoom) break; // the server settles room races
                if (p["payouts"] is Dictionary<string, object> pay)
                {
                    if (pay.TryGetValue(Me, out var mine)) _paid = Convert.ToInt32(mine);
                    foreach (var b in _bets) b.Payout = pay.TryGetValue(b.Player, out var got) ? Convert.ToInt32(got) : 0;
                }
                _wallet += _paid;
                PlayerPrefs.SetInt(WalletKey, _wallet);
                PlayerPrefs.Save();
                break;
        }
    }

    private void Closeup(int number, int other, string caption)
    {
        if (Time.time < _nextCloseup) return;
        _nextCloseup = Time.time + 6f;
        _camera.Closeup(HorseOf(number), other > 0 ? HorseOf(other) : null, 3.2f, caption);
    }

    private void ShowResult()
    {
        Current = Phase.Result;
        var sim = _kit.Simulator;
        var result = new List<(int, string, string, float)>();
        var playback = (float)sim.Tuning.PlaybackSpeed;
        for (var i = 0; i < sim.FinishOrder.Count; i++)
        {
            var n = sim.FinishOrder[i];
            var r = sim.Find(n);
            var margin = i == 0 ? string.Empty
                : r.Fell ? "넘어짐"
                : DerbyText.Margin(HorseRaceEventDetector.MarginCode(HorseRaceEventDetector.GapMeters(sim.Find(sim.FinishOrder[i - 1]), r)));
            result.Add((n, NameOf(n), margin, r.Fell ? -1f : (float)r.FinishTime / playback));
        }
        string myLine;
        var hit = _bet && _pick == _winner;
        if (!_bet) myLine = "이번 경주는 예측하지 않았습니다.";
        else if (hit) myLine = $"적중! {_stake:N0}P를 걸어 {_paid:N0}P를 받았습니다.";
        else myLine = $"{_pick}번 {NameOf(_pick)} {sim.Find(_pick).Place}착 · {_stake:N0}P를 잃었습니다.";
        foreach (var b in _bets) if (b.Payout < 0) b.Payout = 0;
        if (InRoom) CheckRoomOrder(sim.FinishOrder);
        _ui.ShowResult(_raceNo, result, _photo, myLine, hit, _wallet, _bets, _winner,
            InRoom ? RoomLine() : null, InRoom && _roomReady ? "다른 사람 기다리는 중" : "다음 경주");
    }
}
