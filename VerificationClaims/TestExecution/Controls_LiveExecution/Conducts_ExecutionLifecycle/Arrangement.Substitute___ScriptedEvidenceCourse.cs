//◆ Scope: Scripts diagnostic and gap appends, their acknowledgements and the Evidence-end observation.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Scope:
    //◆   Covers:     An independent Evidence fake for RecordSessionDiagnostics and RecordGap so an optional append can
    //◆               block independently of Commands.
    //◆   Excludes:   Frame, sample, closure and job members, which throw if reached.
    internal sealed class ScriptedEvidenceCourse : IRecordCapture
    {
        private readonly List<UnassignedDiagnostics> _accepted = new List<UnassignedDiagnostics>();
        private readonly List<GapFact> _acceptedGaps = new List<GapFact>();
        private readonly Queue<FactWriteStatus> _scripted = new Queue<FactWriteStatus>();
        internal List<GapFact> Gaps { get; } = new List<GapFact>();
        internal IReadOnlyList<GapFact> AcceptedGaps { get { return _acceptedGaps; } }
        //◆ BoundInference:
        //◆   From:       Recorded submissions.
        //◆   Warrants:   Every batch sent in order, including unaccepted and repeated identities.
        internal List<UnassignedDiagnostics> Submissions { get; } = new List<UnassignedDiagnostics>();
        internal List<MonotonicCut> SubmittedCuts { get; } = new List<MonotonicCut>();
        //◆ BoundInference:
        //◆   From:       Accepted identities.
        //◆   Warrants:   In-memory acceptance order. Existing on retry stores no additional row.
        //◆   LeavesOpen: A native file append or flush.
        internal List<string> Stored { get; } = new List<string>();

        //◆ Invariant:    Hold this optional append until the case releases it. The fake owns no additional timer or
        //◆               thread.
        internal ManualResetEventSlim Held { get; } = new ManualResetEventSlim(true);
        //◆ BoundInference:
        //◆   From:       Entered signalled.
        //◆   Warrants:   A diagnostic append reached the hold barrier.
        internal ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);
        internal Exception Throws { get; set; }
        internal Exception HoldFailure { get; private set; }

        //◆ Invariant:    Take one scripted status per call. Unscripted calls commit.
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
            if (!Held.Wait(TimeSpan.FromSeconds(10)))
            {
                HoldFailure = HoldFailure ?? new InvalidOperationException("the held diagnostics append was never released");
                throw HoldFailure;
            }
            if (Throws != null) throw Throws;
            FactWriteStatus status = _scripted.Count > 0 ? _scripted.Dequeue() : FactWriteStatus.Committed;
            //◆ Invariant:    An exact retry of an already stored batch answers Existing regardless of the remaining
            //◆               script.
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

        internal IReadOnlyList<UnassignedDiagnostics> Accepted { get { return _accepted; } }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Frame windows belong to the capture owner, not the lifecycle."); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Stills belong to the capture owner, not the lifecycle."); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Resource samples belong to the capture owner, not the lifecycle."); }

        internal bool EvidenceEndUnestablished { get; set; }

        public bool IsEvidenceEndUnestablished() { return EvidenceEndUnestablished; }

        //◆ Invariant:    The unknown observer gap uses the same scripted acknowledgement and retry convergence as
        //◆               diagnostic batches.
        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            Gaps.Add(gap);
            Entered.Set();
            if (!Held.Wait(TimeSpan.FromSeconds(10)))
            {
                HoldFailure = HoldFailure ?? new InvalidOperationException("the held gap append was never released");
                throw HoldFailure;
            }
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
