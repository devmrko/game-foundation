using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>A raw state change found during one step; HorseRaceEventDetector turns it into a game event.</summary>
    public readonly struct SimSignal
    {
        public readonly string Type;
        public readonly int Number;
        /// <summary>Second horse involved (bump), or 0.</summary>
        public readonly int Other;

        public SimSignal(string type, int number, int other = 0)
        {
            Type = type;
            Number = number;
            Other = other;
        }
    }

    /// <summary>
    /// Deterministic race simulation in fixed steps. The same card, seed and tuning always give the same race,
    /// whatever the caller's frame time. Each step first decides every runner's speed and lane from the previous
    /// state, then moves everyone, so the result does not depend on update order.
    /// </summary>
    public sealed class HorseRaceSimulator
    {
        private const double BlockedSignalSeconds = 1.0;

        private readonly List<RunnerState> _runners = new List<RunnerState>();
        private readonly DeterministicRandom _rng;
        private double[] _form;
        private double[] _kickForm;
        private readonly double[] _target;
        private readonly int[] _laneMove;
        private readonly bool[] _blockedNow;
        private readonly bool[] _drafting;
        // Incident schedule: distance at which each horse stumbles / falls (or -1), and the bump window.
        private readonly double[] _stumbleAt;
        private readonly double[] _fallAt;
        private double _bumpFrom = -1, _bumpTo = -1;

        public RaceCard Card { get; }
        public HorseRaceTuning Tuning { get; }
        public long Seed { get; }
        public double Pace { get; }
        public double Time { get; private set; }
        public int Steps { get; private set; }
        public bool Finished { get; private set; }
        public IReadOnlyList<RunnerState> Runners => _runners;
        public List<int> FinishOrder { get; } = new List<int>();
        public List<SimSignal> Signals { get; } = new List<SimSignal>();

        public HorseRaceSimulator(RaceCard card, long seed, HorseRaceTuning tuning = null)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            var error = card.Validate();
            if (!string.IsNullOrEmpty(error)) throw new ArgumentException(error, nameof(card));
            Card = card.Clone();
            Tuning = tuning ?? HorseRaceTuning.CreateDefault();
            Seed = seed;
            _rng = new DeterministicRandom(seed);
            Pace = (_rng.NextDouble() - 0.5) * Tuning.PaceSpread;

            var horses = new List<HorseProfile>(Card.Horses);
            horses.Sort((a, b) => a.Number.CompareTo(b.Number));
            for (var i = 0; i < horses.Count; i++)
            {
                var horse = horses[i];
                var slow = _rng.NextDouble() < (1.0 - horse.Break) * Tuning.SlowStartChance;
                var delay = slow ? 0.4 + _rng.NextDouble() * 0.6 : _rng.NextDouble() * 0.15;
                _runners.Add(new RunnerState
                {
                    Horse = horse,
                    Lane = Math.Min(i, Tuning.MaxLanes - 1),
                    StaminaLeft = Tuning.StaminaPool * horse.Stamina * Card.Distance / 1600.0,
                    StartDelay = delay
                });
            }
            // Separate stream so adding form does not shift the start and pace draws above.
            var formRng = new DeterministicRandom(seed ^ 0x3C6EF372FE94F82BL);
            _form = new double[_runners.Count];
            _kickForm = new double[_runners.Count];
            for (var i = 0; i < _runners.Count; i++) _form[i] = (formRng.NextDouble() * 2.0 - 1.0) * Tuning.FormSpread;
            for (var i = 0; i < _runners.Count; i++) _kickForm[i] = (formRng.NextDouble() * 2.0 - 1.0) * Tuning.KickFormSpread;
            _target = new double[_runners.Count];
            _laneMove = new int[_runners.Count];
            _blockedNow = new bool[_runners.Count];
            _drafting = new bool[_runners.Count];

            // Incidents come from their own stream, always drawn in the same order, so they do not shift the
            // draws above and a horse's incidents do not depend on what happened to others.
            var n = _runners.Count;
            var incidentRng = new DeterministicRandom(seed ^ 0x5851F42D4C957F2DL);
            _stumbleAt = new double[n];
            _fallAt = new double[n];
            var span = Math.Max(1.0, Card.Distance - 210.0);
            for (var i = 0; i < n; i++)
            {
                var roll = incidentRng.NextDouble();
                var at = 150.0 + incidentRng.NextDouble() * span;
                _stumbleAt[i] = roll < Tuning.StumbleRate / n ? at : -1;
            }
            var fallRoll = incidentRng.NextDouble();
            var fallWho = Math.Min(n - 1, (int)(incidentRng.NextDouble() * n));
            var fallAt = 250.0 + incidentRng.NextDouble() * Math.Max(1.0, Card.Distance - 400.0);
            for (var i = 0; i < n; i++) _fallAt[i] = fallRoll < Tuning.FallRate && i == fallWho ? fallAt : -1;
            var bumpRoll = incidentRng.NextDouble();
            var bumpAt = 200.0 + incidentRng.NextDouble() * Math.Max(1.0, Card.Distance - 450.0);
            if (bumpRoll < Tuning.BumpRate)
            {
                _bumpFrom = bumpAt;
                _bumpTo = bumpAt + 250.0;
            }
        }

        /// <summary>Starts any incident whose distance has been reached. Runs before speeds are decided.</summary>
        private void Incidents()
        {
            for (var i = 0; i < _runners.Count; i++)
            {
                var r = _runners[i];
                if (r.Finished || r.Fell) continue;
                if (_fallAt[i] > 0 && r.Distance >= _fallAt[i])
                {
                    _fallAt[i] = -1;
                    r.Fell = true;
                    r.Blocked = false;
                    Signals.Add(new SimSignal("fall", r.Number));
                    continue;
                }
                if (_stumbleAt[i] > 0 && r.Distance >= _stumbleAt[i])
                {
                    _stumbleAt[i] = -1;
                    Hit(r, Tuning.StumbleFactor, Tuning.StumbleSeconds);
                    Signals.Add(new SimSignal("stumble", r.Number));
                }
            }
            if (_bumpFrom < 0) return;
            var lead = 0.0;
            foreach (var r in _runners) lead = Math.Max(lead, r.Distance);
            if (lead < _bumpFrom) return;
            if (lead > _bumpTo)
            {
                _bumpFrom = -1;
                return;
            }
            // The closest pair running side by side (adjacent lanes, within half a length) bumps.
            RunnerState a = null, b = null;
            var best = double.MaxValue;
            for (var i = 0; i < _runners.Count; i++)
            for (var j = i + 1; j < _runners.Count; j++)
            {
                var x = _runners[i];
                var y = _runners[j];
                if (!Running(x) || !Running(y) || Math.Abs(x.Lane - y.Lane) != 1) continue;
                var gap = Math.Abs(x.Distance - y.Distance);
                if (gap < 1.2 && gap < best)
                {
                    best = gap;
                    a = x;
                    b = y;
                }
            }
            if (a == null) return;
            _bumpFrom = -1;
            Hit(a, Tuning.BumpFactor, Tuning.BumpSeconds);
            Hit(b, Tuning.BumpFactor, Tuning.BumpSeconds);
            Signals.Add(new SimSignal("bump", a.Number, b.Number));
        }

        private void Hit(RunnerState r, double factor, double seconds)
        {
            r.IncidentUntil = Time + seconds;
            r.IncidentFactor = factor;
        }

        private bool Running(RunnerState r)
        {
            return !r.Finished && !r.Fell && Time >= r.StartDelay;
        }

        public void Step()
        {
            Signals.Clear();
            if (Finished) return;
            var dt = Tuning.StepSeconds;
            Time += dt;
            Steps += 1;
            Incidents();
            for (var i = 0; i < _runners.Count; i++) Decide(i, dt);
            var finishedNow = new List<RunnerState>();
            for (var i = 0; i < _runners.Count; i++) Move(i, dt, finishedNow);
            finishedNow.Sort((a, b) => a.FinishTime != b.FinishTime ? a.FinishTime.CompareTo(b.FinishTime) : a.Number.CompareTo(b.Number));
            foreach (var runner in finishedNow)
            {
                FinishOrder.Add(runner.Number);
                runner.Place = FinishOrder.Count;
                Signals.Add(new SimSignal("finish", runner.Number));
            }
            var fallen = 0;
            foreach (var r in _runners) if (r.Fell && !r.Finished) fallen += 1;
            if (FinishOrder.Count + fallen == _runners.Count || Time > Card.Distance / 4.0) ForceFinish();
        }

        public void RunToEnd()
        {
            while (!Finished) Step();
        }

        public RunnerState Find(int number)
        {
            foreach (var runner in _runners)
            {
                if (runner.Number == number) return runner;
            }
            return null;
        }

        private void Decide(int i, double dt)
        {
            var r = _runners[i];
            _target[i] = 0;
            _laneMove[i] = 0;
            _blockedNow[i] = false;
            _drafting[i] = false;
            if (r.Finished || r.Fell || Time < r.StartDelay) return;
            _drafting[i] = r.Distance > 400 && (AheadInLane(r, r.Lane, 0.5, 4.0) != null
                || AheadInLane(r, r.Lane - 1, 0.5, 4.0) != null || AheadInLane(r, r.Lane + 1, 0.5, 4.0) != null);
            r.LaneCooldown = Math.Max(0, r.LaneCooldown - dt);
            var desired = DesiredSpeed(r);
            if (Time < r.IncidentUntil) desired *= r.IncidentFactor;
            var ahead = AheadInLane(r, r.Lane, 0.0, Tuning.HorseLength + 0.6);
            if (ahead != null && desired > ahead.Velocity)
            {
                var move = ChooseLane(r);
                if (move != 0) _laneMove[i] = move;
                else
                {
                    desired = Math.Min(desired, ahead.Velocity * 0.995);
                    _blockedNow[i] = true;
                }
            }
            else if (WantsRail(r) && r.LaneCooldown <= 0 && LaneClear(r, r.Lane - 1))
            {
                _laneMove[i] = -1;
            }
            _target[i] = desired;
        }

        private void Move(int i, double dt, List<RunnerState> finishedNow)
        {
            var r = _runners[i];
            if (r.Finished || Time < r.StartDelay) return;
            if (r.Fell)
            {
                // Slides to a stop where it fell.
                r.Velocity *= Math.Max(0.0, 1.0 - dt * 2.5);
                r.Distance += r.Velocity * dt;
                return;
            }
            if (_laneMove[i] != 0)
            {
                r.Lane += _laneMove[i];
                r.LaneCooldown = Tuning.LaneChangeCooldown;
                if (r.BlockedSeconds >= BlockedSignalSeconds) Signals.Add(new SimSignal("gap_opened", r.Number));
                r.Blocked = false;
                r.BlockedSeconds = 0;
            }
            else if (_blockedNow[i])
            {
                var before = r.BlockedSeconds;
                r.Blocked = true;
                r.BlockedSeconds += dt;
                if (before < BlockedSignalSeconds && r.BlockedSeconds >= BlockedSignalSeconds) Signals.Add(new SimSignal("blocked", r.Number));
            }
            else
            {
                r.Blocked = false;
                r.BlockedSeconds = 0;
            }

            r.Velocity += (_target[i] - r.Velocity) * Math.Min(1.0, dt * Tuning.Acceleration);
            var step = r.Velocity * dt;
            if (Tuning.InCorner(Card.Distance, r.Distance))
            {
                var radius = Tuning.CornerRadius;
                step *= radius / (radius + r.Lane * Tuning.LaneWidth);
            }
            r.Distance += step;
            Drain(r, dt, _drafting[i]);
            if (r.Distance >= Card.Distance && step > 0)
            {
                var over = r.Distance - Card.Distance;
                r.FinishTime = Time - dt * (over / step);
                r.Distance = Card.Distance;
                r.Finished = true;
                finishedNow.Add(r);
            }
        }

        private double LeaderDistance()
        {
            var best = 0.0;
            foreach (var o in _runners) if (!o.Fell && o.Distance > best) best = o.Distance;
            return best;
        }

        private double DesiredSpeed(RunnerState r)
        {
            var t = Tuning;
            var h = r.Horse;
            var style = (int)h.Style;
            var baseSpeed = t.BaseSpeed * (1.0 + (h.Speed - 1.0) * t.SpeedWeight) * (1.0 + Card.ConditionOf(h.Number)) * (1.0 + _form[_runners.IndexOf(r)]) * SurfaceFactor(h) * GoingFactor(h) * DistanceFactor(h);
            double factor;
            if (r.Distance < 400) factor = t.EarlyFactor[style] + Pace * t.PaceWeight[style];
            else if (!r.Spurting && !ShouldSpurt(r, baseSpeed)) factor = t.MiddleFactor[style] + Pace * t.PaceWeight[style];
            else
            {
                if (!r.Spurting)
                {
                    r.Spurting = true;
                    Signals.Add(new SimSignal("spurt_start", r.Number));
                }
                factor = 1.0 + (h.Kick * t.KickGain + _kickForm[_runners.IndexOf(r)]) * Clamp01(r.StaminaLeft / t.KickStaminaFull);
            }
            if (!r.Spurting && r.Distance >= 400 && t.PackPull > 0) factor += Math.Min(t.PackPullMax, Math.Max(0.0, LeaderDistance() - r.Distance - t.PackPullFrom) * t.PackPull);
            if (Card.Distance - r.Distance < 300 && HasDuelPartner(r)) factor += h.Guts * t.DuelGutsGain;
            if (r.StaminaLeft <= 0) factor = Math.Min(factor, t.FadeFactor);
            return baseSpeed * factor;
        }

        /// <summary>
        /// The jockey asks for the spurt when the stamina left can hold the kick speed to the finish,
        /// within SpurtMin..SpurtMax metres to go. EarlyMover goes a little sooner, Patient a little later.
        /// </summary>
        private bool ShouldSpurt(RunnerState r, double baseSpeed)
        {
            var t = Tuning;
            var toGo = Card.Distance - r.Distance;
            if (toGo > t.SpurtMax) return false;
            if (toGo <= t.SpurtMin) return true;
            var kickSpeed = baseSpeed * (1.0 + r.Horse.Kick * t.KickGain);
            var ratio = kickSpeed / t.BaseSpeed;
            var sustain = Math.Max(0.0, r.StaminaLeft) / (t.LateDrain * ratio * ratio) * kickSpeed * t.SpurtReach;
            var shift = r.Horse.Jockey == JockeyStyle.EarlyMover ? t.JockeySpurtShift
                : r.Horse.Jockey == JockeyStyle.Patient ? -t.JockeySpurtShift : 0.0;
            return toGo <= sustain + shift;
        }

        private double SurfaceFactor(HorseProfile h)
        {
            return Card.Surface == TrackSurface.Turf ? h.TurfAptitude : h.DirtAptitude;
        }

        private double GoingFactor(HorseProfile h)
        {
            var heaviness = (int)Card.Going;
            return 1.0 - heaviness * 0.003 + heaviness * 0.004 * h.HeavyAptitude;
        }

        private double DistanceFactor(HorseProfile h)
        {
            return 1.0 - Math.Abs(Card.Distance - h.PreferredDistance) / 1000.0 * Tuning.DistancePenalty;
        }

        private void Drain(RunnerState r, double dt, bool drafting)
        {
            var ratio = r.Velocity / Tuning.BaseSpeed;
            var squared = ratio * ratio;
            var effort = r.Spurting ? squared : squared * squared * squared;
            var rate = r.Spurting ? Tuning.LateDrain : Tuning.MiddleDrain;
            if (drafting) rate *= Tuning.DraftDrain;
            r.StaminaLeft -= dt * effort * rate;
            if (r.StaminaLeft <= 0 && !r.Faded)
            {
                r.Faded = true;
                Signals.Add(new SimSignal("fade", r.Number));
            }
        }

        private int ChooseLane(RunnerState r)
        {
            if (r.LaneCooldown > 0) return 0;
            var noticed = _rng.NextDouble() < 0.1 + r.Horse.Smarts * 0.35;
            if (!noticed) return 0;
            var h = r.Horse;
            var outwardFirst = h.Jockey != JockeyStyle.RailHugger
                && (h.Style == RunningStyle.Closer || h.Style == RunningStyle.Midpack || h.Jockey == JockeyStyle.WideRunner);
            var first = outwardFirst ? 1 : -1;
            if (LaneClear(r, r.Lane + first)) return first;
            if (LaneClear(r, r.Lane - first)) return -first;
            return 0;
        }

        /// <summary>Horses save ground by moving toward the rail when there is room, except while spurting.</summary>
        private static bool WantsRail(RunnerState r)
        {
            if (r.Lane == 0 || r.Spurting) return false;
            return r.Horse.Jockey != JockeyStyle.WideRunner || r.Lane > 1;
        }

        private bool LaneClear(RunnerState r, int lane)
        {
            if (lane < 0 || lane >= Tuning.MaxLanes) return false;
            var room = Tuning.HorseLength + 0.3;
            foreach (var other in _runners)
            {
                if (other == r || other.Finished || other.Fell || other.Lane != lane) continue;
                if (Math.Abs(other.Distance - r.Distance) < room) return false;
            }
            return true;
        }

        private RunnerState AheadInLane(RunnerState r, int lane, double minGap, double maxGap)
        {
            RunnerState nearest = null;
            foreach (var other in _runners)
            {
                if (other == r || other.Finished || other.Fell || other.Lane != lane) continue;
                var gap = other.Distance - r.Distance;
                if (gap <= 0 || gap < minGap || gap > maxGap) continue;
                if (nearest == null || gap < nearest.Distance - r.Distance) nearest = other;
            }
            return nearest;
        }

        private bool HasDuelPartner(RunnerState r)
        {
            foreach (var other in _runners)
            {
                if (other == r || other.Finished || other.Fell) continue;
                if (Math.Abs(other.Lane - r.Lane) <= 1 && Math.Abs(other.Distance - r.Distance) < 1.0) return true;
            }
            return false;
        }

        private void ForceFinish()
        {
            if (FinishOrder.Count < _runners.Count)
            {
                var rest = new List<RunnerState>();
                foreach (var runner in _runners)
                {
                    if (!runner.Finished) rest.Add(runner);
                }
                // Horses still running place ahead of fallen ones; each group by distance covered.
                rest.Sort((a, b) => a.Fell != b.Fell ? a.Fell.CompareTo(b.Fell) : a.Distance != b.Distance ? b.Distance.CompareTo(a.Distance) : a.Number.CompareTo(b.Number));
                foreach (var runner in rest)
                {
                    runner.Finished = true;
                    runner.FinishTime = Time;
                    FinishOrder.Add(runner.Number);
                    runner.Place = FinishOrder.Count;
                    Signals.Add(new SimSignal("finish", runner.Number));
                }
            }
            Finished = true;
        }

        private static double Clamp01(double value)
        {
            return value < 0 ? 0 : value > 1 ? 1 : value;
        }
    }
}
