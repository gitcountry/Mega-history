//◆ Scope: Supplies controlled external Capture ports for global boundary attribution.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:        Provides a successful frame stream lifecycle without offering frame bytes.
    internal sealed class LocalFrameStreamControl : IFrameStreamControl
    {
        private readonly ImmutableArray<FrameLoss> _losses;
        internal bool WithholdRetirement { get; set; }

        internal LocalFrameStreamControl(FrameLoss loss = null)
        {
            _losses = loss == null ? ImmutableArray<FrameLoss>.Empty : ImmutableArray.Create(loss);
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            return new FrameControlAnswer(FrameControlStatus.Started, default(BrowserRefusal));
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        { first = null; return false; }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(0L, false); }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            if (WithholdRetirement)
                return new FrameRetireAnswer(FrameRetireStatus.Owed, 0L, 0L, FrameOwedStage.Delivery,
                    default(ImmutableArray<FrameLoss>));
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                _losses);
        }
    }

    //◆ Invariant:    The real resource timer can wake before stop. SampleMachine and ReadClock answer that wake
    //◆               honestly. ObserveProcesses has no call site.
    internal sealed class LocalHostObservation : IHostObservation
    {
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            throw new NotSupportedException(
                "no unit this Cooperation scenario composes ever calls ObserveProcesses");
        }

        //◆ BoundInference:
        //◆   From:       Unavailable resource reading.
        //◆   Warrants:   No established sample.
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            return new MachineSampleResult(ReadingStatus.Unavailable, null);
        }

        //◆ BoundInference:
        //◆   From:       Null raw clock reading.
        //◆   Warrants:   No raw reading is established.
        public ClockReading ReadClock() { return null; }
    }

    //◆ BoundInference:
    //◆   From:       The local process read.
    //◆   Warrants:   Reports the actual self identity and no further owned members.
    internal sealed class LocalOwnedProcessRead : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            Process self = Process.GetCurrentProcess();
            var reference = new ProcessRef(self.Id, self.StartTime, scope);
            return new OwnedMembers(reference, ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ Invariant:    The controlled frame stream never calls the sink, so the JPEG framing port is structurally
    //◆               unreachable.
    internal sealed class FailLoudJpegFramingRules : IJpegFramingRules
    {
        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        { throw new NotSupportedException("this Cooperation scenario offers no frame byte to inspect"); }
    }
}
