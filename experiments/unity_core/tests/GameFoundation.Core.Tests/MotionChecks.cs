using System;
using GameFoundation.Core.View;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        private static void RunMotionChecks()
        {
            foreach (var fps in new[] { 24, 60, 93, 144 })
            {
                // A runner at 300 units a second, simulated 20 times a second and drawn at another rate.
                var clock = new FixedStepClock(0.05);
                var place = new StepSmoother(60);
                double x = 0,
                    shown = 0,
                    biggest = 0;
                int steps = 0,
                    still = 0;
                place.Push("a", 0, 0);
                for (var f = 0; f < fps * 10; f++)
                {
                    for (var n = clock.Advance(1.0 / fps); n > 0; n--)
                    {
                        x += 15;
                        steps++;
                        place.Push("a", x, 0);
                    }
                    place.TryAt("a", clock.Alpha, out var now, out _);
                    if (f > fps)
                    {
                        biggest = Math.Max(biggest, now - shown);
                        if (now - shown < 0.01)
                            still++;
                    }
                    shown = now;
                }
                Check(Math.Abs(steps - 200) <= 1, $"steps: 20 a second at {fps} fps ({steps})");
                Check(still == 0, $"smooth: moves in every frame at {fps} fps ({still} still)");
                Check(biggest < 300.0 / fps * 1.05, $"smooth: even movement at {fps} fps ({biggest:F2})");
                Check(x - shown >= -1e-6 && x - shown <= 15.001, $"smooth: at most one step late at {fps} fps");
            }
            var stall = new FixedStepClock(0.05);
            Check(stall.Advance(3.0) == 4 && stall.Advance(0.01) == 0, "steps: a long stall is not replayed");
            var jump = new StepSmoother(60);
            jump.Push("a", 0, 0);
            jump.Push("a", 500, 0);
            jump.TryAt("a", 0.1, out var jx, out _);
            Check(jx == 500, "smooth: a restart is shown at once");
            Check(!jump.TryAt("b", 1, out _, out _), "smooth: unknown thing is reported");

            var feel = new ImpactFeel();
            feel.Fire(ImpactTier.Hit);
            feel.Tick(0.03);
            feel.Fire(ImpactTier.Hit);
            feel.Tick(0.031);
            Check(!feel.Frozen, "feel: a second hit does not lengthen the stop");
            for (var i = 0; i < 60; i++)
                feel.Tick(1 / 60.0);
            Check(
                feel.Trauma == 0 && feel.Squash == 0 && feel.ShakeX == 0 && feel.ShakeY == 0,
                "feel: everything returns to rest within a second"
            );
            feel.Fire(ImpactTier.Light);
            Check(!feel.Frozen && feel.Squash > 0, "feel: a light event never stops the race");
            feel.Reset();
            feel.Fire(ImpactTier.Light, stretch: true);
            Check(feel.Squash < 0, "feel: a push stretches");
            for (var i = 0; i < 20; i++)
                feel.Fire(ImpactTier.Heavy);
            Check(feel.Trauma <= 1 && Math.Abs(feel.ShakeX) <= 1, "feel: many hits stay within the limit");
            feel.Reduced = true;
            feel.Tick(0.01);
            feel.Fire(ImpactTier.Heavy);
            Check(!feel.Frozen && feel.Squash == 0 && feel.ShakeX == 0, "feel: reduced motion turns it all off");
        }
    }
}
