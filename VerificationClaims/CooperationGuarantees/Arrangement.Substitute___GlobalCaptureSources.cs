//◆ Controlled local stand-ins for Capture's own externally-sourced ports, for one Cooperation case only.
//◆ Best-known arts: least authority; truthful unavailable reading; no foreign Composition factory.
//◇ Minimal sufficiency: one working frame stream; two truthfully answering ports; one structurally unreachable.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ The one received port this scenario actually exercises: StartFrames always succeeds and RetireFrames
    //◆  answers Retired with the controlled final loss set.
    //◆  This is a controlled exact local value, never a claim that any browser delivered a frame.
    internal sealed class LocalFrameStreamControl : IFrameStreamControl
    {
        private readonly ImmutableArray<FrameLoss> _losses;

        internal LocalFrameStreamControl(FrameLoss loss = null)
        {
            _losses = loss == null ? ImmutableArray<FrameLoss>.Empty : ImmutableArray.Create(loss);
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            return new FrameControlAnswer(FrameControlStatus.Started, default(BrowserRefusal));
        }

        public long ReadAdmitted(ExecutionBinding binding) { return 0L; }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                _losses);
        }
    }

    //◆ The real resource series arms a real wall-clock timer at its own frozen cadence, and the gap between
    //◆  StartCapture and this scenario's own StopCaptureSources is ordinary scheduled code with no wait: it is
    //◆  USUALLY short, but the OS can suspend this process past that cadence, so a legitimate background wake
    //◆  reaching SampleMachine or ReadClock is a real possibility this scenario does not get to rule out by
    //◆  timing. These two answer exactly what a real reader honestly answers when it cannot establish a
    //◆  reading: Unavailable/null, never an invented CPU, memory or clock value. ObserveProcesses is different
    //◆  in kind: no file this box composes calls it at all (verified by inspection, not by timing), so it stays
    //◆  a structural refusal rather than a modeled contract answer.
    internal sealed class LocalHostObservation : IHostObservation
    {
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            throw new NotSupportedException(
                "no unit this Cooperation scenario composes ever calls ObserveProcesses");
        }

        //◆ Unavailable with no Sample: the contract's own honest answer for a reading that could not be
        //◆  established, carrying no fabricated machine or own-process measurement.
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            return new MachineSampleResult(ReadingStatus.Unavailable, null);
        }

        //◆ Null: the contract's own stated meaning for no raw reading established, never a fabricated
        //◆  timestamp or clock domain.
        public ClockReading ReadClock() { return null; }
    }

    //◆ ReadMembers carries no failure status in its own contract, so the only truthful answer under a
    //◆  legitimate background read is this process's own ACTUAL identity, read for real rather than invented,
    //◆  with an honestly empty further membership: this scenario tracks no other owned process at all.
    internal sealed class LocalOwnedProcessRead : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            Process self = Process.GetCurrentProcess();
            var reference = new ProcessRef(self.Id, self.StartTime, scope);
            return new OwnedMembers(reference, ImmutableArray<ProcessRef>.Empty);
        }
    }

    //◆ No frame byte is ever offered to the real pool in this scenario (LocalFrameStreamControl never calls
    //◆  the sink), so its own framing-rule port is never consulted. This is a structural invariant of this
    //◆  scenario's own code, verified by inspection, not a claim resting on scheduling or elapsed time: a real
    //◆  call here would mean this scenario accidentally exercised native frame bytes it never claimed to.
    internal sealed class FailLoudJpegFramingRules : IJpegFramingRules
    {
        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        { throw new NotSupportedException("this Cooperation scenario offers no frame byte to inspect"); }
    }
}
