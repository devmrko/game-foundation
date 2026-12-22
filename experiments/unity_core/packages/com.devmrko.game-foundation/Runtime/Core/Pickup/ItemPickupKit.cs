using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Standalone IGameKit wrapper around ItemPickupCoordinator for cross-engine fixture verification.
    /// </summary>
    public sealed class ItemPickupKit : AbstractGameKit
    {
        private readonly ItemPickupCoordinator _coordinator;

        public override string KitId => "item-pickup-contract";

        public ItemPickupKit(
            PickupRuleConfig config,
            IEnumerable<PickupHolderState> holders,
            IEnumerable<PickupBoxState> boxes,
            IPickupSlotPolicy slotPolicy = null)
        {
            _coordinator = new ItemPickupCoordinator(config, holders, boxes, slotPolicy);
            InitializationError = _coordinator.InitializationError;
        }

        protected override GameResult DoDispatch(string player, string commandType, Dictionary<string, object> command)
        {
            switch (commandType)
            {
                case "pickup_request":
                {
                    if (!GameSession.TryGetString(command, "target_id", out var targetId)
                        || !GameSession.TryGetString(command, "request_id", out var requestId)
                        || !ItemPickupCoordinator.TryGetBool(command, "in_range", out var inRange)
                        || !ItemPickupCoordinator.TryGetDouble(command, "contact_fraction", out var contactFraction))
                    {
                        throw new GameBusinessException(PickupErrors.InvalidContact);
                    }
                    return GameResult.Accepted(_coordinator.HandleSingleRequest(new PickupContactRequest
                    {
                        PlayerId = player,
                        TargetId = targetId,
                        RequestId = requestId,
                        InRange = inRange,
                        ContactFraction = contactFraction
                    }));
                }
                case "pickup_batch_request":
                {
                    if (player != "authority") throw new GameBusinessException(FoundationErrors.Unauthorized);
                    if (!GameSession.TryGetString(command, "target_id", out var targetId)
                        || !command.TryGetValue("contacts", out var rawContacts)
                        || !(rawContacts is List<object> list))
                    {
                        throw new GameBusinessException(PickupErrors.InvalidContact);
                    }
                    var contacts = new List<PickupContactRequest>(list.Count);
                    for (var i = 0; i < list.Count; i++)
                    {
                        if (!(list[i] is Dictionary<string, object> item)
                            || !GameSession.TryGetString(item, "player_id", out var pid)
                            || !GameSession.TryGetString(item, "request_id", out var rid)
                            || !ItemPickupCoordinator.TryGetBool(item, "in_range", out var inRange)
                            || !ItemPickupCoordinator.TryGetDouble(item, "contact_fraction", out var fraction))
                        {
                            throw new GameBusinessException(PickupErrors.InvalidContact);
                        }
                        contacts.Add(new PickupContactRequest
                        {
                            PlayerId = pid,
                            TargetId = targetId,
                            RequestId = rid,
                            InRange = inRange,
                            ContactFraction = fraction
                        });
                    }
                    return GameResult.Accepted(_coordinator.HandleBatchRequests(targetId, contacts));
                }
                case "consume_item":
                {
                    GameSession.TryGetString(command, "request_id", out var requestId);
                    return _coordinator.ConsumeItem(player, requestId ?? string.Empty);
                }
                default:
                    throw new GameBusinessException(FoundationErrors.UnknownCommand);
            }
        }

        protected override IReadOnlyList<GameEvent> DoAdvance(double seconds) => _coordinator.Advance(seconds);
        protected override Dictionary<string, object> DoView(string viewer) => _coordinator.View(viewer);
        protected override Dictionary<string, object> DoSnapshot() => _coordinator.Snapshot();
        protected override string DoRestore(Dictionary<string, object> data) => _coordinator.Restore(data);
    }
}
