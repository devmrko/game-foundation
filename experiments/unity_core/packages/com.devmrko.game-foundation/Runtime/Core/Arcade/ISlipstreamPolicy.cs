using System;

namespace GameFoundation.Core
{
    public sealed class SlipstreamState
    {
        public double Charge { get; set; }
        public double ActiveRemaining { get; set; }
        public bool IsDrafting { get; set; }

        public void Reset()
        {
            Charge = 0.0;
            ActiveRemaining = 0.0;
            IsDrafting = false;
        }
    }

    /// <summary>
    /// Reusable soft-catchup (drafting / slipstream) Strategy for arcade racers.
    /// Rewards trailing players who align behind an ahead opponent without artificial hard rubber-banding.
    /// </summary>
    public interface ISlipstreamPolicy
    {
        double EvaluateSpeedMultiplier(
            SlipstreamState state,
            double myX,
            double myY,
            double myVx,
            double aheadX,
            double aheadY,
            double dt,
            out bool justTriggered
        );
    }

    public sealed class DefaultSlipstreamPolicy : ISlipstreamPolicy
    {
        public double MinGap { get; set; } = 55.0;
        public double MaxGap { get; set; } = 380.0;
        public double MaxLateralDelta { get; set; } = 36.0;
        public double MinSpeed { get; set; } = 115.0;
        public double ChargeSeconds { get; set; } = 1.15;
        public double DecayRate { get; set; } = 1.6;
        public double BoostDuration { get; set; } = 1.5;
        public double SpeedMultiplier { get; set; } = 1.16;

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
            justTriggered = false;
            if (state == null || dt <= 0.0)
                return 1.0;

            if (state.ActiveRemaining > 0.0)
            {
                state.ActiveRemaining = Math.Max(0.0, state.ActiveRemaining - dt);
                state.IsDrafting = false;
                return SpeedMultiplier;
            }

            var gap = aheadX - myX;
            var lateral = Math.Abs(aheadY - myY);
            var inPocket = gap >= MinGap && gap <= MaxGap && lateral <= MaxLateralDelta && myVx >= MinSpeed;

            if (inPocket)
            {
                state.IsDrafting = true;
                state.Charge = Math.Min(1.0, state.Charge + dt / Math.Max(0.1, ChargeSeconds));
                if (state.Charge >= 1.0)
                {
                    state.Charge = 0.0;
                    state.ActiveRemaining = BoostDuration;
                    state.IsDrafting = false;
                    justTriggered = true;
                    return SpeedMultiplier;
                }
            }
            else
            {
                state.IsDrafting = false;
                state.Charge = Math.Max(0.0, state.Charge - dt * DecayRate);
            }

            return 1.0;
        }
    }
}
