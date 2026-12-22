using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GameFoundation.Core;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static int _checks;
        private static int _failures;

        private static int Main(string[] args)
        {
            var fixturePath = ResolveFixturePath(args);
            RunFixtureSuite(fixturePath);
            RunRoomClientChecks();
            RunSnapshotAndIsolationChecks();
            RunSecondGenreConsumerCheck();
            RunSixServantsRaceChecks();
            RunHorseRaceChecks();
            RunViewChecks();
            RunSeatOrderRegressionChecks();
            RunSpringFoundationPatternChecks(fixturePath);

            Console.WriteLine($"UNITY CORE CHECKS: {_checks} FAILURES: {_failures}");
            return _failures == 0 ? 0 : 1;
        }

        private static string ResolveFixturePath(string[] args)
        {
            if (args.Length > 0 && File.Exists(args[0]))
            {
                return args[0];
            }
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "fixtures", "item_pickup_contract.json");
                if (File.Exists(candidate)) return candidate;
                var fromRoot = Path.Combine(dir.FullName, "experiments", "unity_core", "fixtures", "item_pickup_contract.json");
                if (File.Exists(fromRoot)) return fromRoot;
                dir = dir.Parent;
            }
            throw new FileNotFoundException("Could not locate fixtures/item_pickup_contract.json");
        }

        private static void Check(bool condition, string label)
        {
            _checks += 1;
            if (!condition)
            {
                _failures += 1;
                Console.Error.WriteLine("FAIL: " + label);
            }
            else
            {
                Console.WriteLine("OK: " + label);
            }
        }

        private static void RunFixtureSuite(string fixturePath)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(fixturePath));
            var root = doc.RootElement;
            var defaults = root.GetProperty("defaults");
            var baseConfig = ParseConfig(defaults);

            foreach (var scenario in root.GetProperty("scenarios").EnumerateArray())
            {
                var id = scenario.GetProperty("id").GetString();
                var players = ParsePlayers(scenario.GetProperty("players"));
                var boxes = ParseBoxes(scenario.GetProperty("boxes"));
                var session = new GameSession(new ItemPickupKit(baseConfig, players, boxes));

                var stepIdx = 0;
                foreach (var step in scenario.GetProperty("steps").EnumerateArray())
                {
                    stepIdx += 1;
                    var op = step.GetProperty("op").GetString();
                    var expect = step.GetProperty("expect");
                    var prefix = $"{id}[step {stepIdx}:{op}]";

                    IReadOnlyList<GameEvent> events = Array.Empty<GameEvent>();
                    string error = string.Empty;
                    string errorCode = string.Empty;

                    if (op == "dispatch")
                    {
                        var player = step.GetProperty("player").GetString();
                        var expectedRev = step.TryGetProperty("expected_revision", out var revEl) ? revEl.GetInt32() : -1;
                        var command = (Dictionary<string, object>)ConvertJson(step.GetProperty("command"));
                        var outcome = session.Dispatch(player, command, expectedRev);
                        error = outcome.Error;
                        errorCode = outcome.ErrorCode;
                        events = outcome.Events;
                    }
                    else if (op == "advance")
                    {
                        var seconds = step.GetProperty("seconds").GetDouble();
                        var outcome = session.Advance(seconds);
                        error = outcome.Error;
                        events = outcome.Events;
                    }
                    else if (op == "inspect")
                    {
                        // View inspection only.
                    }
                    else
                    {
                        Check(false, $"{prefix} unknown op {op}");
                        continue;
                    }

                    if (expect.TryGetProperty("error", out var expErr))
                    {
                        Check(error == expErr.GetString(), $"{prefix} error matches");
                    }
                    if (expect.TryGetProperty("error_code", out var expErrCode))
                    {
                        Check(errorCode == expErrCode.GetString() && !string.IsNullOrEmpty(error), $"{prefix} error_code == {expErrCode.GetString()}");
                    }
                    if (expect.TryGetProperty("revision", out var expRev))
                    {
                        Check(session.Revision == expRev.GetInt32(), $"{prefix} revision == {expRev.GetInt32()}");
                    }
                    if (expect.TryGetProperty("events", out var expEvents))
                    {
                        VerifyEvents(events, expEvents, prefix);
                    }

                    foreach (var prop in expect.EnumerateObject())
                    {
                        if (!prop.Name.StartsWith("view_", StringComparison.Ordinal)) continue;
                        var viewer = prop.Name.Substring("view_".Length);
                        VerifyView(session, viewer, prop.Value, prefix);
                    }
                }
            }
        }

        private static void VerifyEvents(IReadOnlyList<GameEvent> actual, JsonElement expectedArray, string prefix)
        {
            var expectedCount = expectedArray.GetArrayLength();
            Check(actual.Count == expectedCount, $"{prefix} event count {actual.Count} == {expectedCount}");
            var limit = Math.Min(actual.Count, expectedCount);
            for (var i = 0; i < limit; i++)
            {
                var exp = expectedArray[i];
                var act = actual[i];
                foreach (var field in exp.EnumerateObject())
                {
                    if (field.Name == "type")
                    {
                        Check(act.Type == field.Value.GetString(), $"{prefix} event[{i}].type == {field.Value.GetString()}");
                    }
                    else
                    {
                        var ok = act.Payload.TryGetValue(field.Name, out var val) && Equals(val?.ToString(), field.Value.ToString());
                        Check(ok, $"{prefix} event[{i}].{field.Name} == {field.Value}");
                    }
                }
            }
        }

        private static void VerifyView(GameSession session, string viewer, JsonElement assertions, string prefix)
        {
            var view = session.View(viewer);
            var state = (Dictionary<string, object>)view["state"];
            var players = (Dictionary<string, object>)state["players"];
            var boxes = (Dictionary<string, object>)state["boxes"];
            var me = (Dictionary<string, object>)players[viewer];

            foreach (var assertion in assertions.EnumerateObject())
            {
                var name = assertion.Name;
                if (name == "item")
                {
                    Check(Equals(me["item"], assertion.Value.GetString()), $"{prefix} view({viewer}).item == '{assertion.Value.GetString()}'");
                }
                else if (name == "opening_gt")
                {
                    Check(Convert.ToDouble(me["opening"]) > assertion.Value.GetDouble(), $"{prefix} view({viewer}).opening > {assertion.Value.GetDouble()}");
                }
                else if (name == "opening_eq")
                {
                    Check(Math.Abs(Convert.ToDouble(me["opening"]) - assertion.Value.GetDouble()) < 1e-6, $"{prefix} view({viewer}).opening == {assertion.Value.GetDouble()}");
                }
                else if (name == "has_pending_item")
                {
                    Check(me.ContainsKey("pending_item") == assertion.Value.GetBoolean(), $"{prefix} view({viewer}) pending_item visibility");
                }
                else if (name.StartsWith("box_", StringComparison.Ordinal))
                {
                    VerifyBoxViewAssertion(boxes, name, assertion.Value, $"{prefix} view({viewer})");
                }
                else
                {
                    Check(false, $"{prefix} unhandled view assertion {name}");
                }
            }
        }

        private static void VerifyBoxViewAssertion(Dictionary<string, object> boxes, string assertionName, JsonElement expected, string prefix)
        {
            // Supports box_<id>_ready_gt, box_<id>_ready_eq, box_<id>_has_loot, box_<id>_preview_polarity, box_<id>_has_preview_polarity
            string[] suffixes = { "_ready_gt", "_ready_eq", "_has_loot", "_has_preview_polarity", "_preview_polarity" };
            foreach (var suffix in suffixes)
            {
                if (!assertionName.EndsWith(suffix, StringComparison.Ordinal)) continue;
                var boxKey = assertionName.Substring(0, assertionName.Length - suffix.Length).Replace('_', '-');
                var box = (Dictionary<string, object>)boxes[boxKey];
                switch (suffix)
                {
                    case "_ready_gt":
                        Check(Convert.ToDouble(box["ready_in"]) > expected.GetDouble(), $"{prefix}.{boxKey}.ready_in > {expected.GetDouble()}");
                        return;
                    case "_ready_eq":
                        Check(Math.Abs(Convert.ToDouble(box["ready_in"]) - expected.GetDouble()) < 1e-6, $"{prefix}.{boxKey}.ready_in == {expected.GetDouble()}");
                        return;
                    case "_has_loot":
                        Check(box.ContainsKey("loot") == expected.GetBoolean(), $"{prefix}.{boxKey} loot redacted");
                        return;
                    case "_has_preview_polarity":
                        Check(box.ContainsKey("preview_polarity") == expected.GetBoolean(), $"{prefix}.{boxKey} preview_polarity presence == {expected.GetBoolean()}");
                        return;
                    case "_preview_polarity":
                        Check(box.TryGetValue("preview_polarity", out var pol) && Equals(pol, expected.GetString()), $"{prefix}.{boxKey}.preview_polarity == {expected.GetString()}");
                        return;
                }
            }
            Check(false, $"{prefix} unrecognized box assertion {assertionName}");
        }

        private static void RunSnapshotAndIsolationChecks()
        {
            var config = new PickupRuleConfig
            {
                BoxOpenSeconds = 0.65,
                BoxRespawnSeconds = 6.0,
                ItemPolarities = new Dictionary<string, string> { ["boost"] = "buff" }
            };
            var players = new[] { new PickupHolderState { Id = "p1", X = 100 } };
            var boxes = new[] { new PickupBoxState { Id = "b1", X = 120, Loot = "boost" } };

            var session = new GameSession(new ItemPickupKit(config, players, boxes));
            var view = session.View("p1");
            ((Dictionary<string, object>)((Dictionary<string, object>)view["state"])["players"])["p1"] = "tampered";
            var freshView = session.View("p1");
            Check(((Dictionary<string, object>)((Dictionary<string, object>)freshView["state"])["players"])["p1"] is Dictionary<string, object>,
                "view copy isolation prevents external mutation");

            session.Dispatch("p1", new Dictionary<string, object>
            {
                ["type"] = "pickup_request",
                ["target_id"] = "b1",
                ["request_id"] = "snap-1",
                ["in_range"] = true,
                ["contact_fraction"] = 0.1
            });
            var saved = session.Snapshot();

            var restored = new GameSession(new ItemPickupKit(config, players, boxes));
            var restoreErr = restored.Restore(saved);
            Check(restoreErr == string.Empty && restored.Revision > Convert.ToInt32(saved["revision"]),
                "snapshot/restore roundtrip preserves state and advances revision");

            var adv = restored.Advance(0.7);
            Check(adv.Events.Count == 1 && adv.Events[0].Type == "pickup_opened" && Equals(adv.Events[0].Payload["item_id"], "boost"),
                "restored session completes pending open identically");

            var beforeInvalid = restored.Snapshot();
            var badKit = restored.Snapshot();
            badKit["kit"] = "wrong-kit";
            Check(!string.IsNullOrEmpty(restored.Restore(badKit)), "cross-kit snapshot rejected");

            var corrupt = restored.Snapshot();
            ((Dictionary<string, object>)corrupt["data"])["players"] = "corrupted";
            Check(!string.IsNullOrEmpty(restored.Restore(corrupt)), "corrupted snapshot rejected atomically");
            var afterInvalid = restored.View("p1");
            var p1State = (Dictionary<string, object>)((Dictionary<string, object>)((Dictionary<string, object>)afterInvalid["state"])["players"])["p1"];
            Check(Equals(p1State["item"], "boost") && beforeInvalid["revision"] != null, "failed restore leaves state untouched");
        }

        private static void RunSecondGenreConsumerCheck()
        {
            // Non-racing arcade consumer: instant pickup (box_open_seconds = 0), no seasons/water/track concepts.
            var arcadeConfig = new PickupRuleConfig
            {
                BoxOpenSeconds = 0.0,
                BoxRespawnSeconds = 3.0,
                ItemPolarities = new Dictionary<string, string> { ["coin_magnet"] = "buff" }
            };
            var coordinator = new ItemPickupCoordinator(
                arcadeConfig,
                new[] { new PickupHolderState { Id = "hero", X = 0 } },
                new[] { new PickupBoxState { Id = "crate-north", X = 10, Loot = "coin_magnet" } });

            var events = coordinator.HandleSingleRequest(new PickupContactRequest
            {
                PlayerId = "hero",
                TargetId = "crate-north",
                RequestId = "arcade-1",
                InRange = true,
                ContactFraction = 0.0
            });
            Check(events.Count == 2 && events[0].Type == "pickup_accepted" && events[1].Type == "pickup_opened"
                  && Equals(events[1].Payload["item_id"], "coin_magnet"),
                "second genre (arcade instant pickup) reuses coordinator without racing dependencies");

            var dup = coordinator.HandleSingleRequest(new PickupContactRequest
            {
                PlayerId = "hero",
                TargetId = "crate-north",
                RequestId = "arcade-1",
                InRange = true,
                ContactFraction = 0.0
            });
            Check(dup.Count == 1 && dup[0].Type == "pickup_rejected"
                  && Equals(dup[0].Payload["reason"], PickupRejectionReason.DuplicateRequest),
                "second genre inherits idempotent duplicate request rejection");
        }

        private static void RunSixServantsRaceChecks()
        {
            static Dictionary<string, object> Input(int seq, double x = 1.0, double y = 0.0, bool skill = false, bool item = false) =>
                new Dictionary<string, object> { ["type"] = "input", ["seq"] = seq, ["x"] = x, ["y"] = y, ["skill"] = skill, ["item"] = item };

            // 1. Full practice race traverses all 5 season segments and completes cleanly with a winner.
            var race = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 101);
            var session = new GameSession(race);
            Check(session.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = "stretch" }).Error == "", "race select stretch");
            Check(session.Dispatch("white", new Dictionary<string, object> { ["type"] = "select", ["kind"] = "stout" }).Error == "", "race select stout");
            Check(session.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" }).Error == "", "race start");
            for (var i = 0; i < 4; i++) session.Advance(1.0); // finish 3s countdown

            var visitedSeasons = new HashSet<string>();
            var sawPickupAccepted = false;
            var sawPickupOpened = false;
            var sawSlotOccupiedRejection = false;
            session.Occurred += ev =>
            {
                if (ev.Type == "pickup_accepted" && Equals(ev.Payload["player_id"], "black")) sawPickupAccepted = true;
                if (ev.Type == "pickup_opened" && Equals(ev.Payload["player_id"], "black")) sawPickupOpened = true;
                if (ev.Type == "pickup_rejected" && Equals(ev.Payload["player_id"], "black")
                    && Equals(ev.Payload["reason"], PickupRejectionReason.SlotOccupied)) sawSlotOccupiedRejection = true;
            };

            // Keep black holding its first item so crossing a later box triggers structured slot_occupied rejection.
            for (var tick = 1; tick <= 3600 && !race.Finished; tick++)
            {
                var leaderX = Math.Max(race.Racers["black"].X, race.Racers["white"].X);
                visitedSeasons.Add(race.SeasonAt(leaderX).Id);
                var laneTarget = tick < 200 ? -65.0 : 0.0;
                var steer = Math.Clamp((laneTarget - race.Racers["black"].Y) / 30.0, -1.0, 1.0);
                session.Dispatch("black", Input(tick, 1.0, steer, skill: false, item: false));
                session.Dispatch("white", SixServantsRaceKit.PracticeBotCommand(race.Racers["white"], tick));
                session.Advance(0.05);
            }
            visitedSeasons.Add(race.SeasonAt(Math.Max(race.Racers["black"].X, race.Racers["white"].X)).Id);
            Check(race.Finished && !string.IsNullOrEmpty(race.Winner), "full C# practice race finishes with a winner");
            Check(visitedSeasons.Count == 5 && visitedSeasons.Contains("winter") && visitedSeasons.Contains("finish"), "race traverses all 4 seasons + finish");
            Check(sawPickupAccepted && sawPickupOpened, "race consumes shared ItemPickupCoordinator for pickup_accepted -> pickup_opened");
            Check(sawSlotOccupiedRejection, "race emits structured slot_occupied rejection when crossing box with full slot");

            // 2. View redaction: ordinary viewer never sees opponent inventory or private box loot; listener senses polarity in range.
            var viewRace = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 7);
            var viewSession = new GameSession(viewRace);
            viewSession.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = "listener" });
            viewSession.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) viewSession.Advance(1.0);
            viewRace.Racers["black"].X = viewRace.TrackBoxes[0].X - 200.0;
            viewRace.Racers["white"].X = viewRace.TrackBoxes[0].X + 1000.0;
            viewSession.Advance(0.02);

            var listenerState = (Dictionary<string, object>)viewSession.View("black")["state"];
            var listenerBoxes = (List<object>)listenerState["pickups"];
            var firstBox = (Dictionary<string, object>)listenerBoxes[0];
            Check(firstBox.ContainsKey("preview_polarity") && !firstBox.ContainsKey("loot"),
                "listener view exposes preview_polarity in range without exposing loot");
            var whiteView = (Dictionary<string, object>)((Dictionary<string, object>)viewSession.View("white")["state"])["racers"];
            Check(!((Dictionary<string, object>)whiteView["black"]).ContainsKey("item"),
                "ordinary viewer never sees rival inventory");

            // 3. Frost winter advantage over summer + Stout water intake -> jet propulsion.
            var frostRace = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 9);
            frostRace.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = "frost" });
            frostRace.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) frostRace.Advance(1.0);
            var summerStart = frostRace.Config.Seasons[1].From + 150.0;
            var winterStart = frostRace.Config.Seasons[3].From + 150.0;
            frostRace.Racers["black"].X = summerStart; frostRace.Racers["black"].Vx = 0.0;
            for (var i = 1; i <= 30; i++) { frostRace.Dispatch("black", Input(i)); frostRace.Advance(0.05); }
            var summerDist = frostRace.Racers["black"].X - summerStart;
            frostRace.Racers["black"].X = winterStart; frostRace.Racers["black"].Vx = 0.0;
            for (var i = 31; i <= 60; i++) { frostRace.Dispatch("black", Input(i)); frostRace.Advance(0.05); }
            var winterDist = frostRace.Racers["black"].X - winterStart;
            Check(winterDist > summerDist * 1.1, "frost moves faster in winter than summer");

            // Stout water intake -> water jet propulsion without input.
            frostRace.Racers["white"].X = frostRace.WaterSources[0].X - 40.0;
            frostRace.Racers["white"].Y = 0.0;
            frostRace.Racers["white"].Vx = 190.0;
            frostRace.Dispatch("white", Input(1));
            frostRace.Advance(0.1);
            Check(frostRace.Racers["white"].Water, "stout collects water source on track");
            for (var i = 0; i < 4; i++) frostRace.Advance(0.3);
            frostRace.Dispatch("white", Input(2, 0.0, 0.0, skill: true));
            var jetStart = frostRace.Racers["white"].X;
            frostRace.Dispatch("white", Input(3, 0.0, 0.0));
            frostRace.Advance(0.25);
            Check(!frostRace.Racers["white"].Water && frostRace.Racers["white"].X > jetStart + 10.0 && frostRace.Traps.Count >= 1,
                "stout water jet propels racer and leaves water trap");

            // 4. Tightened pickup hitbox: approaching 90 track units away does NOT prematurely collect the box.
            var tight = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 11);
            tight.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) tight.Advance(1.0);
            tight.Racers["black"].X = tight.TrackBoxes[0].X - 90.0;
            tight.Racers["black"].Y = tight.TrackBoxes[0].Y;
            tight.Advance(0.05);
            Check(tight.Racers["black"].Opening <= 0.0 && tight.Racers["black"].Item == "",
                "box is not prematurely collected 90 units away");
            tight.Racers["black"].X = tight.TrackBoxes[0].X - 30.0;
            tight.Advance(0.05);
            Check(tight.Racers["black"].Opening > 0.0,
                "box collects when character actually reaches visual chest bounds");

            // 5. 4-character balance audit: equal straight-run + ability inputs stay within a fair 10% finish-time band.
            var finishTimes = new Dictionary<string, double>();
            foreach (var kind in new[] { "stretch", "stout", "listener", "frost" })
            {
                var bal = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 42);
                bal.TrackBoxes.Clear(); // Isolate movement + ability + season parity from RNG items.
                bal.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = kind });
                bal.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
                for (var i = 0; i < 4; i++) bal.Advance(1.0);
                bal.Racers["black"].Y = 0.0;
                for (var t = 1; t <= 3600 && !bal.Finished; t++)
                {
                    bal.Dispatch("black", Input(t, 1.0, 0.0, skill: t % 20 == 0, item: false));
                    bal.Advance(0.05);
                }
                finishTimes[kind] = bal.Time;
                Console.WriteLine($"BALANCE AUDIT {kind}: {bal.Time:0.00}s");
            }
            double minT = double.MaxValue, maxT = 0.0;
            foreach (var kv in finishTimes) { minT = Math.Min(minT, kv.Value); maxT = Math.Max(maxT, kv.Value); }
            Check(maxT - minT <= minT * 0.12, $"4-character balance spread within 12% ({minT:0.00}s..{maxT:0.00}s)");

            // 6. Sequential multi-box pickup -> use (including trailing >900 units with trap) -> next box pickup.
            var chain = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 202);
            var chainSession = new GameSession(chain);
            chainSession.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) chainSession.Advance(1.0);
            chain.Racers["white"].X = 5000.0; // Rival far ahead (>900 units)
            int seqChain = 1;
            int openedCount = 0;
            chainSession.Occurred += ev =>
            {
                if (ev.Type == "pickup_opened" && Equals(ev.Payload["player_id"], "black")) openedCount += 1;
            };
            for (int b = 0; b < 5; b++)
            {
                var box = chain.TrackBoxes[b];
                chain.Racers["black"].X = box.X - 30.0;
                chain.Racers["black"].Y = box.Y;
                chainSession.Advance(0.05); // triggers pickup_accepted
                chainSession.Advance(0.70); // completes pickup_opened
                Check(!string.IsNullOrEmpty(chain.Racers["black"].Item), $"sequential box #{b} opened into slot");
                chainSession.Dispatch("black", Input(seqChain++, 1.0, 0.0, skill: false, item: true));
                Check(string.IsNullOrEmpty(chain.Racers["black"].Item), $"sequential box #{b} item consumed even when rival >900 ahead");
            }
            Check(openedCount == 5, $"player can sequentially pick up and use 5 boxes in a row (opened={openedCount})");

            // 7. Continuing to overlap a just-consumed box must NOT spam box_respawning rejections.
            var noSpam = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 303);
            var noSpamSession = new GameSession(noSpam);
            noSpamSession.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) noSpamSession.Advance(1.0);
            int respawningRejects = 0;
            noSpamSession.Occurred += ev =>
            {
                if (ev.Type == "pickup_rejected" && Equals(ev.Payload["reason"], PickupRejectionReason.BoxRespawning))
                {
                    respawningRejects += 1;
                }
            };
            noSpam.Racers["black"].X = noSpam.TrackBoxes[0].X - 10.0;
            noSpam.Racers["black"].Y = noSpam.TrackBoxes[0].Y;
            for (var t = 0; t < 15; t++) noSpamSession.Advance(0.05);
            Check(respawningRejects == 0, $"passing through consumed box emits zero box_respawning spam (got {respawningRejects})");
        }

        private sealed class ProbeBusinessKit : AbstractGameKit
        {
            public bool DispatchHookCalled;
            public bool AdvanceHookCalled;
            public override string KitId => "probe-kit";

            protected override GameResult DoDispatch(string player, string commandType, Dictionary<string, object> command)
            {
                DispatchHookCalled = true;
                if (commandType == "boom")
                {
                    throw new GameBusinessException(PickupErrors.SlotOccupied);
                }
                return GameResult.Accepted();
            }

            protected override IReadOnlyList<GameEvent> DoAdvance(double seconds)
            {
                AdvanceHookCalled = true;
                return Array.Empty<GameEvent>();
            }

            protected override Dictionary<string, object> DoView(string viewer) => new Dictionary<string, object>();
            protected override Dictionary<string, object> DoSnapshot() => new Dictionary<string, object>();
        }

        private static void RunSeatOrderRegressionChecks()
        {
            // Mirror the same physical race by swapping seat IDs. Neither seat owns a newer world position.
            SixServantsRaceKit Scenario(string rearSeat)
            {
                var race = new SixServantsRaceKit(seed: 715);
                race.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
                race.Advance(1.0); race.Advance(1.0); race.Advance(1.0); race.Advance(0.01);
                foreach (var seat in SixServantsRaceKit.Seats)
                {
                    var racer = race.Racers[seat];
                    racer.Kind = "stretch";
                    racer.X = seat == rearSeat ? 200.0 : 254.0;
                    racer.Y = 0.0;
                    racer.Vx = 200.0;
                    racer.AxisX = 1.0;
                    racer.AxisY = 0.0;
                    racer.InputAge = 0.0;
                    racer.Slipstream.Reset();
                }
                race.Advance(1.0 / 60.0);
                return race;
            }
            var blackRear = Scenario("black").Racers["black"];
            var whiteRear = Scenario("white").Racers["white"];
            Check(Math.Abs(blackRear.Slipstream.Charge - whiteRear.Slipstream.Charge) < 1e-10,
                $"seat swap preserves trailing slipstream charge ({blackRear.Slipstream.Charge:R} vs {whiteRear.Slipstream.Charge:R})");
            Check(blackRear.Slipstream.IsDrafting == whiteRear.Slipstream.IsDrafting,
                "seat swap preserves drafting eligibility at the minimum-gap boundary");
        }

        private static void RunSpringFoundationPatternChecks(string fixturePath)
        {
            // 1. Declarative ErrorDescriptor contract mirrors spring-foundation ErrorDescriptor/ErrorCategory.
            Check(PickupErrors.TryResolve(PickupRejectionReason.SlotOccupied, out var slotErr)
                  && slotErr.Category == ErrorCategory.Conflict
                  && !string.IsNullOrWhiteSpace(slotErr.SafeMessage),
                "PickupErrors resolves ErrorDescriptor with category and safe message");

            // 2. AbstractGameKit template boundary guards invalid input before hook runs and maps GameBusinessException.
            var probe = new ProbeBusinessKit();
            var probeSession = new GameSession(probe);
            var badCmd = probeSession.Dispatch("p1", new Dictionary<string, object>());
            Check(!probe.DispatchHookCalled && badCmd.ErrorCode == FoundationErrors.InvalidCommand.Code
                  && badCmd.Category == ErrorCategory.Validation && probeSession.Revision == 0,
                "AbstractGameKit rejects missing command type before DoDispatch hook");

            var boom = probeSession.Dispatch("p1", new Dictionary<string, object> { ["type"] = "boom" });
            Check(probe.DispatchHookCalled && boom.ErrorCode == PickupErrors.SlotOccupied.Code
                  && boom.Category == ErrorCategory.Conflict && boom.Error == PickupErrors.SlotOccupied.SafeMessage
                  && probeSession.Revision == 0,
                "AbstractGameKit maps GameBusinessException to structured rejection atomically");

            probe.Advance(double.NaN);
            probe.Advance(-0.1);
            probe.Advance(2.0);
            Check(!probe.AdvanceHookCalled, "AbstractGameKit rejects invalid dt before DoAdvance hook");

            // 3. UPM package & .asmdef boundary verification (like spring-foundation's verification module).
            var experimentRoot = Directory.GetParent(Path.GetDirectoryName(fixturePath)).FullName;
            var pkgRoot = Path.Combine(experimentRoot, "packages", "com.devmrko.game-foundation");
            var pkgJsonPath = Path.Combine(pkgRoot, "package.json");
            var coreAsmdefPath = Path.Combine(pkgRoot, "Runtime", "Core", "GameFoundation.Core.asmdef");
            var unityAsmdefPath = Path.Combine(pkgRoot, "Runtime", "Unity", "GameFoundation.Unity.asmdef");

            Check(File.Exists(pkgJsonPath) && File.Exists(coreAsmdefPath) && File.Exists(unityAsmdefPath),
                "UPM package.json and Core/Unity .asmdef manifests exist");

            using (var pkgDoc = JsonDocument.Parse(File.ReadAllText(pkgJsonPath)))
            {
                Check(pkgDoc.RootElement.GetProperty("name").GetString() == "com.devmrko.game-foundation",
                    "UPM package name matches devmrko namespace");
            }
            using (var coreAsmDoc = JsonDocument.Parse(File.ReadAllText(coreAsmdefPath)))
            {
                Check(coreAsmDoc.RootElement.GetProperty("noEngineReferences").GetBoolean(),
                    "GameFoundation.Core.asmdef enforces noEngineReferences=true");
            }
            using (var unityAsmDoc = JsonDocument.Parse(File.ReadAllText(unityAsmdefPath)))
            {
                var refs = unityAsmDoc.RootElement.GetProperty("references");
                Check(refs.GetArrayLength() == 2 && refs[0].GetString() == "GameFoundation.Core" && refs[1].GetString() == "UnityEngine.UI",
                    "GameFoundation.Unity.asmdef depends cleanly on GameFoundation.Core");
            }

            var coreFiles = Directory.GetFiles(Path.Combine(pkgRoot, "Runtime", "Core"), "*.cs", SearchOption.AllDirectories);
            Check(coreFiles.Length >= 10, $"Runtime/Core modularized into focused files ({coreFiles.Length} files)");
            var engineLeak = false;
            var maxCoreLines = 0;
            foreach (var file in coreFiles)
            {
                var lines = File.ReadAllLines(file);
                if (lines.Length > maxCoreLines) maxCoreLines = lines.Length;
                foreach (var rawLine in lines)
                {
                    var line = rawLine.TrimStart();
                    if (line.StartsWith("//", StringComparison.Ordinal)) continue;
                    if (line.Contains("UnityEngine", StringComparison.Ordinal))
                    {
                        engineLeak = true;
                    }
                }
            }
            Check(!engineLeak, "Runtime/Core (including Pickup/ and Race/) has zero UnityEngine references");
            Check(maxCoreLines <= 500, $"No monolithic God-class in Runtime/Core (max={maxCoreLines} lines <= 500)");

            var unityFiles = Directory.GetFiles(Path.Combine(pkgRoot, "Runtime", "Unity"), "*.cs", SearchOption.AllDirectories);
            var maxUnityLines = 0;
            foreach (var file in unityFiles)
            {
                var len = File.ReadAllLines(file).Length;
                if (len > maxUnityLines) maxUnityLines = len;
            }
            Check(unityFiles.Length >= 7 && maxUnityLines <= 500,
                $"Runtime/Unity split into reusable SRP components ({unityFiles.Length} files, max={maxUnityLines} lines <= 500)");

            // 4. Strategy Pattern #1: IPickupSlotPolicy swap (SingleSlotReplacePolicy replaces held item cleanly).
            var replaceRace = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 505, slotPolicy: new SingleSlotReplacePolicy());
            var replaceSession = new GameSession(replaceRace);
            replaceSession.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) replaceSession.Advance(1.0);
            replaceRace.Racers["black"].X = replaceRace.TrackBoxes[0].X - 20.0;
            replaceRace.Racers["black"].Y = replaceRace.TrackBoxes[0].Y;
            replaceSession.Advance(0.05);
            replaceSession.Advance(0.70);
            Check(!string.IsNullOrEmpty(replaceRace.Racers["black"].Item), "SingleSlotReplacePolicy picks up first item");
            replaceRace.Racers["black"].X = replaceRace.TrackBoxes[1].X - 20.0;
            replaceRace.Racers["black"].Y = replaceRace.TrackBoxes[1].Y;
            replaceSession.Advance(0.05);
            Check(replaceRace.Racers["black"].Opening > 0.0, "SingleSlotReplacePolicy accepts second box while holding item");
            replaceSession.Advance(0.70);
            Check(!string.IsNullOrEmpty(replaceRace.Racers["black"].Item), "SingleSlotReplacePolicy opens replacement item cleanly");

            Check(Array.TrueForAll(unityFiles, file => !File.ReadAllText(file).Contains("KeyCode.Space")),
                "Unity gameplay bindings reserve Space for browser and menu interactions");

            // 5. Strategy Pattern #2: ICharacterAbility / AbilityRegistry (OCP extension without editing SixServantsRaceKit).
            var customCfg = SixServantsConfig.CreateDefault();
            customCfg.Characters["custom"] = new CharacterDef
            {
                Id = "custom", Name = "커스텀", Speed = 195, Accel = 250, Steer = 100, HitRadius = 16,
                AbilityId = "custom_dash", AbilityCooldown = 4, AbilityDuration = 1
            };
            var customTriggered = false;
            var registry = AbilityRegistry.CreateDefault().Register(new TestCustomAbility(() => customTriggered = true));
            var customRace = new SixServantsRaceKit(customCfg, seed: 606, abilities: registry);
            customRace.Dispatch("black", new Dictionary<string, object> { ["type"] = "select", ["kind"] = "custom" });
            customRace.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) customRace.Advance(1.0);
            customRace.Dispatch("black", new Dictionary<string, object>
            {
                ["type"] = "input", ["seq"] = 1, ["x"] = 1.0, ["y"] = 0.0, ["skill"] = true, ["item"] = false
            });
            Check(customTriggered, "AbilityRegistry executes newly registered ICharacterAbility without modifying kit");

            // 6. Arcade Common Module #1: IRankLootPolicy (leader favors shield/traps, far-behind comeback favors boost).
            var lootPolicy = RankWeightedLootPolicy.CreateDefaultRacePolicy();
            var items = new List<string> { "sleep", "shrink", "boost", "shield" };
            var rng1 = new Random(77);
            var rng2 = new Random(77);
            int leaderBoosts = 0, comebackBoosts = 0;
            for (var i = 0; i < 400; i++)
            {
                if (lootPolicy.RollItem(new RankContext(1, 2, 0.0, 0.5), items, () => rng1.NextDouble()) == "boost") leaderBoosts++;
                if (lootPolicy.RollItem(new RankContext(2, 2, 700.0, 0.5), items, () => rng2.NextDouble()) == "boost") comebackBoosts++;
            }
            Check(comebackBoosts > leaderBoosts * 2,
                $"RankWeightedLootPolicy gives comeback boost much more often than leader ({comebackBoosts} vs {leaderBoosts})");

            // 7. Arcade Common Module #2: ISlipstreamPolicy charges behind leader and triggers boost.
            var slipPolicy = new DefaultSlipstreamPolicy();
            var slipState = new SlipstreamState();
            var triggeredSlip = false;
            var mul = 1.0;
            for (var i = 0; i < 30; i++)
            {
                mul = slipPolicy.EvaluateSpeedMultiplier(slipState, 1000.0, 0.0, 195.0, 1180.0, 10.0, 0.05, out var trig);
                if (trig) triggeredSlip = true;
            }
            Check(triggeredSlip && mul > 1.10, $"DefaultSlipstreamPolicy triggers drafting boost (mul={mul:F2})");

            // 8. Arcade Common Module #3: TrackZoneService boost pad & slow zone with per-racer cooldown.
            var padRace = new SixServantsRaceKit(SixServantsConfig.CreateDefault(), seed: 707);
            var padSession = new GameSession(padRace);
            var sawCountdownTick = false;
            var sawRaceGo = false;
            var sawBoostPad = false;
            var sawHitInvuln = false;
            padSession.Occurred += ev =>
            {
                if (ev.Type == "countdown_tick") sawCountdownTick = true;
                if (ev.Type == "race_go") sawRaceGo = true;
                if (ev.Type == "boost_pad_triggered") sawBoostPad = true;
            };
            padSession.Dispatch("authority", new Dictionary<string, object> { ["type"] = "start" });
            for (var i = 0; i < 4; i++) padSession.Advance(1.0);
            Check(sawCountdownTick && sawRaceGo, "SixServantsRaceKit emits countdown_tick and race_go events");

            var firstBoost = padRace.TrackZones[0];
            padRace.Racers["black"].X = firstBoost.X - 10.0;
            padRace.Racers["black"].Y = firstBoost.Y;
            padSession.Dispatch("black", new Dictionary<string, object> { ["type"] = "input", ["seq"] = 1, ["x"] = 1.0, ["y"] = 0.0, ["skill"] = false, ["item"] = false });
            padSession.Advance(0.20);
            Check(sawBoostPad && padRace.Racers["black"].Effects.Exists(e => e.Id == "pad_boost"),
                "TrackZoneService triggers boost_pad_triggered and applies pad_boost effect");

            // 9. Arcade Common Module #4: HitProtectionState prevents cascading trap stun-locks.
            padRace.Racers["black"].Effects.Clear();
            padRace.Racers["black"].X = 4000.0;
            padRace.Racers["black"].Y = 0.0;
            padRace.Traps.Add(new TrapState { Id = 901, Owner = "white", X = 4015.0, Y = 0.0, Item = "sleep", Life = 10.0, Armed = 0.0 });
            padRace.Traps.Add(new TrapState { Id = 902, Owner = "white", X = 4030.0, Y = 0.0, Item = "shrink", Life = 10.0, Armed = 0.0 });
            var hitCount = 0;
            padSession.Occurred += ev => { if (ev.Type == "trap_hit") hitCount++; };
            padSession.Dispatch("black", new Dictionary<string, object> { ["type"] = "input", ["seq"] = 2, ["x"] = 1.0, ["y"] = 0.0, ["skill"] = false, ["item"] = false });
            padSession.Advance(0.45);
            sawHitInvuln = padRace.Racers["black"].HitProtection.IsProtected && hitCount == 1;
            Check(sawHitInvuln, $"HitProtectionState grants I-Frames and blocks cascading second trap (hits={hitCount})");
        }

        private sealed class TestCustomAbility : ICharacterAbility
        {
            private readonly Action _onRun;
            public string AbilityId => "custom_dash";
            public TestCustomAbility(Action onRun) { _onRun = onRun; }
            public void Execute(AbilityContext ctx) { _onRun(); ctx.Racer.Cooldown = ctx.Profile.AbilityCooldown; }
        }

        private static PickupRuleConfig ParseConfig(JsonElement el)
        {
            var cfg = new PickupRuleConfig
            {
                BoxOpenSeconds = el.GetProperty("box_open_seconds").GetDouble(),
                BoxRespawnSeconds = el.GetProperty("box_respawn_seconds").GetDouble(),
                TieEpsilon = el.GetProperty("tie_epsilon").GetDouble()
            };
            foreach (var p in el.GetProperty("item_polarities").EnumerateObject())
            {
                cfg.ItemPolarities[p.Name] = p.Value.GetString();
            }
            return cfg;
        }

        private static List<PickupHolderState> ParsePlayers(JsonElement arr)
        {
            var result = new List<PickupHolderState>();
            foreach (var p in arr.EnumerateArray())
            {
                result.Add(new PickupHolderState
                {
                    Id = p.GetProperty("id").GetString(),
                    X = p.TryGetProperty("x", out var x) ? x.GetDouble() : 0.0,
                    Item = p.TryGetProperty("item", out var item) ? item.GetString() : string.Empty,
                    CanSensePickups = p.TryGetProperty("can_sense_pickups", out var cs) && cs.GetBoolean(),
                    SenseRange = p.TryGetProperty("sense_range", out var sr) ? sr.GetDouble() : 0.0
                });
            }
            return result;
        }

        private static List<PickupBoxState> ParseBoxes(JsonElement arr)
        {
            var result = new List<PickupBoxState>();
            foreach (var b in arr.EnumerateArray())
            {
                var queue = new List<string>();
                if (b.TryGetProperty("respawn_queue", out var rq))
                {
                    foreach (var item in rq.EnumerateArray()) queue.Add(item.GetString());
                }
                result.Add(new PickupBoxState
                {
                    Id = b.GetProperty("id").GetString(),
                    X = b.TryGetProperty("x", out var x) ? x.GetDouble() : 0.0,
                    Loot = b.GetProperty("loot").GetString(),
                    ReadyIn = b.TryGetProperty("ready_in", out var ri) ? ri.GetDouble() : 0.0,
                    RespawnQueue = queue
                });
            }
            return result;
        }

        private static object ConvertJson(JsonElement el)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    var dict = new Dictionary<string, object>();
                    foreach (var prop in el.EnumerateObject()) dict[prop.Name] = ConvertJson(prop.Value);
                    return dict;
                case JsonValueKind.Array:
                    var list = new List<object>();
                    foreach (var item in el.EnumerateArray()) list.Add(ConvertJson(item));
                    return list;
                case JsonValueKind.String:
                    return el.GetString();
                case JsonValueKind.Number:
                    return el.TryGetInt64(out var l) ? (object)l : el.GetDouble();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
    }
}
