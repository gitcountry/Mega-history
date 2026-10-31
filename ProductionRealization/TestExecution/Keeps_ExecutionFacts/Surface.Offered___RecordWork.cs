//◆ Append actual background, recovery, completion and publication observations.
//◆ Best-known arts: least authority; crash-consistent commit before reclamation.
//◇ Minimal sufficiency: work cannot admit or issue commands, replay browser work, or replace an accepted terminal.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordWork
    {
        FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut, CancellationToken cancellation);
        //◆ Completed output precedes safe deletion; retained stills exclude reclamation and failed deletion stays owed.
        FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Only the verified end of live ownership permits recovered closure or outcome proposal, never an ordinary
        //◆ exit guess.
        FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation);
        //◆ Finalized binds the stable Evidence prefix; its own post-append Commands digest is returned, not circular
        //◆ input.
        FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation);
        //◆ Keep local and configured-target standing separate; a failed copy cannot erase verified local readiness.
        FactWriteAnswer RecordPublication(PublicationFact publication,
            MonotonicCut cut,
            CancellationToken cancellation);
    }
}
