using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Resolves track-floor interactions (water sources, boost pads, slow zones) for SixServantsRaceKit.
    /// </summary>
    public static class RaceTrackEffects
    {
        private const double WaterHalfW = 48.0;
        private const double WaterHalfH = 30.0;

        public static void ResolveWaterSources(
            string seat,
            RacerState r,
            CharacterDef def,
            double oldX,
            double oldY,
            double radius,
            List<WaterSourceState> sources,
            SixServantsConfig config,
            List<GameEvent> events)
        {
            if (!def.RequiresWater || r.Water || r.Active > 0.0) return;
            for (var w = 0; w < sources.Count; w++)
            {
                var src = sources[w];
                if (src.Taken.Contains(seat)) continue;
                if (RaceCollision2D.SweptCircleRectFraction(oldX, oldY, r.X, r.Y, radius, src.X, src.Y, WaterHalfW, WaterHalfH) < 0.0) continue;
                r.Water = true;
                src.Taken.Add(seat);
                r.Cooldown = Math.Max(r.Cooldown, config.WaterIntakeSeconds);
                r.Notice = "물 마심 · Z로 분사 가속";
                events.Add(new GameEvent("water_collected", new Dictionary<string, object> { ["player_id"] = seat, ["source_id"] = src.Id }));
                return;
            }
        }

        public static void ResolveTrackZones(
            string seat,
            RacerState r,
            CharacterDef def,
            double oldX,
            double oldY,
            double radius,
            TrackZoneService zoneService,
            List<GameEvent> events)
        {
            var skipSlow = (r.Kind == "stretch" && r.Active > 0.0) || def.DebuffImmune || r.HitProtection.IsProtected;
            var hitZones = zoneService.EvaluateContacts(seat, oldX, oldY, r.X, r.Y, radius, skipSlow);
            for (var i = 0; i < hitZones.Count; i++)
            {
                var z = hitZones[i];
                if (z.Kind == TrackZoneKind.BoostPad)
                {
                    var eff = new ItemDef
                    {
                        Id = z.EffectId, Name = "부스트 패드", Target = "self", Polarity = "buff", Seconds = z.Duration,
                        Modifiers = new Dictionary<string, double> { ["speed"] = z.SpeedMultiplier, ["accel"] = 1.65 }
                    };
                    RaceStatsCalculator.AddEffect(r, eff, def);
                    r.Notice = "부스트 패드 가속!";
                    events.Add(new GameEvent("boost_pad_triggered", new Dictionary<string, object> { ["player_id"] = seat, ["zone_id"] = z.Id }));
                }
                else
                {
                    var shieldIdx = r.Effects.FindIndex(e => e.Id == "shield");
                    if (shieldIdx >= 0)
                    {
                        r.Effects.RemoveAt(shieldIdx);
                        r.Notice = "보호막으로 둔화 구간 방어";
                        events.Add(new GameEvent("trap_blocked", new Dictionary<string, object> { ["player_id"] = seat, ["item_id"] = z.EffectId }));
                        continue;
                    }
                    var slow = new ItemDef
                    {
                        Id = z.EffectId, Name = "진흙 구간", Target = "trap", Polarity = "debuff", Seconds = z.Duration,
                        Modifiers = new Dictionary<string, double> { ["speed"] = z.SpeedMultiplier }
                    };
                    RaceStatsCalculator.AddEffect(r, slow, def);
                    r.HitProtection.Grant(0.8);
                    r.Notice = "둔화 구간 통과 · 속도 저하";
                    events.Add(new GameEvent("slow_zone_hit", new Dictionary<string, object> { ["player_id"] = seat, ["zone_id"] = z.Id }));
                }
            }
        }
    }
}
