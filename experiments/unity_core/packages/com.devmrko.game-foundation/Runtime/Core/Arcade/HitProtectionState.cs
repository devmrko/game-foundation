using System;

namespace GameFoundation.Core
{
    /// <summary>
    /// Reusable post-hit invulnerability (I-Frame) state preventing cascading stun-locks in action/combat racers.
    /// </summary>
    public sealed class HitProtectionState
    {
        public double Remaining { get; private set; }
        public bool IsProtected => Remaining > 0.0;

        public void Grant(double seconds)
        {
            if (seconds <= 0.0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            Remaining = Math.Max(Remaining, seconds);
        }

        public void Advance(double dt)
        {
            if (dt <= 0.0 || Remaining <= 0.0) return;
            Remaining = Math.Max(0.0, Remaining - dt);
        }

        public void Reset()
        {
            Remaining = 0.0;
        }
    }
}
