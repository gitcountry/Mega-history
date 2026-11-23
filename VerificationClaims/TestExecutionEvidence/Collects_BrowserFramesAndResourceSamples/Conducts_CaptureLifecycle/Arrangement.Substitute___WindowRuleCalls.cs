//◆ Scope: Scripts the window-rule answers Capture receives and records the values it supplied per call.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ BoundInference:
    //◆   From:       Scripted extents and retained calls.
    //◆   Warrants:   The case can distinguish a no-footage boundary that skips the bounds rule from one that invokes
    //◆               it.
    //◆   LeavesOpen: Lead-in arithmetic and clamping.
    //◆ Scope:
    //◆   Covers:     The bounds rule Capture receives.
    //◆   Excludes:   The window union, which Capture never receives and Recovery owns.
    internal sealed class WindowRuleCalls : IWindowRules
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private ProtectionSpec _onStart;
        private WindowDecision _onEnd;
        private WindowDecision _onEndWithTail;
        private WindowDecision _onExecutionBoundary;
        private Action _beforeExecutionBoundaryAnswer;

        internal WindowRuleCalls(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            OperationStarts = new List<ObservationTime>();
            LeadInFloors = new List<ObservationTime>();
            EndPhases = new List<BoundaryPhase>();
            Ends = new List<ObservationTime>();
            HeldAtBoundary = new List<ImmutableArray<ProtectionSpec>>();
            BoundaryObservations = new List<ObservationTime>();
            BoundaryLeadInFloors = new List<ObservationTime>();
        }

        internal List<ObservationTime> OperationStarts { get; }
        internal List<ObservationTime> LeadInFloors { get; }
        internal List<BoundaryPhase> EndPhases { get; }
        internal List<ObservationTime> Ends { get; }
        internal List<ImmutableArray<ProtectionSpec>> HeldAtBoundary { get; }
        internal List<ObservationTime> BoundaryObservations { get; }
        internal List<ObservationTime> BoundaryLeadInFloors { get; }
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

        public ProtectionSpec OnStart(CaptureTerms terms, ObservationTime operationStart, ObservationTime leadInFloor,
            TimeSpan? admittedOperationBudget)
        {
            LeadInFloors.Add(leadInFloor);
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
            Ends.Add(end);
            _journal.Note("rules.end");
            return includeFailureTail ? _onEndWithTail : _onEnd;
        }
    }
}
