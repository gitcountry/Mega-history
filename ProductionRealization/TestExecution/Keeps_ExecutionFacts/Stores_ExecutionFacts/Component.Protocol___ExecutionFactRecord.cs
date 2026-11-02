//◆ Preserve typed execution facts in two independent append courses and latch the first proposed terminal.
//◆ Best-known arts: append-only log; single-writer exclusion; atomic first-writer-wins terminal.
//◇ Minimal sufficiency: ordinary owned file handles replace grants, catalogs and a transaction framework.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class ExecutionFactRecord : IRecordControl,
            IRecordCommands,
            IRecordCapture,
            IRecordWork,
            IRecordRead
    {
        internal ExecutionFactRecord(IRecordFiles files, IRecordRetirement retirement, RecordCourseState state,
            TimeProvider time, long maximumRowBytes)
        { throw new System.NotImplementedException(); }

        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public CommandWriteAnswer RecordUncertainty(CommandReference command,
            string attemptId,
            UncertaintyKind uncertainty,
            CommandObservations observations,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordUnassignedDiagnostics(UnassignedDiagnostics diagnostics,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer CloseRecording(RecordingClosure closure,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public FactWriteAnswer RecordPublication(PublicationFact publication,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public ActivationRead ReadActivation(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public SourceRead ReadSources(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
