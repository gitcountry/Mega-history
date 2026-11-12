//◆ Scope: Forwards every record work call to the real course and withholds exactly one completion submission.
//◆ Best-known arts: thin forwarding boundary; least authority; decline before any write.
//◇ Minimal sufficiency: one declined completion preserves the actual artifact-only prefix.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     The real course factory and its real work port, reached through one forwarding boundary. Every
    //◆               call reaches the real course unchanged except one named job's first Completed submission, which
    //◆               is declined before the real course is asked to write anything.
    //◆   Excludes:   Holding, authoring, reading, replaying or storing any row, and every other stream. Control,
    //◆               Commands and Capture are passed through untouched, so the real record owns all of its own law.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Decline one acknowledgment instead of restoring a prepared prefix.
    //◇   Because:    The producer's own real pass then leaves the exact durable state under test: its artifact row is
    //◇               written by the real record, and the completion it authored beside it never reaches the file.
    //◇               Dropping this composition afterwards discards the in-memory custody holding that pending pair,
    //◇               which is what the loss of the writing process also discards.
    internal sealed class WithheldJobCompletion : IRecordCourseFactory
    {
        private readonly IRecordCourseFactory _real;
        private readonly string _jobId;
        private bool _artifactCommitted;
        private int _withheld;
        private JobProgress _declined;

        //◆ Precondition: The real factory this boundary forwards to, and the exact job whose first completion is
        //◆              withheld. Both are required; this boundary never discovers either for itself.
        internal WithheldJobCompletion(IRecordCourseFactory real, string jobId)
        {
            if (real == null) throw new System.ArgumentNullException(nameof(real));
            if (string.IsNullOrEmpty(jobId)) throw new System.ArgumentException("one job id", nameof(jobId));
            _real = real;
            _jobId = jobId;
        }

        //◆ Scope:        Observations of this boundary's own behaviour, for the case to assert against.
        internal int Withheld { get { return _withheld; } }

        //◆ BoundInference:
        //◆   From:       A Committed answer for this job's artifact through this boundary.
        //◆   Warrants:   The real record accepted that artifact row before any completion was declined. It does not
        //◆               establish what the file holds; the case reads that for itself.
        internal bool ArtifactCommitted { get { return _artifactCommitted; } }

        internal JobProgress Declined { get { return _declined; } }

        public void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work)
        {
            IRecordWork real;
            _real.Create(out control, out commands, out capture, out real);
            work = real == null ? null : new WithholdingWork(this, real);
        }

        //◆ Invariant:    Decline only this job's first Completed submission, and only once the real record has already
        //◆               committed that job's artifact through this same boundary. Every other submission, standing,
        //◆               job and call forwards.
        private bool Withholds(JobProgress progress)
        {
            if (progress == null || _withheld != 0 || !_artifactCommitted) return false;
            if (progress.Standing != JobStanding.Completed) return false;
            if (!string.Equals(progress.JobId, _jobId, System.StringComparison.Ordinal)) return false;
            _withheld++;
            _declined = progress;
            return true;
        }

        private void Committed(QualifiedArtifact artifact, FactWriteAnswer answer)
        {
            if (artifact == null || answer == null) return;
            if (answer.Status != FactWriteStatus.Committed) return;
            if (!string.Equals(artifact.JobId, _jobId, System.StringComparison.Ordinal)) return;
            _artifactCommitted = true;
        }

        //◆ Scope:
        //◆   Covers:     The real work port, forwarded call for call.
        //◆   Excludes:   Any decision of its own beyond the one declined completion named above.
        private sealed class WithholdingWork : IRecordWork
        {
            private readonly WithheldJobCompletion _gate;
            private readonly IRecordWork _real;

            internal WithholdingWork(WithheldJobCompletion gate, IRecordWork real)
            { _gate = gate; _real = real; }

            //◆ Invariant:    A withheld submission returns Refused and Unestablished without asking the real course
            //◆               to write, so no partial row, sequence or chain digest is produced by this boundary.
            public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (_gate.Withholds(progress))
                    return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Unestablished, null);
                return _real.RecordProgress(progress, cut, cancellation);
            }

            public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
                CancellationToken cancellation)
            {
                FactWriteAnswer answer = _real.RecordArtifact(artifact, cut, cancellation);
                _gate.Committed(artifact, answer);
                return answer;
            }

            public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.RecordAbsence(absence, cut, cancellation); }

            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            { return _real.RecordGap(gap, cut, cancellation); }

            public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
                out RecordFault fault)
            { return _real.EstablishExistingEvidence(cut, cancellation, out fault); }

            public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
                MonotonicCut cut, CancellationToken cancellation)
            { return _real.RecordRecoveredLifecycle(fact, terminal, cut, cancellation); }

            public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.CloseRecoveredRecording(closure, cut, cancellation); }

            public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.CloseRecoveredCapture(closure, cut, cancellation); }

            public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.DefineRecoveredJob(job, cut, cancellation); }

            public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.BindRecoveredHandoff(handoff, cut, cancellation); }

            public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.Finalize(finalized, cut, cancellation); }

            public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.RecordPublication(publication, cut, cancellation); }

            public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
                MonotonicCut cut, CancellationToken cancellation)
            { return _real.CopyStablePrefixes(commands, evidence, stage, cut, cancellation); }
        }
    }
}
