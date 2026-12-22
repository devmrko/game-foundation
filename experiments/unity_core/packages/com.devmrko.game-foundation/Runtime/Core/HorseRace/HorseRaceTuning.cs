using System;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>
    /// SplitMix64. Same sequence on every runtime (Mono, IL2CPP, CoreCLR), unlike System.Random,
    /// so the server and a solo client replay the same race from the same seed.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(long seed)
        {
            _state = unchecked((ulong)seed);
        }

        public ulong State => _state;

        public ulong NextULong()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                var z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double NextDouble()
        {
            return (NextULong() >> 11) * (1.0 / 9007199254740992.0);
        }
    }

    /// <summary>
    /// Balance constants for the race simulation. Defaults were tuned with the balance check in tests/GameFoundation.Core.Tests
    /// against the targets in docs/design/0041-horse-race-core.md. Change them only with that tool.
    /// </summary>
    public sealed class HorseRaceTuning
    {
        // Race-internal seconds per step. Physics runs in race-internal time (realistic 16 m/s horses).
        public double StepSeconds = 0.1;
        // Race-internal seconds per real second. 1.63 brings a 1600 m race (about 98 s inside) to about 60 s
        // for viewers without changing the balance. Event times, records and View time are in viewer seconds.
        public double PlaybackSpeed = 1.63;
        public double BaseSpeed = 16.2;
        public double LaneWidth = 1.2;
        public double HorseLength = 2.4;
        public double LapLength = 1600.0;
        // How much of a horse's Speed deviation from 1.0 becomes cruising speed (1.0 = all of it).
        public double SpeedWeight = 0.4;
        // Speed loss per 1000 m between race distance and a horse's preferred distance.
        public double DistancePenalty = 0.015;
        public int MaxLanes = 10;
        // Hidden race-day form: each horse's cruising speed moves by up to ±FormSpread every race.
        // Drawn from the race seed (not the card), so nobody can know it before the start.
        public double FormSpread = 0.012;
        // Hidden race-day kick: the spurt speed factor moves by up to ±KickFormSpread every race.
        // It only acts in the stretch, so the field stays close and upsets come late.
        public double KickFormSpread = 0.05;

        // Incidents, drawn from the race seed so every viewer sees the same race.
        // Expected stumbles per race (any horse): speed drops to StumbleFactor for StumbleSeconds.
        public double StumbleRate = 1.0;
        public double StumbleFactor = 0.55;
        public double StumbleSeconds = 1.4;
        // Chance per race that two horses side by side bump: both drop to BumpFactor for BumpSeconds.
        public double BumpRate = 0.5;
        public double BumpFactor = 0.8;
        public double BumpSeconds = 0.9;
        // Chance per race that one horse falls; it does not finish and is placed last.
        public double FallRate = 1.0 / 12.0;

        // Cruise factor of each style in the opening 400 m and in the middle of the race.
        public double[] EarlyFactor = { 1.04, 1.015, 1.0, 0.98 };
        public double[] MiddleFactor = { 1.015, 0.99, 0.985, 0.98 };
        // How strongly the race pace pushes each style (front styles burn more on a fast pace).
        public double[] PaceWeight = { 1.0, 0.7, 0.3, 0.0 };
        public double PaceSpread = 0.05;

        // Spurt window (metres to go) and how much of the sustainable distance a jockey dares to use.
        public double SpurtMin = 250.0;
        public double SpurtMax = 800.0;
        public double SpurtReach = 1.0;
        public double JockeySpurtShift = 40.0;
        public double KickGain = 0.08;
        public double KickStaminaFull = 30.0;
        public double FadeFactor = 0.95;
        public double DuelGutsGain = 0.09;
        // Jockeys keep in touch: before their spurt, a horse this many metres behind the leader runs faster by
        // PackPull per metre (capped at PackPullMax), so the field reaches the straight in a bunch.
        public double PackPull = 0.004;
        public double PackPullMax = 0.06;
        // Gap (m) to the leader that is left alone: only horses farther back than this are pulled in.
        public double PackPullFrom = 8.0;

        public double StaminaPool = 100.0;
        public double MiddleDrain = 0.8;
        public double LateDrain = 1.5;
        public double DraftDrain = 0.75;

        public double SlowStartChance = 0.35;
        public double LaneChangeCooldown = 0.8;
        public double Acceleration = 1.6;

        // 600 m split speed against BaseSpeed: above Fast is called a fast pace, below Slow a slow pace.
        public double PaceFastRatio = 1.03;
        public double PaceSlowRatio = 0.99;

        public double MinOdds = 1.2;

        public static HorseRaceTuning CreateDefault()
        {
            return new HorseRaceTuning();
        }

        /// <summary>
        /// Course layout: the race ends at the end of the home straight. Counting back from the finish,
        /// the lap is home straight, 3·4 corner, back straight, 1·2 corner (each a quarter of the lap).
        /// </summary>
        public bool InCorner(double raceDistance, double covered)
        {
            var toFinish = raceDistance - covered;
            if (toFinish <= 0) return false;
            var quarter = LapLength / 4.0;
            var fromFinishInLap = toFinish % LapLength;
            var section = (int)Math.Floor(fromFinishInLap / quarter);
            return section == 1 || section == 3;
        }

        /// <summary>Section name used by commentary and HUD: start, back_straight, far_turn, home_straight.</summary>
        public string SectionOf(double raceDistance, double covered)
        {
            var toFinish = raceDistance - covered;
            if (toFinish <= 0) return "finish";
            var quarter = LapLength / 4.0;
            if (toFinish <= quarter) return "home_straight";
            if (toFinish <= quarter * 2) return "far_turn";
            if (covered < 400) return "start";
            return toFinish <= quarter * 3 ? "back_straight" : "first_turn";
        }

        public double CornerRadius => LapLength / 4.0 / Math.PI;
    }
}
