//◆ One bounded wait over explicit executions and their actual readiness.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum FinalWaitExit { Ready = 0, TerminalFinalizationFailed = 1, InvalidOrReportFailure = 2, DeadlineUnresolved = 3 }

    public sealed class FinalWaitRequest
    {
        public FinalWaitRequest(
            ImmutableArray<ExecutionBinding> selection,
            TimeSpan budget,
            TimeSpan poll)
        {
            Selection = selection;
            Budget = budget;
            Poll = poll;
        }
        public ImmutableArray<ExecutionBinding> Selection { get; }
        public TimeSpan Budget { get; }
        public TimeSpan Poll { get; }
    }
    public sealed class FinalWaitAnswer
    {
        public FinalWaitAnswer(
            FinalWaitExit exit,
            ImmutableArray<Readiness> readiness)
        {
            Exit = exit;
            Readiness = readiness;
        }
        public FinalWaitExit Exit { get; }
        public ImmutableArray<Readiness> Readiness { get; }
    }
}
