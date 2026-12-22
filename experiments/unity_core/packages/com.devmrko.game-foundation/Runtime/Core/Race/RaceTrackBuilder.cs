using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Deterministic track object generator for SixServantsRaceKit:
    /// pickup boxes, water sources, and floor gimmicks (boost pads + slow zones).
    /// </summary>
    public static class RaceTrackBuilder
    {
        public static List<PickupBoxState> BuildTrackBoxes(
            SixServantsConfig config,
            Random rng,
            List<PickupTrackBox> trackBoxesOut)
        {
            var pickupStates = new List<PickupBoxState>();
            var lanes = new[] { -65.0, 0.0, 65.0 };
            var px = 650.0;
            var idx = 0;
            while (px < config.Length - 600.0)
            {
                var id = "box-" + idx;
                trackBoxesOut.Add(new PickupTrackBox { Id = id, X = px, Y = lanes[idx % 3] });
                var queue = new List<string>();
                for (var r = 0; r < 16; r++) queue.Add(Draw(config, rng));
                pickupStates.Add(new PickupBoxState { Id = id, X = px, Loot = Draw(config, rng), ReadyIn = 0.0, RespawnQueue = queue });
                px += 720.0;
                idx += 1;
            }
            return pickupStates;
        }

        public static void BuildWaterSources(SixServantsConfig config, List<WaterSourceState> waterOut)
        {
            var wx = config.WaterStart;
            var wIdx = 0;
            while (wx < config.Length - 600.0)
            {
                waterOut.Add(new WaterSourceState { Id = "water-" + wIdx, X = wx, Y = 0.0 });
                wx += config.WaterSpacing;
                wIdx += 1;
            }
        }

        public static List<TrackZoneDef> BuildTrackZones(SixServantsConfig config)
        {
            var zones = new List<TrackZoneDef>();
            var padIdx = 0;
            var px = 1150.0;
            while (px < config.Length - 700.0)
            {
                // Placed along outer racing lines (+/-70) to reward active steering without distorting straight-line audits.
                var laneY = (padIdx % 2 == 0) ? -70.0 : 70.0;
                zones.Add(new TrackZoneDef
                {
                    Id = "boost-pad-" + padIdx,
                    Kind = TrackZoneKind.BoostPad,
                    X = px,
                    Y = laneY,
                    HalfW = 54.0,
                    HalfH = 16.0,
                    SpeedMultiplier = 1.48,
                    Duration = 1.15,
                    CooldownPerRacer = 1.4,
                    EffectId = "pad_boost",
                    Polarity = "buff"
                });

                if (padIdx % 2 == 1 && px + 560.0 < config.Length - 800.0)
                {
                    zones.Add(new TrackZoneDef
                    {
                        Id = "slow-zone-" + padIdx,
                        Kind = TrackZoneKind.SlowZone,
                        X = px + 560.0,
                        Y = -laneY,
                        HalfW = 46.0,
                        HalfH = 16.0,
                        SpeedMultiplier = 0.62,
                        Duration = 1.0,
                        CooldownPerRacer = 1.6,
                        EffectId = "mud_slow",
                        Polarity = "debuff"
                    });
                }

                px += 1550.0;
                padIdx += 1;
            }
            return zones;
        }

        private static string Draw(SixServantsConfig config, Random rng)
        {
            return config.BoxItems[rng.Next(0, config.BoxItems.Count)];
        }
    }
}
