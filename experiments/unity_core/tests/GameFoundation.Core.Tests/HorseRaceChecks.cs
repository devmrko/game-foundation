using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GameFoundation.Core.HorseRace;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static void RunHorseRaceChecks()
        {
            CheckHorseRaceDeterminism();
            CheckHorseRaceKitFlow();
            CheckHorseRaceRestore();
            CheckHorseRaceForecastAndPaddock();
            CheckHorseRaceBalance(10000);
            CheckHorseRaceIncidents(3000);
            CheckHorseRaceRoom();
        }

        /// <summary>Friend room rules: join limits, bets, closing early, a full race, settlement, client rebuild, next race.</summary>
        private static void CheckHorseRaceRoom()
        {
            IRoomGame room = new HorseRaceRoom("TEST", 0, 42);
            Check(room.Join("민트", 0) == "" && room.Join("도토리", 0) == "", "room: two people join");
            Check(room.Join("민트", 0) != "", "room: the same name cannot join twice while connected");
            for (var i = 0; i < 6; i++) room.Join("p" + i, 0);
            Check(room.Join("full", 0) != "", "room: ninth person is refused");
            for (var i = 0; i < 6; i++) room.Leave("p" + i, 0);

            var state = room.State("민트", 0);
            Check((string)state["phase"] == "paddock", "room: starts in the paddock");
            var fields = new Dictionary<string, object> { ["number"] = 3L, ["points"] = 300L };
            Check(room.Command("민트", "bet", fields, 1) == "", "room: bet accepted");
            Check(room.Command("민트", "bet", fields, 1) != "", "room: second bet in the same race refused");
            Check(room.Command("도토리", "bet", new Dictionary<string, object> { ["number"] = 3L, ["points"] = 5000L }, 1) != "", "room: bet above the wallet refused");
            Check(room.Command("도토리", "skip", new Dictionary<string, object>(), 2) == "", "room: skip accepted");
            room.Tick(5.1);
            Check((string)room.State("민트", 5.1)["phase"] == "countdown", "room: closes early once everyone present decided");

            // Run the room's clock through the race.
            var t = 5.2;
            while ((string)room.State("민트", t)["phase"] != "result" && t < 400) { room.Tick(t); t += 0.2; }
            state = room.State("민트", t);
            Check((string)state["phase"] == "result", $"room: race reaches the result ({t:F0}s)");
            var order = ((List<int>)state["order"]);
            Check(order.Count == 8, "room: result has all eight horses");

            // A client rebuilds the same race from race_id and seeds alone.
            var card = HorseRaceCatalog.CreateCard((string)state["race_id"], long.Parse((string)state["card_seed"]));
            var sim = new HorseRaceSimulator(card, long.Parse((string)state["race_seed"]));
            while (!sim.Finished) sim.Step();
            Check(sim.FinishOrder.SequenceEqual(order), "room: client rebuild gives the server's finish order");

            int wallet = 0, payout = 0;
            foreach (var o in (List<object>)state["players"])
            {
                var p = (Dictionary<string, object>)o;
                if ((string)p["name"] == "민트") { wallet = (int)p["wallet"]; payout = (int)p["payout"]; }
            }
            Check(wallet == 1000 - 300 + payout && (order[0] == 3) == (payout > 0), $"room: settlement (wallet {wallet}, payout {payout}, winner {order[0]})");

            room.Command("민트", "next", null, t);
            room.Command("도토리", "next", null, t);
            room.Tick(t + 0.2);
            state = room.State("민트", t + 0.2);
            Check((string)state["phase"] == "paddock" && (int)state["race_no"] == 2, "room: next race opens when everyone is ready");
            room.Leave("민트", t); room.Leave("도토리", t);
            Check(!room.Idle(t + 10) && room.Idle(t + 700), "room: removed only after ten idle minutes");
        }

        /// <summary>Incident rates match the tuning, and a horse that fell is always placed behind every finisher.</summary>
        private static void CheckHorseRaceIncidents(int races)
        {
            int stumbles = 0, bumps = 0, falls = 0, misplaced = 0;
            for (var i = 0; i < races; i++)
            {
                var card = HorseRaceCatalog.CreateCard("inc-" + i, 3000 + i);
                var sim = new HorseRaceSimulator(card, 9000 + i * 17L);
                while (!sim.Finished)
                {
                    sim.Step();
                    foreach (var signal in sim.Signals)
                    {
                        if (signal.Type == "stumble") stumbles += 1;
                        else if (signal.Type == "bump") bumps += 1;
                        else if (signal.Type == "fall") falls += 1;
                    }
                }
                var seenFallen = false;
                foreach (var number in sim.FinishOrder)
                {
                    var fell = sim.Find(number).Fell;
                    if (seenFallen && !fell) misplaced += 1;
                    seenFallen |= fell;
                }
            }
            var perStumble = stumbles / (double)races;
            var perBump = bumps / (double)races;
            var fallRate = falls * 100.0 / races;
            Console.WriteLine($"HORSE RACE INCIDENTS ({races} races): stumbles {perStumble:F2}/race, bumps {perBump:F2}/race, falls {fallRate:F1}% of races");
            Check(perStumble >= 0.8 && perStumble <= 1.2, $"incidents: about one stumble per race ({perStumble:F2})");
            Check(perBump >= 0.25 && perBump <= 0.55, $"incidents: a bump in about half the races ({perBump:F2})");
            Check(fallRate >= 5 && fallRate <= 12, $"incidents: a fall in about 1 of 12 races ({fallRate:F1}%)");
            Check(misplaced == 0, $"incidents: fallen horses are placed after every finisher ({misplaced} wrong)");
        }

        private static void CheckHorseRaceDeterminism()
        {
            var card = HorseRaceCatalog.CreateCard("det-1", 77);
            var a = new HorseRaceSimulator(card, 4242);
            var b = new HorseRaceSimulator(card, 4242);
            a.RunToEnd();
            b.RunToEnd();
            var sameOrder = a.FinishOrder.SequenceEqual(b.FinishOrder);
            var sameTimes = a.Runners.Zip(b.Runners, (x, y) => x.FinishTime == y.FinishTime && x.Lane == y.Lane).All(v => v);
            Check(sameOrder && sameTimes, "horse race: same card and seed give the identical race (order, times, lanes)");

            var differs = 0;
            for (var seed = 1; seed <= 20; seed++)
            {
                var sim = new HorseRaceSimulator(card, seed);
                sim.RunToEnd();
                if (!sim.FinishOrder.SequenceEqual(a.FinishOrder)) differs += 1;
            }
            Check(differs >= 10, $"horse race: different seeds change the result ({differs}/20 differ)");

            // Published SplitMix64 reference output for seed 0; pins the generator so every runtime agrees.
            Check(new DeterministicRandom(0).NextULong() == 0xE220A8397B1DCDAFUL, "horse race: random generator matches the SplitMix64 reference value");
            var r1 = new DeterministicRandom(99);
            var r2 = new DeterministicRandom(99);
            Check(Enumerable.Range(0, 100).All(_ => r1.NextULong() == r2.NextULong()), "horse race: random sequence is reproducible");
            Check(HorseRaceForecaster.StableHash("abc") == HorseRaceForecaster.StableHash("abc")
                && HorseRaceForecaster.StableHash("abc") != HorseRaceForecaster.StableHash("abd"), "horse race: stable hash does not depend on process");
        }

        private static void CheckHorseRaceKitFlow()
        {
            var card = HorseRaceCatalog.CreateCard("kit-1", 5);
            var kit = new HorseRaceKit(card, 9001);
            var session = new GameSession(kit);
            Check(string.IsNullOrEmpty(kit.InitializationError), "horse race kit initializes with the default stable");

            var ok = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 3, ["points"] = 300 });
            Check(ok.Error == "" && ok.Events.Count == 1 && ok.Events[0].Type == "prediction_placed", "predict accepted while open");
            var over = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 4, ["points"] = 800 });
            Check(over.ErrorCode == "budget_exceeded", "predict over the per-race budget is rejected");
            var huge = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 4, ["points"] = 2147483640 });
            Check(huge.ErrorCode == "budget_exceeded", "huge points cannot overflow past the budget check");
            var badHorse = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 12, ["points"] = 10 });
            Check(badHorse.ErrorCode == "unknown_horse", "predict on a horse not running is rejected");
            var badPoints = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 2, ["points"] = 15 });
            Check(badPoints.ErrorCode == "invalid_points", "predict with points not in steps of 10 is rejected");
            var playerClose = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "close" });
            Check(playerClose.ErrorCode == "room_only", "a player cannot close predictions");

            foreach (var horse in card.Horses)
            {
                session.Dispatch("bob", new Dictionary<string, object> { ["type"] = "predict", ["number"] = horse.Number, ["points"] = 100 });
            }

            var openView = JsonSerializer.Serialize(session.View("amy"));
            Check(!openView.Contains("seed", StringComparison.OrdinalIgnoreCase) && !openView.Contains("condition", StringComparison.OrdinalIgnoreCase)
                && !openView.Contains("stamina", StringComparison.OrdinalIgnoreCase),
                "view hides the seed, hidden condition and stamina");

            var closed = session.Dispatch(HorseRaceKit.RoomPlayer, new Dictionary<string, object> { ["type"] = "close" });
            Check(closed.Error == "" && closed.Events.Any(e => e.Type == "predictions_closed") && closed.Events.Any(e => e.Type == "gate_open"),
                "room closes predictions and opens the gate");
            var late = session.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 3, ["points"] = 10 });
            Check(late.ErrorCode == "predictions_closed", "predict after close is rejected");

            var events = new List<GameEvent>();
            var guard = 0;
            while (kit.Phase != RacePhase.Finished && guard++ < 20000)
            {
                events.AddRange(session.Advance(1.0 / 60.0).Events);
            }
            Check(kit.Phase == RacePhase.Finished, $"race finishes under 60 fps frames ({guard} frames)");
            var settled = events.LastOrDefault(e => e.Type == "settled");
            Check(settled != null && events.Count(e => e.Type == "finish") == card.Horses.Count && events.Any(e => e.Type == "result"),
                "every horse finishes and the race settles once");

            var reference = new HorseRaceSimulator(card, 9001);
            reference.RunToEnd();
            var viewTime = Convert.ToDouble(session.View("amy")["state"].As()["time"]);
            Check(viewTime > 40 && viewTime < 80 && Math.Abs(viewTime - reference.Time / reference.Tuning.PlaybackSpeed) < 0.02,
                $"kit plays the race in viewer seconds ({viewTime:F1}s for {reference.Time:F1}s inside the race)");
            Check(guard * (1.0 / 60.0) < 80, $"race takes about a minute of real frames ({guard / 60.0:F1}s)");
            Check(kit.Simulator.FinishOrder.SequenceEqual(reference.FinishOrder), "frame size does not change the result (60 fps equals fixed 0.1 s steps)");

            var winner = (int)settled.Payload["winner"];
            var odds = (double)settled.Payload["odds"];
            var payouts = (Dictionary<string, object>)settled.Payload["payouts"];
            var bobExpected = (int)Math.Floor(100 * odds + 1e-9);
            Check(payouts.TryGetValue("bob", out var bobPaid) && (int)bobPaid == bobExpected,
                $"payout = stake x final odds (bob 100 x {odds} = {bobExpected})");
            Check(winner == 3 ? payouts.ContainsKey("amy") : !payouts.ContainsKey("amy"), "only stakes on the winner are paid");

            var times = events.Where(e => e.Payload.ContainsKey("t")).Select(e => Convert.ToDouble(e.Payload["t"])).ToList();
            Check(events.All(e => e.Payload.ContainsKey("tension") || e.Type == "settled"), "race events carry a tension level for camera and commentary");
            Check(times.Count > 0 && times.All(t => t >= 0 && t < 200), "race event times are within the race");
        }

        private static void CheckHorseRaceRestore()
        {
            var card = HorseRaceCatalog.CreateCard("restore-1", 11);
            var forecast = HorseRaceForecaster.WinShares(card, 50);
            var kitA = new HorseRaceKit(card, 314, null, forecast);
            var a = new GameSession(kitA);
            a.Dispatch("amy", new Dictionary<string, object> { ["type"] = "predict", ["number"] = 5, ["points"] = 200 });
            a.Dispatch(HorseRaceKit.RoomPlayer, new Dictionary<string, object> { ["type"] = "close" });
            for (var i = 0; i < 300; i++) a.Advance(0.1);
            var snapshot = a.Snapshot();
            var snapshotText = JsonSerializer.Serialize(snapshot);
            Check(!snapshotText.Contains("\"seed\"", StringComparison.Ordinal), "snapshot keeps only a seed fingerprint, not the seed");

            var kitB = new HorseRaceKit(card, 314, null, forecast);
            var b = new GameSession(kitB);
            var error = b.Restore(snapshot);
            Check(error == "" && kitB.Phase == RacePhase.Running && Math.Abs(kitB.Simulator.Time - kitA.Simulator.Time) < 1e-9,
                "mid-race restore rebuilds the same race moment");
            var sameNow = kitA.Simulator.Runners.Zip(kitB.Simulator.Runners, (x, y) => x.Distance == y.Distance && x.Lane == y.Lane).All(v => v);
            Check(sameNow, "restored runners are at identical positions");
            while (kitA.Phase != RacePhase.Finished) a.Advance(0.25);
            while (kitB.Phase != RacePhase.Finished) b.Advance(0.25);
            Check(kitA.Simulator.FinishOrder.SequenceEqual(kitB.Simulator.FinishOrder), "restored race ends with the same result");
            Check((int)b.View("amy")["state"].As()["my_payout"] == (int)a.View("amy")["state"].As()["my_payout"], "restored stakes settle the same");

            var wrongSeed = new GameSession(new HorseRaceKit(card, 315, null, forecast));
            Check(wrongSeed.Restore(snapshot) != "", "snapshot from another seed is refused");
        }

        private static void CheckHorseRaceForecastAndPaddock()
        {
            // Regression: a forecast with all conditions at zero gave horses that win about 8% a share near 0 (odds 101x).
            var shares = HorseRaceForecaster.WinShares(HorseRaceCatalog.CreateCard("forecast-1", 1), 200);
            Check(shares.Values.All(v => v >= 0.015) && shares.Values.Max() <= 0.45,
                "forecast includes unknown conditions: every horse has a real chance (" + string.Join(" ", shares.Select(kv => $"{kv.Key}:{kv.Value:F2}")) + ")");
            var hints = new Dictionary<string, int>();
            for (var i = 0; i < 50; i++)
            {
                var card = HorseRaceCatalog.CreateCard("paddock-" + i, i);
                foreach (var horse in card.Horses)
                {
                    var hint = card.HintOf(horse.Number);
                    hints[hint] = hints.TryGetValue(hint, out var c) ? c + 1 : 1;
                }
            }
            Check(hints.ContainsKey("good") && hints.ContainsKey("poor") && hints["normal"] < 400 * 0.8,
                "paddock hints show good and poor horses (" + string.Join(" ", hints.Select(kv => $"{kv.Key}:{kv.Value}")) + ")");
        }

        private static void CheckHorseRaceBalance(int races)
        {
            var wins = new Dictionary<int, int>();
            var styles = new Dictionary<RunningStyle, int>();
            var photo = 0;
            var winnerTimes = new List<double>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < races; i++)
            {
                var card = HorseRaceCatalog.CreateCard("bal-" + i, 1000 + i);
                var sim = new HorseRaceSimulator(card, 5000 + i * 31L);
                sim.RunToEnd();
                var winner = sim.FinishOrder[0];
                winnerTimes.Add(HorseRaceEventDetector.Clock(sim, sim.Find(winner).FinishTime));
                wins[winner] = wins.TryGetValue(winner, out var w) ? w + 1 : 1;
                var style = card.Find(winner).Style;
                styles[style] = styles.TryGetValue(style, out var s) ? s + 1 : 1;
                if (HorseRaceEventDetector.GapMeters(sim.Find(sim.FinishOrder[0]), sim.Find(sim.FinishOrder[1])) < HorseRaceEventDetector.PhotoFinishMeters) photo += 1;
            }
            var top = wins.Values.Max() * 100.0 / races;
            var photoRate = photo * 100.0 / races;
            var line = string.Join(" ", Enumerable.Range(1, 8).Select(n => $"#{n}:{(wins.TryGetValue(n, out var c) ? c : 0) * 100.0 / races:F1}%"));
            Console.WriteLine($"HORSE RACE BALANCE ({races} races, {watch.ElapsedMilliseconds} ms): {line} photo {photoRate:F1}%");
            Check(top >= 12 && top <= 20, $"balance: strongest horse wins 12-20% of races ({top:F1}%)");
            Check(Enum.GetValues(typeof(RunningStyle)).Cast<RunningStyle>().All(st => styles.ContainsKey(st) && styles[st] * 100.0 / races >= 5),
                "balance: each running style wins at least 5% (" + string.Join(" ", styles.Select(kv => $"{kv.Key}:{kv.Value * 100.0 / races:F1}%")) + ")");
            winnerTimes.Sort();
            var median = winnerTimes[winnerTimes.Count / 2];
            Console.WriteLine($"HORSE RACE TIME: winner median {median:F1}s (viewer seconds), fastest {winnerTimes[0]:F1}s, slowest {winnerTimes[winnerTimes.Count - 1]:F1}s");
            Check(median >= 55 && median <= 65, $"race length: winner time median 55-65 viewer seconds ({median:F1}s)");
            var weakest = Enumerable.Range(1, 8).Min(n => (wins.TryGetValue(n, out var c) ? c : 0) * 100.0 / races);
            Check(weakest >= 7, $"balance: every horse wins at least 7% ({weakest:F1}%)");
            var eight = (wins.TryGetValue(8, out var e8) ? e8 : 0) * 100.0 / races;
            Check(eight >= 7, $"balance: #8 구름다리 wins at least 7% ({eight:F1}%)");
            Check(photoRate >= 5 && photoRate <= 15, $"balance: photo finish in 5-15% of races ({photoRate:F1}%)");
        }

        private static Dictionary<string, object> As(this object value)
        {
            return (Dictionary<string, object>)value;
        }
    }
}
