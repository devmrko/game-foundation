using System.Collections.Generic;

namespace GameFoundation.Core
{
    public static class PickupRejectionReason
    {
        public const string OutOfRange = "out_of_range";
        public const string BoxRespawning = "box_respawning";
        public const string SlotOccupied = "slot_occupied";
        public const string OpeningInProgress = "opening_in_progress";
        public const string DuplicateRequest = "duplicate_request";
        public const string UnknownTarget = "unknown_target";
        public const string UnknownPlayer = "unknown_player";
        public const string InvalidContact = "invalid_contact";
    }

    public sealed class PickupRuleConfig
    {
        public double BoxOpenSeconds { get; set; } = 0.65;
        public double BoxRespawnSeconds { get; set; } = 6.0;
        public double TieEpsilon { get; set; } = 0.0001;
        public Dictionary<string, string> ItemPolarities { get; set; } = new Dictionary<string, string>();

        public string Validate()
        {
            if (!IsFiniteNonNegative(BoxOpenSeconds) || BoxOpenSeconds > 30.0)
            {
                return "box_open_seconds must be a finite number in [0, 30].";
            }
            if (!IsFiniteNonNegative(BoxRespawnSeconds) || BoxRespawnSeconds > 600.0)
            {
                return "box_respawn_seconds must be a finite number in [0, 600].";
            }
            if (!IsFiniteNonNegative(TieEpsilon) || TieEpsilon > 1.0)
            {
                return "tie_epsilon must be a finite number in [0, 1].";
            }
            return string.Empty;
        }

        public PickupRuleConfig Clone()
        {
            return new PickupRuleConfig
            {
                BoxOpenSeconds = BoxOpenSeconds,
                BoxRespawnSeconds = BoxRespawnSeconds,
                TieEpsilon = TieEpsilon,
                ItemPolarities = new Dictionary<string, string>(ItemPolarities ?? new Dictionary<string, string>()),
            };
        }

        internal static bool IsFiniteNonNegative(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0.0;
        }
    }

    public sealed class PickupHolderState
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public string Item { get; set; } = string.Empty;
        public string PendingItem { get; set; } = string.Empty;
        public double OpeningRemaining { get; set; }
        public bool CanSensePickups { get; set; }
        public double SenseRange { get; set; }

        public PickupHolderState Clone()
        {
            return new PickupHolderState
            {
                Id = Id,
                X = X,
                Item = Item,
                PendingItem = PendingItem,
                OpeningRemaining = OpeningRemaining,
                CanSensePickups = CanSensePickups,
                SenseRange = SenseRange,
            };
        }
    }

    public sealed class PickupBoxState
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public string Loot { get; set; } = string.Empty;
        public double ReadyIn { get; set; }
        public List<string> RespawnQueue { get; set; } = new List<string>();

        public PickupBoxState Clone()
        {
            return new PickupBoxState
            {
                Id = Id,
                X = X,
                Loot = Loot,
                ReadyIn = ReadyIn,
                RespawnQueue = new List<string>(RespawnQueue ?? new List<string>()),
            };
        }
    }

    public sealed class PickupContactRequest
    {
        public string PlayerId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
        public bool InRange { get; set; }
        public double ContactFraction { get; set; }
    }
}
