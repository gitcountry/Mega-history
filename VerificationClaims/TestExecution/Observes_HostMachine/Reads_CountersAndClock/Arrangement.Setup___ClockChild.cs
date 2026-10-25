// ◆ Real-OS arrangement: this test assembly's own compiled entry, run as a separate process inside the
//   Controls_TestProcesses owned Job, acquires a producing clock context through the product's acquisition path and
//   writes the domain of its WindowsCounters clock to a file.
using System;
using System.IO;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] the child is an independently started process running the subject with its own system clock and its
    //   own acquired context; it writes exactly the domain it read. Run answers null when the child did not complete
    //   normally or wrote nothing.
    public static class ClockChildSetup
    {
        private const int Usage = 2;

        private static int Main(string[] args)
        {
            if (args.Length != 2 || args[0] != "clock-domain") return Usage;
            File.WriteAllText(args[1], new WindowsCounters(TimeProvider.System, new ClockContextSource().Acquire()).ReadClock().ClockDomain);
            return 0;
        }

        internal static string Run()
        {
            string control = Path.Combine(Path.GetTempPath(), "h1-clock-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(control);
            try
            {
                string output = Path.Combine(control, "domain.txt");
                string command = "\"" + BoundEntry() + "\" clock-domain \"" + output + "\"";
                JobLaunchResult result = JobLaunch.Run(command, control, Path.Combine(control, "stdout.txt"), Path.Combine(control, "stderr.txt"), 60000, IntPtr.Zero);
                if (!result.NormalCompletion || result.ExitCode != 0 || !File.Exists(output)) return null;
                return File.ReadAllText(output);
            }
            finally
            {
                try { Directory.Delete(control, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        // [Constraint] the test assembly's own executable, found through the bound .exe configuration of this run.
        private static string BoundEntry()
        {
            string configuration = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
            const string Suffix = ".exe.config";
            if (configuration == null || !configuration.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("no bound .exe configuration for this test assembly: " + configuration);
            string entry = configuration.Substring(0, configuration.Length - ".config".Length);
            if (!File.Exists(entry)) throw new InvalidOperationException("the bound test entry is missing: " + entry);
            return entry;
        }
    }
}
