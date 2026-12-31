using System;
using System.Collections.Generic;

namespace GameFoundation.Core.View
{
    /// <summary>
    /// Smooth places from host snapshots that arrive unevenly over a network. Drawing runs a little behind the newest
    /// snapshot and moves between the two around that moment. It never guesses ahead: when snapshots stop, things stand.
    /// </summary>
    public sealed class SnapshotTimeline
    {
        private sealed class Snapshot
        {
            public double Time;
            public readonly Dictionary<string, KeyValuePair<double, double>> Places =
                new Dictionary<string, KeyValuePair<double, double>>();
        }

        private readonly double _delay,
            _snap;
        private readonly List<Snapshot> _snapshots = new List<Snapshot>();
        private double _local,
            _offset,
            _shown;

        /// <param name="delay">Seconds behind the host. Longer hides more network jitter but feels later.</param>
        /// <param name="snapDistance">A longer jump between two snapshots is shown at once.</param>
        public SnapshotTimeline(double delay, double snapDistance)
        {
            _delay = delay;
            _snap = snapDistance;
        }

        /// <summary>Host time currently drawn.</summary>
        public double Shown => _shown;

        public void Reset()
        {
            _snapshots.Clear();
            _local = _offset = _shown = 0.0;
        }

        /// <summary>Starts a snapshot at host time <paramref name="time"/>; false when it is not newer than the last one.</summary>
        public bool Begin(double time)
        {
            if (_snapshots.Count > 0 && time <= _snapshots[_snapshots.Count - 1].Time)
                return false;
            double measured = time - _local;
            // Follow the host clock slowly, so one late message does not change the speed on screen.
            _offset =
                _snapshots.Count == 0 || Math.Abs(measured - _offset) > 0.4 ? measured : _offset + (measured - _offset) * 0.1;
            if (_snapshots.Count == 0)
                _shown = time;
            _snapshots.Add(new Snapshot { Time = time });
            while (_snapshots.Count > 2 && _snapshots[1].Time <= _shown)
                _snapshots.RemoveAt(0);
            return true;
        }

        public void Place(string id, double x, double y) =>
            _snapshots[_snapshots.Count - 1].Places[id] = new KeyValuePair<double, double>(x, y);

        public void Advance(double deltaTime)
        {
            _local += Math.Max(0.0, deltaTime);
            if (_snapshots.Count == 0)
                return;
            _shown = Math.Max(_shown, Math.Min(_snapshots[_snapshots.Count - 1].Time, _local + _offset - _delay));
        }

        public bool TryAt(string id, out double x, out double y)
        {
            x = y = 0.0;
            int next = _snapshots.FindIndex(s => s.Time >= _shown);
            if (next < 0 || !_snapshots[next].Places.TryGetValue(id, out var to))
                return false;
            x = to.Key;
            y = to.Value;
            if (next == 0 || !_snapshots[next - 1].Places.TryGetValue(id, out var from))
                return true;
            if (Math.Abs(to.Key - from.Key) > _snap || Math.Abs(to.Value - from.Value) > _snap)
                return true;
            double a = (_shown - _snapshots[next - 1].Time) / (_snapshots[next].Time - _snapshots[next - 1].Time);
            x = from.Key + (to.Key - from.Key) * a;
            y = from.Value + (to.Value - from.Value) * a;
            return true;
        }
    }
}
