//◆ Scope: Control Record reads and retirement answers at the depth each Box fact actually exercises.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    internal sealed class CleanupRetirement : IReviewRetirement
    {
        private readonly Exception failure;
        private readonly ReaderCloseStatus status;
        internal CleanupRetirement(ReaderCloseStatus status, Exception failure = null)
        { this.status = status; this.failure = failure; }
        internal int Calls { get; private set; }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Calls++;
            if (this.failure != null) throw this.failure;
            return new ReaderCloseAnswer(this.status,
                this.status == ReaderCloseStatus.Retired ? RecordFault.None : RecordFault.IoFailure);
        }
    }

    //◆ Scope:        Model an absent execution, one running activation, or the caller's exact typed prefixes and rows.
    //◆ Invariant:    Configured sources refuse the wrong physical root and unregistered prefixes. Only SetRunning
    //◆               supplies the single-activation fallback.
    internal sealed class BoxRecordSource : IRecordRead
    {
        private readonly Dictionary<string, ActivationRead> discovered = new Dictionary<string, ActivationRead>();
        private readonly HashSet<string> runningIds = new HashSet<string>();
        private readonly Dictionary<string, SourceConfig> sources = new Dictionary<string, SourceConfig>();
        //◆ Invariant:    Serve configured rows only for the exact prefix instance returned by the substitute.
        private readonly Dictionary<RecordPrefix, ImmutableArray<RecordedCommand>> commandRows
            = new Dictionary<RecordPrefix, ImmutableArray<RecordedCommand>>();
        private readonly Dictionary<RecordPrefix, ImmutableArray<RecordedEvidence>> evidenceRows
            = new Dictionary<RecordPrefix, ImmutableArray<RecordedEvidence>>();
        internal int DiscoverCalls;
        internal int ReadSourcesCalls;

        internal void SetDiscovered(string executionId, ActivationRead answer) { discovered[executionId] = answer; }
        internal void SetRunning(string executionId) { runningIds.Add(executionId); }

        //◆ Precondition: Every call for a configured execution must use the expected physical read root. A nonfinal
        //◆               source has neither finalized field.
        internal void SetSource(string executionId, StorageRoot expectedReadRoot, RecordPrefix commands, RecordPrefix evidence,
            RecordReadStatus status = RecordReadStatus.Read, RecordFault fault = RecordFault.None,
            FinalizedFact finalized = null, RecordPrefix finalizedCommands = null)
        {
            sources[executionId] = new SourceConfig(expectedReadRoot, status, fault, commands, evidence, finalized, finalizedCommands);
        }
        internal void SetCommandRows(RecordPrefix prefix, params RecordedCommand[] rows)
        { commandRows[prefix] = ImmutableArray.Create(rows); }
        internal void SetEvidenceRows(RecordPrefix prefix, params RecordedEvidence[] rows)
        { evidenceRows[prefix] = ImmutableArray.Create(rows); }

        //◆ Invariant:    Folder keys are scripted only for the exact selectors and continuation these cases pass;
        //◆               any other input fails the case. The script is not evidence of Record's key, proved at
        //◆               Record.
        private static readonly Dictionary<string, string> ScriptedKeys = new Dictionary<string, string>
        {
            { "exec-good", "exec-good" }, { "exec-never", "exec-never" },
            { "exec-b", "exec-b" }, { "EXEC-B", "exec-b" }, { "EXEC-C", "exec-c" },
        };
        public string ExecutionFolderKey(string executionId)
        {
            string key;
            if (executionId == null || !ScriptedKeys.TryGetValue(executionId, out key))
                throw new InvalidOperationException("no folder key is scripted for " + (executionId ?? "null"));
            return key;
        }
        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut, CancellationToken cancellation)
        {
            DiscoverCalls = DiscoverCalls + 1;
            ActivationRead found;
            return discovered.TryGetValue(executionId, out found) ? found
                : new ActivationRead(RecordReadStatus.Absent, RecordFault.Missing, null, null);
        }
        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException(); }
        //◆ Invariant:    The running arrangement supplies both prefixes. Its empty Evidence differs from an absent
        //◆               Evidence prefix.
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ReadSourcesCalls = ReadSourcesCalls + 1;
            SourceConfig configured;
            if (sources.TryGetValue(binding.ExecutionId, out configured))
            {
                if (!SameRoot(readRoot, configured.ExpectedReadRoot))
                    return new SourceRead(RecordReadStatus.Refused, RecordFault.Invalid, null, null, null, null);
                return new SourceRead(configured.Status, configured.Fault, configured.Commands, configured.Evidence,
                    configured.Finalized, configured.FinalizedCommands);
            }
            if (!runningIds.Contains(binding.ExecutionId))
                return new SourceRead(RecordReadStatus.Absent, RecordFault.Missing, null, null, null, null);
            RecordPrefix commands = new RecordPrefix(binding, RecordStream.Commands, "box-src", 512, 0, "digest-commands");
            RecordPrefix evidence = new RecordPrefix(binding, RecordStream.Evidence, "box-src", 0, 0, "digest-evidence");
            return new SourceRead(RecordReadStatus.Read, RecordFault.None, commands, evidence, null, null);
        }
        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException(); }
        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        {
            SourceConfig configured;
            bool configuredExecution = IsConfiguredExecution(prefix, out configured);
            if (configuredExecution && !SameRoot(readRoot, configured.ExpectedReadRoot)) { reader = null; return RecordReadStatus.Refused; }
            ImmutableArray<RecordedCommand> rows;
            if (commandRows.TryGetValue(prefix, out rows)) { reader = new RowsCommandReader(prefix, rows); return RecordReadStatus.Read; }
            if (configuredExecution) { reader = null; return RecordReadStatus.Unavailable; }
            reader = new OneActivationReader(prefix);
            return RecordReadStatus.Read;
        }
        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null;
            SourceConfig configured;
            bool configuredExecution = IsConfiguredExecution(prefix, out configured);
            if (configuredExecution && !SameRoot(readRoot, configured.ExpectedReadRoot)) { reader = null; return RecordReadStatus.Refused; }
            ImmutableArray<RecordedEvidence> rows;
            if (evidenceRows.TryGetValue(prefix, out rows)) { reader = new RowsEvidenceReader(prefix, rows); return RecordReadStatus.Read; }
            if (configuredExecution) { reader = null; return RecordReadStatus.Unavailable; }
            reader = new EmptyEvidenceReader(prefix);
            return RecordReadStatus.Read;
        }

        private bool IsConfiguredExecution(RecordPrefix prefix, out SourceConfig configured)
        {
            if (prefix != null && prefix.Binding != null && sources.TryGetValue(prefix.Binding.ExecutionId, out configured))
                return true;
            configured = null;
            return false;
        }
        private static bool SameRoot(StorageRoot actual, StorageRoot expected)
        {
            if (actual == null || expected == null) return false;
            return ReferenceEquals(actual, expected) || string.Equals(actual.Identity, expected.Identity, StringComparison.Ordinal);
        }

        private sealed class SourceConfig
        {
            internal SourceConfig(StorageRoot expectedReadRoot, RecordReadStatus status, RecordFault fault,
                RecordPrefix commands, RecordPrefix evidence, FinalizedFact finalized, RecordPrefix finalizedCommands)
            {
                ExpectedReadRoot = expectedReadRoot; Status = status; Fault = fault; Commands = commands; Evidence = evidence;
                Finalized = finalized; FinalizedCommands = finalizedCommands;
            }
            internal StorageRoot ExpectedReadRoot { get; }
            internal RecordReadStatus Status { get; }
            internal RecordFault Fault { get; }
            internal RecordPrefix Commands { get; }
            internal RecordPrefix Evidence { get; }
            internal FinalizedFact Finalized { get; }
            internal RecordPrefix FinalizedCommands { get; }
        }

        //◆ Invariant:    A fresh reader serves the given order within item and byte asks. Nonpositive asks, ended cuts
        //◆               and post-close reads are refused.
        private sealed class RowsCommandReader : ICommandFactReader
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Charge one uniform recorded extent per row.
            //◇   Because:    The Box needs to distinguish capacity without a private wire codec.
            private const long AssumedRowBytes = 64;
            private readonly RecordPrefix prefix;
            private readonly ImmutableArray<RecordedCommand> rows;
            private int served;
            private bool closed;
            internal RowsCommandReader(RecordPrefix prefix, ImmutableArray<RecordedCommand> rows)
            { this.prefix = prefix; this.rows = rows; }
            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                if (closed) return Stopped(RecordReadStatus.Refused, RecordFault.Invalid);
                if (maximumFacts <= 0 || maximumBytes <= 0) return Stopped(RecordReadStatus.Refused, RecordFault.Invalid);
                //◆ Invariant:    Elapsed wins when the cut has both expired and been withdrawn.
                if (cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp))) return Stopped(RecordReadStatus.Expired, RecordFault.None);
                if (cancellation.IsCancellationRequested) return Stopped(RecordReadStatus.Cancelled, RecordFault.None);
                if (served >= rows.Length) return new CommandPage(RecordReadStatus.End, RecordFault.None, prefix, NextSequence(), ImmutableArray<RecordedCommand>.Empty);
                int take = (int)Math.Min(Math.Min((long)maximumFacts, maximumBytes / AssumedRowBytes), rows.Length - served);
                if (take <= 0) return Stopped(RecordReadStatus.Refused, RecordFault.Capacity);
                ImmutableArray<RecordedCommand> page = ImmutableArray.CreateRange(rows.Skip(served).Take(take));
                served = served + take;
                return new CommandPage(RecordReadStatus.Read, RecordFault.None, prefix, NextSequence(), page);
            }
            private long NextSequence() { return served == 0 ? 0 : rows[served - 1].Sequence + 1; }
            private CommandPage Stopped(RecordReadStatus status, RecordFault fault)
            { return new CommandPage(status, fault, prefix, NextSequence(), ImmutableArray<RecordedCommand>.Empty); }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { closed = true; return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None); }
        }

        private sealed class RowsEvidenceReader : IEvidenceFactReader
        {
            private const long AssumedRowBytes = 64;
            private readonly RecordPrefix prefix;
            private readonly ImmutableArray<RecordedEvidence> rows;
            private int served;
            private bool closed;
            internal RowsEvidenceReader(RecordPrefix prefix, ImmutableArray<RecordedEvidence> rows)
            { this.prefix = prefix; this.rows = rows; }
            public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                if (closed) return Stopped(RecordReadStatus.Refused, RecordFault.Invalid);
                if (maximumFacts <= 0 || maximumBytes <= 0) return Stopped(RecordReadStatus.Refused, RecordFault.Invalid);
                if (cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp))) return Stopped(RecordReadStatus.Expired, RecordFault.None);
                if (cancellation.IsCancellationRequested) return Stopped(RecordReadStatus.Cancelled, RecordFault.None);
                if (served >= rows.Length) return new EvidencePage(RecordReadStatus.End, RecordFault.None, prefix, NextSequence(), ImmutableArray<RecordedEvidence>.Empty);
                int take = (int)Math.Min(Math.Min((long)maximumFacts, maximumBytes / AssumedRowBytes), rows.Length - served);
                if (take <= 0) return Stopped(RecordReadStatus.Refused, RecordFault.Capacity);
                ImmutableArray<RecordedEvidence> page = ImmutableArray.CreateRange(rows.Skip(served).Take(take));
                served = served + take;
                return new EvidencePage(RecordReadStatus.Read, RecordFault.None, prefix, NextSequence(), page);
            }
            private long NextSequence() { return served == 0 ? 0 : rows[served - 1].Sequence + 1; }
            private EvidencePage Stopped(RecordReadStatus status, RecordFault fault)
            { return new EvidencePage(status, fault, prefix, NextSequence(), ImmutableArray<RecordedEvidence>.Empty); }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { closed = true; return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None); }
        }

        //◆ Invariant:    The running fallback returns one activation carrying the exact announced binding, then End.
        private sealed class OneActivationReader : ICommandFactReader
        {
            private readonly RecordPrefix prefix;
            private bool served;
            internal OneActivationReader(RecordPrefix prefix) { this.prefix = prefix; }
            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                if (served) return new CommandPage(RecordReadStatus.End, RecordFault.None, prefix, 1,
                    ImmutableArray<RecordedCommand>.Empty);
                served = true;
                ActivationSnapshot activation = new ActivationSnapshot(
                    prefix.Binding, "invocation-1", null,
                    new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false), null, null, null, null, null, 0L, "meaning");
                RecordedCommand row = new RecordedCommand(0, CommandFactKind.Activation, activation, null, null,
                    null, null, null, null, null);
                return new CommandPage(RecordReadStatus.Read, RecordFault.None, prefix, 1, ImmutableArray.Create(row));
            }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None); }
        }

        private sealed class EmptyEvidenceReader : IEvidenceFactReader
        {
            private readonly RecordPrefix prefix;
            internal EmptyEvidenceReader(RecordPrefix prefix) { this.prefix = prefix; }
            public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            { return new EvidencePage(RecordReadStatus.End, RecordFault.None, prefix, 0, ImmutableArray<RecordedEvidence>.Empty); }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None); }
        }
    }
}
