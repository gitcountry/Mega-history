//◆ One controlled Record read port, at the exact depth each Box fact actually needs.
//◆ Best-known arts: single-shot reader double; least authority.
//◇ Minimal sufficiency: no real Record writer is wired at Box scope; this port answers only what it was told.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    //◆ Every executionId this record answers for is either Absent (no commands at all, giving NotLocated), or
    //◆  carries exactly one activation row and nothing else (no terminal, giving Running), matching the depth
    //◆  each Box fact actually exercises; none here reaches a verified local Published or failed finalization.
    internal sealed class BoxRecordSource : IRecordRead
    {
        private readonly Dictionary<string, ActivationRead> discovered = new Dictionary<string, ActivationRead>();
        private readonly HashSet<string> runningIds = new HashSet<string>();
        internal int DiscoverCalls;
        internal int ReadSourcesCalls;

        internal void SetDiscovered(string executionId, ActivationRead answer) { discovered[executionId] = answer; }
        internal void SetRunning(string executionId) { runningIds.Add(executionId); }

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
            reader = new OneActivationReader(prefix);
            return RecordReadStatus.Read;
        }
        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        {
            reader = new EmptyEvidenceReader(prefix);
            return RecordReadStatus.Read;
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
