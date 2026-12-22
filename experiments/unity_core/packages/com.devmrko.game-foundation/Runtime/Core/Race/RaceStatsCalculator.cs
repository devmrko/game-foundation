using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    public readonly struct ComputedRaceStats
    {
        public double Speed { get; }
        public double Accel { get; }
        public double Steer { get; }
        public double Resistance { get; }
        public double HitRadius { get; }

        public ComputedRaceStats(double speed, double accel, double steer, double resistance, double hitRadius)
        {
            Speed = speed;
            Accel = accel;
            Steer = steer;
            Resistance = resistance;
            HitRadius = hitRadius;
        }
    }

    /// <summary>
    /// Pure, stateless character stat & effect calculator mirroring GFCharacterRules.
    /// </summary>
    public static class RaceStatsCalculator
    {
        public static ComputedRaceStats Compute(
            CharacterDef def,
            string climate,
            bool active,
            bool loaded,
            IReadOnlyList<ActiveEffectState> effects)
        {
            var speed = def.Speed;
            var accel = def.Accel;
            var steer = def.Steer;
            var resistance = def.Resistance;
            var hitRadius = def.HitRadius;

            void Apply(Dictionary<string, double> mods)
            {
                if (mods == null) return;
                if (mods.TryGetValue("speed", out var s)) speed *= s;
                if (mods.TryGetValue("accel", out var a)) accel *= a;
                if (mods.TryGetValue("steer", out var st)) steer *= st;
                if (mods.TryGetValue("resistance", out var res)) resistance *= res;
                if (mods.TryGetValue("hit_radius", out var hr)) hitRadius *= hr;
            }

            if (def.EnvironmentModifiers.TryGetValue(climate, out var envMods)) Apply(envMods);
            if (active && def.StateModifiers.TryGetValue("active", out var actMods)) Apply(actMods);
            if (loaded && def.StateModifiers.TryGetValue("loaded", out var loadMods)) Apply(loadMods);

            var clampedRes = RaceCollision2D.Clamp(resistance, 0.0, 1.0);
            if (effects != null)
            {
                for (var i = 0; i < effects.Count; i++)
                {
                    var eff = effects[i];
                    if (def.DebuffImmune && eff.Polarity == "debuff") continue;
                    foreach (var kv in eff.Modifiers)
                    {
                        var factor = kv.Value;
                        if (factor < 1.0 && (kv.Key == "speed" || kv.Key == "accel" || kv.Key == "steer"))
                        {
                            factor = factor + (1.0 - factor) * clampedRes;
                        }
                        if (kv.Key == "speed") speed *= factor;
                        else if (kv.Key == "accel") accel *= factor;
                        else if (kv.Key == "steer") steer *= factor;
                        else if (kv.Key == "hit_radius") hitRadius *= factor;
                    }
                }
            }
            return new ComputedRaceStats(speed, accel, steer, clampedRes, hitRadius);
        }

        public static void AddEffect(RacerState racer, ItemDef item, CharacterDef profile)
        {
            if (profile.DebuffImmune && item.Polarity == "debuff") return;
            var scale = profile.EffectDurationScales.TryGetValue(item.Id, out var sc) ? sc : 1.0;
            var duration = item.Seconds * scale;
            var existing = racer.Effects.Find(e => e.Id == item.Id);
            if (existing != null)
            {
                existing.Remaining = Math.Max(existing.Remaining, duration);
                return;
            }
            racer.Effects.Add(new ActiveEffectState
            {
                Id = item.Id,
                Polarity = item.Polarity,
                Remaining = duration,
                Modifiers = new Dictionary<string, double>(item.Modifiers)
            });
        }
    }
}
