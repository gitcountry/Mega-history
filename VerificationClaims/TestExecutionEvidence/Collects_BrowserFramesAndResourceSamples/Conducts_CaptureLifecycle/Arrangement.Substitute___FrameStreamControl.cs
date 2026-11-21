//◆ Scope: Controls frame-stream start, admission snapshot and retirement for one binding.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ BoundInference:
    //◆   From:       Retained stream requests and the scripted admitted mark.
    //◆   Warrants:   Which bounds, sink and cutoff capture submitted.
    //◆   LeavesOpen: Real frame counts, ingress, delivery, cutoff ordering or loss summaries.
    internal sealed class FrameStreamControl : IFrameStreamControl
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private FrameControlStatus _start = FrameControlStatus.Started;
        private FrameRetireStatus _retire = FrameRetireStatus.Retired;
        private FrameOwedStage _owed = FrameOwedStage.None;
        private ImmutableArray<FrameLoss> _losses = ImmutableArray<FrameLoss>.Empty;
        private long _admitted;
        private bool _activityKnown;
        private ObservationTime _firstActivity;
        private bool _throwOnRetire;

        internal FrameStreamControl(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Started = new List<StartFramesRequest>();
            Cutoffs = new List<ObservationTime>();
        }

        internal List<StartFramesRequest> Started { get; }
        internal List<ObservationTime> Cutoffs { get; }
        internal IFrameSink Sink { get; private set; }

        internal void RefuseStart() { _start = FrameControlStatus.Refused; }

        internal void AnswerAdmitted(long mark) { _admitted = mark; }

        internal void AnswerFirstFrameActivity(ObservationTime first)
        { _activityKnown = true; _firstActivity = first; }

        //◆ BoundInference:
        //◆   From:       Scripted Owed followed by Retired.
        //◆   Warrants:   Capture waits for the established retirement answer before reading the final snapshot.
        //◆   LeavesOpen: A real browser-stream join.
        internal void AnswerOwedRetirement(FrameOwedStage stage)
        {
            _retire = FrameRetireStatus.Owed;
            _owed = stage;
        }

        internal void AnswerRetired(ImmutableArray<FrameLoss> losses)
        {
            _retire = FrameRetireStatus.Retired;
            _owed = FrameOwedStage.None;
            _losses = losses;
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            Started.Add(request);
            Sink = sink;
            _journal.Note("stream.start");
            return new FrameControlAnswer(_start, default(BrowserRefusal));
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        {
            first = _firstActivity;
            return _activityKnown;
        }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding)
        {
            AdmissionReads++;
            _journal.Note("stream.admitted");
            return _admission ?? new FrameAdmissionSnapshot(_admitted, false);
        }

        private FrameAdmissionSnapshot _admission;
        internal int AdmissionReads { get; private set; }
        internal void AnswerAdmission(FrameAdmissionSnapshot admission) { _admission = admission; }

        //◆ Invariant:    The one-shot retirement failure retains the requested cutoff before throwing.
        internal void ThrowOnceOnRetire() { _throwOnRetire = true; }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            Cutoffs.Add(request == null ? null : request.CaptureCutoff);
            _journal.Note("stream.retire");
            if (_throwOnRetire)
            {
                _throwOnRetire = false;
                throw new IOException("scripted known storage failure at the frame retirement request");
            }
            if (_retire == FrameRetireStatus.Retired)
                return new FrameRetireAnswer(FrameRetireStatus.Retired, 4L, 0L, FrameOwedStage.None, _losses);
            return new FrameRetireAnswer(FrameRetireStatus.Owed, 0L, 0L, _owed,
                default(ImmutableArray<FrameLoss>));
        }
    }
}
