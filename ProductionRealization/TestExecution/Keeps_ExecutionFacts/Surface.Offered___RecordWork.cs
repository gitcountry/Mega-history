//◆ Append actual background, recovery, completion and publication observations.
//◆ Best-known arts: least authority; crash-consistent commit before reclamation.
//◇ Minimal sufficiency: work cannot admit or issue commands, replay browser work, or replace an accepted terminal.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordWork
    {
        FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut, CancellationToken cancellation);
        //◆ Only established absence opens a frame key after its job completes. Failed deletion stays owed.
        //◆ Existing rows, including historical failures, converge on the same payload and conflict on change.
        FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Only the verified end of live ownership permits recovered closure or outcome proposal, never an ordinary
        //◆ exit guess.
        //◆ One inert Participant observation -- a host or shared-worker process identity, exit or absence finding
        //◆ carrying no terminal, command, effect, delivery, own closure or session -- is also accepted after the
        //◆ recording closed and before it is finalized. An absence finding carries no observation source at all.
        //◆ Every other fact, and every fact after finalization, stays refused Closed there, as does any fact
        //◆ through the live RecordLifecycle entry.
        //◆ Precondition: a retry re-submits the first accepted observation's own payload and time. A re-observed
        //◆ time is a changed meaning under an established identity, which conflicts rather than converging.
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
        //◆ The named pair is the FINALIZED row's own two extents, so a course that reopened an already finalized
        //◆ record publishes against them; any other extent conflicts, and a row that bound no Evidence admits
        //◆ only an absent one.
        FactWriteAnswer RecordPublication(PublicationFact publication,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Copy exactly the supplied accepted prefixes, byte for byte over [0,End), into this binding's own two
        //◆ stream files under a caller-owned stage, and answer with the pair re-validated from that copy. The
        //◆ answer's prefixes keep the original Binding, SourceId, End, LastSequence and ChainDigest; only the read
        //◆ root differs. A newer origin tail is not copied, and a legitimately older accepted prefix is not refused
        //◆ because the live head grew. Null evidence stays absent: no empty file is created for it.
        //◆ An existing stage file holding the exact COMPLETE prefix is idempotent; a failed or interrupted copy may
        //◆ leave a partial stage file instead, which Record never adopts or overwrites. The owning caller must
        //◆ clear its own stage before a fresh retry can succeed. This is the raw pair only, and it certifies no
        //◆ configured publication.
        SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
