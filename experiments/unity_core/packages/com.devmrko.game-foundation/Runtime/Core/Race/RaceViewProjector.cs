using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Read-side viewer projection & redaction for SixServantsRaceKit:
    /// strips private inventory/traps/loot based on viewer identity and sensing traits.
    /// </summary>
    public static class RaceViewProjector
    {
        public static Dictionary<string, object> BuildView(
            SixServantsRaceKit kit,
            ItemPickupCoordinator pickupCoordinator,
            string viewer)
        {
            var coordView = pickupCoordinator.View(viewer);
            var coordBoxes = (Dictionary<string, object>)coordView["boxes"];
            var viewerRacer = kit.Racers.TryGetValue(viewer, out var vr) ? vr : null;
            var viewerDef = viewerRacer != null ? kit.Config.Characters[viewerRacer.Kind] : null;
            var ear = viewerDef != null && viewerDef.CanSensePickups;

            var racersView = new Dictionary<string, object>();
            foreach (var seat in SixServantsRaceKit.Seats)
            {
                var r = kit.Racers[seat];
                var effectsView = new List<object>();
                for (var i = 0; i < r.Effects.Count; i++)
                {
                    effectsView.Add(new Dictionary<string, object>
                    {
                        ["id"] = r.Effects[i].Id,
                        ["polarity"] = r.Effects[i].Polarity,
                        ["remaining"] = r.Effects[i].Remaining
                    });
                }
                var entry = new Dictionary<string, object>
                {
                    ["kind"] = r.Kind,
                    ["x"] = r.X,
                    ["y"] = r.Y,
                    ["vx"] = r.Vx,
                    ["opening"] = r.Opening,
                    ["cooldown"] = r.Cooldown,
                    ["active"] = r.Active,
                    ["water"] = r.Water,
                    ["invuln"] = r.HitProtection.Remaining,
                    ["slipstream_charge"] = r.Slipstream.Charge,
                    ["slipstream_active"] = r.Slipstream.ActiveRemaining,
                    ["drafting"] = r.Slipstream.IsDrafting,
                    ["effects"] = effectsView
                };
                if (seat == viewer)
                {
                    entry["item"] = r.Item;
                    entry["notice"] = r.Notice;
                    entry["last_rejection_reason"] = r.LastRejectionReason;
                    entry["last_seq"] = r.Seq;
                }
                else if (ear && Math.Abs(r.X - viewerRacer.X) <= viewerDef.SenseRange)
                {
                    entry["item"] = r.Item;
                }
                racersView[seat] = entry;
            }

            var pickupsView = new List<object>();
            for (var i = 0; i < kit.TrackBoxes.Count; i++)
            {
                var tb = kit.TrackBoxes[i];
                var cb = (Dictionary<string, object>)coordBoxes[tb.Id];
                var entry = new Dictionary<string, object>
                {
                    ["id"] = tb.Id,
                    ["x"] = tb.X,
                    ["y"] = tb.Y,
                    ["ready_in"] = cb["ready_in"]
                };
                if (cb.TryGetValue("preview_polarity", out var pol)) entry["preview_polarity"] = pol;
                pickupsView.Add(entry);
            }

            var trapsView = new List<object>();
            for (var i = 0; i < kit.Traps.Count; i++)
            {
                var t = kit.Traps[i];
                if (t.Life <= 0.0) continue;
                var visible = t.Owner == viewer || t.Landing || t.Item == "water"
                    || (ear && Math.Sqrt((t.X - viewerRacer.X) * (t.X - viewerRacer.X) + (t.Y - viewerRacer.Y) * (t.Y - viewerRacer.Y)) < viewerDef.SenseRange);
                if (!visible) continue;
                trapsView.Add(new Dictionary<string, object>
                {
                    ["id"] = t.Id,
                    ["owner"] = t.Owner,
                    ["x"] = t.X,
                    ["y"] = t.Y,
                    ["item"] = t.Item,
                    ["armed"] = t.Armed,
                    ["landing"] = t.Landing
                });
            }

            var waterView = new List<object>();
            for (var i = 0; i < kit.WaterSources.Count; i++)
            {
                var w = kit.WaterSources[i];
                waterView.Add(new Dictionary<string, object>
                {
                    ["id"] = w.Id,
                    ["x"] = w.X,
                    ["y"] = w.Y,
                    ["available"] = !w.Taken.Contains(viewer)
                });
            }

            var zonesView = new List<object>();
            for (var i = 0; i < kit.TrackZones.Count; i++)
            {
                var z = kit.TrackZones[i];
                zonesView.Add(new Dictionary<string, object>
                {
                    ["id"] = z.Id,
                    ["kind"] = z.Kind == TrackZoneKind.BoostPad ? "boost" : "slow",
                    ["x"] = z.X,
                    ["y"] = z.Y,
                    ["half_w"] = z.HalfW,
                    ["half_h"] = z.HalfH
                });
            }

            var seasonsView = new List<object>();
            for (var i = 0; i < kit.Config.Seasons.Count; i++)
            {
                var s = kit.Config.Seasons[i];
                seasonsView.Add(new Dictionary<string, object>
                {
                    ["id"] = s.Id,
                    ["from"] = s.From,
                    ["to"] = s.To
                });
            }

            return new Dictionary<string, object>
            {
                ["racers"] = racersView,
                ["pickups"] = pickupsView,
                ["traps"] = trapsView,
                ["water_sources"] = waterView,
                ["zones"] = zonesView,
                ["seasons"] = seasonsView,
                ["time"] = kit.Time,
                ["countdown"] = kit.Countdown,
                ["started"] = kit.Started,
                ["finished"] = kit.Finished,
                ["winner"] = kit.Winner,
                ["finish_reason"] = kit.FinishReason,
                ["finish_gap"] = kit.FinishGap,
                ["length"] = kit.Config.Length,
                ["duration"] = kit.Config.Duration,
                ["season"] = kit.SeasonAt(viewerRacer?.X ?? 0.0).Id
            };
        }
    }
}
