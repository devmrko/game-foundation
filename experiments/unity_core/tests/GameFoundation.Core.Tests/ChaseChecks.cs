using GameFoundation.Core;

namespace GameFoundation.Core.Tests
{
    internal static partial class Program
    {
        /// <summary>The one behind must get past the one ahead, not only next to it, and the lead must be counted once per pass.</summary>
        private static void RunChaseChecks()
        {
            var chase = new ChaseSlipstreamPolicy();
            var state = new SlipstreamState();
            var lead = new LeadTracker(20.0);
            double back = 0.0, front = 160.0, seconds = 0.0;
            var runs = 0;
            for (; seconds < 60.0 && back < front + 60.0; seconds += 0.05)
            {
                back += 190.0 * 0.05 * chase.EvaluateSpeedMultiplier(state, back, 80.0, 190.0, front, -80.0, 0.05, out var started);
                front += 190.0 * 0.05;
                if (started) runs++;
                lead.Track(back - front, seconds > 5.0);
            }
            Check(runs == 1 && seconds < 15.0, $"ChaseSlipstreamPolicy speeds up once and passes ({seconds:F1}s, {runs})");
            Check(chase.EvaluateSpeedMultiplier(state, back + 5.0, 80.0, 190.0, front, -80.0, 0.05, out _) == 1.0, "ChaseSlipstreamPolicy ends after the pass");
            Check(lead.Changes == 1 && lead.LateChanges == 1 && lead.Leader == 1 && lead.WidestGap >= 150.0, "LeadTracker counts one late pass and the widest gap");

            var even = new LeadTracker(20.0);
            Check(!even.Track(30.0), "LeadTracker does not call the first lead a pass");
            for (var i = 0; i < 10; i++) even.Track(i % 2 == 0 ? 19.0 : -19.0);
            Check(even.Changes == 0, "LeadTracker ignores running side by side");
            Check(even.Track(-21.0) && even.Changes == 1 && even.LateChanges == 0, "LeadTracker reports a clear pass");
        }
    }
}
