using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    public sealed class AbilityContext
    {
        public string Seat { get; }
        public RacerState Racer { get; }
        public CharacterDef Profile { get; }
        public List<TrapState> Traps { get; }
        public Func<int> AllocateTrapId { get; }
        public List<GameEvent> Events { get; }

        public AbilityContext(
            string seat,
            RacerState racer,
            CharacterDef profile,
            List<TrapState> traps,
            Func<int> allocateTrapId,
            List<GameEvent> events)
        {
            Seat = seat;
            Racer = racer;
            Profile = profile;
            Traps = traps;
            AllocateTrapId = allocateTrapId;
            Events = events;
        }
    }

    /// <summary>
    /// Strategy contract for character-specific abilities (Open-Closed Principle):
    /// new characters register a new ICharacterAbility without modifying SixServantsRaceKit.
    /// </summary>
    public interface ICharacterAbility
    {
        string AbilityId { get; }
        void Execute(AbilityContext ctx);
    }

    public sealed class StretchAbility : ICharacterAbility
    {
        public string AbilityId => "stretch";

        public void Execute(AbilityContext ctx)
        {
            ctx.Racer.Active = ctx.Profile.AbilityDuration;
            ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown;
            ctx.Racer.Notice = "큰 보폭 · 잠시 함정 넘기";
            ctx.Events.Add(new GameEvent("ability_used", new Dictionary<string, object>
            {
                ["player_id"] = ctx.Seat,
                ["ability"] = AbilityId
            }));
        }
    }

    public sealed class StoutAbility : ICharacterAbility
    {
        public string AbilityId => "stout";

        public void Execute(AbilityContext ctx)
        {
            if (!ctx.Racer.Water)
            {
                ctx.Racer.Notice = "앞의 파란 물을 마신 뒤 분사하세요.";
                return;
            }
            ctx.Traps.Add(new TrapState
            {
                Id = ctx.AllocateTrapId(),
                Owner = ctx.Seat,
                X = Math.Max(0.0, ctx.Racer.X - 55.0),
                Y = ctx.Racer.Y,
                Item = "water",
                Life = 14.0,
                Armed = 0.5
            });
            ctx.Racer.Water = false;
            ctx.Racer.Active = ctx.Profile.AbilityDuration;
            ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown;
            ctx.Racer.Notice = "물 분사 가속 · 뒤에 물웅덩이";
            ctx.Events.Add(new GameEvent("ability_used", new Dictionary<string, object>
            {
                ["player_id"] = ctx.Seat,
                ["ability"] = AbilityId
            }));
        }
    }

    public sealed class ListenerAbility : ICharacterAbility
    {
        public string AbilityId => "listener";

        public void Execute(AbilityContext ctx)
        {
            TrapState best = null;
            var bestDist = ctx.Profile.SenseResetRange;
            for (var i = 0; i < ctx.Traps.Count; i++)
            {
                var t = ctx.Traps[i];
                if (t.Armed > 0.0 || t.Owner == ctx.Seat) continue;
                var dist = Math.Sqrt((t.X - ctx.Racer.X) * (t.X - ctx.Racer.X) + (t.Y - ctx.Racer.Y) * (t.Y - ctx.Racer.Y));
                if (dist < bestDist) { best = t; bestDist = dist; }
            }

            if (best == null)
            {
                ctx.Racer.Active = ctx.Profile.AbilityDuration;
                ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown;
                ctx.Racer.Notice = "집중 청취 · 짧은 가속";
                ctx.Events.Add(new GameEvent("ability_used", new Dictionary<string, object>
                {
                    ["player_id"] = ctx.Seat,
                    ["ability"] = "listener_focus"
                }));
                return;
            }

            best.Owner = ctx.Seat;
            best.X = Math.Max(0.0, ctx.Racer.X - 45.0);
            best.Y = ctx.Racer.Y;
            best.Armed = 0.7;
            best.Landing = false;
            ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown;
            ctx.Racer.Notice = "적 함정을 내 뒤로 재설정했습니다.";
            ctx.Events.Add(new GameEvent("ability_used", new Dictionary<string, object>
            {
                ["player_id"] = ctx.Seat,
                ["ability"] = AbilityId
            }));
        }
    }

    public sealed class FrostAbility : ICharacterAbility
    {
        public string AbilityId => "frost";

        public void Execute(AbilityContext ctx)
        {
            ctx.Racer.Effects.RemoveAll(e => e.Polarity != "buff");
            ctx.Racer.Active = ctx.Profile.AbilityDuration;
            ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown;
            ctx.Racer.Notice = "온도 반응 강화 · 둔화 해제";
            ctx.Events.Add(new GameEvent("ability_used", new Dictionary<string, object>
            {
                ["player_id"] = ctx.Seat,
                ["ability"] = AbilityId
            }));
        }
    }

    public sealed class AbilityRegistry
    {
        private readonly Dictionary<string, ICharacterAbility> _abilities = new Dictionary<string, ICharacterAbility>();

        public AbilityRegistry Register(ICharacterAbility ability)
        {
            if (ability != null && !string.IsNullOrEmpty(ability.AbilityId))
            {
                _abilities[ability.AbilityId] = ability;
            }
            return this;
        }

        public bool TryGet(string abilityId, out ICharacterAbility ability)
        {
            ability = null;
            return !string.IsNullOrEmpty(abilityId) && _abilities.TryGetValue(abilityId, out ability);
        }

        public static AbilityRegistry CreateDefault()
        {
            return new AbilityRegistry()
                .Register(new StretchAbility())
                .Register(new StoutAbility())
                .Register(new ListenerAbility())
                .Register(new FrostAbility());
        }
    }
}
