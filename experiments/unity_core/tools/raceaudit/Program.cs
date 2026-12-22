using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Core.HorseRace;

// How close and how surprising races are: margins, lead changes late, and whether the late leader just holds on.
static class Program
{
    static int Main(string[] args)
    {
        var races = args.Length > 0 ? int.Parse(args[0]) : 2000;
        var tuning = HorseRaceTuning.CreateDefault();
        foreach (var a in args.Skip(1))
        {
            var kv = a.Split('=');
            var f = typeof(HorseRaceTuning).GetField(kv[0]);
            if (f.FieldType == typeof(double)) f.SetValue(tuning, double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture));
            else f.SetValue(tuning, kv[1].Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            Console.WriteLine("set " + a);
        }
        var wins = new int[9];
        var m12 = new List<double>(); var m18 = new List<double>(); var m13 = new List<double>();
        int leaderHolds600 = 0, leaderHolds300 = 0, lateChanges = 0, racesWithLateChange = 0, closeFinish = 0;
        for (var i = 0; i < races; i++)
        {
            var card = HorseRaceCatalog.CreateCard("aud-" + i, 7000 + i);
            var sim = new HorseRaceSimulator(card, 9000 + i * 37L, tuning);
            var dist = card.Distance;
            int lead600 = 0, lead300 = 0, prevLead = 0, changes = 0;
            while (!sim.Finished)
            {
                sim.Step();
                var running = sim.Runners.Where(r => !r.Fell).ToList();
                var leader = running.OrderByDescending(r => r.Distance).First();
                var toGo = dist - leader.Distance;
                if (lead600 == 0 && toGo <= 600) lead600 = leader.Number;
                if (lead300 == 0 && toGo <= 300) lead300 = leader.Number;
                if (toGo <= 600 && prevLead != 0 && leader.Number != prevLead && !leader.Finished) changes++;
                prevLead = leader.Number;
            }
            var order = sim.FinishOrder;
            double Gap(int a, int b) => HorseRaceEventDetector.GapMeters(sim.Find(order[a]), sim.Find(order[b]));
            m12.Add(Gap(0, 1)); m13.Add(Gap(0, 2));
            var lastFin = order.Where(n => !sim.Find(n).Fell).Last();
            m18.Add(HorseRaceEventDetector.GapMeters(sim.Find(order[0]), sim.Find(lastFin)));
            if (order[0] == lead600) leaderHolds600++;
            if (order[0] == lead300) leaderHolds300++;
            lateChanges += changes; if (changes > 0) racesWithLateChange++;
            if (Gap(0, 1) < 2.4) closeFinish++;
            wins[order[0]]++;
        }
        double Med(List<double> l) { var s = l.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
        double Pct(int c) => c * 100.0 / races;
        Console.WriteLine($"races {races}");
        Console.WriteLine($"1st-2nd gap median {Med(m12):F1} m (horse length 2.4 m), within one length {Pct(closeFinish):F0}%");
        Console.WriteLine($"1st-3rd gap median {Med(m13):F1} m, 1st-last gap median {Med(m18):F1} m");
        Console.WriteLine($"leader at 600 m to go wins {Pct(leaderHolds600):F0}%, at 300 m to go wins {Pct(leaderHolds300):F0}%");
        Console.WriteLine($"lead changes in last 600 m: {lateChanges / (double)races:F2} per race, races with any {Pct(racesWithLateChange):F0}%");
        Console.WriteLine("wins " + string.Join(" ", Enumerable.Range(1, 8).Select(n => $"#{n}:{Pct(wins[n]):F0}%")));
        return 0;
    }
}
