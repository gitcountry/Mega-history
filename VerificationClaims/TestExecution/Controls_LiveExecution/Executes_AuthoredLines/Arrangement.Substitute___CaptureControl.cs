//◆ Scope:        Records line capture boundaries and answers on the caller's original cut.
//◆ Best-known arts: recording test double; evidence degradation kept separate from automation outcome.
//◇ Minimal sufficiency: one boundary recorder replaces real frame sources, windows and retirement.
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◇ Meaning:
    //◇   From:       A scripted window promise.
    //◇   Warrants:   The line reached the capture port with a live cut and eligible failure class.
    //◇   Excludes:   An actual window, frame, protection, obligation, job or shipping footage.
    //◇ Assumption:
    //◇   Source:     The case's frozen evidence policy.
    //◇   Fact:       The arranged failure class requests Required FailureVideo.
    //◆ Invariant:    Capture start and retirement are outside line ownership and throw here.
    internal sealed class ScriptedCaptureControl : ICaptureControl
    {
        private readonly List<RecordedBoundary> _boundaries = new List<RecordedBoundary>();
        private readonly List<RecordedBoundary> _promised = new List<RecordedBoundary>();
        private readonly System.TimeProvider _time;

        //◆ Precondition: Supply the caller's clock so this substitute can judge the original cut.
        internal ScriptedCaptureControl(System.TimeProvider time)
        {
            _time = time;
        }

        //◆ Invariant:    Record the boundary attempt before throwing the selected phase's scripted defect.
        internal System.Exception Fault { get; set; }
        internal BoundaryPhase? FaultingPhase { get; set; }

        internal RecordedBoundary[] Boundaries() { return _boundaries.ToArray(); }

        //◇ Meaning:
        //◇   From:       PromisedFailureWindows.
        //◇   Warrants:   Only eligible requests whose cut was still live. Other attempts remain visible in Boundaries.
        internal RecordedBoundary[] PromisedFailureWindows() { return _promised.ToArray(); }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, System.TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        {
            RecordedBoundary attempted = new RecordedBoundary(command, phase, triggerClass, verification,
                lineTimeout, observed, cut);
            _boundaries.Add(attempted);
            //◆ Invariant:    Check expiry before withdrawal. Either ended cut prevents a window.
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None)
                return new CaptureAnswer(
                    end == CutEnd.Expired ? CaptureStanding.Expired : CaptureStanding.Cancelled, null,
                    RecordFault.None, "the caller's own cut ended before this boundary could be recorded");
            if (Fault != null && FaultingPhase == phase) throw Fault;
            if (phase == BoundaryPhase.Start)
                return new CaptureAnswer(CaptureStanding.Protected, null, RecordFault.None, null);
            //◆ Scope:
            //◆   Owns:       Scripts requested failure windows.
            //◆   Excludes:   Verification stills.
            if (triggerClass == null)
                return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None,
                    "this double promises footage only for a requested failure class");
            _promised.Add(attempted);
            return new CaptureAnswer(CaptureStanding.Recorded, null, RecordFault.None, null);
        }

        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never starts capture");
        }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff)
        {
            throw new System.InvalidOperationException("this line owner never stops capture sources");
        }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff,
            MonotonicCut cut, CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never retires capture");
        }

        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never records execution boundaries");
        }
    }
}
