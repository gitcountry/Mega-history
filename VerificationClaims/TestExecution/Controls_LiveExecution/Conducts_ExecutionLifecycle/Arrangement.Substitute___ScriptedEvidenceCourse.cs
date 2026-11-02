//◆ The Evidence append stream of this case's record course, scripted for the session-diagnostics slot only.
//◆ Best-known arts: idempotent append with canonical retry identity; one independent slot per append stream.
//◇ Minimal sufficiency: an in-memory slot proves the acknowledgement protocol; it claims no file or flush.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Deliberately a second substitute beside ScriptedRecordCourse rather than more members on it. The property
    //◆  under test is that the optional Evidence slot is independent of the mandatory Commands course: one fake
    //◆  answering for both could satisfy a body that had quietly joined them, and could not be scripted to hold
    //◆  an Evidence append while a command append still succeeds.
    //◆ Only RecordSessionDiagnostics and RecordGap are implemented, which are the two members this owner
    //◆  actually reaches. The lifecycle is not the capture owner and reaches none of the frame, sample, closure
    //◆  or job members, so those throw: there is no call site for them, and a quiet answer would let a body
    //◆  that started writing frames from here pass unnoticed.
    internal sealed class ScriptedEvidenceCourse : IRecordCapture
    {
        private readonly List<UnassignedDiagnostics> _accepted = new List<UnassignedDiagnostics>();
        private readonly List<GapFact> _acceptedGaps = new List<GapFact>();
        private readonly Queue<FactWriteStatus> _scripted = new Queue<FactWriteStatus>();
        //◆ Every gap this course was asked to append, accepted or not, in call order; a retry appears again.
        internal List<GapFact> Gaps { get; } = new List<GapFact>();
        //◆ The gaps actually made durable, in acceptance order.
        internal IReadOnlyList<GapFact> AcceptedGaps { get { return _acceptedGaps; } }
        //◆ Every batch this course was ever asked to append, accepted or not, in call order. A retry appears
        //◆ again here, which is how a case can show the exact same identity and payload came back.
        internal List<UnassignedDiagnostics> Submissions { get; } = new List<UnassignedDiagnostics>();
        internal List<MonotonicCut> SubmittedCuts { get; } = new List<MonotonicCut>();
        //◆ The identities this course actually made durable, in acceptance order. A second accepted append of an
        //◆ already-stored identity answers Existing and stores nothing new, exactly as a real idempotent append.
        internal List<string> Stored { get; } = new List<string>();

        //◆ Held blocks inside the call until released, so a case can prove a command still progresses while this
        //◆ optional Evidence write is in flight. It is a plain latch: no timer, no thread of this fake's own.
        internal ManualResetEventSlim Held { get; } = new ManualResetEventSlim(true);
        //◆ Raised while a call is inside this course, so a case can wait for the drain to actually be blocked
        //◆ rather than sleeping and hoping.
        internal ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);
        internal Exception Throws { get; set; }

        //◆ Answer the next scripted status once per call; an unscripted call commits, which is the healthy case.
        internal void Script(params FactWriteStatus[] statuses)
        {
            for (int index = 0; index < statuses.Length; index++) _scripted.Enqueue(statuses[index]);
        }

        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Submissions.Add(diagnostics);
            SubmittedCuts.Add(cut);
            Entered.Set();
            Held.Wait();
            if (Throws != null) throw Throws;
            FactWriteStatus status = _scripted.Count > 0 ? _scripted.Dequeue() : FactWriteStatus.Committed;
            //◆ A real append is idempotent by identity: an exact retry of a batch already stored is Existing,
            //◆ whatever the script said, so a case cannot accidentally prove durability twice over one row.
            if (status == FactWriteStatus.Committed && diagnostics != null
                && Stored.Contains(diagnostics.Identity))
                status = FactWriteStatus.Existing;
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing)
            {
                if (diagnostics != null && !Stored.Contains(diagnostics.Identity))
                {
                    Stored.Add(diagnostics.Identity);
                    _accepted.Add(diagnostics);
                }
                return new FactWriteAnswer(status, RecordFault.None, null);
            }
            return new FactWriteAnswer(status, RecordFault.IoFailure, null);
        }

        //◆ The durable batches, in the order this course accepted them.
        internal IReadOnlyList<UnassignedDiagnostics> Accepted { get { return _accepted; } }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Frame windows belong to the capture owner, not the lifecycle."); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Stills belong to the capture owner, not the lifecycle."); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Resource samples belong to the capture owner, not the lifecycle."); }

        //◆ The lifecycle does append one gap of its own: the unknown-collection disclosure for a diagnostics
        //◆ observer it could not read. It shares the scripted statuses and the identity idempotency above, so a
        //◆ case can lose a reply and show the exact retry converge rather than append a second disclosure.
        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            Gaps.Add(gap);
            Entered.Set();
            Held.Wait();
            FactWriteStatus status = _scripted.Count > 0 ? _scripted.Dequeue() : FactWriteStatus.Committed;
            if (status == FactWriteStatus.Committed && gap != null && Stored.Contains(gap.Identity))
                status = FactWriteStatus.Existing;
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing)
            {
                if (gap != null && !Stored.Contains(gap.Identity))
                {
                    Stored.Add(gap.Identity);
                    _acceptedGaps.Add(gap);
                }
                return new FactWriteAnswer(status, RecordFault.None, null);
            }
            return new FactWriteAnswer(status, RecordFault.IoFailure, null);
        }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Capture closure belongs to the capture owner, not the lifecycle."); }

        public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Video jobs belong to the capture owner, not the lifecycle."); }
    }
}
