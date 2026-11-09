//◆ Scope:        Dispatches the test executable to its one explicit neutral or GIGA course mode.
//◆ Best-known arts: explicit protocol dispatch; failure propagation.
//◇ Minimal sufficiency: One child entry replaces extra per-course executables.
using System;
using System.IO;

namespace Mega.Tests.ProductGoals
{
    //◆ Invariant:    Only explicit fixture, recovery-watch, Slim and GIGA vectors dispatch. Malformed input exits
    //◆               Usage. Main returns the course result unchanged.
    public static class FixtureEntryChild
    {
        public const int Completed = 0;
        public const int Usage = 2;
        public const int Faulted = 6;

        public const string Executable = "Mega.Tests.ProductGoals.exe";

        public static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 3 && args[0] == "fixture") return FixtureSteps.Run(args[1], args[2]);
                if (args.Length == 3 && args[0] == "recovery-watch") return RecoveryWatch.Run(args[1], args[2]);
                if (args.Length == 5 && args[0] == "slim") return SlimSteps.Run(args[1], args[2], args[3], args[4]);
                //◆ Precondition:
                //◆   Requires:   An optional sixth Slim argument is positive ASCII decimal milliseconds within Int32.
                //◆   By:         Reject invalid input as Usage before stock-runner launch.
                if (args.Length == 6 && args[0] == "slim")
                {
                    int stepsBudgetMs;
                    if (!PositiveMilliseconds(args[5], out stepsBudgetMs)) return Usage;
                    return SlimSteps.Run(args[1], args[2], args[3], args[4], stepsBudgetMs);
                }
                if (args.Length == 4 && args[0] == "--giga-application-uri" && args[2] == "--giga-run-identity")
                    return GigaWalkingCourse.Run(args[1], args[3]);
                return Usage;
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine(failure);
                return Faulted;
            }
        }

        private static bool PositiveMilliseconds(string text, out int milliseconds)
        {
            milliseconds = 0;
            if (string.IsNullOrEmpty(text)) return false;
            long value = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return false;
                value = value * 10 + (c - '0');
                if (value > int.MaxValue) return false;
            }
            if (value <= 0) return false;
            milliseconds = (int)value;
            return true;
        }
    }
}
