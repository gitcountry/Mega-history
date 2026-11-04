//◆ One controlled Record read port, at the exact depth each Box fact actually needs.
//◆ Best-known arts: single-shot reader double; least authority.
//◇ Minimal sufficiency: no real Record writer is wired at Box scope; this port answers only what it was told.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    //◆ Every executionId this record answers for is either Absent (no commands at all, giving NotLocated), carries
    //◆  exactly one activation row and nothing else (no terminal, giving Running, via SetRunning), or carries the
    //◆  exact typed source and rows a caller explicitly supplied (via SetSource/SetCommandRows/SetEvidenceRows).
    //◆  A SetSource execution also names its own expected physical read root: a call arriving through a different
    //◆  root (for instance the origin ExecutionBinding.Root, instead of the root this box was actually composed
    //◆  over) is refused, never silently served. A SetSource execution with no configured rows for an opened
    //◆  prefix is refused too, never handed the SetRunning fallback's invented single Activation row -- only a
    //◆  legacy SetRunning execution ever reaches that fallback.
    internal sealed class BoxRecordSource : IRecordRead
    {
        private readonly Dictionary<string, ActivationRead> discovered = new Dictionary<string, ActivationRead>();
        private readonly HashSet<string> runningIds = new HashSet<string>();
        private readonly Dictionary<string, SourceConfig> sources = new Dictionary<string, SourceConfig>();
        //◆ Keyed by the exact RecordPrefix instance a case already holds, since the box's own ReadSources answer
        //◆  carries that identical reference back into OpenCommands/OpenEvidence: no decode and no second identity.
        private readonly Dictionary<RecordPrefix, ImmutableArray<RecordedCommand>> commandRows
            = new Dictionary<RecordPrefix, ImmutableArray<RecordedCommand>>();
        private readonly Dictionary<RecordPrefix, ImmutableArray<RecordedEvidence>> evidenceRows
            = new Dictionary<RecordPrefix, ImmutableArray<RecordedEvidence>>();
        internal int DiscoverCalls;
        internal int ReadSourcesCalls;

        internal void SetDiscovered(string executionId, ActivationRead answer) { discovered[executionId] = answer; }
        internal void SetRunning(string executionId) { runningIds.Add(executionId); }

        //◆ One exact copied source answer this box reads for an execution: the caller's own prefixes, status and
        //◆  fault, never a canned "generic healthy record". expectedReadRoot is the one physical root every
        //◆  ReadSources/OpenCommands/OpenEvidence call for this execution must actually carry; a different root
        //◆  (reference or Identity) is refused. Finalized/finalizedCommands stay null for a nonfinal selection,
        //◆  matching ReviewRetrieval.Selected's own Commands-stream choice.
        internal void SetSource(string executionId, StorageRoot expectedReadRoot, RecordPrefix commands, RecordPrefix evidence,
            RecordReadStatus status = RecordReadStatus.Read, RecordFault fault = RecordFault.None,
            FinalizedFact finalized = null, RecordPrefix finalizedCommands = null)
        {
            sources[executionId] = new SourceConfig(expectedReadRoot, status, fault, commands, evidence, finalized, finalizedCommands);
        }
        //◆ The exact Commands rows a case built, served once in sequence order through a fresh bounded reader.
        internal void SetCommandRows(RecordPrefix prefix, params RecordedCommand[] rows)
        { commandRows[prefix] = ImmutableArray.Create(rows); }
        //◆ The exact Evidence rows a case built, served once in sequence order through a fresh bounded reader.
        internal void SetEvidenceRows(RecordPrefix prefix, params RecordedEvidence[] rows)
        { evidenceRows[prefix] = ImmutableArray.Create(rows); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut, CancellationToken cancellation)
        {
            DiscoverCalls = DiscoverCalls + 1;
            ActivationRead found;
            return discovered.TryGetValue(executionId, out found) ? found
                : new ActivationRead(RecordReadStatus.Absent, RecordFault.Missing, null, null);
        }
        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException(); }
        //◆ A running execution's own actual source shape has both prefixes present -- Evidence not yet holding a
        //◆  fact is still an actually opened, actually empty stream, never the same thing as no Evidence prefix
        //◆  at all. Announcing only Commands here was exactly the "generic healthy record" gap: a null Evidence
        //◆  prefix reads as that prefix's own genuine absence and reaches ExpectedRecordMissing, never Running.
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
            //◆ A configured execution with no rows registered for this prefix is an authoring gap, never a
            //◆  healthy empty record: the legacy single-Activation fallback belongs only to SetRunning.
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

        //◆ A fresh bounded reader over one case-supplied, already sequence-ordered row set: a nonpositive ask,
        //◆  a lapsed cut or a withdrawn caller is refused before anything is served, each served page charges a
        //◆  simple uniform per-row cost against the caller's own byte ask, and no further ReadNext succeeds once
        //◆  Close has answered. It carries no state a second OpenCommands call could see.
        private sealed class RowsCommandReader : ICommandFactReader
        {
            //◆ One simple uniform declared charge per served row -- enough to make maximumBytes a real bound
            //◆  without a private codec or per-row configuration no current case needs.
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
                //◆ Elapsed time is read first, exactly like MonotonicCut.End's own law: a lapsed cut is Expired
                //◆  even when the caller also withdrew.
                if (cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp))) return Stopped(RecordReadStatus.Expired, RecordFault.None);
                if (cancellation.IsCancellationRequested) return Stopped(RecordReadStatus.Cancelled, RecordFault.None);
                if (served >= rows.Length) return new CommandPage(RecordReadStatus.End, RecordFault.None, prefix, NextSequence(), ImmutableArray<RecordedCommand>.Empty);
                int take = (int)Math.Min(Math.Min((long)maximumFacts, maximumBytes / AssumedRowBytes), rows.Length - served);
                //◆ The real Record reader answers Refused/Capacity, never Unavailable, when the byte budget
                //◆  cannot even fit one row.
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
                //◆ Elapsed time is read first, exactly like MonotonicCut.End's own law: a lapsed cut is Expired
                //◆  even when the caller also withdrew.
                if (cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp))) return Stopped(RecordReadStatus.Expired, RecordFault.None);
                if (cancellation.IsCancellationRequested) return Stopped(RecordReadStatus.Cancelled, RecordFault.None);
                if (served >= rows.Length) return new EvidencePage(RecordReadStatus.End, RecordFault.None, prefix, NextSequence(), ImmutableArray<RecordedEvidence>.Empty);
                int take = (int)Math.Min(Math.Min((long)maximumFacts, maximumBytes / AssumedRowBytes), rows.Length - served);
                //◆ The real Record reader answers Refused/Capacity, never Unavailable, when the byte budget
                //◆  cannot even fit one row.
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

        //◆ One Activation row, once, then End: enough for a fold to establish Activation != null and no
        //◆  Terminal, which is exactly Running. The row's own binding is the exact one ReadSources already
        //◆  announced for this prefix, never a separate invented execution: a fabricated row naming another
        //◆  execution is exactly the "generic healthy record" shortcut this double must not take.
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
                    null, null, null, null, null, null, null);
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
