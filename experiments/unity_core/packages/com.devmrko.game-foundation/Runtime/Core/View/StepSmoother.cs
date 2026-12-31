using System;
using System.Collections.Generic;

namespace GameFoundation.Core.View
{
    /// <summary>Turns uneven frame times into equal simulation steps, so rules behave the same at any frame rate.</summary>
    public sealed class FixedStepClock
    {
        private readonly double _step;
        private readonly int _maxSteps;
        private double _left;

        public FixedStepClock(double step, int maxSteps = 4)
        {
            if (step <= 0)
                throw new ArgumentOutOfRangeException(nameof(step));
            _step = step;
            _maxSteps = Math.Max(1, maxSteps);
        }

        public double Step => _step;

        /// <summary>How far the present moment is between the last two steps, 0..1.</summary>
        public double Alpha => Math.Min(1.0, _left / _step);

        /// <summary>Steps to run now. After a long stall the lost time is dropped instead of replayed in a burst.</summary>
        public int Advance(double deltaTime)
        {
            _left += Math.Max(0.0, deltaTime);
            int n = (int)Math.Floor(_left / _step + 1e-9);
            _left = Math.Max(0.0, _left - n * _step);
            return Math.Min(n, _maxSteps);
        }

        public void Reset() => _left = 0.0;
    }

    /// <summary>
    /// Draws things between their last two simulated places. Positions are up to one step late but move every frame.
    /// Presentation only: rules keep reading the simulation. A jump longer than SnapDistance is shown at once.
    /// </summary>
    public sealed class StepSmoother
    {
        private sealed class Track
        {
            public double FromX,
                FromY,
                X,
                Y;
        }

        private readonly Dictionary<string, Track> _tracks = new Dictionary<string, Track>();
        private readonly double _snap;

        public StepSmoother(double snapDistance)
        {
            _snap = snapDistance;
        }

        public void Push(string id, double x, double y)
        {
            if (!_tracks.TryGetValue(id, out var t))
            {
                _tracks[id] = new Track
                {
                    FromX = x,
                    FromY = y,
                    X = x,
                    Y = y,
                };
                return;
            }
            bool jump = Math.Abs(x - t.X) > _snap || Math.Abs(y - t.Y) > _snap;
            t.FromX = jump ? x : t.X;
            t.FromY = jump ? y : t.Y;
            t.X = x;
            t.Y = y;
        }

        public bool TryAt(string id, double alpha, out double x, out double y)
        {
            x = y = 0.0;
            if (!_tracks.TryGetValue(id, out var t))
                return false;
            double a = Math.Max(0.0, Math.Min(1.0, alpha));
            x = t.FromX + (t.X - t.FromX) * a;
            y = t.FromY + (t.Y - t.FromY) * a;
            return true;
        }

        public void Reset() => _tracks.Clear();
    }
}
