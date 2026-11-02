//◆ Records the per-line capture boundaries this owner orders and answers them on the producer's own cut gate.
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
    //◆ Scripted port, not real capture: no frame, window, obligation or protection is established here, so a
    //◆ promised window is only this double's note that the real owner was actually reached while it could still
    //◆ act. Capture start and retirement belong to the execution lifecycle, so this substitute refuses them loudly.
    //◆ It answers on the producer's own reached gate rather than accepting everything: the supplied cut is read
    //◆ elapsed-first on this world's clock, so a boundary whose caller cut already ended answers Expired or
    //◆ Cancelled and promises nothing, exactly as Conducts_CaptureLifecycle answers before it reaches its end
    //◆ boundary at all. A boundary carrying a merely different cut identity therefore proves nothing here; only a
    //◆ cut that is actually still live can obtain a window.
    //◇ Arrangement assumption, not a policy modelled here: the frozen evidence policy of the course this double
    //◇ stands for obligates Required FailureVideo for the ending's trigger class, so a requested class is what
    //◇ asks for footage. No real obligation, extent, frame, append, job or shipping footage follows from it.
    internal sealed class ScriptedCaptureControl : ICaptureControl
    {
        private readonly List<RecordedBoundary> _boundaries = new List<RecordedBoundary>();
        private readonly List<RecordedBoundary> _promised = new List<RecordedBoundary>();
        private readonly System.TimeProvider _time;

        //◆ The clock is required, not optional: without it this port could not answer on the caller's own cut.
        internal ScriptedCaptureControl(System.TimeProvider time)
        {
            _time = time;
        }

        //◆ Instead of answering, raise exactly this defect from the boundary of exactly this phase, until the
        //◆ arrangement clears it. The attempted call is recorded first, so an assertion still reads which
        //◆ boundary the line actually ordered; nothing else about a real degraded capture is modelled here.
        internal System.Exception Fault { get; set; }
        internal BoundaryPhase? FaultingPhase { get; set; }

        internal RecordedBoundary[] Boundaries() { return _boundaries.ToArray(); }

        //◆ Exactly the endings that reached this owner's window promise: a requested trigger class asked for on a
        //◆ cut that was still live. An ignored ending appears in Boundaries() and never here.
        internal RecordedBoundary[] PromisedFailureWindows() { return _promised.ToArray(); }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, System.TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        {
            RecordedBoundary attempted = new RecordedBoundary(command, phase, triggerClass, verification,
                lineTimeout, observed, cut);
            _boundaries.Add(attempted);
            //◆ Elapsed is read first, so a lapsed cut answers Expired even when the caller also withdrew, and a
            //◆ withdrawn caller is never answered as though it had supplied no cancellation at all.
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None)
                return new CaptureAnswer(
                    end == CutEnd.Expired ? CaptureStanding.Expired : CaptureStanding.Cancelled, null,
                    RecordFault.None, "the caller's own cut ended before this boundary could be recorded");
            if (Fault != null && FaultingPhase == phase) throw Fault;
            if (phase == BoundaryPhase.Start)
                return new CaptureAnswer(CaptureStanding.Protected, null, RecordFault.None, null);
            //◆ Only a requested failure class is modelled as asking for anything, so the verification stills the
            //◆ real owner may still promise here are deliberately out of this double's claim.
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
