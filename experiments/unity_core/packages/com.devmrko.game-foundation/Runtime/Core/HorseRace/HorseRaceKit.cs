using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>Stable error contracts of the horse race kit.</summary>
    public static class HorseRaceErrors
    {
        public static readonly ErrorDescriptor PredictionsClosed = new ErrorDescriptor(ErrorCategory.Conflict, "predictions_closed", "예측이 마감되었습니다.");
        public static readonly ErrorDescriptor UnknownHorse = new ErrorDescriptor(ErrorCategory.Validation, "unknown_horse", "출전하지 않는 말입니다.");
        public static readonly ErrorDescriptor InvalidPoints = new ErrorDescriptor(ErrorCategory.Validation, "invalid_points", "예측 포인트가 올바르지 않습니다.");
        public static readonly ErrorDescriptor BudgetExceeded = new ErrorDescriptor(ErrorCategory.Validation, "budget_exceeded", "이번 경주에 쓸 수 있는 포인트를 넘었습니다.");
        public static readonly ErrorDescriptor RoomOnly = new ErrorDescriptor(ErrorCategory.Validation, "room_only", "방 진행 명령은 서버만 보낼 수 있습니다.");
        public static readonly ErrorDescriptor UnknownCommand = new ErrorDescriptor(ErrorCategory.Validation, "unknown_command", "알 수 없는 명령입니다.");
    }

    /// <summary>
    /// Auto-run horse race with a pari-mutuel win pool, on the five-operation contract.
    /// Players only send "predict" / "cancel_predictions" while the phase is open. The room server sends
    /// "close" as <see cref="RoomPlayer"/>, then calls Advance; the race runs in fixed 0.1 s steps from the
    /// seed and settles itself. The seed and hidden conditions never appear in View, so clients cannot
    /// compute the result in advance. Snapshot is server-side state and holds only a seed fingerprint.
    /// </summary>
    public sealed class HorseRaceKit : AbstractGameKit
    {
        public const string RoomPlayer = "@room";

        private readonly RaceCard _card;
        private readonly long _seed;
        private readonly HorseRaceTuning _tuning;
        private readonly HorsePredictionPool _pool;
        private HorseRaceSimulator _sim;
        private HorseRaceEventDetector _detector;
        private double _carry;
        private Dictionary<int, double> _finalOdds;
        private Dictionary<string, int> _payouts;
        private readonly List<object> _result = new List<object>();

        public override string KitId => "horse-race";
        public RacePhase Phase { get; private set; } = RacePhase.Open;
        public HorseRaceSimulator Simulator => _sim;

        public HorseRaceKit(RaceCard card, long seed, HorseRaceTuning tuning = null, IReadOnlyDictionary<int, double> forecast = null,
            int budgetPerPlayer = 1000, int houseSeedPoints = 1000)
        {
            _tuning = tuning ?? HorseRaceTuning.CreateDefault();
            var error = card == null ? "경주 카드가 없습니다." : card.Validate();
            if (!string.IsNullOrEmpty(error))
            {
                InitializationError = error;
                return;
            }
            _card = card.Clone();
            _seed = seed;
            var shares = forecast ?? HorseRaceForecaster.WinShares(_card, 200, _tuning);
            _pool = new HorsePredictionPool(shares, houseSeedPoints, budgetPerPlayer, 10, _tuning.MinOdds);
        }

        protected override GameResult DoDispatch(string player, string commandType, Dictionary<string, object> command)
        {
            switch (commandType)
            {
                case "predict":
                    return Predict(player, command);
                case "cancel_predictions":
                    RequireOpen();
                    var refunded = _pool.Cancel(player);
                    return GameResult.Accepted(new GameEvent("predictions_cancelled", new Dictionary<string, object> { ["player"] = player, ["points"] = refunded }));
                case "close":
                    if (player != RoomPlayer) throw new GameBusinessException(HorseRaceErrors.RoomOnly);
                    RequireOpen();
                    return GameResult.Accepted(StartRace());
                default:
                    throw new GameBusinessException(HorseRaceErrors.UnknownCommand);
            }
        }

        protected override IReadOnlyList<GameEvent> DoAdvance(double seconds)
        {
            if (Phase != RacePhase.Running) return Array.Empty<GameEvent>();
            _carry += seconds * _tuning.PlaybackSpeed;
            var events = new List<GameEvent>();
            while (_carry + 1e-9 >= _tuning.StepSeconds && Phase == RacePhase.Running)
            {
                _carry -= _tuning.StepSeconds;
                StepOnce(events);
            }
            return events;
        }

        protected override Dictionary<string, object> DoView(string viewer)
        {
            var horses = new List<object>();
            var odds = Phase == RacePhase.Open ? _pool.AllOdds() : _finalOdds;
            foreach (var horse in _card.Horses)
            {
                horses.Add(new Dictionary<string, object>
                {
                    ["number"] = horse.Number,
                    ["name"] = horse.Name,
                    ["style"] = horse.Style.ToString(),
                    ["jockey"] = horse.JockeyName,
                    ["jockey_style"] = horse.Jockey.ToString(),
                    ["paddock"] = _card.HintOf(horse.Number),
                    ["odds"] = odds[horse.Number],
                    ["my_points"] = _pool.StakeOf(viewer, horse.Number)
                });
            }
            var view = new Dictionary<string, object>
            {
                ["phase"] = Phase.ToString(),
                ["race_id"] = _card.RaceId,
                ["distance"] = _card.Distance,
                ["surface"] = _card.Surface.ToString(),
                ["going"] = _card.Going.ToString(),
                ["horses"] = horses,
                ["budget_left"] = _pool.BudgetPerPlayer - _pool.SpentBy(viewer)
            };
            if (_sim != null)
            {
                view["time"] = HorseRaceEventDetector.Clock(_sim, _sim.Time);
                view["runners"] = RunnerView();
            }
            if (Phase == RacePhase.Finished)
            {
                view["result"] = new List<object>(_result);
                view["my_payout"] = _payouts.TryGetValue(viewer, out var paid) ? paid : 0;
            }
            return view;
        }

        protected override Dictionary<string, object> DoSnapshot()
        {
            return new Dictionary<string, object>
            {
                ["race_id"] = _card.RaceId,
                ["seed_check"] = SeedCheck(),
                ["phase"] = Phase.ToString(),
                ["steps"] = _sim == null ? 0 : _sim.Steps,
                ["carry"] = _carry,
                ["pool"] = _pool.Snapshot()
            };
        }

        /// <summary>Restores by replaying the same number of steps; requires the same card and seed.</summary>
        protected override string DoRestore(Dictionary<string, object> data)
        {
            if (!GameSession.TryGetString(data, "race_id", out var raceId) || raceId != _card.RaceId
                || !GameSession.TryGetWholeNumber(data, "seed_check", out var check) || check != SeedCheck()
                || !GameSession.TryGetString(data, "phase", out var phaseText) || !Enum.TryParse(phaseText, out RacePhase phase)
                || !GameSession.TryGetWholeNumber(data, "steps", out var steps) || steps < 0 || steps > 100000)
            {
                return FoundationErrors.SnapshotMismatch.SafeMessage;
            }
            _pool.RestoreStakes(data.TryGetValue("pool", out var pool) ? pool as Dictionary<string, object> : null);
            Phase = RacePhase.Open;
            _sim = null;
            _result.Clear();
            if (phase != RacePhase.Open)
            {
                StartRace();
                var ignored = new List<GameEvent>();
                for (var i = 0; i < steps && Phase == RacePhase.Running; i++) StepOnce(ignored);
            }
            _carry = data.TryGetValue("carry", out var carry) && carry is double c && c >= 0 && c < _tuning.StepSeconds ? c : 0.0;
            return string.Empty;
        }

        private GameResult Predict(string player, Dictionary<string, object> command)
        {
            RequireOpen();
            if (!GameSession.TryGetWholeNumber(command, "number", out var number)) throw new GameBusinessException(HorseRaceErrors.UnknownHorse);
            if (!GameSession.TryGetWholeNumber(command, "points", out var points) || points > int.MaxValue) throw new GameBusinessException(HorseRaceErrors.InvalidPoints);
            var code = _pool.Place(player, (int)number, (int)points);
            switch (code)
            {
                case "": break;
                case "unknown_horse": throw new GameBusinessException(HorseRaceErrors.UnknownHorse);
                case "budget_exceeded": throw new GameBusinessException(HorseRaceErrors.BudgetExceeded);
                default: throw new GameBusinessException(HorseRaceErrors.InvalidPoints);
            }
            return GameResult.Accepted(new GameEvent("prediction_placed", new Dictionary<string, object>
            {
                ["player"] = player,
                ["number"] = (int)number,
                ["points"] = (int)points,
                ["odds"] = _pool.OddsOf((int)number)
            }));
        }

        private List<GameEvent> StartRace()
        {
            Phase = RacePhase.Running;
            _finalOdds = _pool.AllOdds();
            _sim = new HorseRaceSimulator(_card, _seed, _tuning);
            _detector = new HorseRaceEventDetector();
            var events = new List<GameEvent>();
            var oddsPayload = new Dictionary<string, object>();
            foreach (var kv in _finalOdds) oddsPayload[kv.Key.ToString()] = kv.Value;
            events.Add(new GameEvent("predictions_closed", new Dictionary<string, object> { ["odds"] = oddsPayload }));
            events.AddRange(_detector.Start(_sim));
            return events;
        }

        private void StepOnce(List<GameEvent> events)
        {
            _sim.Step();
            events.AddRange(_detector.AfterStep(_sim));
            if (!_sim.Finished) return;
            Phase = RacePhase.Finished;
            foreach (var number in _sim.FinishOrder) _result.Add(number);
            var winner = _sim.FinishOrder[0];
            _payouts = _pool.Settle(winner);
            var paid = new Dictionary<string, object>();
            foreach (var kv in _payouts) paid[kv.Key] = kv.Value;
            events.Add(new GameEvent("settled", new Dictionary<string, object>
            {
                ["winner"] = winner,
                ["odds"] = _finalOdds[winner],
                ["payouts"] = paid
            }));
        }

        private List<object> RunnerView()
        {
            var list = new List<object>();
            foreach (var runner in _sim.Runners)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["number"] = runner.Number,
                    ["distance"] = Math.Round(runner.Distance, 2),
                    ["lane"] = runner.Lane,
                    ["speed"] = Math.Round(runner.Velocity, 2),
                    ["spurting"] = runner.Spurting,
                    ["blocked"] = runner.Blocked,
                    ["place"] = runner.Place
                });
            }
            return list;
        }

        private void RequireOpen()
        {
            if (Phase != RacePhase.Open) throw new GameBusinessException(HorseRaceErrors.PredictionsClosed);
        }

        private long SeedCheck()
        {
            return HorseRaceForecaster.StableHash(_card.RaceId + ":" + _seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
