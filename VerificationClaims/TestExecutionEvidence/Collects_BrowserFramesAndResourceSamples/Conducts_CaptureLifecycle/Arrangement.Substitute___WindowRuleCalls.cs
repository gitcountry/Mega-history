//◆ Scripts the shared pure bounds and union answers and records whether each rule was invoked at all.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction; independent expected values.
//◇ Minimal sufficiency: supplies decisions and one test rendezvous; arithmetic and union stay in the rule unit.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ The window rules are a received port, so a case states the extents and jobs it expects independently
    //◆  and this substitute answers exactly those. Counting the calls is what lets a case assert that a
    //◆  boundary asking for no footage never invoked the bounds rule, and that the closed-window union is the
    //◆  ONLY source of this capture's jobs.
    //◆ This substitute establishes only what capture passed to the rules and what it did with their answers.
    //◆  The lead-in arithmetic, the clamping and the real overlap union are the rule unit's own claims.
    internal sealed class WindowRuleCalls : IWindowRules, IWindowUnion
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private ProtectionSpec _onStart;
        private WindowDecision _onEnd;
        private WindowDecision _onExecutionBoundary;
        private Action _beforeExecutionBoundaryAnswer;
        private ImmutableArray<VideoJob> _jobs = ImmutableArray<VideoJob>.Empty;

        internal WindowRuleCalls(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            StartTerms = new List<CaptureTerms>();
            LineTimeouts = new List<TimeSpan>();
            OperationStarts = new List<ObservationTime>();
            EndPhases = new List<BoundaryPhase>();
            EndProtections = new List<ProtectionSpec>();
            Ends = new List<ObservationTime>();
            HeldAtBoundary = new List<ImmutableArray<ProtectionSpec>>();
            BoundaryObservations = new List<ObservationTime>();
            Merged = new List<ImmutableArray<WindowFact>>();
        }

        internal List<CaptureTerms> StartTerms { get; }
        internal List<TimeSpan> LineTimeouts { get; }
        internal List<ObservationTime> OperationStarts { get; }
        internal List<BoundaryPhase> EndPhases { get; }
        internal List<ProtectionSpec> EndProtections { get; }
        internal List<ObservationTime> Ends { get; }
        internal List<ImmutableArray<ProtectionSpec>> HeldAtBoundary { get; }
        internal List<ObservationTime> BoundaryObservations { get; }
        internal List<ImmutableArray<WindowFact>> Merged { get; }
        internal int OnStartCalls { get { return OperationStarts.Count; } }
        internal int OnEndCalls { get { return Ends.Count; } }
        internal int OnExecutionBoundaryCalls { get { return BoundaryObservations.Count; } }

        internal void AnswerOnStart(ProtectionSpec protection) { _onStart = protection; }

        internal void AnswerOnEnd(WindowDecision decision) { _onEnd = decision; }

        internal void AnswerOnExecutionBoundary(WindowDecision decision) { _onExecutionBoundary = decision; }

        internal void InterleaveBeforeExecutionBoundaryAnswer(Action other)
        {
            _beforeExecutionBoundaryAnswer = other;
        }

        internal void AnswerJobs(ImmutableArray<VideoJob> jobs) { _jobs = jobs; }

        //◆ The union's unestablished answer: a default array, which is not a healthy empty job set.
        internal void AnswerNoJobSet() { _jobs = default(ImmutableArray<VideoJob>); }

        public ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart)
        {
            StartTerms.Add(terms);
            LineTimeouts.Add(lineTimeout);
            OperationStarts.Add(operationStart);
            _journal.Note("rules.start");
            return _onStart;
        }

        //◆ The execution-boundary extent is this port's own answer too, so a case states the extent it expects
        //◆  independently and reads back exactly what this capture handed over: the held protections it copied
        //◆  and the cause's own observation. The rule's own arithmetic stays with its own unit test.
        public WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed)
        {
            HeldAtBoundary.Add(held);
            BoundaryObservations.Add(observed);
            _journal.Note("rules.boundary");
            Action other = _beforeExecutionBoundaryAnswer;
            _beforeExecutionBoundaryAnswer = null;
            other?.Invoke();
            return _onExecutionBoundary;
        }

        public WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase,
            ObservationTime end)
        {
            EndPhases.Add(phase);
            EndProtections.Add(protection);
            Ends.Add(end);
            _journal.Note("rules.end");
            return _onEnd;
        }

        public ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows)
        {
            Merged.Add(closedWindows);
            _journal.Note("rules.merge");
            return _jobs;
        }
    }
}
