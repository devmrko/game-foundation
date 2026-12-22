using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>
    /// Turns simulator signals and positions into the race's decisive moments. Every event carries
    /// "t" (race seconds) and "tension" (0-100) so a camera director and commentary can pick what to show.
    /// Event types: gate_open, slow_start, lead_taken, pace_called, spurt_start, blocked, gap_opened,
    /// fade, lead_change, duel, finish, photo_finish, result.
    /// </summary>
    public sealed class HorseRaceEventDetector
    {
        public const double SlowStartSeconds = 0.4;
        public const double PhotoFinishMeters = 0.6;
        private const double LeadHysteresis = 0.3;
        private const double DuelSeconds = 1.5;

        private readonly HashSet<int> _blockedReported = new HashSet<int>();
        private int _leader = -1;
        private bool _leadTaken;
        private bool _paceCalled;
        private bool _duelReported;
        private double _duelTime;
        private bool _resultReported;

        public List<GameEvent> Start(HorseRaceSimulator sim)
        {
            var events = new List<GameEvent> { Make(sim, "gate_open", 0.0, 40, null) };
            foreach (var runner in sim.Runners)
            {
                if (runner.StartDelay >= SlowStartSeconds)
                {
                    events.Add(Make(sim, "slow_start", runner.StartDelay, 50, new Dictionary<string, object> { ["number"] = runner.Number }));
                }
            }
            return events;
        }

        public List<GameEvent> AfterStep(HorseRaceSimulator sim)
        {
            var events = new List<GameEvent>();
            var t = sim.Time;
            var order = OrderByPosition(sim);
            foreach (var signal in sim.Signals)
            {
                var runner = sim.Find(signal.Number);
                var who = new Dictionary<string, object> { ["number"] = signal.Number };
                switch (signal.Type)
                {
                    case "spurt_start":
                        events.Add(Make(sim, "spurt_start", t, 45, who));
                        break;
                    case "blocked":
                        if (sim.Card.Distance - runner.Distance <= 700 && _blockedReported.Add(signal.Number)) events.Add(Make(sim, "blocked", t, 75, who));
                        break;
                    case "gap_opened":
                        if (_blockedReported.Contains(signal.Number)) events.Add(Make(sim, "gap_opened", t, 70, who));
                        break;
                    case "fade":
                        if (order.IndexOf(runner) < 3) events.Add(Make(sim, "fade", t, 60, who));
                        break;
                    case "stumble":
                        events.Add(Make(sim, "stumble", t, 70, who));
                        break;
                    case "bump":
                        who["other"] = signal.Other;
                        events.Add(Make(sim, "bump", t, 72, who));
                        break;
                    case "fall":
                        events.Add(Make(sim, "fall", t, 95, who));
                        break;
                    case "finish":
                        who["place"] = runner.Place;
                        who["time"] = Clock(sim, runner.FinishTime);
                        events.Add(Make(sim, "finish", runner.FinishTime, runner.Place == 1 ? 90 : 20, who));
                        if (runner.Place == 2) AddPhotoFinish(sim, runner, events);
                        break;
                }
            }
            TrackLeader(sim, order, events);
            TrackPace(sim, order, events);
            TrackDuel(sim, order, events);
            if (sim.Finished && !_resultReported)
            {
                _resultReported = true;
                AddResult(sim, events);
            }
            return events;
        }

        public static string MarginCode(double meters)
        {
            if (meters < 0.3) return "nose";
            if (meters < 0.6) return "head";
            if (meters < 1.2) return "neck";
            if (meters < 1.8) return "half";
            var lengths = Math.Round(meters / 2.4 * 2.0, MidpointRounding.AwayFromZero) / 2.0;
            return lengths.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Distance between two consecutive finishers, from finish times and the leader's speed.</summary>
        public static double GapMeters(RunnerState ahead, RunnerState behind)
        {
            return Math.Max(0.0, (behind.FinishTime - ahead.FinishTime) * Math.Max(1.0, ahead.Velocity));
        }

        private void TrackLeader(HorseRaceSimulator sim, List<RunnerState> order, List<GameEvent> events)
        {
            var leader = order[0];
            if (!_leadTaken)
            {
                if (leader.Distance < 300) return;
                _leadTaken = true;
                _leader = leader.Number;
                events.Add(Make(sim, "lead_taken", sim.Time, 30, new Dictionary<string, object> { ["number"] = leader.Number }));
                return;
            }
            if (leader.Number == _leader) return;
            var current = sim.Find(_leader);
            if (leader.Distance - current.Distance < LeadHysteresis && !current.Finished) return;
            if (current.Finished && current.Place == 1) return;
            var previous = _leader;
            _leader = leader.Number;
            if (!(current.Finished || leader.Finished))
            {
                var late = leader.Distance >= sim.Card.Distance - 600;
                events.Add(Make(sim, "lead_change", sim.Time, late ? 80 : 45, new Dictionary<string, object> { ["number"] = leader.Number, ["previous"] = previous }));
            }
        }

        private void TrackPace(HorseRaceSimulator sim, List<RunnerState> order, List<GameEvent> events)
        {
            if (_paceCalled || order[0].Distance < 600) return;
            _paceCalled = true;
            var ratio = 600.0 / sim.Time / sim.Tuning.BaseSpeed;
            var pace = ratio >= sim.Tuning.PaceFastRatio ? "fast" : ratio <= sim.Tuning.PaceSlowRatio ? "slow" : "average";
            events.Add(Make(sim, "pace_called", sim.Time, 35, new Dictionary<string, object>
            {
                ["pace"] = pace,
                ["split600"] = Clock(sim, sim.Time),
                ["number"] = order[0].Number
            }));
        }

        private void TrackDuel(HorseRaceSimulator sim, List<RunnerState> order, List<GameEvent> events)
        {
            if (_duelReported || order.Count < 2) return;
            var a = order[0];
            var b = order[1];
            var close = !a.Finished && !b.Finished
                && sim.Card.Distance - a.Distance < 300
                && Math.Abs(a.Lane - b.Lane) <= 1
                && a.Distance - b.Distance < 1.0;
            _duelTime = close ? _duelTime + sim.Tuning.StepSeconds : 0.0;
            if (_duelTime + 1e-9 < DuelSeconds) return;
            _duelReported = true;
            events.Add(Make(sim, "duel", sim.Time, 85, new Dictionary<string, object>
            {
                ["numbers"] = new List<object> { a.Number, b.Number }
            }));
        }

        private static void AddResult(HorseRaceSimulator sim, List<GameEvent> events)
        {
            var order = new List<object>();
            var margins = new List<object>();
            var times = new List<object>();
            RunnerState previous = null;
            foreach (var number in sim.FinishOrder)
            {
                var runner = sim.Find(number);
                order.Add(number);
                times.Add(runner.Fell ? "fell" : (object)Clock(sim, runner.FinishTime));
                if (previous != null) margins.Add(runner.Fell ? "fell" : MarginCode(GapMeters(previous, runner)));
                previous = runner;
            }
            events.Add(Make(sim, "result", sim.Time, 50, new Dictionary<string, object>
            {
                ["order"] = order,
                ["margins"] = margins,
                ["times"] = times
            }));
        }

        /// <summary>Called when the runner-up crosses: a photo is announced at that moment, before the rest finish.</summary>
        private static void AddPhotoFinish(HorseRaceSimulator sim, RunnerState second, List<GameEvent> events)
        {
            var first = sim.Find(sim.FinishOrder[0]);
            var gap = GapMeters(first, second);
            if (gap >= PhotoFinishMeters) return;
            events.Add(Make(sim, "photo_finish", second.FinishTime, 95, new Dictionary<string, object>
            {
                ["numbers"] = new List<object> { first.Number, second.Number },
                ["margin"] = MarginCode(gap)
            }));
        }

        private static List<RunnerState> OrderByPosition(HorseRaceSimulator sim)
        {
            var order = new List<RunnerState>(sim.Runners);
            order.Sort((a, b) =>
            {
                if (a.Finished && b.Finished) return a.Place.CompareTo(b.Place);
                if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
                return a.Distance != b.Distance ? b.Distance.CompareTo(a.Distance) : a.Number.CompareTo(b.Number);
            });
            return order;
        }

        /// <summary>Race-internal seconds to the seconds viewers see (divided by PlaybackSpeed).</summary>
        public static double Clock(HorseRaceSimulator sim, double simSeconds)
        {
            return Math.Round(simSeconds / sim.Tuning.PlaybackSpeed, 2);
        }

        private static GameEvent Make(HorseRaceSimulator sim, string type, double simSeconds, int tension, Dictionary<string, object> payload)
        {
            var data = payload ?? new Dictionary<string, object>();
            data["t"] = Clock(sim, simSeconds);
            data["tension"] = tension;
            return new GameEvent(type, data);
        }
    }
}
