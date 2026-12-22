using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Genre-neutral item pickup coordinator implementing the 0038 interaction flow
    /// with pluggable IPickupSlotPolicy (Strategy) and direct holder state updates.
    /// </summary>
    public sealed class ItemPickupCoordinator
    {
        private PickupRuleConfig _config;
        private readonly IPickupSlotPolicy _slotPolicy;
        private readonly Dictionary<string, PickupHolderState> _holders = new Dictionary<string, PickupHolderState>();
        private readonly List<string> _holderOrder = new List<string>();
        private readonly Dictionary<string, PickupBoxState> _boxes = new Dictionary<string, PickupBoxState>();
        private readonly List<string> _boxOrder = new List<string>();
        private readonly HashSet<string> _processedRequests = new HashSet<string>();

        public string InitializationError { get; }

        public ItemPickupCoordinator(
            PickupRuleConfig config,
            IEnumerable<PickupHolderState> holders,
            IEnumerable<PickupBoxState> boxes,
            IPickupSlotPolicy slotPolicy = null)
        {
            _config = (config ?? new PickupRuleConfig()).Clone();
            _slotPolicy = slotPolicy ?? new SingleSlotRejectPolicy();
            InitializationError = _config.Validate();
            if (!string.IsNullOrEmpty(InitializationError)) return;

            if (holders != null)
            {
                foreach (var holder in holders)
                {
                    if (holder == null || string.IsNullOrEmpty(holder.Id) || _holders.ContainsKey(holder.Id))
                    {
                        InitializationError = "Invalid or duplicate player id.";
                        return;
                    }
                    _holders[holder.Id] = holder.Clone();
                    _holderOrder.Add(holder.Id);
                }
            }
            if (boxes != null)
            {
                foreach (var box in boxes)
                {
                    if (box == null || string.IsNullOrEmpty(box.Id) || _boxes.ContainsKey(box.Id))
                    {
                        InitializationError = "Invalid or duplicate pickup target id.";
                        return;
                    }
                    _boxes[box.Id] = box.Clone();
                    _boxOrder.Add(box.Id);
                }
            }
        }

        public bool IsBoxReady(string targetId)
        {
            return _boxes.TryGetValue(targetId ?? string.Empty, out var box) && box.ReadyIn <= 0.0;
        }

        public bool TryGetBoxPolarity(string targetId, out string polarity)
        {
            polarity = string.Empty;
            if (!_boxes.TryGetValue(targetId ?? string.Empty, out var box)) return false;
            return _config.ItemPolarities.TryGetValue(box.Loot, out polarity);
        }

        public bool IsBoxSensedByAnyHolder(string targetId)
        {
            if (!_boxes.TryGetValue(targetId ?? string.Empty, out var box) || box.ReadyIn > 0.0) return false;
            for (var i = 0; i < _holderOrder.Count; i++)
            {
                var h = _holders[_holderOrder[i]];
                if (h.CanSensePickups && Math.Abs(box.X - h.X) <= h.SenseRange) return true;
            }
            return false;
        }

        public void OverrideBoxLoot(string targetId, string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (_boxes.TryGetValue(targetId ?? string.Empty, out var box) && box.ReadyIn <= 0.0)
            {
                box.Loot = itemId;
            }
        }

        public bool CanHolderAccept(string playerId)
        {
            return _holders.TryGetValue(playerId ?? string.Empty, out var holder)
                && _slotPolicy.Evaluate(holder).Decision == PickupSlotDecision.Accept;
        }

        public void SetHolderPosition(string playerId, double x)
        {
            if (_holders.TryGetValue(playerId ?? string.Empty, out var holder))
            {
                holder.X = x;
            }
        }

        public void UpdateHolderProfile(string playerId, double x, bool canSensePickups, double senseRange)
        {
            if (_holders.TryGetValue(playerId ?? string.Empty, out var holder))
            {
                holder.X = x;
                holder.CanSensePickups = canSensePickups;
                holder.SenseRange = senseRange;
            }
        }

        public double GetOpeningRemaining(string playerId)
        {
            return _holders.TryGetValue(playerId ?? string.Empty, out var holder) ? holder.OpeningRemaining : 0.0;
        }

        public IReadOnlyList<GameEvent> HandleSingleRequest(PickupContactRequest request)
        {
            return HandleBatchRequests(request.TargetId, new[] { request });
        }

        public IReadOnlyList<GameEvent> HandleBatchRequests(string targetId, IReadOnlyList<PickupContactRequest> contacts)
        {
            var events = new List<GameEvent>();
            if (contacts == null || contacts.Count == 0) return events;

            _boxes.TryGetValue(targetId ?? string.Empty, out var box);
            var eligible = new List<PickupContactRequest>();

            for (var i = 0; i < contacts.Count; i++)
            {
                var req = contacts[i];
                var effectiveTarget = string.IsNullOrEmpty(req.TargetId) ? targetId : req.TargetId;

                if (string.IsNullOrEmpty(req.RequestId))
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.InvalidContact));
                    continue;
                }
                if (_processedRequests.Contains(req.RequestId))
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.DuplicateRequest));
                    continue;
                }
                if (!_holders.TryGetValue(req.PlayerId ?? string.Empty, out var holder))
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.UnknownPlayer));
                    continue;
                }
                if (box == null)
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.UnknownTarget));
                    continue;
                }
                if (!req.InRange || double.IsNaN(req.ContactFraction) || double.IsInfinity(req.ContactFraction)
                    || req.ContactFraction < 0.0 || req.ContactFraction > 1.0)
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.OutOfRange));
                    continue;
                }
                if (box.ReadyIn > 0.0)
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, PickupErrors.BoxRespawning));
                    continue;
                }

                var slotCheck = _slotPolicy.Evaluate(holder);
                if (slotCheck.Decision == PickupSlotDecision.Reject)
                {
                    events.Add(RejectedEvent(req.PlayerId, effectiveTarget, req.RequestId, slotCheck.Rejection));
                    continue;
                }
                eligible.Add(req);
            }

            if (eligible.Count == 0 || box == null) return events;

            eligible.Sort((a, b) => a.ContactFraction.CompareTo(b.ContactFraction));
            var earliest = eligible[0].ContactFraction;
            var awardedAny = false;

            for (var i = 0; i < eligible.Count; i++)
            {
                var candidate = eligible[i];
                var effectiveTarget = string.IsNullOrEmpty(candidate.TargetId) ? targetId : candidate.TargetId;
                if (Math.Abs(candidate.ContactFraction - earliest) <= _config.TieEpsilon)
                {
                    var holder = _holders[candidate.PlayerId];
                    _processedRequests.Add(candidate.RequestId);
                    awardedAny = true;
                    _slotPolicy.ApplyAccepted(holder, box.Loot, _config.BoxOpenSeconds);

                    events.Add(new GameEvent("pickup_accepted", new Dictionary<string, object>
                    {
                        ["player_id"] = candidate.PlayerId,
                        ["target_id"] = effectiveTarget,
                        ["request_id"] = candidate.RequestId,
                        ["open_seconds"] = _config.BoxOpenSeconds
                    }));

                    if (_config.BoxOpenSeconds <= 0.0)
                    {
                        events.Add(new GameEvent("pickup_opened", new Dictionary<string, object>
                        {
                            ["player_id"] = candidate.PlayerId,
                            ["item_id"] = holder.Item
                        }));
                    }
                }
                else
                {
                    events.Add(RejectedEvent(candidate.PlayerId, effectiveTarget, candidate.RequestId, PickupErrors.BoxRespawning));
                }
            }

            if (awardedAny) box.ReadyIn = _config.BoxRespawnSeconds;
            return events;
        }

        public GameResult ConsumeItem(string playerId, string requestId)
        {
            if (!_holders.TryGetValue(playerId ?? string.Empty, out var holder))
            {
                return GameResult.Rejected(PickupErrors.UnknownPlayer);
            }
            if (!string.IsNullOrEmpty(requestId) && _processedRequests.Contains(requestId))
            {
                return GameResult.Accepted(new GameEvent("item_consume_rejected", new Dictionary<string, object>
                {
                    ["player_id"] = playerId,
                    ["request_id"] = requestId,
                    ["reason"] = PickupErrors.DuplicateRequest.Code,
                    ["safe_message"] = PickupErrors.DuplicateRequest.SafeMessage
                }));
            }
            if (string.IsNullOrEmpty(holder.Item))
            {
                return GameResult.Rejected("보관 중인 아이템이 없습니다.", "empty_slot", ErrorCategory.Conflict);
            }
            var used = holder.Item;
            holder.Item = string.Empty;
            if (!string.IsNullOrEmpty(requestId)) _processedRequests.Add(requestId);
            return GameResult.Accepted(new GameEvent("item_consumed", new Dictionary<string, object>
            {
                ["player_id"] = playerId,
                ["item_id"] = used
            }));
        }

        public IReadOnlyList<GameEvent> Advance(double seconds)
        {
            var events = new List<GameEvent>();
            if (seconds <= 0.0) return events;

            for (var i = 0; i < _boxOrder.Count; i++)
            {
                var box = _boxes[_boxOrder[i]];
                if (box.ReadyIn > 0.0)
                {
                    box.ReadyIn = Math.Max(0.0, box.ReadyIn - seconds);
                    if (box.ReadyIn <= 0.0)
                    {
                        if (box.RespawnQueue.Count > 0)
                        {
                            box.Loot = box.RespawnQueue[0];
                            box.RespawnQueue.RemoveAt(0);
                        }
                        events.Add(new GameEvent("pickup_respawned", new Dictionary<string, object> { ["target_id"] = box.Id }));
                    }
                }
            }

            for (var i = 0; i < _holderOrder.Count; i++)
            {
                var holder = _holders[_holderOrder[i]];
                if (holder.OpeningRemaining > 0.0)
                {
                    holder.OpeningRemaining = Math.Max(0.0, holder.OpeningRemaining - seconds);
                    if (holder.OpeningRemaining <= 0.0)
                    {
                        holder.Item = holder.PendingItem;
                        holder.PendingItem = string.Empty;
                        events.Add(new GameEvent("pickup_opened", new Dictionary<string, object>
                        {
                            ["player_id"] = holder.Id,
                            ["item_id"] = holder.Item
                        }));
                    }
                }
            }
            return events;
        }

        public Dictionary<string, object> View(string viewer)
        {
            _holders.TryGetValue(viewer ?? string.Empty, out var viewerHolder);

            var playersView = new Dictionary<string, object>();
            for (var i = 0; i < _holderOrder.Count; i++)
            {
                var holder = _holders[_holderOrder[i]];
                var entry = new Dictionary<string, object>
                {
                    ["id"] = holder.Id,
                    ["x"] = holder.X,
                    ["opening"] = holder.OpeningRemaining
                };
                if (holder.Id == viewer || (viewerHolder != null && viewerHolder.CanSensePickups
                    && Math.Abs(holder.X - viewerHolder.X) <= viewerHolder.SenseRange))
                {
                    entry["item"] = holder.Item;
                }
                playersView[holder.Id] = entry;
            }

            var boxesView = new Dictionary<string, object>();
            for (var i = 0; i < _boxOrder.Count; i++)
            {
                var box = _boxes[_boxOrder[i]];
                var entry = new Dictionary<string, object>
                {
                    ["id"] = box.Id,
                    ["x"] = box.X,
                    ["ready_in"] = box.ReadyIn
                };
                if (viewerHolder != null && viewerHolder.CanSensePickups && box.ReadyIn <= 0.0
                    && Math.Abs(box.X - viewerHolder.X) <= viewerHolder.SenseRange)
                {
                    entry["preview_polarity"] = _config.ItemPolarities.TryGetValue(box.Loot, out var p) ? p : "debuff";
                }
                boxesView[box.Id] = entry;
            }

            return new Dictionary<string, object> { ["players"] = playersView, ["boxes"] = boxesView };
        }

        public Dictionary<string, object> Snapshot()
        {
            return PickupSnapshotSerializer.Serialize(_config, _holderOrder, _holders, _boxOrder, _boxes, _processedRequests);
        }

        public string Restore(Dictionary<string, object> data)
        {
            var err = PickupSnapshotSerializer.Deserialize(
                data, out var newConfig, out var newHolderOrder, out var newHolders,
                out var newBoxOrder, out var newBoxes, out var newProcessed);
            if (!string.IsNullOrEmpty(err)) return err;

            _config = newConfig;
            _holders.Clear(); foreach (var kv in newHolders) _holders[kv.Key] = kv.Value;
            _holderOrder.Clear(); _holderOrder.AddRange(newHolderOrder);
            _boxes.Clear(); foreach (var kv in newBoxes) _boxes[kv.Key] = kv.Value;
            _boxOrder.Clear(); _boxOrder.AddRange(newBoxOrder);
            _processedRequests.Clear(); foreach (var reqId in newProcessed) _processedRequests.Add(reqId);
            return string.Empty;
        }

        private static GameEvent RejectedEvent(string playerId, string targetId, string requestId, IErrorDescriptor descriptor)
        {
            return new GameEvent("pickup_rejected", new Dictionary<string, object>
            {
                ["player_id"] = playerId ?? string.Empty,
                ["target_id"] = targetId ?? string.Empty,
                ["request_id"] = requestId ?? string.Empty,
                ["reason"] = descriptor.Code,
                ["category"] = descriptor.Category.ToString(),
                ["safe_message"] = descriptor.SafeMessage
            });
        }

        internal static bool TryGetDouble(Dictionary<string, object> dict, string key, out double value)
        {
            value = 0.0;
            if (dict == null || !dict.TryGetValue(key, out var raw) || raw == null) return false;
            switch (raw)
            {
                case double d when !double.IsNaN(d) && !double.IsInfinity(d): value = d; return true;
                case float f when !float.IsNaN(f) && !float.IsInfinity(f): value = f; return true;
                case int i: value = i; return true;
                case long l: value = l; return true;
                default: return false;
            }
        }

        internal static bool TryGetBool(Dictionary<string, object> dict, string key, out bool value)
        {
            value = false;
            if (dict == null || !dict.TryGetValue(key, out var raw) || !(raw is bool b)) return false;
            value = b;
            return true;
        }
    }
}
