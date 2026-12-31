using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    public enum TrackZoneKind
    {
        BoostPad = 0,
        SlowZone = 1,
    }

    public sealed class TrackZoneDef
    {
        public string Id { get; set; } = string.Empty;
        public TrackZoneKind Kind { get; set; } = TrackZoneKind.BoostPad;
        public double X { get; set; }
        public double Y { get; set; }
        public double HalfW { get; set; } = 46.0;
        public double HalfH { get; set; } = 18.0;
        public double SpeedMultiplier { get; set; } = 1.45;
        public double Duration { get; set; } = 1.1;
        public double CooldownPerRacer { get; set; } = 1.4;
        public string EffectId { get; set; } = "pad_boost";
        public string Polarity { get; set; } = "buff";
    }

    /// <summary>
    /// Reusable 2D floor-gimmick trigger service (boost pads, hazard/slow patches) with per-racer cooldowns
    /// and swept circle-vs-rect collision detection.
    /// </summary>
    public sealed class TrackZoneService
    {
        private readonly List<TrackZoneDef> _zones;
        private readonly Dictionary<string, double> _cooldowns = new Dictionary<string, double>();

        public IReadOnlyList<TrackZoneDef> Zones => _zones;

        public TrackZoneService(IEnumerable<TrackZoneDef> zones)
        {
            _zones = zones != null ? new List<TrackZoneDef>(zones) : new List<TrackZoneDef>();
        }

        public void Advance(double dt)
        {
            if (dt <= 0.0 || _cooldowns.Count == 0)
                return;
            var keys = new List<string>(_cooldowns.Keys);
            for (var i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                var next = _cooldowns[k] - dt;
                if (next <= 0.0)
                    _cooldowns.Remove(k);
                else
                    _cooldowns[k] = next;
            }
        }

        public List<TrackZoneDef> EvaluateContacts(
            string racerId,
            double oldX,
            double oldY,
            double newX,
            double newY,
            double hitRadius,
            bool ignoreSlowZones
        )
        {
            var triggered = new List<TrackZoneDef>();
            for (var i = 0; i < _zones.Count; i++)
            {
                var zone = _zones[i];
                if (ignoreSlowZones && zone.Kind == TrackZoneKind.SlowZone)
                    continue;

                var key = zone.Id + "|" + racerId;
                if (_cooldowns.ContainsKey(key))
                    continue;

                var frac = RaceCollision2D.SweptCircleRectFraction(
                    oldX,
                    oldY,
                    newX,
                    newY,
                    hitRadius,
                    zone.X,
                    zone.Y,
                    zone.HalfW,
                    zone.HalfH
                );
                if (frac < 0.0)
                    continue;

                _cooldowns[key] = Math.Max(0.1, zone.CooldownPerRacer);
                triggered.Add(zone);
            }
            return triggered;
        }
    }
}
