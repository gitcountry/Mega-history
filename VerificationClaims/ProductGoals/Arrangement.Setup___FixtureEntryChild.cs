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
    }
}
