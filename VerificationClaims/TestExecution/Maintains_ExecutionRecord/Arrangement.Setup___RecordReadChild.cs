// ◆ Real-OS arrangement: this test assembly's own compiled entry, run as a separate process inside the
//   Controls_TestProcesses owned Job, reads one execution's stored record through the actual ExecutionRecord box and
//   writes the stored clock coordinates, with a fresh reading of its own producing clock context.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] the child is an independently started process: it composes the record box over the given root with
    //   its own system clock (a scripted authority that admits nothing, so it cannot write), reads the execution, and
    //   writes "key=value" lines: the activation's deadline tick and domain, each command's Started domain, source
    //   and receipt ticks and UTC bracket (in record order), and the domain of a fresh reading of a producing clock
    //   context it acquired for itself (a disclosed reach into Observes_HostMachine's public box factory, used only
    //   for that acquisition and reading). Run answers null when the child did not complete normally.
    public static class RecordReadChildSetup
    {
        private const int Usage = 2;
        private const int NotFound = 3;

        private static int Main(string[] args)
        {
            if (args.Length != 4 || args[0] != "read-record") return Usage;
            var root = new StorageRoot(args[1]);
            ExecutionRecordOffer offer = ExecutionRecordBox.Create(new ExecutionRecordOptions(root, TimeProvider.System), new ScriptedWriteAuthority());
            ExecutionBinding binding = offer.Activation.BindInvocation(args[2]);
            ReadExecutionResult read = offer.Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            if (read.Status != ReadExecutionStatus.Found) return NotFound;
            var lines = new List<string>();
            lines.Add("deadline.tick=" + read.Snapshot.Activation.Deadline.ArmedMonotonicTick.ToString(CultureInfo.InvariantCulture));
            lines.Add("deadline.domain=" + read.Snapshot.Activation.Deadline.ClockDomain);
            for (int i = 0; i < read.Snapshot.Commands.Length; i++)
            {
                ObservationTime started = read.Snapshot.Commands[i].Admission.Started;
                string key = "command." + read.Snapshot.Commands[i].Admission.Reference.Sequence.ToString(CultureInfo.InvariantCulture);
                lines.Add(key + ".domain=" + started.ClockDomain);
                lines.Add(key + ".source=" + started.SourceTick.ToString(CultureInfo.InvariantCulture));
                lines.Add(key + ".receipt=" + started.ReceiptTick.ToString(CultureInfo.InvariantCulture));
                lines.Add(key + ".utc=" + started.UtcBefore.UtcTicks.ToString(CultureInfo.InvariantCulture) + "," + started.UtcAfter.UtcTicks.ToString(CultureInfo.InvariantCulture));
            }
            IHostObservation own = HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, HostMachineBox.CreateClockContextSource().Acquire()));
            lines.Add("fresh.domain=" + own.ReadClock().ClockDomain);
            File.WriteAllLines(args[3], lines);
            return 0;
        }

        internal static Dictionary<string, string> Run(string root, string invocationId)
        {
            string control = Path.Combine(Path.GetTempPath(), "d1-read-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(control);
            try
            {
                string output = Path.Combine(control, "record.txt");
                string command = "\"" + BoundEntry() + "\" read-record \"" + root + "\" " + invocationId + " \"" + output + "\"";
                JobLaunchResult result = JobLaunch.Run(command, control, Path.Combine(control, "stdout.txt"), Path.Combine(control, "stderr.txt"), 60000, IntPtr.Zero);
                if (!result.NormalCompletion || result.ExitCode != 0 || !File.Exists(output)) return null;
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string line in File.ReadAllLines(output))
                {
                    int split = line.IndexOf('=');
                    values[line.Substring(0, split)] = line.Substring(split + 1);
                }
                return values;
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
