//◆ Controls the browser frame stream's start, admitted mark and nonblocking retirement for one binding.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction; owed-stage fault injection.
//◇ Minimal sufficiency: recorded requests, scripted answers and one thrown failure; no provider or delivery.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Retains the exact start request, the sink instance it was handed and every retirement cutoff, which is
    //◆  how a case states that the frozen bounds, the pool's own sink and the FIRST latched cutoff are what
    //◆  reached this source. The admitted mark is a scripted finite number, never a count of real frames.
    //◆ This substitute establishes only what capture asked of the stream. Real ingress, delivery, cutoff
    //◆  ordering and loss summaries are the stream owner's own claims.
    internal sealed class FrameStreamControl : IFrameStreamControl
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private FrameControlStatus _start = FrameControlStatus.Started;
        private FrameRetireStatus _retire = FrameRetireStatus.Retired;
        private FrameOwedStage _owed = FrameOwedStage.None;
        private ImmutableArray<FrameLoss> _losses = ImmutableArray<FrameLoss>.Empty;
        private long _admitted;
        private bool _throwOnRetire;

        internal FrameStreamControl(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Started = new List<StartFramesRequest>();
            Cutoffs = new List<ObservationTime>();
            Bindings = new List<ExecutionBinding>();
        }

        internal List<StartFramesRequest> Started { get; }
        internal List<ObservationTime> Cutoffs { get; }
        internal List<ExecutionBinding> Bindings { get; }
        internal IFrameSink Sink { get; private set; }
        internal int AdmittedReads { get; private set; }

        internal void RefuseStart() { _start = FrameControlStatus.Refused; }

        internal void AnswerAdmitted(long mark) { _admitted = mark; }

        //◆ Retirement that has not ended, with the stage the contract names; a later scripted Retired is what
        //◆  lets a case prove capture joined the source instead of reading a final snapshot through an owed one.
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

        public long ReadAdmitted(ExecutionBinding binding)
        {
            AdmittedReads++;
            Bindings.Add(binding);
            _journal.Note("stream.admitted");
            return _admitted;
        }

        //◆ Throws ONE known operational storage failure from the retirement request, AFTER retaining the
        //◆  cutoff it was actually asked with, so a case can state both that this source was asked and that
        //◆  the request failed. The next call behaves normally.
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
