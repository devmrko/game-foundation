using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>
    /// One friend room of the horse race (IRoomGame). The host owns the clock, the bets and the settlement; the race
    /// itself comes from HorseRaceKit with the race id and seeds in State, so every client rebuilds the same race
    /// (HorseRaceCatalog.CreateCard(race_id, card_seed) + new HorseRaceKit(card, race_seed)).
    /// Phases: paddock (bets, 40 s or until everyone decided) → countdown → race → result (15 s or everyone ready).
    /// Game messages: bet{number,points}, skip, next.
    /// </summary>
    public sealed class HorseRaceRoom : IRoomGame
    {
        public const int MaxPlayers = 8;
        public const int StartWallet = 1000;
        public const double PaddockSeconds = 40;
        public const double DecidedGraceSeconds = 3;
        public const double CountdownSeconds = 3.2;
        public const double RunOutSeconds = 4;
        public const double ResultSeconds = 15;
        public const double IdleSeconds = 600;

        public sealed class Player
        {
            public string Name;
            public int Wallet = StartWallet;
            public bool Connected = true;
            public int Number;
            public int Points;
            public bool Skipped;
            public bool Ready;
            public int Payout = -1;
            public bool Decided => Number > 0 || Skipped;
        }

        public string Code { get; }
        public string Phase { get; private set; } = "paddock";
        public int RaceNo { get; private set; }
        /// <summary>Bumped on every change, so the hub knows when to send.</summary>
        public int Version { get; private set; }
        public IReadOnlyList<Player> Players => _players;

        private readonly List<Player> _players = new List<Player>();
        private readonly Random _random;
        private HorseRaceKit _kit;
        private GameSession _session;
        private string _raceId;
        private long _cardSeed, _raceSeed;
        private double _endsAt, _raceStart, _advancedTo, _finishedAt = -1, _lastDecision, _emptySince;
        private readonly List<int> _order = new List<int>();
        private int _winner;

        public HorseRaceRoom(string code, double now, int randomSeed)
        {
            Code = code;
            _random = new Random(randomSeed);
            NewRace(now);
        }

        public bool Idle(double now) => _players.TrueForAll(p => !p.Connected) && now - _emptySince > IdleSeconds;

        /// <summary>Joins or rejoins by name. Returns an error message, or "" when accepted.</summary>
        public string Join(string name, double now)
        {
            name = CleanName(name);
            if (name.Length == 0) return "이름을 입력해 주세요.";
            var p = Find(name);
            if (p != null)
            {
                if (p.Connected) return "같은 이름이 이미 방에 있습니다. 다른 이름을 써 주세요.";
                p.Connected = true;
            }
            else
            {
                if (_players.Count >= MaxPlayers) return $"방이 꽉 찼습니다 (최대 {MaxPlayers}명).";
                _players.Add(new Player { Name = name });
            }
            Version++;
            return string.Empty;
        }

        public string Command(string name, string type, IReadOnlyDictionary<string, object> fields, double now)
        {
            switch (type)
            {
                case "bet": return Bet(name, Whole(fields, "number"), Whole(fields, "points"), now);
                case "skip": return Skip(name, now);
                case "next": Next(name); return string.Empty;
                default: return "알 수 없는 요청입니다.";
            }
        }

        private static int Whole(IReadOnlyDictionary<string, object> f, string key)
        {
            if (f == null || !f.TryGetValue(key, out var v) || v == null) return 0;
            try { return Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is InvalidCastException) { return 0; }
        }

        public void Leave(string name, double now)
        {
            var p = Find(name);
            if (p == null || !p.Connected) return;
            p.Connected = false;
            if (_players.TrueForAll(x => !x.Connected)) _emptySince = now;
            Version++;
        }

        public string Bet(string name, int number, int points, double now)
        {
            var p = Find(name);
            if (p == null) return "방에 없는 사람입니다.";
            if (Phase != "paddock") return "예측이 마감되었습니다.";
            if (p.Decided) return "이번 경주는 이미 정했습니다.";
            if (points < 10 || points > p.Wallet) return "포인트가 올바르지 않습니다.";
            var outcome = _session.Dispatch(name, new Dictionary<string, object> { ["type"] = "predict", ["number"] = number, ["points"] = points });
            if (!string.IsNullOrEmpty(outcome.Error)) return outcome.Error;
            p.Wallet -= points;
            p.Number = number;
            p.Points = points;
            _lastDecision = now;
            Version++;
            return string.Empty;
        }

        public string Skip(string name, double now)
        {
            var p = Find(name);
            if (p == null) return "방에 없는 사람입니다.";
            if (Phase != "paddock" || p.Decided) return string.Empty;
            p.Skipped = true;
            _lastDecision = now;
            Version++;
            return string.Empty;
        }

        /// <summary>"다음 경주" on the result screen; the room moves on when everyone present is ready.</summary>
        public void Next(string name)
        {
            var p = Find(name);
            if (p == null || Phase != "result" || p.Ready) return;
            p.Ready = true;
            Version++;
        }

        public void Tick(double now)
        {
            var present = _players.FindAll(p => p.Connected);
            switch (Phase)
            {
                case "paddock":
                    var allDecided = present.Count > 0 && present.TrueForAll(p => p.Decided);
                    if (now >= _endsAt || (allDecided && now - _lastDecision >= DecidedGraceSeconds)) Enter("countdown", now, CountdownSeconds);
                    break;
                case "countdown":
                    if (now < _endsAt) break;
                    foreach (var p in _players) if (!p.Decided) p.Skipped = true;
                    _session.Dispatch(HorseRaceKit.RoomPlayer, new Dictionary<string, object> { ["type"] = "close" });
                    _raceStart = _advancedTo = now;
                    Enter("race", now, 0);
                    break;
                case "race":
                    if (_finishedAt < 0)
                    {
                        // Advance in small pieces so the events come in race order.
                        while (_advancedTo < now && _kit.Phase == RacePhase.Running)
                        {
                            var step = Math.Min(0.5, now - _advancedTo);
                            foreach (var e in _session.Advance(step).Events) if (e.Type == "settled") Settle(e);
                            _advancedTo += step;
                        }
                        if (_kit.Phase == RacePhase.Finished) _finishedAt = now;
                    }
                    else if (now - _finishedAt >= RunOutSeconds) Enter("result", now, ResultSeconds);
                    break;
                case "result":
                    if (now >= _endsAt || (present.Count > 0 && present.TrueForAll(p => p.Ready))) NewRace(now);
                    break;
            }
        }

        /// <summary>What one person sees. The race itself is rebuilt by the client from race_id and the two seeds.</summary>
        public Dictionary<string, object> State(string viewer, double now)
        {
            var odds = new Dictionary<string, object>();
            var view = (Dictionary<string, object>)_session.View(viewer)["state"];
            foreach (var o in (List<object>)view["horses"])
            {
                var h = (Dictionary<string, object>)o;
                odds[Convert.ToString(h["number"])] = Math.Round(Convert.ToDouble(h["odds"]), 2);
            }
            var players = new List<object>();
            foreach (var p in _players)
            {
                players.Add(new Dictionary<string, object>
                {
                    ["name"] = p.Name, ["wallet"] = p.Wallet, ["connected"] = p.Connected, ["number"] = p.Number,
                    ["points"] = p.Points, ["skipped"] = p.Skipped, ["ready"] = p.Ready, ["payout"] = p.Payout
                });
            }
            return new Dictionary<string, object>
            {
                ["type"] = "state",
                ["code"] = Code,
                ["you"] = viewer,
                ["phase"] = Phase,
                ["race_no"] = RaceNo,
                ["race_id"] = _raceId,
                ["card_seed"] = _cardSeed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["race_seed"] = _raceSeed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["left"] = Math.Round(Math.Max(0, _endsAt - now), 1),
                ["elapsed"] = Phase == "race" || Phase == "result" ? Math.Round(now - _raceStart, 2) : 0.0,
                ["odds"] = odds,
                ["players"] = players,
                ["order"] = new List<int>(_order),
                ["winner"] = _winner
            };
        }

        private void Settle(GameEvent e)
        {
            _winner = Convert.ToInt32(e.Payload["winner"]);
            _order.Clear();
            _order.AddRange(_kit.Simulator.FinishOrder);
            var paid = (Dictionary<string, object>)e.Payload["payouts"];
            foreach (var p in _players)
            {
                if (p.Number <= 0) continue;
                p.Payout = paid.TryGetValue(p.Name, out var v) ? Convert.ToInt32(v) : 0;
                p.Wallet += p.Payout;
            }
            Version++;
        }

        private void NewRace(double now)
        {
            RaceNo++;
            _cardSeed = _random.Next(1, int.MaxValue);
            _raceSeed = (long)_random.Next(1, int.MaxValue) * 31 + 7;
            _raceId = $"R{RaceNo}-{_cardSeed}";
            var card = HorseRaceCatalog.CreateCard(_raceId, _cardSeed);
            _kit = new HorseRaceKit(card, _raceSeed);
            _session = new GameSession(_kit);
            _order.Clear();
            _winner = 0;
            _finishedAt = -1;
            _lastDecision = now;
            foreach (var p in _players)
            {
                p.Number = 0; p.Points = 0; p.Skipped = false; p.Ready = false; p.Payout = -1;
                if (p.Wallet < 100) p.Wallet += 500;
            }
            Enter("paddock", now, PaddockSeconds);
        }

        private void Enter(string phase, double now, double seconds)
        {
            Phase = phase;
            _endsAt = now + seconds;
            Version++;
        }

        private Player Find(string name) => _players.Find(p => p.Name == name);

        public static string CleanName(string name) => RoomNames.Clean(name);
    }
}
