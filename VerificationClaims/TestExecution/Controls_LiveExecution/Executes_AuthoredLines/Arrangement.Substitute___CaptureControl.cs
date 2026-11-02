//◆ Records the per-line capture boundaries this owner orders and can script a degraded capture answer.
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
    //◆ Scripted port, not real capture: no frame, window or protection is established here. Capture start and
    //◆ retirement belong to the execution lifecycle, so this substitute refuses them loudly.
    internal sealed class ScriptedCaptureControl : ICaptureControl
    {
        private readonly List<RecordedBoundary> _boundaries = new List<RecordedBoundary>();

        internal ScriptedCaptureControl()
        {
            Standing = CaptureStanding.Recorded;
        }

        //◆ What every boundary answers; a degraded or refused answer must not change an authored line's outcome.
        internal CaptureStanding Standing { get; set; }

        //◆ Instead of answering, raise exactly this defect from the boundary of exactly this phase, until the
        //◆ arrangement clears it. The attempted call is recorded first, so an assertion still reads which
        //◆ boundary the line actually ordered; nothing else about a real degraded capture is modelled here.
        internal System.Exception Fault { get; set; }
        internal BoundaryPhase? FaultingPhase { get; set; }

        internal RecordedBoundary[] Boundaries() { return _boundaries.ToArray(); }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, System.TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _boundaries.Add(new RecordedBoundary(command, phase, triggerClass, verification, lineTimeout, observed,
                cut));
            if (Fault != null && FaultingPhase == phase) throw Fault;
            return new CaptureAnswer(Standing, null, RecordFault.None, null);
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
