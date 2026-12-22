using System;
using System.Collections.Generic;
using GameFoundation.Core;
using GameFoundation.Unity;
using UnityEngine;

/// <summary>
/// Friend room: the server (game-foundation/experiments/unity_core/server/HorseRaceRooms, rules in HorseRaceRoom) holds
/// who is in the room, the bets, the betting deadline and everyone's points. Each browser builds the race from the race
/// id and seeds the server sends, so all of them show the same race; the server's finish order is checked locally.
/// Connection handling is the shared NamedRoomClient over JsonRoomTransport.
/// </summary>
public sealed partial class DerbyGame
{
    private const string RoomPath = "/derby-rooms";
    private const string PublicOrigin = "https://casualaigame.online";
    private const string RoomLinkBase = "casualaigame.online/derby/?room=";

    private JsonRoomTransport _net;
    private readonly NamedRoomClient _room = new NamedRoomClient();
    private string _roomMessage = string.Empty;
    private string _roomRaceId = string.Empty;
    private string _roomSignature = string.Empty;
    private float _roomLeft, _roomLeftAt;
    private bool _roomReady;
    private bool _roomDecided;
    private readonly Dictionary<int, double> _roomOdds = new Dictionary<int, double>();
    private readonly List<int> _roomOrder = new List<int>();
    private readonly List<string> _roomPeople = new List<string>();

    private bool InRoom => _room.InRoom;
    /// <summary>The room's phase as the server last said: paddock, countdown, race or result.</summary>
    public string RoomPhase { get; private set; } = string.Empty;
    public string RoomCode => _room.Code;

    private void ShowTitleScreen() => _ui.ShowTitle(_wallet, _name, UrlRoomCode(), _roomMessage);

    /// <summary>The 4-letter code from "?room=ABCD" in the page address, if any.</summary>
    private static string UrlRoomCode()
    {
        var url = Application.absoluteURL ?? string.Empty;
        var at = url.IndexOf("room=", StringComparison.Ordinal);
        if (at < 0) return string.Empty;
        var code = url.Substring(at + 5);
        var end = code.IndexOfAny(new[] { '&', '#' });
        if (end >= 0) code = code.Substring(0, end);
        return code.Length <= 4 ? code.ToUpperInvariant() : string.Empty;
    }

    public void UiCreateRoom() => RoomConnect("create", string.Empty);

    public void UiJoinRoom(string code)
    {
        code = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length != 4)
        {
            _roomMessage = "방 코드 4자리를 입력해 주세요.";
            ShowTitleScreen();
            return;
        }
        RoomConnect("join", code);
    }

    private void RoomConnect(string op, string code)
    {
        if (Current != Phase.Title || InRoom) return;
        if (_net == null)
        {
            _net = gameObject.AddComponent<JsonRoomTransport>();
            _net.Opened = _room.Opened;
            _net.Closed = _room.Closed;
            _net.Message = m => { var say = _room.Receive(m); if (say.Length > 0) _ui.Say(say, true); };
            _room.Outbound = _net.Send;
            _room.Joined = () => Debug.Log($"[DerbyRoom] joined {_room.Code} as {_room.Name}");
            _room.Failed = OnRoomFailed;
            _room.StateReceived = ApplyRoomState;
        }
        _room.Begin(op, code, _name);
        _roomMessage = _room.Message;
        ShowTitleScreen();
        _net.Connect(RoomPath, RoomOrigin());
    }

    /// <summary>Desktop builds and the editor connect to the public server unless -derby-room-origin says otherwise.</summary>
    private static string RoomOrigin()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-derby-room-origin");
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : PublicOrigin;
    }

    /// <summary>Joining failed or the connection dropped: back to the title with the reason.</summary>
    private void OnRoomFailed()
    {
        _net.Stop();
        _roomMessage = _room.Message;
        var wasInRace = RoomPhase.Length > 0;
        RoomPhase = string.Empty;
        _roomRaceId = string.Empty;
        if (wasInRace)
        {
            // A fresh solo race; the room's points stay on the server.
            _wallet = PlayerPrefs.GetInt(WalletKey, 1000);
            NewRace();
        }
        Current = Phase.Title;
        ShowTitleScreen();
    }

    private void ApplyRoomState(Dictionary<string, object> m)
    {
        _name = _room.Name;
        RoomPhase = Str(m, "phase");
        _roomLeft = Convert.ToSingle(m["left"]);
        _roomLeftAt = Time.time;

        // A new race id means a new race: build it from the server's seeds.
        var raceId = Str(m, "race_id");
        if (raceId != _roomRaceId)
        {
            _roomRaceId = raceId;
            _roomReady = false;
            _roomSignature = string.Empty;
            NewRace(Convert.ToInt32(m["race_no"]), raceId, long.Parse(Str(m, "card_seed")), long.Parse(Str(m, "race_seed")));
            Current = Phase.Paddock;
            _pick = -1;
        }

        _roomOdds.Clear();
        if (m["odds"] is Dictionary<string, object> odds)
            foreach (var kv in odds) _roomOdds[int.Parse(kv.Key)] = Convert.ToDouble(kv.Value);
        _roomOrder.Clear();
        if (m["order"] is List<object> order) foreach (var o in order) _roomOrder.Add(Convert.ToInt32(o));

        // Everyone's bets become the bettor list; my own line comes first.
        var you = Str(m, "you");
        _bets.Clear();
        _roomPeople.Clear();
        _roomDecided = false;
        var signature = new System.Text.StringBuilder();
        foreach (var o in (List<object>)m["players"])
        {
            var p = (Dictionary<string, object>)o;
            var name = Str(p, "name");
            var number = Convert.ToInt32(p["number"]);
            var points = Convert.ToInt32(p["points"]);
            var skipped = p["skipped"] is bool s && s;
            var connected = p["connected"] is bool c && c;
            var payout = Convert.ToInt32(p["payout"]);
            var me = name == you;
            if (me)
            {
                _wallet = Convert.ToInt32(p["wallet"]);
                _roomDecided = number > 0 || skipped;
                _bet = number > 0;
                if (_bet) { _pick = number; _stake = points; }
                _paid = Math.Max(0, payout);
            }
            if (number > 0)
            {
                var bet = new Bet { Player = name, Name = name, Number = number, Points = points, Payout = payout, Me = me };
                if (me) _bets.Insert(0, bet); else _bets.Add(bet);
            }
            var state = !connected ? "나감" : number > 0 ? $"{number}번" : skipped || RoomPhase != "paddock" ? "구경" : "고르는 중";
            _roomPeople.Add($"{name}({state})");
            signature.Append(name).Append(number).Append(points).Append(skipped).Append(connected).Append(payout).Append(';');
        }
        foreach (var kv in _roomOdds) signature.Append(kv.Key).Append(':').Append(kv.Value.ToString("0.0")).Append(';');

        switch (RoomPhase)
        {
            case "paddock":
                if (Current == Phase.Paddock && signature.ToString() != _roomSignature) ShowPaddock();
                break;
            case "countdown":
                if (Current == Phase.Paddock)
                {
                    BeginCountdown();
                    _countdown = _roomLeft;
                }
                break;
            case "race":
            case "result":
                if (Current == Phase.Paddock || Current == Phase.Countdown) RoomJoinRace(Convert.ToSingle(m["elapsed"]));
                if (Current == Phase.Result && signature.ToString() != _roomSignature) ShowResult();
                break;
        }
        _roomSignature = signature.ToString();
    }

    /// <summary>Starts the local copy of the race; someone arriving late is fast-forwarded to the server's race time.</summary>
    private void RoomJoinRace(float elapsed)
    {
        if (Current == Phase.Paddock)
        {
            // Arriving during the race (or betting closed before the countdown was shown): race screen first.
            TagHorses();
            _ui.ShowRace(_raceNo);
        }
        StartRace();
        if (elapsed < 1f) return;
        var mute = _nextCloseup;
        _nextCloseup = float.MaxValue; // no close-ups for events that happened before we arrived
        var remaining = elapsed;
        while (remaining > 1e-3f && _kit.Phase == GameFoundation.Core.HorseRace.RacePhase.Running)
        {
            var step = Mathf.Min(remaining, 0.5f);
            foreach (var e in _session.Advance(step).Events) Handle(e);
            remaining -= step;
        }
        _nextCloseup = mute;
        Debug.Log($"[DerbyRoom] joined race at {elapsed:0.0}s");
    }

    private void CheckRoomOrder(IReadOnlyList<int> local)
    {
        if (_roomOrder.Count == 0) return;
        var same = _roomOrder.Count == local.Count;
        for (var i = 0; same && i < local.Count; i++) same = _roomOrder[i] == local[i];
        Debug.Log(same
            ? $"[DerbyRoom] order match {string.Join(",", local)}"
            : $"[DerbyRoom] order MISMATCH local {string.Join(",", local)} server {string.Join(",", _roomOrder)}");
    }

    private string RoomLine()
    {
        var left = Mathf.Max(0, Mathf.CeilToInt(_roomLeft - (Time.time - _roomLeftAt)));
        var when = RoomPhase == "paddock" ? $"마감까지 {left}초" : RoomPhase == "result" ? $"{left}초 뒤 다음 경주" : "경주 중";
        return $"친구 방 {_room.Code} · {when} · 초대 링크 {RoomLinkBase}{_room.Code}\n{string.Join(" · ", _roomPeople)}";
    }

    private string RoomWaiting()
    {
        if (!_roomDecided) return null;
        return _bet ? $"{_pick}번에 {_stake:N0}P를 걸었습니다. 마감되면 다 같이 출발합니다." : "이번 경주는 구경합니다. 마감되면 출발합니다.";
    }

    private void RoomSend(string type, params (string key, object value)[] fields) => _room.Send(type, fields);

    private static string Str(Dictionary<string, object> m, string key) => NamedRoomClient.Text(m, key);
}
