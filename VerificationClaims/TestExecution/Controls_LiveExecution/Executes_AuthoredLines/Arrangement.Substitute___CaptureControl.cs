//◆ Scope: Records line capture boundaries and answers on the caller's original cut.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ BoundInference:
    //◆   From:       A scripted window promise.
    //◆   Warrants:   The line reached the capture port with a live cut and a non-null failure trigger. The substitute
    //◆               creates no window, protection, footage or job.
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
        internal bool AskForVerificationImage { get; set; }
        internal VerificationStillImage CompletedImage { get; private set; }

        internal RecordedBoundary[] Boundaries() { return _boundaries.ToArray(); }

        //◆ BoundInference:
        //◆   From:       PromisedFailureWindows.
        //◆   Warrants:   Only eligible requests whose cut was still live. Other attempts remain visible in Boundaries.
        internal RecordedBoundary[] PromisedFailureWindows() { return _promised.ToArray(); }

        public void CompleteVerificationStill(VerificationStillNeed need, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CompletedImage = image;
        }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation, TimeSpan? admittedOperationBudget = null)
        {
            RecordedBoundary attempted = new RecordedBoundary(command, phase, triggerClass, verification,
                observed, cut);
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
            if (AskForVerificationImage && verification)
            {
                var obligation = new EvidenceObligation(EvidenceSourceKind.VerificationStills,
                    EvidenceRequirement.Optional, null);
                return new CaptureAnswer(CaptureStanding.Degraded, null, RecordFault.None, null,
                    new VerificationStillNeed(command, obligation, phase, observed));
            }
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

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false)
        {
            throw new System.InvalidOperationException("this line owner never stops capture sources");
        }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff,
            MonotonicCut cut, CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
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
