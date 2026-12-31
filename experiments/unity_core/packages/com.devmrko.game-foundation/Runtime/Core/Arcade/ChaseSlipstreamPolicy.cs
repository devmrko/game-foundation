using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// The usual slipstream plus a chase: whoever falls clearly behind runs faster until just past the one ahead.
    /// Stopping only after the pass, not at equal places, is what makes the lead change hands.
    /// The same rule serves both racers, so a person and a rival can use it alike.
    /// </summary>
    public sealed class ChaseSlipstreamPolicy : ISlipstreamPolicy
    {
        public double StartGap { get; set; } = 150.0;
        public double PassedBy { get; set; } = 60.0;
        public double SpeedMultiplier { get; set; } = 1.10;

        /// <summary>Added on top when far behind, in full from FarGap on.</summary>
        public double FarBonus { get; set; } = 0.10;
        public double FarGap { get; set; } = 600.0;

        private readonly ISlipstreamPolicy _near = new DefaultSlipstreamPolicy();
        private readonly HashSet<SlipstreamState> _chasing = new HashSet<SlipstreamState>();

        public double EvaluateSpeedMultiplier(
            SlipstreamState state,
            double myX,
            double myY,
            double myVx,
            double aheadX,
            double aheadY,
            double dt,
            out bool justTriggered
        )
        {
            var behind = aheadX - myX;
            if (_chasing.Contains(state))
            {
                justTriggered = false;
                if (behind > -PassedBy)
                {
                    state.ActiveRemaining = dt * 2.0;
                    return Chase(behind);
                } // shown like a running slipstream
                _chasing.Remove(state);
                state.Reset();
                return 1.0;
            }
            var near = _near.EvaluateSpeedMultiplier(state, myX, myY, myVx, aheadX, aheadY, dt, out justTriggered);
            if (behind < StartGap || state.ActiveRemaining > 0.0)
                return near;
            state.Reset();
            _chasing.Add(state);
            justTriggered = true;
            return Chase(behind);
        }

        private double Chase(double behind) =>
            SpeedMultiplier + FarBonus * RaceCollision2D.Clamp((behind - StartGap) / (FarGap - StartGap), 0.0, 1.0);
    }
}
