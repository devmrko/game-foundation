using System;

namespace GameFoundation.Core.Tests
{
    /// <summary>
    /// Counts checks and says which failed. A test program includes this file (Compile Include in its .csproj),
    /// calls Check(...) and returns Report("NAME") from Main.
    /// </summary>
    internal static partial class Program
    {
        private static int _checks;
        private static int _failures;

        private static void Check(bool condition, string label)
        {
            _checks += 1;
            if (condition)
            {
                Console.WriteLine("OK: " + label);
                return;
            }
            _failures += 1;
            Console.Error.WriteLine("FAIL: " + label);
        }

        /// <summary>Prints the totals. The answer is the exit code: 0 when everything passed.</summary>
        private static int Report(string name)
        {
            Console.WriteLine($"{name} CHECKS: {_checks} FAILURES: {_failures}");
            return _failures == 0 ? 0 : 1;
        }
    }
}
