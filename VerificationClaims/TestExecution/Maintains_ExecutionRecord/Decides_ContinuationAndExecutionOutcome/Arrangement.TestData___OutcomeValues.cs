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
                "page", ImmutableArray<string>.Empty, "", TimeSpan.FromSeconds(10), "default", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        // [Constraint] the committed projection of one line: its reference is the stored one (execution exec-1 and
        //   admission adm-<sequence> unless a case gives its own), and endedSession and uncertainty are explicit
        //   arguments to the CommandOutcome constructor, null and None by default only in this arrangement. A Completed
        //   line's result kind is Succeeded unless a case gives one; a line at any other stage has none unless a case
        //   gives one.
        internal static CommandOutcome Command(long sequence, EffectiveClassification classification, CommandStage stage, ObjectiveResultKind? result = null, int softFailureCount = 0, ObservedSession endedSession = null, UncertaintyKind uncertainty = UncertaintyKind.None, string executionId = "exec-1", string admissionId = null)
        {
            return new CommandOutcome(new CommandReference(executionId, admissionId ?? "adm-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), sequence), classification, stage,
                stage == CommandStage.Completed ? result ?? ObjectiveResultKind.Succeeded : result, softFailureCount, endedSession, uncertainty);
        }

        internal static OutcomeCommandInputs Commands(params CommandOutcome[] commands)
        {
            return new OutcomeCommandInputs(ImmutableArray.Create(commands));
        }

        internal static OutcomeEndingInputs Ending(TerminalSnapshot terminal = null, params LifecycleFact[] events)
        {
            return new OutcomeEndingInputs(ExecutionId, 10, 4, ImmutableArray.Create(events), terminal, null);
        }

        internal static OutcomeEndingInputs EndingClosed(TerminalSnapshot terminal, params LifecycleFact[] events)
        {
            return new OutcomeEndingInputs(ExecutionId, 10, 4, ImmutableArray.Create(events), terminal, new CommandRecordingClosure(9, Time(9)));
        }

        internal static TerminalSnapshot Terminal(TerminalOutcome outcome)
        {
            return new TerminalSnapshot("terminal-existing", outcome, 4, 9, Time(3), new TerminalBasis(BasisKind.Lifecycle, "earlier"));
        }

        internal static LifecycleFact Fact(string identity, LifecycleFactKind kind, BoundaryKind boundary = BoundaryKind.None,
            BoundaryObservationKind observation = BoundaryObservationKind.None, ObservedEffect effect = ObservedEffect.None,
            ParticipantIdentity participant = null, OwnClosureScope scope = OwnClosureScope.None, ObservedSession target = null,
            ObservationTime closureBegan = null, long observedTick = 7, ObservedSession session = null, CommandReference command = null)
        {
            return new LifecycleFact(identity, kind, boundary, observation, effect, TerminalDeliveryStanding.None,
                participant == null ? null : "participant", participant, command, Time(observedTick), UnavailableTime(), closureBegan ?? UnavailableTime(),
                scope, target, session, null, 0);
        }

        internal static LiveTenureView Tenure(long liveEpoch, long grantEpoch, GrantPurpose purpose)
        {
            return new LiveTenureView(liveEpoch, grantEpoch, purpose, Time(8));
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind)
        {
            return new ObjectiveResult(kind, new CommandObservations("code", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Time(5), true, true, TimeSpan.FromSeconds(1), Time(6)));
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
