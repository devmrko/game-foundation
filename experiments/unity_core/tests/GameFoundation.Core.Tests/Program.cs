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
            RunSnapshotAndIsolationChecks();
            RunSecondGenreConsumerCheck();
            RunViewChecks();
            RunRoomClientChecks();
            RunChaseChecks();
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
            Check(!engineLeak, "Runtime/Core has zero UnityEngine references");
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

            Check(Array.TrueForAll(unityFiles, file => !File.ReadAllText(file).Contains("KeyCode.Space")),
                "Unity gameplay bindings reserve Space for browser and menu interactions");

            // 4. Arcade Common Module #1: IRankLootPolicy (leader favors shield/traps, far-behind comeback favors boost).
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

            // 5. Arcade Common Module #2: ISlipstreamPolicy charges behind leader and triggers boost.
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
