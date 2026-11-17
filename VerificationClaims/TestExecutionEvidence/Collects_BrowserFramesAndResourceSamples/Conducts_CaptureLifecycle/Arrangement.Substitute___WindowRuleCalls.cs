//◆ Scope: Scripts shared window-rule answers and records which ports capture invokes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ BoundInference:
    //◆   From:       Scripted extents and retained calls.
    //◆   Warrants:   The case can distinguish a no-footage boundary that skips the bounds rule from one that invokes
    //◆               it.
    //◆   LeavesOpen: Lead-in arithmetic, clamping, overlap union or recovery job creation.
    internal sealed class WindowRuleCalls : IWindowRules, IWindowUnion
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private ProtectionSpec _onStart;
        private WindowDecision _onEnd;
        private WindowDecision _onEndWithTail;
        private WindowDecision _onExecutionBoundary;
        private Action _beforeExecutionBoundaryAnswer;
        private readonly ImmutableArray<VideoJob> _jobs = ImmutableArray<VideoJob>.Empty;

        internal WindowRuleCalls(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            StartTerms = new List<CaptureTerms>();
            OperationStarts = new List<ObservationTime>();
            LeadInFloors = new List<ObservationTime>();
            EndPhases = new List<BoundaryPhase>();
            EndProtections = new List<ProtectionSpec>();
            Ends = new List<ObservationTime>();
            HeldAtBoundary = new List<ImmutableArray<ProtectionSpec>>();
            BoundaryObservations = new List<ObservationTime>();
            BoundaryLeadInFloors = new List<ObservationTime>();
            Merged = new List<ImmutableArray<WindowFact>>();
        }

        internal List<CaptureTerms> StartTerms { get; }
        internal List<ObservationTime> OperationStarts { get; }
        internal List<ObservationTime> LeadInFloors { get; }
        internal List<BoundaryPhase> EndPhases { get; }
        internal List<ProtectionSpec> EndProtections { get; }
        internal List<ObservationTime> Ends { get; }
        internal List<ImmutableArray<ProtectionSpec>> HeldAtBoundary { get; }
        internal List<ObservationTime> BoundaryObservations { get; }
        internal List<ObservationTime> BoundaryLeadInFloors { get; }
        internal List<ImmutableArray<WindowFact>> Merged { get; }
        internal int OnEndCalls { get { return Ends.Count; } }
        internal int OnExecutionBoundaryCalls { get { return BoundaryObservations.Count; } }

        internal void AnswerOnStart(ProtectionSpec protection) { _onStart = protection; }

        internal void AnswerOnEnd(WindowDecision decision, WindowDecision withTail = null)
        { _onEnd = decision; _onEndWithTail = withTail; }

        internal void AnswerOnExecutionBoundary(WindowDecision decision) { _onExecutionBoundary = decision; }

        internal void InterleaveBeforeExecutionBoundaryAnswer(Action other)
        {
            _beforeExecutionBoundaryAnswer = other;
        }

        public ProtectionSpec OnStart(CaptureTerms terms, ObservationTime operationStart, ObservationTime leadInFloor)
        {
            LeadInFloors.Add(leadInFloor);
            StartTerms.Add(terms);
            OperationStarts.Add(operationStart);
            _journal.Note("rules.start");
            return _onStart;
        }

        //◆ BoundInference:
        //◆   From:       The execution-boundary rule call.
        //◆   Warrants:   The substitute records the protection values, the cause observation and the lead-in floor
        //◆               capture supplied, one entry per call.
        //◆   LeavesOpen: Physical custody or the rule's extent arithmetic.
        public WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed, ObservationTime leadInFloor)
        {
            HeldAtBoundary.Add(held);
            BoundaryObservations.Add(observed);
            BoundaryLeadInFloors.Add(leadInFloor);
            _journal.Note("rules.boundary");
            Action other = _beforeExecutionBoundaryAnswer;
            _beforeExecutionBoundaryAnswer = null;
            other?.Invoke();
            return _onExecutionBoundary;
        }

        public WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase,
            ObservationTime end, bool includeFailureTail = false)
        {
            EndPhases.Add(phase);
            EndProtections.Add(protection);
            Ends.Add(end);
            _journal.Note("rules.end");
            return includeFailureTail ? _onEndWithTail : _onEnd;
        }

        public ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows)
        {
            Merged.Add(closedWindows);
            _journal.Note("rules.merge");
            return _jobs;
        }
    }
}
