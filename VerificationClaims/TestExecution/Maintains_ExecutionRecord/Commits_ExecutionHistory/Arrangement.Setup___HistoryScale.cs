// ◆ Owns modest valid history specimens, real owned-file reads and CLR/process measurement for one characterization.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryScaleResult
    {
        internal long EncodedBytes;
        internal int Commands;
        internal int Events;
        internal int LastPayloadCodeUnits;
    }

    // [Constraint] Codec-valid Completed commands have one diagnostic with2048 UTF16 units (4096 raw text bytes),
    //   or32768 units in the final row of the fourth matrix. Small unique Cleanup events use the existing own-unit
    //   specimen. This does not assert public producer admission or a maximum-profile performance bound.
    internal static class HistoryScaleSetup
    {
        internal static HistoryScaleResult Run(int commands, int events, bool larger)
        {
            AppDomain.MonitoringIsEnabled = true;
            using (var root = new OwnedHistoryRoot())
            using (Process process = Process.GetCurrentProcess())
            {
                var binding = HistorySpecimen.Binding(root.Path, "scale");
                var deltas = new List<HistoryDelta> { HistorySpecimen.ActivationDelta(binding, "scale") };
                for (int i = 1; i <= commands; i++)
                {
                    int units = larger && i == commands ? 32768 : 2048;
                    var meaning = new ProtectedCommandMeaning("scale", i, CommandIntent.WaitCondition, "raw", "#target", "group", "session", "digest", WaitIntent.Verification,
                        "p", ImmutableArray<string>.Empty, "", TimeSpan.FromSeconds(1), "default", BrowserReadSelection.None);
                    var admission = new CommandAdmission(new CommandReference(binding.ExecutionId, "scale-" + i, i), meaning, EffectiveClassification.ContinuationPermitted, null, i + 1);
                    var observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                        ImmutableArray.Create(new ResultDiagnostic("scale", new string('x', units), 0, null)), DiagnosticsCollection.Observed,
                        ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.Zero, null);
                    var fact = new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.Succeeded, observations),
                        UncertaintyKind.None, null, ContinuationKind.Continue, 0, i + 1);
                    deltas.Add(new HistoryDelta(null, fact, i, null, null, null));
                }
                for (int i = 0; i < events; i++) deltas.Add(HistorySpecimen.FactDelta("scale-event-" + i, deltas.Count + 1));
                string label = commands + "c-" + events + "e-" + (larger ? "large-row" : "4KiB");
                Console.WriteLine("history-scale-input|case=" + label + "|commands=" + commands + "|events=" + events
                    + "|revisions=" + deltas.Count + "|ordinaryPayloadCodeUnits=2048|lastPayloadCodeUnits=" + (larger ? 32768 : 2048));
                byte[] log = null;
                string digest = HistoryFormat.GenesisDigest;
                Measure(process, label, "encode-chain-and-fixture-join", () =>
                {
                    using (var stream = new MemoryStream())
                    {
                        for (int i = 0; i < deltas.Count; i++)
                        {
                            byte[] chunk = HistoryFormat.EncodeRevision(binding, i + 1, deltas[i], digest);
                            ChunkScan scan = HistoryFormat.InspectChunks(chunk, i + 1, digest);
                            if (!scan.Valid) throw new InvalidOperationException("encoded chain invalid");
                            digest = scan.TailDigest;
                            stream.Write(chunk, 0, chunk.Length);
                        }
                        log = stream.ToArray();
                    }
                });
                if (log.Length > 32 * 1024 * 1024) throw new InvalidOperationException("characterization encoded-input budget exceeded");
                Console.WriteLine("history-scale-encoded|case=" + label + "|bytes=" + log.Length + "|tailDigest=" + digest);
                HistoryRecord applied = null;
                Measure(process, label, "revision-apply", () =>
                {
                    for (int i = 0; i < deltas.Count; i++) applied = HistoryRevision.Apply(applied, binding, i + 1, deltas[i]);
                });
                if (applied.Commands.Length != commands || applied.Events.Length != events) throw new InvalidOperationException("apply cardinality");
                HistoryFold folded = null;
                Measure(process, label, "full-codec-fold", () => folded = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, binding));
                if (folded.Status != HistoryFrameStatus.Valid || folded.Revision != deltas.Count || folded.TailDigest != digest) throw new InvalidOperationException("fold invalid");
                // [Constraint] An own-unit durable seed uses the actual codec's log/head, not fabricated bytes or an
                //   alternate fold. Native writes are fixture setup outside the measurement. ReadExecution then
                //   traverses the real HistoryStore and its ordinary1MiB pages with null decision rules (unused).
                string folder = Path.Combine(root.Path, binding.ExecutionId, "history");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "log"), log);
                File.WriteAllBytes(Path.Combine(folder, "head"), HistoryFormat.EncodeHead(binding, new HistoryHead(deltas.Count, log.Length, digest)));
                var store = new HistoryStore(root.Root, new ScriptedWriteTail(), TimeProvider.System, HistoryFormat.ProvisionalCommitBytes);
                var reader = new HistoryCommitter(null, null, null, store, TimeProvider.System, HistoryFormat.ProvisionalCommitBytes);
                ReadExecutionResult read = null;
                Measure(process, label, "durable-record-read", () => read = reader.ReadExecution(new ReadExecutionRequest(binding, deltas.Count, null,
                    new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(90))), CancellationToken.None));
                if (read.Status != ReadExecutionStatus.Found || read.Snapshot.Commands.Length != commands || read.Snapshot.Events.Length != events)
                    throw new InvalidOperationException("durable read/cardinality");
                int last = read.Snapshot.Commands[commands - 1].Result.Observations.Diagnostics[0].Message.Length;
                if (last != (larger ? 32768 : 2048)) throw new InvalidOperationException("payload fidelity");
                return new HistoryScaleResult { EncodedBytes = log.Length, Commands = read.Snapshot.Commands.Length, Events = read.Snapshot.Events.Length, LastPayloadCodeUnits = last };
            }
        }

        // [Constraint] Allocation is the whole test AppDomain's cumulative CLR counter delta, not just this thread.
        //   Private bytes are boundary samples. PeakPagedMemorySize64 is the process-lifetime peak page-file-backed
        //   commit counter exposed by Process, not sampled managed-heap peak or a resettable per-phase/private RSS.
        //   Working-set peak is separate. CPU is process TotalProcessorTime and wall is Stopwatch ticks/frequency.
        //   JIT, GC and ordinary competing work remain present; all reports are diagnostics without pass thresholds.
        private static void Measure(Process process, string label, string phase, Action action)
        {
            process.Refresh();
            long beforePrivate = process.PrivateMemorySize64;
            long beforeAllocation = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            TimeSpan beforeCpu = process.TotalProcessorTime;
            var wall = Stopwatch.StartNew();
            action();
            wall.Stop();
            long allocation = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - beforeAllocation;
            process.Refresh();
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "history-scale-phase|case={0}|phase={1}|allocatedBytes={2}|privateBeforeBytes={3}|privateAfterBytes={4}|lifetimePeakPagedBytes={5}|lifetimePeakWorkingSetBytes={6}|managedLiveSampleBytes={7}|cpuTicks={8}|wallTicks={9}|wallFrequency={10}",
                label, phase, allocation, beforePrivate, process.PrivateMemorySize64, process.PeakPagedMemorySize64, process.PeakWorkingSet64,
                GC.GetTotalMemory(false), (process.TotalProcessorTime - beforeCpu).Ticks, wall.ElapsedTicks, Stopwatch.Frequency));
        }
    }
}
