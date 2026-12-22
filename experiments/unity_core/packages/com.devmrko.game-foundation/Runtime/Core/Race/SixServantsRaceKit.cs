using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Concrete race kit composing AbstractGameKit (Template Method), ItemPickupCoordinator + IPickupSlotPolicy (Strategy),
    /// AbilityRegistry (Strategy/OCP), IRankLootPolicy, ISlipstreamPolicy, TrackZoneService, and HitProtectionState.
    /// </summary>
    public sealed class SixServantsRaceKit : AbstractGameKit
    {
        public static readonly string[] Seats = { "black", "white" };

        private const double PickupHalfW = 44.0;
        private const double PickupHalfH = 34.0;

        public SixServantsConfig Config { get; }
        public Dictionary<string, RacerState> Racers { get; } = new Dictionary<string, RacerState>();
        public List<PickupTrackBox> TrackBoxes { get; } = new List<PickupTrackBox>();
        public List<TrapState> Traps { get; } = new List<TrapState>();
        public List<WaterSourceState> WaterSources { get; } = new List<WaterSourceState>();
        public IReadOnlyList<TrackZoneDef> TrackZones => _trackZones.Zones;

        public double Time { get; private set; }
        public double Countdown { get; private set; } = 3.0;
        public bool Started { get; private set; }
        public bool Finished { get; private set; }
        public string Winner { get; private set; } = string.Empty;
        public string FinishReason { get; private set; } = string.Empty;
        public double FinishGap { get; private set; }

        private readonly Random _rng;
        private readonly AbilityRegistry _abilities;
        private readonly IRankLootPolicy _rankLootPolicy;
        private readonly ISlipstreamPolicy _slipstreamPolicy;
        private readonly TrackZoneService _trackZones;
        private readonly ItemPickupCoordinator _pickupCoordinator;
        private int _nextTrapId = 1;
        private int _nextPickupReqId = 1;
        private int _lastCountdownWhole = 4;

        public override string KitId => "six-servants-race";

        public SixServantsRaceKit(
            SixServantsConfig config = null,
            int seed = 101,
            IPickupSlotPolicy slotPolicy = null,
            AbilityRegistry abilities = null,
            IRankLootPolicy rankLootPolicy = null,
            ISlipstreamPolicy slipstreamPolicy = null,
            IEnumerable<TrackZoneDef> trackZones = null)
        {
            Config = config ?? SixServantsConfig.CreateDefault();
            _rng = new Random(seed);
            _abilities = abilities ?? AbilityRegistry.CreateDefault();
            _rankLootPolicy = rankLootPolicy ?? RankWeightedLootPolicy.CreateDefaultRacePolicy();
            _slipstreamPolicy = slipstreamPolicy ?? new DefaultSlipstreamPolicy();

            if (Config.BoxItems == null || Config.BoxItems.Count == 0)
            {
                InitializationError = "상자 아이템 목록이 비어 있습니다.";
                return;
            }

            Racers["black"] = new RacerState { Seat = "black", Kind = "stretch", X = 140.0, Y = -45.0 };
            Racers["white"] = new RacerState { Seat = "white", Kind = "stout", X = 140.0, Y = 45.0 };

            var pickupStates = RaceTrackBuilder.BuildTrackBoxes(Config, _rng, TrackBoxes);
            RaceTrackBuilder.BuildWaterSources(Config, WaterSources);
            _trackZones = new TrackZoneService(trackZones ?? RaceTrackBuilder.BuildTrackZones(Config));
            _pickupCoordinator = BuildPickupCoordinator(pickupStates, slotPolicy);
        }

        private ItemPickupCoordinator BuildPickupCoordinator(List<PickupBoxState> boxes, IPickupSlotPolicy slotPolicy)
        {
            var polarities = new Dictionary<string, string>();
            foreach (var kv in Config.Items) polarities[kv.Key] = kv.Value.Polarity;

            var ruleCfg = new PickupRuleConfig
            {
                BoxOpenSeconds = Config.BoxOpenSeconds,
                BoxRespawnSeconds = Config.BoxRespawnSeconds,
                TieEpsilon = 0.0001,
                ItemPolarities = polarities
            };

            var holders = new List<PickupHolderState>();
            foreach (var seat in Seats)
            {
                var r = Racers[seat];
                var def = Config.Characters[r.Kind];
                holders.Add(new PickupHolderState
                {
                    Id = seat, X = r.X, Item = r.Item,
                    CanSensePickups = def.CanSensePickups, SenseRange = def.SenseRange
                });
            }
            return new ItemPickupCoordinator(ruleCfg, holders, boxes, slotPolicy);
        }

        public SeasonConfig SeasonAt(double x)
        {
            for (var i = 0; i < Config.Seasons.Count; i++)
            {
                var s = Config.Seasons[i];
                if (x >= s.From && x < s.To) return s;
            }
            return Config.Seasons[Config.Seasons.Count - 1];
        }

        public static Dictionary<string, object> PracticeBotCommand(RacerState bot, int seq, RacerState player = null)
            => RacePracticeBot.NextInput(bot, seq, player);

        protected override GameResult DoDispatch(string player, string commandType, Dictionary<string, object> command)
        {
            if (player == "authority" && commandType == "halt")
            {
                foreach (var r in Racers.Values) { r.AxisX = 0.0; r.AxisY = 0.0; r.Vx = 0.0; }
                return GameResult.Accepted();
            }
            if (player == "authority" && commandType == "start")
            {
                if (Started) throw new GameBusinessException(ErrorCategory.Conflict, "already_started", "이미 시작한 경기입니다.");
                Started = true;
                SyncHolderProfiles();
                return GameResult.Accepted(new GameEvent("race_started"));
            }
            if (!Racers.TryGetValue(player, out var racer)) throw new GameBusinessException(PickupErrors.UnknownPlayer);

            if (commandType == "select")
            {
                if (Started || !GameSession.TryGetString(command, "kind", out var kind) || !Config.Characters.ContainsKey(kind))
                {
                    throw new GameBusinessException(ErrorCategory.Validation, "invalid_select", "대기실에서 캐릭터를 골라 주세요.");
                }
                racer.Kind = kind;
                SyncHolderProfiles();
                return GameResult.Accepted(new GameEvent("character_selected", new Dictionary<string, object> { ["player_id"] = player, ["kind"] = kind }));
            }
            if (Finished || !Started) throw new GameBusinessException(ErrorCategory.Conflict, "not_playing", "진행 중인 경기에서 조작해 주세요.");
            if (commandType != "input") throw new GameBusinessException(FoundationErrors.InvalidCommand);
            if (!GameSession.TryGetWholeNumber(command, "seq", out var seq) || seq < 0 || seq > int.MaxValue || seq <= racer.Seq)
                throw new GameBusinessException(ErrorCategory.Conflict, "stale_seq", "이미 처리한 입력입니다.");
            if (!ItemPickupCoordinator.TryGetDouble(command, "x", out var ax) || Math.Abs(ax) > 1.0
                || !ItemPickupCoordinator.TryGetDouble(command, "y", out var ay) || Math.Abs(ay) > 1.0)
                throw new GameBusinessException(ErrorCategory.Validation, "invalid_axis", "이동 방향이 올바르지 않습니다.");
            if (!ItemPickupCoordinator.TryGetBool(command, "skill", out var skill)
                || !ItemPickupCoordinator.TryGetBool(command, "item", out var useItem))
                throw new GameBusinessException(ErrorCategory.Validation, "invalid_action", "능력 요청이 올바르지 않습니다.");

            racer.Seq = (int)seq;
            racer.AxisX = ax;
            racer.AxisY = ay;
            racer.InputAge = 0.0;

            var events = new List<GameEvent>();
            if (Countdown <= 0.0)
            {
                if (skill) UseSkill(player, events);
                if (useItem) UseItem(player, events);
            }
            return GameResult.Accepted(events);
        }

        private void UseSkill(string seat, List<GameEvent> events)
        {
            var r = Racers[seat];
            if (r.Cooldown > 0.0) return;
            var profile = Config.Characters[r.Kind];
            if (_abilities.TryGet(profile.AbilityId, out var ability))
            {
                ability.Execute(new AbilityContext(seat, r, profile, Traps, () => _nextTrapId++, events));
            }
        }

        private void UseItem(string seat, List<GameEvent> events)
        {
            var r = Racers[seat];
            if (string.IsNullOrEmpty(r.Item))
            {
                r.Notice = "아이템이 없습니다. 길의 상자를 획득하세요.";
                return;
            }
            var itemDef = Config.Items[r.Item];
            var consume = _pickupCoordinator.ConsumeItem(seat, string.Empty);
            if (!string.IsNullOrEmpty(consume.Error)) return;

            if (itemDef.Target == "self")
            {
                RaceStatsCalculator.AddEffect(r, itemDef, Config.Characters[r.Kind]);
                r.Item = string.Empty;
                r.Notice = itemDef.Name + " 사용";
                events.AddRange(consume.Events);
                return;
            }

            var rival = Racers[seat == "black" ? "white" : "black"];
            var trap = RaceTrapService.CreateTrap(_nextTrapId++, seat, r, rival, r.Item, Config);
            Traps.Add(trap);
            r.Item = string.Empty;
            r.Notice = itemDef.Name + (trap.Landing ? " 전방 투척" : " 뒤에 설치");
            events.AddRange(consume.Events);
            events.Add(new GameEvent("trap_placed", new Dictionary<string, object>
            {
                ["player_id"] = seat, ["item_id"] = trap.Item, ["landing"] = trap.Landing, ["x"] = trap.X, ["y"] = trap.Y
            }));
        }

        protected override IReadOnlyList<GameEvent> DoAdvance(double seconds)
        {
            var events = new List<GameEvent>();
            if (!Started || Finished) return events;

            var rest = seconds;
            while (rest > 0.00001 && !Finished)
            {
                var dt = Math.Min(rest, 1.0 / 60.0);
                if (Countdown <= 0.0) dt = Math.Min(dt, Math.Max(0.0, Config.Duration - Time));
                Step(dt, events);
                rest -= dt;
                if (dt <= 0.0) break;
            }
            return events;
        }

        private void Step(double dt, List<GameEvent> events)
        {
            if (Countdown > 0.0)
            {
                Countdown = Math.Max(0.0, Countdown - dt);
                var whole = (int)Math.Ceiling(Countdown);
                if (whole < _lastCountdownWhole)
                {
                    _lastCountdownWhole = whole;
                    events.Add(new GameEvent(whole > 0 ? "countdown_tick" : "race_go", new Dictionary<string, object> { ["count"] = whole }));
                }
                return;
            }
            Time += dt;

            AdvancePickups(dt, events);
            AdvanceTraps(dt);
            _trackZones.Advance(dt);

            var prevX = new Dictionary<string, double>();
            var prevY = new Dictionary<string, double>();
            var hitRadii = new Dictionary<string, double>();
            var finishers = new List<(string Seat, double Fraction)>();

            // All racers read the same tick-start world, regardless of seat iteration order.
            foreach (var seat in Seats)
            {
                prevX[seat] = Racers[seat].X;
                prevY[seat] = Racers[seat].Y;
            }
            foreach (var seat in Seats)
            {
                StepRacer(seat, dt, prevX, prevY, hitRadii, finishers, events);
            }

            foreach (var seat in Seats) _pickupCoordinator.SetHolderPosition(seat, Racers[seat].X);
            CollectPickupsViaCoordinator(prevX, prevY, hitRadii, events);
            ResolveFinish(dt, prevX, prevY, finishers, events);
        }

        private void AdvancePickups(double dt, List<GameEvent> events)
        {
            var pickupAdvanceEvents = _pickupCoordinator.Advance(dt);
            for (var i = 0; i < pickupAdvanceEvents.Count; i++)
            {
                var ev = pickupAdvanceEvents[i];
                events.Add(ev);
                if (ev.Type == "pickup_opened" && GameSession.TryGetString(ev.Payload, "player_id", out var pid)
                    && GameSession.TryGetString(ev.Payload, "item_id", out var itemId) && Racers.TryGetValue(pid, out var r))
                {
                    r.Item = itemId;
                    r.Opening = 0.0;
                    r.Notice = Config.Items[itemId].Name + " 획득 · X로 사용";
                }
            }
            foreach (var seat in Seats) Racers[seat].Opening = _pickupCoordinator.GetOpeningRemaining(seat);
        }

        private void AdvanceTraps(double dt)
        {
            for (var i = 0; i < Traps.Count; i++)
            {
                Traps[i].Life -= dt;
                Traps[i].Armed = Math.Max(0.0, Traps[i].Armed - dt);
            }
            Traps.RemoveAll(t => t.Life <= 0.0);
        }

        private void StepRacer(
            string seat, double dt,
            Dictionary<string, double> prevX, Dictionary<string, double> prevY, Dictionary<string, double> hitRadii,
            List<(string Seat, double Fraction)> finishers, List<GameEvent> events)
        {
            var r = Racers[seat];
            var rivalSeat = seat == "black" ? "white" : "black";
            r.Cooldown = Math.Max(0.0, r.Cooldown - dt);
            r.Active = Math.Max(0.0, r.Active - dt);
            r.HitProtection.Advance(dt);
            for (var e = 0; e < r.Effects.Count; e++) r.Effects[e].Remaining = Math.Max(0.0, r.Effects[e].Remaining - dt);
            r.Effects.RemoveAll(e => e.Remaining <= 0.0);

            r.InputAge += dt;
            if (r.InputAge > 0.6) { r.AxisX = 0.0; r.AxisY = 0.0; }

            var def = Config.Characters[r.Kind];
            var stats = RaceStatsCalculator.Compute(def, SeasonAt(r.X).Climate, r.Active > 0.0, r.Water, r.Effects);
            var slipMul = _slipstreamPolicy.EvaluateSpeedMultiplier(
                r.Slipstream, prevX[seat], prevY[seat], r.Vx, prevX[rivalSeat], prevY[rivalSeat], dt, out var slipTriggered);
            if (slipTriggered)
            {
                r.Notice = "슬립스트림 가속!";
                events.Add(new GameEvent("slipstream_triggered", new Dictionary<string, object> { ["player_id"] = seat }));
            }

            hitRadii[seat] = stats.HitRadius;

            var forward = (r.Kind == "stout" && r.Active > 0.0) ? 1.0 : r.AxisX;
            r.Vx = RaceCollision2D.MoveToward(r.Vx, forward * stats.Speed * slipMul, stats.Accel * dt);
            r.X = RaceCollision2D.Clamp(r.X + r.Vx * dt, 0.0, Config.Length);
            r.Y = RaceCollision2D.Clamp(r.Y + r.AxisY * stats.Steer * dt, -92.0, 92.0);

            RaceTrackEffects.ResolveWaterSources(seat, r, def, prevX[seat], prevY[seat], stats.HitRadius, WaterSources, Config, events);
            RaceTrackEffects.ResolveTrackZones(seat, r, def, prevX[seat], prevY[seat], stats.HitRadius, _trackZones, events);
            RaceTrapService.ResolveHits(seat, r, def, prevX[seat], prevY[seat], stats.HitRadius, Traps, Config, events);

            if (r.X >= Config.Length)
            {
                var travel = r.Vx * dt;
                finishers.Add((seat, travel > 0.0 ? RaceCollision2D.Clamp((Config.Length - prevX[seat]) / travel, 0.0, 1.0) : 0.0));
            }
        }

        private void CollectPickupsViaCoordinator(
            Dictionary<string, double> prevX, Dictionary<string, double> prevY, Dictionary<string, double> hitRadii, List<GameEvent> events)
        {
            for (var i = 0; i < TrackBoxes.Count; i++)
            {
                var box = TrackBoxes[i];
                if (!_pickupCoordinator.IsBoxReady(box.Id)) continue;
                var batch = new List<PickupContactRequest>();
                foreach (var seat in Seats)
                {
                    var r = Racers[seat];
                    var frac = RaceCollision2D.SweptCircleRectFraction(prevX[seat], prevY[seat], r.X, r.Y, hitRadii[seat], box.X, box.Y, PickupHalfW, PickupHalfH);
                    if (frac < 0.0) continue;
                    if (!_pickupCoordinator.CanHolderAccept(seat) && !(prevX[seat] < box.X && r.X >= box.X)) continue;
                    batch.Add(new PickupContactRequest
                    {
                        PlayerId = seat, TargetId = box.Id, RequestId = "race-pick-" + (_nextPickupReqId++),
                        InRange = true, ContactFraction = frac
                    });
                }
                if (batch.Count == 0) continue;

                ApplyPositionalLootBeforePickup(box.Id, batch);
                var pickupEvents = _pickupCoordinator.HandleBatchRequests(box.Id, batch);
                for (var e = 0; e < pickupEvents.Count; e++)
                {
                    var ev = pickupEvents[e];
                    events.Add(ev);
                    if (!GameSession.TryGetString(ev.Payload, "player_id", out var pid) || !Racers.TryGetValue(pid, out var r)) continue;
                    if (ev.Type == "pickup_accepted")
                    {
                        r.Item = string.Empty;
                        r.Opening = Config.BoxOpenSeconds;
                        r.LastRejectionReason = string.Empty;
                        r.Notice = "상자 개봉 중…";
                    }
                    else if (ev.Type == "pickup_rejected" && GameSession.TryGetString(ev.Payload, "reason", out var reason))
                    {
                        r.LastRejectionReason = reason;
                        if (PickupErrors.TryResolve(reason, out var descriptor)) r.Notice = descriptor.SafeMessage;
                    }
                }
            }
        }

        private void ApplyPositionalLootBeforePickup(string boxId, List<PickupContactRequest> batch)
        {
            if (_pickupCoordinator.IsBoxSensedByAnyHolder(boxId)) return;

            PickupContactRequest first = batch[0];
            for (var i = 1; i < batch.Count; i++)
            {
                if (batch[i].ContactFraction < first.ContactFraction) first = batch[i];
            }
            if (!_pickupCoordinator.CanHolderAccept(first.PlayerId)) return;

            var r = Racers[first.PlayerId];
            var rival = Racers[first.PlayerId == "black" ? "white" : "black"];
            var rank = r.X >= rival.X ? 1 : 2;
            var gap = Math.Max(0.0, rival.X - r.X);
            var ctx = new RankContext(rank, Seats.Length, gap, r.X / Math.Max(1.0, Config.Length));
            var rolled = _rankLootPolicy.RollItem(ctx, Config.BoxItems, () => _rng.NextDouble());
            _pickupCoordinator.OverrideBoxLoot(boxId, rolled);
        }

        private void ResolveFinish(
            double dt, Dictionary<string, double> prevX, Dictionary<string, double> prevY,
            List<(string Seat, double Fraction)> finishers, List<GameEvent> events)
        {
            if (finishers.Count > 0)
            {
                finishers.Sort((a, b) => a.Fraction.CompareTo(b.Fraction));
                var first = finishers[0];
                var tied = finishers.Count > 1 && Math.Abs(finishers[1].Fraction - first.Fraction) * dt <= 0.00001;
                foreach (var seat in Seats)
                {
                    var r = Racers[seat];
                    r.X = RaceCollision2D.Clamp(prevX[seat] + r.Vx * dt * first.Fraction, 0.0, Config.Length);
                    r.Y = prevY[seat] + (r.Y - prevY[seat]) * first.Fraction;
                }
                Time -= dt * (1.0 - first.Fraction);
                Finished = true;
                Winner = tied ? string.Empty : first.Seat;
                FinishReason = "finish";
                events.Add(new GameEvent("race_finished", new Dictionary<string, object> { ["winner"] = Winner, ["reason"] = FinishReason }));
            }
            else if (Time >= Config.Duration)
            {
                Finished = true;
                Winner = Math.Abs(Racers["black"].X - Racers["white"].X) < 1e-6 ? string.Empty : (Racers["black"].X > Racers["white"].X ? "black" : "white");
                FinishReason = "timeout";
                events.Add(new GameEvent("race_finished", new Dictionary<string, object> { ["winner"] = Winner, ["reason"] = FinishReason }));
            }
            if (Finished) FinishGap = Math.Abs(Racers["black"].X - Racers["white"].X);
        }

        private void SyncHolderProfiles()
        {
            foreach (var seat in Seats)
            {
                var r = Racers[seat];
                var def = Config.Characters[r.Kind];
                _pickupCoordinator.UpdateHolderProfile(seat, r.X, def.CanSensePickups, def.SenseRange);
            }
        }

        protected override Dictionary<string, object> DoView(string viewer)
            => RaceViewProjector.BuildView(this, _pickupCoordinator, viewer);

        protected override Dictionary<string, object> DoSnapshot()
        {
            return new Dictionary<string, object>
            {
                ["time"] = Time, ["countdown"] = Countdown, ["started"] = Started, ["finished"] = Finished,
                ["winner"] = Winner, ["finish_reason"] = FinishReason, ["finish_gap"] = FinishGap,
                ["pickup_coordinator"] = _pickupCoordinator.Snapshot()
            };
        }
    }
}
