// ◆ Real-OS arrangement: this test assembly's own compiled entry, run as a separate process inside the
//   Controls_TestProcesses owned Job, reads one execution's stored record through the actual ExecutionRecord box and
//   writes the stored clock coordinates exactly as read.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] the child is an independently started process: it composes the record box over the given root with
    //   its own system clock (a scripted authority that admits nothing, so it cannot write), reads the execution, and
    //   writes "key=value" lines: the activation's deadline tick and domain, each command's Started domain, source
    //   and receipt ticks and UTC bracket (in record order). Run answers null when the child did not complete
    //   normally.
    public static class RecordReadChildSetup
    {
        private const int Usage = 2;
        private const int NotFound = 3;

        private static int Main(string[] args)
        {
            if (args.Length == 5 && args[0] == "read-measure") return MeasureStored(args);
            if (args.Length != 4 || args[0] != "read-record") return Usage;
            var root = new StorageRoot(args[1]);
            ExecutionRecordOffer offer = ExecutionRecordBox.Create(MaintainsExecutionRecordSetup.Options(root, TimeProvider.System), new ScriptedWriteAuthority());
            ExecutionBinding binding = offer.Activation.BindInvocation(args[2]);
            var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
            ExecutionReadCursor cursor = null;
            try
            {
                ReadExecutionResult summary = Read(offer.Read, binding, ExecutionReadSelection.ForSummary(), null, cut, ref cursor);
                if (summary.Status != ReadExecutionStatus.Ready) return NotFound;
                using (var output = new StreamWriter(args[3]))
                {
                    output.WriteLine("deadline.tick=" + summary.Page.Summary.Activation.Deadline.ArmedMonotonicTick.ToString(CultureInfo.InvariantCulture));
                    output.WriteLine("deadline.domain=" + summary.Page.Summary.Activation.Deadline.ClockDomain);
                    do
                    {
                        ReadExecutionResult page = Read(offer.Read, binding, ExecutionReadSelection.ForCommands(), summary.Page.Pin, cut, ref cursor);
                        if (page.Status != ReadExecutionStatus.Ready) return NotFound;
                        foreach (CommandFact command in page.Page.Commands.Items)
                        {
                            ObservationTime started = command.Admission.Started;
                            string key = "command." + command.Admission.Reference.Sequence.ToString(CultureInfo.InvariantCulture);
                            output.WriteLine(key + ".domain=" + started.ClockDomain);
                            output.WriteLine(key + ".source=" + started.SourceTick.ToString(CultureInfo.InvariantCulture));
                            output.WriteLine(key + ".receipt=" + started.ReceiptTick.ToString(CultureInfo.InvariantCulture));
                            output.WriteLine(key + ".utc=" + started.UtcBefore.UtcTicks.ToString(CultureInfo.InvariantCulture) + "," + started.UtcAfter.UtcTicks.ToString(CultureInfo.InvariantCulture));
                        }
                    } while (cursor != null);
                }
            }
            finally { offer.Read.ReleaseRead(cursor); }
            return 0;
        }

        private static ReadExecutionResult Read(IExecutionRead reader, ExecutionBinding binding,
            ExecutionReadSelection selection, ExecutionHistoryPin pin, MonotonicCut cut, ref ExecutionReadCursor cursor)
        {
            for (int step = 0; step < 256; step++)
            {
                ReadExecutionResult answer = reader.ReadExecution(new ReadExecutionRequest(binding,
                    new ExecutionReadExpectation(pin, 0, ""), selection, new ExecutionReadPageBudget(128, 4L * 1024 * 1024),
                    new ExecutionReadWorkBudget(1024 * 1024, 64), cursor, cut), CancellationToken.None);
                if (answer.Status == ReadExecutionStatus.Scanning) { cursor = answer.Progress.Continuation; continue; }
                if (answer.Page != null && answer.Page.Commands != null) cursor = answer.Page.Commands.Continuation;
                else if (answer.Status == ReadExecutionStatus.Ready) cursor = null;
                return answer;
            }
            throw new InvalidOperationException("child read exceeded its scan watchdog");
        }

        // [Constraint] separate process baseline over the same admitted bytes: no producer input array is received.
        //   Startup/watchdog is outside one original ten-second child cut shared by Summary and the pinned exact row.
        //   Metrics are nonforcing process/domain observations, not live-object sizes or another clock's coordinates.
        private static int MeasureStored(string[] args)
        {
            long sequence;
            if (!long.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out sequence) || sequence <= 0) return Usage;
            AppDomain.MonitoringIsEnabled = true;
            long began = Stopwatch.GetTimestamp();
            ExecutionReadCursor cursor = null;
            IExecutionRead reader = null;
            using (var output = new StreamWriter(args[3]))
            {
                WriteMeasure(output, "before", began);
                var root = new StorageRoot(args[1]);
                ExecutionRecordOffer offer = ExecutionRecordBox.Create(MaintainsExecutionRecordSetup.Options(root,
                    TimeProvider.System, 64L * 1024 * 1024, 160L * 1024 * 1024), new ScriptedWriteAuthority());
                reader = offer.Read;
                ExecutionBinding binding = offer.Activation.BindInvocation(args[2]);
                var original = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10));
                try
                {
                    ReadExecutionResult summary = Read(reader, binding, ExecutionReadSelection.ForSummary(), null, original, ref cursor);
                    output.WriteLine("summary.status=" + summary.Status);
                    output.WriteLine("summary.unavailable=" + summary.Unavailable);
                    output.WriteLine("summary.refusal=" + summary.Refusal);
                    WriteMeasure(output, "summary-returned", began);
                    if (summary.Status != ReadExecutionStatus.Ready) return NotFound;
                    output.WriteLine("pin.revision=" + summary.Page.Pin.Revision.ToString(CultureInfo.InvariantCulture));
                    output.WriteLine("pin.end=" + summary.Page.Pin.CommittedEndOffset.ToString(CultureInfo.InvariantCulture));
                    output.WriteLine("pin.tailDigest=" + summary.Page.Pin.TailDigest);
                    ReadExecutionResult exact = Read(reader, binding, ExecutionReadSelection.ForCommandSequence(sequence), summary.Page.Pin, original, ref cursor);
                    output.WriteLine("exact.status=" + exact.Status);
                    output.WriteLine("exact.unavailable=" + exact.Unavailable);
                    output.WriteLine("exact.refusal=" + exact.Refusal);
                    WriteMeasure(output, "exact-returned-before-oracle", began);
                    if (exact.Status != ReadExecutionStatus.Ready || exact.Page.Commands.End != ExecutionPageEnd.Complete || exact.Page.Commands.Items.Length != 1) return NotFound;
                    CommandFact row = exact.Page.Commands.Items[0];
                    output.WriteLine("command.admissionId=" + row.Admission.Reference.AdmissionId);
                    output.WriteLine("command.sequence=" + row.Admission.Reference.Sequence.ToString(CultureInfo.InvariantCulture));
                    output.WriteLine("command.fields=" + row.Admission.Meaning.OriginalFields.Length.ToString(CultureInfo.InvariantCulture));
                    int firstMismatch = -1;
                    for (int i = 0; i < row.Admission.Meaning.OriginalFields.Length; i++)
                        if (row.Admission.Meaning.OriginalFields[i] != null && firstMismatch < 0) firstMismatch = i;
                    bool values = firstMismatch < 0 && row.Stage == CommandStage.Completed && row.Issuance != null
                        && row.Issuance.AttemptId == "attempt" && row.Admission.Meaning.OriginalTarget == "target\uD800\0\uDC00"
                        && row.Result != null && row.Result.Kind == ObjectiveResultKind.Succeeded
                        && row.Result.Observations.ProviderCode == "result\uD800\0\uDC00";
                    output.WriteLine("command.firstNonNull=" + firstMismatch.ToString(CultureInfo.InvariantCulture));
                    output.WriteLine("command.rawFidelity=" + values.ToString());
                    WriteMeasure(output, "oracle-complete", began);
                    return values ? 0 : NotFound;
                }
                finally { reader.ReleaseRead(cursor); }
            }
        }

        private static void WriteMeasure(StreamWriter output, string stage, long began)
        {
            using (Process process = Process.GetCurrentProcess())
            {
                process.Refresh();
                output.WriteLine(stage + ".pid=" + process.Id.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".birthUtcTicks=" + process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".allocatedDomainBytes=" + AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".privateBytes=" + process.PrivateMemorySize64.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".peakPagefileBytes=" + process.PeakPagedMemorySize64.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".workingSetBytes=" + process.WorkingSet64.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".cpuTicks=" + process.TotalProcessorTime.Ticks.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".wallTicks=" + (Stopwatch.GetTimestamp() - began).ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".stopwatchFrequency=" + Stopwatch.Frequency.ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".gcHeapEstimateBytes=" + GC.GetTotalMemory(false).ToString(CultureInfo.InvariantCulture));
                output.WriteLine(stage + ".collections=" + GC.CollectionCount(0) + "," + GC.CollectionCount(1) + "," + GC.CollectionCount(2));
                output.WriteLine(stage + ".forcedGc=False");
            }
        }

        internal static Dictionary<string, string> Run(string root, string invocationId)
        { return RunChild(root, invocationId, null); }

        internal static Dictionary<string, string> Measure(string root, string invocationId, long sequence)
        { return RunChild(root, invocationId, sequence); }

        private static Dictionary<string, string> RunChild(string root, string invocationId, long? sequence)
        {
            string control = Path.Combine(Path.GetTempPath(), "d1-read-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(control);
            try
            {
                string output = Path.Combine(control, "record.txt");
                string command = "\"" + BoundEntry() + "\" " + (sequence.HasValue ? "read-measure" : "read-record") + " \"" + root + "\" " + invocationId + " \"" + output + "\""
                    + (sequence.HasValue ? " " + sequence.Value.ToString(CultureInfo.InvariantCulture) : "");
                JobLaunchResult result = JobLaunch.Run(command, control, Path.Combine(control, "stdout.txt"), Path.Combine(control, "stderr.txt"), 60000, IntPtr.Zero);
                if (!sequence.HasValue && (!result.NormalCompletion || result.ExitCode != 0 || !File.Exists(output))) return null;
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string line in File.Exists(output) ? File.ReadAllLines(output) : new string[0])
                {
                    int split = line.IndexOf('=');
                    values[line.Substring(0, split)] = line.Substring(split + 1);
                }
                if (sequence.HasValue)
                {
                    values["launch.actual"] = result.Describe();
                    values["launch.normal"] = result.NormalCompletion.ToString();
                    values["launch.exitCode"] = result.RootExitEstablished ? result.ExitCode.ToString(CultureInfo.InvariantCulture) : "unknown";
                    values["launch.pid"] = result.ChildPid.ToString(CultureInfo.InvariantCulture);
                    values["launch.birthUtcTicks"] = result.ChildCreatedUtc.HasValue ? result.ChildCreatedUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture) : "unknown";
                    values["launch.stdout"] = File.ReadAllText(Path.Combine(control, "stdout.txt"));
                    values["launch.stderr"] = File.ReadAllText(Path.Combine(control, "stderr.txt"));
                }
                return values;
            }
            finally
            {
                try { Directory.Delete(control, true); }
                catch (IOException) { if (sequence.HasValue) throw; }
                catch (UnauthorizedAccessException) { if (sequence.HasValue) throw; }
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
