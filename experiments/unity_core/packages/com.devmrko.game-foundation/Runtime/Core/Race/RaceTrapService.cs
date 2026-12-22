using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Encapsulates trap placement, forward-throw targeting, and trap collision/defense resolution
    /// (stretch leap, listener debuff immunity, shield block, debuff application).
    /// </summary>
    public static class RaceTrapService
    {
        private const double TrapHalfW = 24.0;
        private const double TrapHalfH = 14.0;

        public static TrapState CreateTrap(
            int trapId,
            string seat,
            RacerState r,
            RacerState rival,
            string itemId,
            SixServantsConfig config)
        {
            var trap = new TrapState
            {
                Id = trapId,
                Owner = seat,
                X = Math.Max(0.0, r.X - 50.0),
                Y = r.Y,
                Item = itemId,
                Life = 16.0,
                Armed = 0.7
            };
            if (rival.X > r.X + 0.01
                && rival.X - r.X <= config.ThrowRange
                && rival.X + config.ThrowLead < config.Length)
            {
                trap.X = rival.X + config.ThrowLead;
                trap.Y = rival.Y;
                trap.Armed = config.ThrowArmingSeconds;
                trap.Landing = true;
                trap.ThrowSeconds = trap.Armed;
                trap.LaunchX = r.X;
                trap.LaunchY = r.Y;
            }
            return trap;
        }

        public static void ResolveHits(
            string seat,
            RacerState r,
            CharacterDef def,
            double oldX,
            double oldY,
            double radius,
            List<TrapState> traps,
            SixServantsConfig config,
            List<GameEvent> events)
        {
            for (var i = 0; i < traps.Count; i++)
            {
                var trap = traps[i];
                if (trap.Owner == seat || trap.Armed > 0.0 || trap.Life <= 0.0) continue;
                if (r.HitProtection.IsProtected) continue;
                if (RaceCollision2D.SweptCircleRectFraction(oldX, oldY, r.X, r.Y, radius, trap.X, trap.Y, TrapHalfW, TrapHalfH) < 0.0) continue;
                if (r.Kind == "stretch" && r.Active > 0.0) continue;

                var trapDef = config.Items[trap.Item];
                if (def.DebuffImmune && trapDef.Polarity == "debuff")
                {
                    trap.Life = 0.0;
                    r.Notice = "청각 회피 · 디버프 무효";
                    events.Add(new GameEvent("trap_evaded", new Dictionary<string, object> { ["player_id"] = seat, ["reason"] = "debuff_immune" }));
                    continue;
                }

                var shieldIdx = r.Effects.FindIndex(e => e.Id == "shield");
                if (shieldIdx >= 0)
                {
                    r.Effects.RemoveAt(shieldIdx);
                    trap.Life = 0.0;
                    r.Notice = "보호막으로 함정 방어";
                    events.Add(new GameEvent("trap_blocked", new Dictionary<string, object> { ["player_id"] = seat, ["item_id"] = trap.Item }));
                    continue;
                }

                RaceStatsCalculator.AddEffect(r, trapDef, def);
                r.HitProtection.Grant(config.HitInvulnSeconds);
                trap.Life = 0.0;
                r.Notice = trapDef.Name + "에 걸렸습니다.";
                events.Add(new GameEvent("trap_hit", new Dictionary<string, object> { ["player_id"] = seat, ["item_id"] = trap.Item }));
            }
        }
    }
}
