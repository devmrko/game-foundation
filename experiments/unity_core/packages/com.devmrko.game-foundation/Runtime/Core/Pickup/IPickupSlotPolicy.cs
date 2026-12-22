namespace GameFoundation.Core
{
    public enum PickupSlotDecision
    {
        Accept,
        Reject
    }

    public readonly struct PickupSlotCheck
    {
        public PickupSlotDecision Decision { get; }
        public IErrorDescriptor Rejection { get; }

        private PickupSlotCheck(PickupSlotDecision decision, IErrorDescriptor rejection)
        {
            Decision = decision;
            Rejection = rejection;
        }

        public static PickupSlotCheck Allow() => new PickupSlotCheck(PickupSlotDecision.Accept, null);
        public static PickupSlotCheck Deny(IErrorDescriptor error) => new PickupSlotCheck(PickupSlotDecision.Reject, error);
    }

    /// <summary>
    /// Strategy contract for inventory slot acceptance when a player contacts a ready pickup box.
    /// Swap policy implementations without modifying ItemPickupCoordinator.
    /// </summary>
    public interface IPickupSlotPolicy
    {
        PickupSlotCheck Evaluate(PickupHolderState holder);
        void ApplyAccepted(PickupHolderState holder, string loot, double openSeconds);
    }

    /// <summary>
    /// Default 1-slot policy: rejects pickup while holding an item or opening a box.
    /// </summary>
    public sealed class SingleSlotRejectPolicy : IPickupSlotPolicy
    {
        public PickupSlotCheck Evaluate(PickupHolderState holder)
        {
            if (!string.IsNullOrEmpty(holder.Item))
            {
                return PickupSlotCheck.Deny(PickupErrors.SlotOccupied);
            }
            if (holder.OpeningRemaining > 0.0)
            {
                return PickupSlotCheck.Deny(PickupErrors.OpeningInProgress);
            }
            return PickupSlotCheck.Allow();
        }

        public void ApplyAccepted(PickupHolderState holder, string loot, double openSeconds)
        {
            if (openSeconds <= 0.0)
            {
                holder.Item = loot;
                holder.PendingItem = string.Empty;
                holder.OpeningRemaining = 0.0;
            }
            else
            {
                holder.PendingItem = loot;
                holder.OpeningRemaining = openSeconds;
            }
        }
    }

    /// <summary>
    /// Alternative 1-slot policy: replaces held item with newly picked box (still rejects mid-open).
    /// </summary>
    public sealed class SingleSlotReplacePolicy : IPickupSlotPolicy
    {
        public PickupSlotCheck Evaluate(PickupHolderState holder)
        {
            if (holder.OpeningRemaining > 0.0)
            {
                return PickupSlotCheck.Deny(PickupErrors.OpeningInProgress);
            }
            return PickupSlotCheck.Allow();
        }

        public void ApplyAccepted(PickupHolderState holder, string loot, double openSeconds)
        {
            holder.Item = string.Empty;
            if (openSeconds <= 0.0)
            {
                holder.Item = loot;
                holder.PendingItem = string.Empty;
                holder.OpeningRemaining = 0.0;
            }
            else
            {
                holder.PendingItem = loot;
                holder.OpeningRemaining = openSeconds;
            }
        }
    }
}
