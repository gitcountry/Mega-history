// ◆ Closed public values for this box's cases: activation requests, one authored command and its objective results.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    internal static class ExecutionRecordSpecimen
    {
        internal static ObservationTime Time(long tick)
        {
            return new ObservationTime("boot-a", true, tick, tick + 1, Disposition.Observed, new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 24, 12, 0, 1, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ActivateRequest Activation(WriterGrant grant, string invocationId, MonotonicCut cut)
        {
            return Activation(grant, invocationId, cut, new DeadlineCoordinates(1000, "boot-a", TimeSpan.FromMinutes(20)));
        }

        internal static ActivateRequest Activation(WriterGrant grant, string invocationId, MonotonicCut cut, DeadlineCoordinates deadline)
        {
            return new ActivateRequest(grant, invocationId, new ExternalReferences("run-1", "test-1", "attempt-1"), new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None), deadline, Time(1000), cut);
        }

        // [Constraint] one authored Navigate line in session s1; Operation is its matching actual binding.
        internal static ProtectedCommandMeaning Navigate(string authoredId, int row)
        {
            return new ProtectedCommandMeaning(authoredId, row, CommandIntent.Navigate, "navigate", "https://example.test/page", "group-1", "s1", "input-digest-" + authoredId, WaitIntent.NotAWait, "page-1", ImmutableArray.Create("target"), null, TimeSpan.FromSeconds(10), "default", BrowserReadSelection.None);
        }

        // [Constraint] one authored line of the given intent in session s1: a verification or wait is read-only (no
        //   effect, no attempt), and SetOperationTimeout is local configuration, not a provider operation.
        internal static ProtectedCommandMeaning Line(string authoredId, int row, CommandIntent intent, WaitIntent wait)
        {
            string rowKey = intent == CommandIntent.VerifyCollection ? "" : null;
            BrowserReadSelection read = intent == CommandIntent.VerifyCollection
                ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", rowKey, ImmutableArray.Create("Column"))
                : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty)
                : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)
                : BrowserReadSelection.None;
            return new ProtectedCommandMeaning(authoredId, row, intent, "cmd", "target", "group-1", "s1", "input-digest-" + authoredId, wait, "page-1", ImmutableArray.Create("target"), rowKey, TimeSpan.FromSeconds(10), "default", read);
        }

        internal static OperationBinding Operation(ProtectedCommandMeaning meaning)
        {
            return new OperationBinding(meaning.Intent, meaning.SessionId, meaning.OriginalTarget, meaning.ProtectedInputDigest);
        }

        // [Constraint] what one operation's unknown response returned; tick separates two values. A missing details
        //   array beside observed-empty diagnostics, so absence and emptiness both travel, and a null poll element.
        internal static CommandObservations Observations(string providerCode, long tick)
        {
            return new CommandObservations(providerCode, default(ImmutableArray<CommandDetail>), ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Interrupted,
                ImmutableArray.Create(new ResultPoll(0, false, Time(tick)), null, new ResultPoll(1, true, Time(tick + 1))), new ObservedSession("s1", 1), Time(tick - 1), true, false, TimeSpan.FromMilliseconds(tick), Time(tick + 2));
        }

        // [Constraint] a returned unknown response with full diagnostics, provider code, start and flags: closed (a
        //   closing observation and a measured Elapsed, zero allowed) or unclosed (no closing observation, so no
        //   duration: Observed and Elapsed null).
        internal static CommandObservations Returned(long tick, bool closed, TimeSpan elapsed)
        {
            return new CommandObservations("reply-" + tick.ToString(System.Globalization.CultureInfo.InvariantCulture), ImmutableArray<CommandDetail>.Empty,
                ImmutableArray.Create(new ResultDiagnostic("console", "kept-" + tick.ToString(System.Globalization.CultureInfo.InvariantCulture), 3, Time(tick + 1))), DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, null, Time(tick), true, true, closed ? elapsed : (TimeSpan?)null, closed ? Time(tick + 2) : null);
        }

        // [Constraint] a state-changing line's Failed result as its operation reports a lapse before issuance: no
        //   provider start (unless started), delivery or completion.
        internal static ObjectiveResult PreIssuanceFailure(long tick, bool started)
        {
            return new ObjectiveResult(ObjectiveResultKind.Failed, new CommandObservations("budget-lapsed", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, started ? Time(tick) : null, false, false, TimeSpan.FromSeconds(10), Time(tick + 1)));
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind, long tick)
        {
            return Result(kind, tick, null);
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind, long tick, string providerCode)
        {
            return new ObjectiveResult(kind, new CommandObservations(providerCode, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Time(tick), true, true, TimeSpan.FromMilliseconds(250), Time(tick + 2)));
        }

        internal static LifecycleFact Fact(string identity, LifecycleFactKind kind, ObservedEffect effect, long tick)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, Time(tick), null, null, OwnClosureScope.Execution, null, null, null, 0);
        }
    }
}
