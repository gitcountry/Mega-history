// ◆ Closed ending and command-outcome values for the continuation and election cases.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal static class OutcomeValues
    {
        internal const string ExecutionId = "exec-1";

        internal static ObservationTime Time(long tick)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ObservationTime UnavailableTime()
        {
            return new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ProtectedCommandMeaning Meaning(CommandIntent intent, WaitIntent wait = WaitIntent.NotAWait)
        {
            return new ProtectedCommandMeaning("line-1", 1, intent, "cmd", "target", "group", "session-1", "digest", wait,
                "page", ImmutableArray<string>.Empty, "", TimeSpan.FromSeconds(10), "default");
        }

        // [Constraint] a line that is not an authored EndSession unless endSessionId or endedSession is given: both
        //   reach the CommandOutcome constructor explicitly, as null by default only in this arrangement.
        internal static CommandOutcome Command(long sequence, EffectiveClassification classification, CommandStage stage, ObjectiveResultKind result = ObjectiveResultKind.Succeeded, int softFailureCount = 0, string endSessionId = null, ObservedSession endedSession = null)
        {
            return new CommandOutcome(sequence, classification, stage, result, softFailureCount, endSessionId, endedSession);
        }

        internal static CommandOutcomeView Commands(params CommandOutcome[] commands)
        {
            return new CommandOutcomeView(ImmutableArray.Create(commands));
        }

        internal static EndingView Ending(TerminalSnapshot terminal = null, params LifecycleFact[] events)
        {
            return new EndingView(ExecutionId, 10, 4, ImmutableArray.Create(events), terminal, null);
        }

        internal static EndingView EndingClosed(TerminalSnapshot terminal, params LifecycleFact[] events)
        {
            return new EndingView(ExecutionId, 10, 4, ImmutableArray.Create(events), terminal, new CommandRecordingClosure(9, Time(9)));
        }

        internal static TerminalSnapshot Terminal(TerminalOutcome outcome)
        {
            return new TerminalSnapshot("terminal-existing", outcome, 4, 9, Time(3), new TerminalBasis(BasisKind.Lifecycle, "earlier"));
        }

        internal static LifecycleFact Fact(string identity, LifecycleFactKind kind, BoundaryKind boundary = BoundaryKind.None,
            BoundaryObservationKind observation = BoundaryObservationKind.None, ObservedEffect effect = ObservedEffect.None,
            ParticipantIdentity participant = null, OwnClosureScope scope = OwnClosureScope.None, ObservedSession target = null,
            ObservationTime closureBegan = null, long observedTick = 7)
        {
            return new LifecycleFact(identity, kind, boundary, observation, effect, TerminalDeliveryStanding.None,
                participant == null ? null : "participant", participant, null, Time(observedTick), UnavailableTime(), closureBegan ?? UnavailableTime(),
                scope, target, null, 0);
        }

        internal static LiveTenureView Tenure(long liveEpoch, long grantEpoch, GrantPurpose purpose)
        {
            return new LiveTenureView(liveEpoch, grantEpoch, purpose, Time(8));
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind)
        {
            return new ObjectiveResult(kind, true, true, "code", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Time(5), TimeSpan.FromSeconds(1), Time(6));
        }

        internal static CommandAdmission Admission(long sequence, EffectiveClassification classification)
        {
            return new CommandAdmission(new CommandReference(ExecutionId, "adm-" + sequence, sequence), Meaning(CommandIntent.VerifyProperty), classification, Time(1), 3);
        }

        internal static LifecycleSettings Settings(int softFailureMaximum)
        {
            return new LifecycleSettings(TimeSpan.FromMinutes(20), false, softFailureMaximum, softFailureMaximum != 4);
        }

        internal static TerminalOutcome? Elected(EndingDecision decision)
        {
            if (decision.Proposal == null || decision.Proposal.Elected == null) return null;
            return decision.Proposal.Elected.Outcome;
        }
    }
}
