// ◆ This test executable's one entry: starts a child process in the fixture-steps, recovery-watch or Slim-steps
//   mode, or runs one GIGA-driven walking course; no case outcome is decided here.
using System;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] "fixture <steps file> <report file>" runs FixtureSteps; anything else exits Usage. This is the
    //   assembly's only Main (its explicit StartupObject).
    // [Constraint] "recovery-watch <request file> <report file>" runs RecoveryWatch.
    // [Constraint] "slim <runner image> <fixture assembly> <steps file> <report file>" runs SlimSteps.
    // [Constraint] GIGA's external-runner mode builds exactly "--giga-application-uri <uri> --giga-run-identity
    //   <id>"; those four arguments run GigaWalkingCourse, whose own exit signals this entry passes through
    //   unchanged. No other mode's arguments or exit codes change.
    public static class FixtureEntryChild
    {
        public const int Completed = 0;
        public const int Usage = 2;
        public const int Faulted = 6;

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
