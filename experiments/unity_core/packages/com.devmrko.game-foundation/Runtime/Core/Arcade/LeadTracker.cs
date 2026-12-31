using System;

namespace GameFoundation.Core
{
    /// <summary>
    /// Counts how often the lead of a two-sided race changes hands. Use it to announce a pass, and to measure over many
    /// simulated races whether they are close: how long they take and who wins do not show a race with no passing.
    /// </summary>
    public sealed class LeadTracker
    {
        /// <summary>Gaps below this do not count, so two running side by side are not a row of passes.</summary>
        public double Stride { get; }
        public int Changes { get; private set; }

        /// <summary>Changes reported as late, for example in the last third of the course.</summary>
        public int LateChanges { get; private set; }
        public double WidestGap { get; private set; }

        /// <summary>1 when this side leads, -1 when the other does, 0 before anyone is clearly ahead.</summary>
        public int Leader { get; private set; }

        public LeadTracker(double stride)
        {
            Stride = stride;
        }

        /// <summary>ahead: how far this side is in front, negative when behind. True when the lead just changed hands.</summary>
        public bool Track(double ahead, bool late = false)
        {
            var gap = Math.Abs(ahead);
            if (gap > WidestGap)
                WidestGap = gap;
            if (gap < Stride || Math.Sign(ahead) == Leader)
                return false;
            var first = Leader == 0;
            Leader = Math.Sign(ahead);
            if (first)
                return false;
            Changes++;
            if (late)
                LateChanges++;
            return true;
        }
    }
}
