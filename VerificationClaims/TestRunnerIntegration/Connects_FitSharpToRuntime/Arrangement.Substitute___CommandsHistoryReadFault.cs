//◆ Scope: Fails only the combined history read with a Commands-only fault and forwards every other Record read.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ Scope:
    //◆   Covers:     The lifecycle's reader. Named activation and command probes, release reads and cursors stay
    //◆               real.
    //◆   Excludes:   The Record writer, settlement's reader and the case's own reads.
    internal sealed class CommandsHistoryReadFault : IRecordRead
    {
        private readonly IRecordRead _record;
        private int _sourceReads;

        internal CommandsHistoryReadFault(IRecordRead record) { _record = record; }

        internal int SourceReads { get { return Volatile.Read(ref _sourceReads); } }

        //◆ Invariant:    Answer as the real combined read does when its Commands walk fails: neither extent.
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Interlocked.Increment(ref _sourceReads);
            return new SourceRead(RecordReadStatus.Unavailable, RecordFault.IoFailure, null, null, null, null);
        }

        public string ExecutionFolderKey(string executionId) { return _record.ExecutionFolderKey(executionId); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { return _record.DiscoverActivation(root, executionId, cut, cancellation); }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { return _record.ReadActivation(readRoot, binding, cut, cancellation); }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        { return _record.ReadReleasedHandoff(binding, commands, cut, cancellation); }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        { return _record.OpenCommands(readRoot, prefix, out reader, cut, cancellation); }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut,
            CancellationToken cancellation)
        { return _record.OpenEvidence(readRoot, prefix, out reader, out fault, out close, cut, cancellation); }
    }
}
