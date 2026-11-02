//◆ The exact arguments each scripted port received, so assertions read actual producer values rather than defaults.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal sealed class RecordedAdmission
    {
        internal RecordedAdmission(CommandAdmission command, MonotonicCut cut, OwedLineFacts drained)
        { Command = command; Cut = cut; Drained = drained; }
        internal CommandAdmission Command { get; }
        internal MonotonicCut Cut { get; }
        internal OwedLineFacts Drained { get; }
    }

    internal sealed class RecordedResult
    {
        internal RecordedResult(CommandReference command, string attemptId, ObjectiveResult result, MonotonicCut cut,
            int order)
        { Command = command; AttemptId = attemptId; Result = result; Cut = cut; Order = order; }
        internal CommandReference Command { get; }
        internal string AttemptId { get; }
        internal ObjectiveResult Result { get; }
        internal MonotonicCut Cut { get; }
        internal int Order { get; }
    }

    internal sealed class RecordedUncertainty
    {
        internal RecordedUncertainty(CommandReference command, string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, MonotonicCut cut, int order)
        { Command = command; AttemptId = attemptId; Uncertainty = uncertainty; Observations = observations;
          Cut = cut; Order = order; }
        internal CommandReference Command { get; }
        internal string AttemptId { get; }
        internal UncertaintyKind Uncertainty { get; }
        internal CommandObservations Observations { get; }
        internal MonotonicCut Cut { get; }
        internal int Order { get; }
    }

    internal sealed class RecordedParticipant
    {
        internal RecordedParticipant(LifecycleFact fact, MonotonicCut cut, int order)
        { Fact = fact; Cut = cut; Order = order; }
        internal LifecycleFact Fact { get; }
        internal MonotonicCut Cut { get; }
        internal int Order { get; }
    }

    internal sealed class RecordedFault
    {
        internal RecordedFault(System.Exception error, LifecycleFaultStep? step, int order)
        { Error = error; Step = step; Order = order; }
        internal System.Exception Error { get; }
        internal LifecycleFaultStep? Step { get; }
        internal int Order { get; }
    }

    internal sealed class RecordedBoundary
    {
        internal RecordedBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass,
            bool verification, System.TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut)
        { Command = command; Phase = phase; TriggerClass = triggerClass; Verification = verification;
          LineTimeout = lineTimeout; Observed = observed; Cut = cut; }
        internal CommandReference Command { get; }
        internal BoundaryPhase Phase { get; }
        internal TriggerClass? TriggerClass { get; }
        internal bool Verification { get; }
        internal System.TimeSpan LineTimeout { get; }
        internal ObservationTime Observed { get; }
        internal MonotonicCut Cut { get; }
    }
}
