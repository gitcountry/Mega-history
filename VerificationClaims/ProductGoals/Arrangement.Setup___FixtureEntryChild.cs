//◆ Dispatches the test executable to its one explicit neutral or GIGA course mode.
//◆ Best-known arts: explicit protocol dispatch; failure propagation.
//◇ Minimal sufficiency: One child entry replaces extra per-course executables.
using System;
using System.IO;

namespace Mega.Tests.ProductGoals
{
    //◆ Only explicit fixture/recovery-watch/slim/GIGA argument vectors dispatch; malformed input exits Usage.
    //◆ The sole Main passes each course result unchanged; it supplies no course verdict.
    public static class FixtureEntryChild
    {
        public const int Completed = 0;
        public const int Usage = 2;
        public const int Faulted = 6;

        //◆ Resolves this dispatch executable beside the test assembly for callers using the child entry.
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
                //◆ An optional sixth "slim" argument is this caller's own explicit inner steps budget in
                //◆  milliseconds; a strict positive decimal parse runs before the stock runner ever starts, so
                //◆  a malformed, zero, negative or overflowing value exits Usage with nothing launched.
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

        //◆ ASCII decimal digits only, 1 to int.MaxValue, overflow checked; anything else is malformed.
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
