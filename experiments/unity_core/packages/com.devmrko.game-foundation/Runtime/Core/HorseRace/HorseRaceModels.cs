using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>How a horse wants to run: 도주, 선행, 선입, 추입.</summary>
    public enum RunningStyle
    {
        Leader,
        Stalker,
        Midpack,
        Closer
    }

    /// <summary>Jockey tendency: changes lane preference and spurt timing, not ability.</summary>
    public enum JockeyStyle
    {
        Balanced,
        RailHugger,
        WideRunner,
        EarlyMover,
        Patient
    }

    public enum TrackSurface
    {
        Turf,
        Dirt
    }

    /// <summary>Track moisture, light to heavy: 건조, 양호, 다습, 포화, 불량.</summary>
    public enum TrackGoing
    {
        Dry = 0,
        Good = 1,
        Damp = 2,
        Wet = 3,
        Heavy = 4
    }

    public enum RacePhase
    {
        Open,
        Running,
        Finished
    }

    /// <summary>Public, reusable description of one horse. Values near 1.0 are average.</summary>
    public sealed class HorseProfile
    {
        public int Number;
        public string Name = string.Empty;
        public RunningStyle Style;
        public JockeyStyle Jockey;
        public string JockeyName = string.Empty;
        public double Speed = 1.0;
        public double Stamina = 1.0;
        public double Kick = 0.7;
        public double Guts = 0.5;
        public double Break = 0.8;
        public double Smarts = 0.5;
        public double TurfAptitude = 1.0;
        public double DirtAptitude = 1.0;
        public double HeavyAptitude;
        public double PreferredDistance = 1600.0;
        public double ConditionSpread = 0.05;

        public HorseProfile Clone()
        {
            return (HorseProfile)MemberwiseClone();
        }

        public string Validate()
        {
            if (Number < 1 || Number > 16) return "출전 번호는 1~16이어야 합니다.";
            if (string.IsNullOrWhiteSpace(Name)) return "말 이름이 비어 있습니다.";
            if (!InRange(Speed, 0.8, 1.2) || !InRange(Stamina, 0.6, 1.4)) return Name + ": 속도·지구력 범위를 벗어났습니다.";
            if (!InRange(Kick, 0, 1) || !InRange(Guts, 0, 1) || !InRange(Break, 0, 1) || !InRange(Smarts, 0, 1)) return Name + ": 0~1 능력치 범위를 벗어났습니다.";
            if (!InRange(TurfAptitude, 0.9, 1.1) || !InRange(DirtAptitude, 0.9, 1.1) || !InRange(HeavyAptitude, -1, 1)) return Name + ": 주로 적성 범위를 벗어났습니다.";
            if (!InRange(PreferredDistance, 800, 3600) || !InRange(ConditionSpread, 0, 0.15)) return Name + ": 거리 적성 또는 컨디션 폭이 올바르지 않습니다.";
            return string.Empty;
        }

        private static bool InRange(double value, double min, double max)
        {
            return !double.IsNaN(value) && value >= min && value <= max;
        }
    }

    /// <summary>
    /// One race as published before predictions open. Condition is decided when the card is made,
    /// stays hidden, and reaches viewers only as a paddock hint.
    /// </summary>
    public sealed class RaceCard
    {
        public string RaceId = string.Empty;
        public double Distance = 1600.0;
        public TrackSurface Surface = TrackSurface.Turf;
        public TrackGoing Going = TrackGoing.Good;
        public List<HorseProfile> Horses = new List<HorseProfile>();
        public Dictionary<int, double> Condition = new Dictionary<int, double>();

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(RaceId)) return "경주 ID가 비어 있습니다.";
            if (Distance < 1000 || Distance > 3200 || double.IsNaN(Distance)) return "경주 거리는 1000~3200m여야 합니다.";
            if (Horses == null || Horses.Count < 2 || Horses.Count > 16) return "출전마는 2~16두여야 합니다.";
            var seen = new HashSet<int>();
            foreach (var horse in Horses)
            {
                if (horse == null) return "비어 있는 출전마가 있습니다.";
                var error = horse.Validate();
                if (!string.IsNullOrEmpty(error)) return error;
                if (!seen.Add(horse.Number)) return "출전 번호가 중복됩니다: " + horse.Number;
            }
            foreach (var kv in Condition)
            {
                if (!seen.Contains(kv.Key) || double.IsNaN(kv.Value) || Math.Abs(kv.Value) > 0.15) return "컨디션 값이 올바르지 않습니다.";
            }
            return string.Empty;
        }

        public double ConditionOf(int number)
        {
            return Condition.TryGetValue(number, out var value) ? value : 0.0;
        }

        /// <summary>With the default ±1.5% spread, about a quarter of horses look good and a quarter poor.</summary>
        public const double PaddockHintThreshold = 0.0125;

        /// <summary>Paddock hint shown to players instead of the hidden condition value.</summary>
        public string HintOf(int number)
        {
            var value = ConditionOf(number);
            if (value >= PaddockHintThreshold) return "good";
            if (value <= -PaddockHintThreshold) return "poor";
            return "normal";
        }

        public HorseProfile Find(int number)
        {
            foreach (var horse in Horses)
            {
                if (horse.Number == number) return horse;
            }
            return null;
        }

        public RaceCard Clone()
        {
            var copy = new RaceCard
            {
                RaceId = RaceId,
                Distance = Distance,
                Surface = Surface,
                Going = Going,
                Condition = new Dictionary<int, double>(Condition)
            };
            foreach (var horse in Horses) copy.Horses.Add(horse.Clone());
            return copy;
        }
    }

    /// <summary>Mutable per-race state of one runner, owned by the simulator.</summary>
    public sealed class RunnerState
    {
        public HorseProfile Horse;
        public double Distance;
        public double Velocity;
        public int Lane;
        public double StaminaLeft;
        public double StartDelay;
        public double LaneCooldown;
        public double BlockedSeconds;
        public bool Blocked;
        public bool Spurting;
        public bool Faded;
        public bool Finished;
        /// <summary>Fell during the race: stops, does not finish, placed last.</summary>
        public bool Fell;
        /// <summary>While Time is before IncidentUntil, desired speed is multiplied by IncidentFactor.</summary>
        public double IncidentUntil;
        public double IncidentFactor = 1.0;
        public double FinishTime;
        public int Place;

        public int Number => Horse.Number;
    }
}
