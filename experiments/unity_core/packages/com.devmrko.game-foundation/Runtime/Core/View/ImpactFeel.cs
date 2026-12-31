using System;

namespace GameFoundation.Core.View
{
    /// <summary>How strongly one event should be felt. Keep routine events small so real hits stand out.</summary>
    public enum ImpactTier
    {
        Light,
        Hit,
        Heavy,
    }

    /// <summary>
    /// Shake, a very short freeze and squash for one event, all in real time. Presentation only: the caller holds its own
    /// clock while Frozen and applies the values to the camera offset and a visual child, never to a simulated body.
    /// </summary>
    public sealed class ImpactFeel
    {
        private const double TraumaPerSecond = 1.8,
            SquashSeconds = 0.42;
        private double _trauma,
            _freeze,
            _squash,
            _squashAge = SquashSeconds,
            _clock;

        /// <summary>Player setting: no shake, freeze or squash.</summary>
        public bool Reduced { get; set; }
        public bool Frozen => !Reduced && _freeze > 0.0;
        public double Trauma => _trauma;

        /// <summary>-1..1 offsets; summed sines, so the camera sways instead of buzzing.</summary>
        public double ShakeX => Shake(47.0, 29.0);
        public double ShakeY => Shake(53.0, 37.0);

        /// <summary>Above 0 is flattened, below 0 is stretched; exactly 0 at rest.</summary>
        public double Squash { get; private set; }

        /// <param name="stretch">True for a push forward (boost, ability), false for a collision.</param>
        public void Fire(ImpactTier tier, bool stretch = false)
        {
            if (Reduced)
                return;
            double trauma =
                tier == ImpactTier.Light ? 0.18
                : tier == ImpactTier.Hit ? 0.55
                : 0.8;
            double freeze =
                tier == ImpactTier.Light ? 0.0
                : tier == ImpactTier.Hit ? 0.06
                : 0.11;
            double squash =
                tier == ImpactTier.Light ? 0.12
                : tier == ImpactTier.Hit ? 0.26
                : 0.34;
            _trauma = Math.Min(1.0, _trauma + trauma);
            // A second hit during a freeze never lengthens it: long stops feel like lag.
            if (_freeze <= 0.0)
                _freeze = freeze;
            _squash = stretch ? -squash : squash;
            _squashAge = 0.0;
            Squash = _squash;
        }

        public void Tick(double realDeltaTime)
        {
            if (Reduced)
            {
                Reset();
                return;
            }
            double dt = Math.Max(0.0, realDeltaTime);
            _clock += dt;
            _trauma = Math.Max(0.0, _trauma - TraumaPerSecond * dt);
            _freeze = Math.Max(0.0, _freeze - dt);
            _squashAge = Math.Min(SquashSeconds, _squashAge + dt);
            double left = 1.0 - _squashAge / SquashSeconds;
            Squash = left <= 0.0 ? 0.0 : _squash * left * left * Math.Cos(_squashAge * 24.0);
        }

        public void Reset()
        {
            _trauma = _freeze = _squash = Squash = 0.0;
            _squashAge = SquashSeconds;
        }

        private double Shake(double a, double b) =>
            _trauma <= 0.0 || Reduced ? 0.0 : _trauma * _trauma * (0.6 * Math.Sin(_clock * a) + 0.4 * Math.Sin(_clock * b + 1.3));
    }
}
