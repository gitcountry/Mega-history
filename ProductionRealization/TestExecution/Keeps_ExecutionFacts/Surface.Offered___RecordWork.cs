//◆ Scope: Offers recovery Evidence acquisition, work facts and stable prefix copies for publication.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordWork
    {
        FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition: Only established absence after a completed job opens a new frame key.
        //◆ Invariant:    Failed removal remains owed. An existing key, including a historical failure, converges on the
        //◆               same payload and conflicts on changed meaning.
        FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   The accepted recovery course still owns its Commands exclusion and has not attempted this
        //◆               tenure's Close. Record additionally requires its own recovery purpose, no unknown Evidence
        //◆               append end and no owed Evidence flush. No earlier authenticated Evidence end is required:
        //◆               with no handle held, acquisition authenticates the actual file.
        //◆   By:         The recovery caller for the first two; Record for its own.
        //◆ Invariant:    Acquire only an Evidence stream that already exists. No file or directory is created, no
        //◆               row is appended and no flush unrelated to the proven repair is submitted. A same-length
        //◆               proven torn tail drops to its authenticated end. A zero-byte stream, an unauthenticated
        //◆               head and committed damage are never written.
        //◆ BoundInference:
        //◆   From:       Opened while the course already holds Evidence.
        //◆   Warrants:   Its accepted prefix stands as the course recorded it. Nothing was opened, read, truncated
        //◆               or flushed.
        //◆ BoundInference:
        //◆   From:       Opened after acquisition.
        //◆   Warrants:   Record holds this course's authenticated existing Evidence prefix and its writer handle
        //◆               for the rest of the tenure, and no physical tail extends past that prefix. It claims no
        //◆               fact and no row.
        //◆ Duty:
        //◆   When:       Any answer other than Opened.
        //◆   Actor:      Record.
        //◆   Do:         Submit every handle the file port transferred to this course for close and keep an
        //◆               unobserved close owed. A native stream the port never handed over is its own cleanup.
        RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
            out RecordFault fault);
        //◆ Precondition: Recovered closure or outcome needs verified end of live ownership.
        //◆ Invariant:    After recording closes and before finalization, recovery may append an inert Participant
        //◆               observation of the host or shared worker's identity, exit or absence. It carries no terminal,
        //◆               command, effect, delivery, own closure or session. An absence carries no observed source.
        //◆ Invariant:    Other new facts of this family, new facts after finalization, and the live lifecycle entry
        //◆               remain Closed.
        //◆ Precondition: A retry resubmits the first accepted observation with its own payload and time. Re-observation
        //◆               time changes the meaning under that key.
        FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    The recovered handoff is bound as supplied, apart from the live selection law. A supplied
        //◆               Evidence extent must be the accepted one on a first write.
        FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   Before sealing, the caller has settled the applicable lost-capture and materialization
        //◆               duties and established completeness against the exact Evidence extent it binds. Settled
        //◆               completeness can include an accepted deficit. No reader infers Complete or materialization
        //◆               from the format, its authentication or a Verified publication alone.
        //◆   By:         Recovery, the production caller. Record checks only its structural and persistence
        //◆               prerequisites.
        //◆ BoundInference:
        //◆   From:       The Finalize acknowledgment.
        //◆   Warrants:   Its first successful commit returns the post-append Commands prefix. An exact retry may return
        //◆               current Commands. ReadSources owns the stable finalized boundary.
        //◆ Invariant:    Finalized binds the stable Evidence prefix.
        FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Publication names the exact accepted finalized Commands and Evidence extents, including after
        //◆               the course reopens. Any other extent conflicts.
        //◆ Invariant:    Local and configured publication standing stay separate. Configured-copy failure cannot erase
        //◆               verified local readiness.
        FactWriteAnswer RecordPublication(PublicationFact publication,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Precondition: Commands and optional Evidence belong to one accepted original binding, including the same
        //◆               origin root.
        //◆ Invariant:    Copy exactly the accepted [0, End) pair under the caller-owned stage and validate the result
        //◆               there. Preserve original Binding, SourceId, End, LastSequence and ChainDigest. A newer tail is
        //◆               excluded and a valid older accepted prefix remains eligible. Absent Evidence creates no file.
        //◆ BoundInference:
        //◆   From:       An existing exact complete stage file.
        //◆   Warrants:   The copy is idempotent. A partial file is neither adopted nor overwritten.
        //◆ Duty:
        //◆   When:       A failed or interrupted copy left an incomplete file.
        //◆   Actor:      The stage owner.
        //◆   Do:         Clear the partial stage before retrying.
        //◆ Scope:
        //◆   Covers:     Stage the raw pair only.
        //◆   Excludes:   Configured publication certification.
        SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
