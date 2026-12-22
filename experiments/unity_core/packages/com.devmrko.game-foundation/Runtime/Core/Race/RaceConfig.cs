using System.Collections.Generic;

namespace GameFoundation.Core
{
    public sealed class SeasonConfig
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Climate { get; set; } = string.Empty;
        public double From { get; set; }
        public double To { get; set; }
    }

    public sealed class ItemDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Target { get; set; } = "trap";
        public string Polarity { get; set; } = "debuff";
        public double Seconds { get; set; }
        public Dictionary<string, double> Modifiers { get; set; } = new Dictionary<string, double>();
    }

    public sealed class CharacterDef
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public double Speed { get; set; } = 195.0;
        public double Accel { get; set; } = 270.0;
        public double Steer { get; set; } = 92.0;
        public double Resistance { get; set; }
        public double HitRadius { get; set; } = 16.0;
        public string AbilityId { get; set; } = string.Empty;
        public double AbilityCooldown { get; set; } = 6.0;
        public double AbilityDuration { get; set; } = 1.4;
        public bool RequiresWater { get; set; }
        public bool DebuffImmune { get; set; }
        public bool CanSensePickups { get; set; }
        public double SenseRange { get; set; }
        public double SenseResetRange { get; set; }
        public Dictionary<string, double> EffectDurationScales { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, Dictionary<string, double>> EnvironmentModifiers { get; set; } = new Dictionary<string, Dictionary<string, double>>();
        public Dictionary<string, Dictionary<string, double>> StateModifiers { get; set; } = new Dictionary<string, Dictionary<string, double>>();
    }

    public sealed class ActiveEffectState
    {
        public string Id { get; set; } = string.Empty;
        public string Polarity { get; set; } = "debuff";
        public double Remaining { get; set; }
        public Dictionary<string, double> Modifiers { get; set; } = new Dictionary<string, double>();
    }

    public sealed class TrapState
    {
        public int Id { get; set; }
        public string Owner { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public string Item { get; set; } = string.Empty;
        public double Life { get; set; }
        public double Armed { get; set; }
        public bool Landing { get; set; }
        public double ThrowSeconds { get; set; }
        public double LaunchX { get; set; }
        public double LaunchY { get; set; }
    }

    public sealed class WaterSourceState
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public HashSet<string> Taken { get; } = new HashSet<string>();
    }

    public sealed class PickupTrackBox
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
    }

    public sealed class RacerState
    {
        public string Seat { get; set; } = string.Empty;
        public string Kind { get; set; } = "stretch";
        public double X { get; set; } = 140.0;
        public double Y { get; set; }
        public double Vx { get; set; }
        public double AxisX { get; set; }
        public double AxisY { get; set; }
        public double InputAge { get; set; }
        public List<ActiveEffectState> Effects { get; } = new List<ActiveEffectState>();
        public string Item { get; set; } = string.Empty;
        public double Opening { get; set; }
        public double Cooldown { get; set; }
        public double Active { get; set; }
        public bool Water { get; set; }
        public int Seq { get; set; } = -1;
        public string Notice { get; set; } = string.Empty;
        public string LastRejectionReason { get; set; } = string.Empty;
        public HitProtectionState HitProtection { get; } = new HitProtectionState();
        public SlipstreamState Slipstream { get; } = new SlipstreamState();
    }

    public sealed class SixServantsConfig
    {
        public double Length { get; set; } = 14400.0;
        public double Duration { get; set; } = 180.0;
        public double BoxOpenSeconds { get; set; } = 0.65;
        public double BoxRespawnSeconds { get; set; } = 6.0;
        public double HitInvulnSeconds { get; set; } = 1.6;
        public double ThrowRange { get; set; } = 900.0;
        public double ThrowLead { get; set; } = 220.0;
        public double ThrowArmingSeconds { get; set; } = 0.7;
        public double WaterStart { get; set; } = 500.0;
        public double WaterSpacing { get; set; } = 1200.0;
        public double WaterIntakeSeconds { get; set; } = 0.8;
        public List<string> BoxItems { get; set; } = new List<string> { "sleep", "shrink", "boost", "shield" };
        public List<SeasonConfig> Seasons { get; set; } = new List<SeasonConfig>();
        public Dictionary<string, CharacterDef> Characters { get; set; } = new Dictionary<string, CharacterDef>();
        public Dictionary<string, ItemDef> Items { get; set; } = new Dictionary<string, ItemDef>();

        public static SixServantsConfig CreateDefault()
        {
            var cfg = new SixServantsConfig();
            cfg.Seasons.AddRange(new[]
            {
                new SeasonConfig { Id = "spring", Name = "봄 · 정원", Climate = "spring", From = 0, To = 2800 },
                new SeasonConfig { Id = "summer", Name = "여름 · 불의 회랑", Climate = "summer", From = 2800, To = 5600 },
                new SeasonConfig { Id = "autumn", Name = "가을 · 바람길", Climate = "autumn", From = 5600, To = 8400 },
                new SeasonConfig { Id = "winter", Name = "겨울 · 얼음 정원", Climate = "winter", From = 8400, To = 11400 },
                new SeasonConfig { Id = "finish", Name = "봄 · 결승", Climate = "spring", From = 11400, To = 14401 }
            });

            cfg.Items["sleep"] = new ItemDef { Id = "sleep", Name = "잠의 마법", Target = "trap", Polarity = "debuff", Seconds = 1.6, Modifiers = new Dictionary<string, double> { ["speed"] = 0.18 } };
            cfg.Items["shrink"] = new ItemDef { Id = "shrink", Name = "축소 마법", Target = "trap", Polarity = "debuff", Seconds = 4.2, Modifiers = new Dictionary<string, double> { ["speed"] = 0.45, ["hit_radius"] = 0.42 } };
            cfg.Items["water"] = new ItemDef { Id = "water", Name = "물웅덩이", Target = "trap", Polarity = "debuff", Seconds = 2.2, Modifiers = new Dictionary<string, double> { ["speed"] = 0.38, ["steer"] = 0.55 } };
            cfg.Items["boost"] = new ItemDef { Id = "boost", Name = "질주", Target = "self", Polarity = "buff", Seconds = 2.6, Modifiers = new Dictionary<string, double> { ["speed"] = 1.9, ["accel"] = 2.4 } };
            cfg.Items["shield"] = new ItemDef { Id = "shield", Name = "보호막", Target = "self", Polarity = "buff", Seconds = 8.0 };

            cfg.Characters["stretch"] = new CharacterDef
            {
                Id = "stretch", Name = "늘어나는 하인", Speed = 195, Accel = 270, Steer = 92, Resistance = 0.0, HitRadius = 16,
                AbilityId = "stretch", AbilityCooldown = 6, AbilityDuration = 1.4,
                EffectDurationScales = new Dictionary<string, double> { ["boost"] = 1.05, ["shrink"] = 1.1 },
                EnvironmentModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["winter"] = new Dictionary<string, double> { ["speed"] = 0.92 },
                    ["autumn"] = new Dictionary<string, double> { ["speed"] = 0.95 }
                },
                StateModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["active"] = new Dictionary<string, double> { ["speed"] = 1.42 }
                }
            };
            cfg.Characters["stout"] = new CharacterDef
            {
                Id = "stout", Name = "저장하는 하인", Speed = 190, Accel = 240, Steer = 105, Resistance = 0.3, HitRadius = 20,
                AbilityId = "stout", AbilityCooldown = 6.5, AbilityDuration = 1.3, RequiresWater = true,
                EffectDurationScales = new Dictionary<string, double> { ["shrink"] = 0.75, ["boost"] = 0.9 },
                EnvironmentModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["winter"] = new Dictionary<string, double> { ["speed"] = 0.92 }
                },
                StateModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["loaded"] = new Dictionary<string, double> { ["speed"] = 0.95, ["resistance"] = 1.5, ["hit_radius"] = 1.12 },
                    ["active"] = new Dictionary<string, double> { ["speed"] = 1.38, ["accel"] = 2.4 }
                }
            };
            cfg.Characters["listener"] = new CharacterDef
            {
                Id = "listener", Name = "귀 밝은 하인", Speed = 196, Accel = 250, Steer = 125, Resistance = 0.0, HitRadius = 16,
                AbilityId = "listener", AbilityCooldown = 5, AbilityDuration = 1.0,
                DebuffImmune = true, CanSensePickups = true, SenseRange = 440, SenseResetRange = 145,
                EffectDurationScales = new Dictionary<string, double> { ["boost"] = 0.85 },
                StateModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["active"] = new Dictionary<string, double> { ["speed"] = 1.18 }
                }
            };
            cfg.Characters["frost"] = new CharacterDef
            {
                Id = "frost", Name = "온도 반전 하인", Speed = 196, Accel = 275, Steer = 115, Resistance = 0.1, HitRadius = 16,
                AbilityId = "frost", AbilityCooldown = 7.5, AbilityDuration = 2.0,
                EffectDurationScales = new Dictionary<string, double> { ["water"] = 0.8 },
                EnvironmentModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["summer"] = new Dictionary<string, double> { ["speed"] = 0.92 },
                    ["winter"] = new Dictionary<string, double> { ["speed"] = 1.15 },
                    ["autumn"] = new Dictionary<string, double> { ["speed"] = 0.97 }
                },
                StateModifiers = new Dictionary<string, Dictionary<string, double>>
                {
                    ["active"] = new Dictionary<string, double> { ["speed"] = 1.20 }
                }
            };
            return cfg;
        }
    }
}
