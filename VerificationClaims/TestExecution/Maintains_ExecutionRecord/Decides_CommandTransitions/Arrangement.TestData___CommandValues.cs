// ◆ Closed command values for the command-stage cases; each builder names the one fact the case turns on.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    internal static class CommandValues
    {
        internal const string ExecutionId = "exec-1";
        internal const string AdmissionId = "adm-7";
        internal const string Session = "session-1";
        internal const string Target = "target-1";
        internal const string Digest = "digest-1";
        internal const string Attempt = "attempt-1";

        internal static ObservationTime Time(long tick)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ProtectedCommandMeaning Meaning(CommandIntent intent, string authoredId = "line-7", int row = 7, string command = "cmd",
            string target = Target, string group = "group", string session = Session, string digest = Digest, WaitIntent wait = WaitIntent.NotAWait,
            string page = "page", string field = null, string rowKey = "", int timeoutSeconds = 10, string timeoutSource = "default")
        {
            ImmutableArray<string> fields = field == null ? ImmutableArray<string>.Empty : ImmutableArray.Create(field);
            return new ProtectedCommandMeaning(authoredId, row, intent, command, target, group, session, digest, wait,
                page, fields, rowKey, TimeSpan.FromSeconds(timeoutSeconds), timeoutSource, intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", rowKey, ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        internal static CommandReference Reference() { return new CommandReference(ExecutionId, AdmissionId, 7); }

        internal static OperationBinding Binding(CommandIntent intent, string session = Session, string target = Target, string digest = Digest)
        {
            return new OperationBinding(intent, session, target, digest);
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind, string providerCode = "code", int polls = 0)
        {
            ResultPoll[] seen = new ResultPoll[polls];
            for (int i = 0; i < polls; i++) seen[i] = new ResultPoll(i, i == polls - 1, Time(10 + i));
            return new ObjectiveResult(kind, new CommandObservations(providerCode, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(seen), null, Time(5), true, true, TimeSpan.FromSeconds(1), Time(6)));
        }

        // [Constraint] a result as a state-changing line's operation reports it when it concluded before issuance: no
        //   provider start, delivery or completion unless a case sets one, so a case can break exactly one condition.
        internal static ObjectiveResult PreIssuance(ObjectiveResultKind kind, bool started = false, bool delivered = false, bool completed = false)
        {
            return new ObjectiveResult(kind, new CommandObservations("lapsed", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, started ? Time(5) : null, delivered, completed, TimeSpan.FromSeconds(10), Time(6)));
        }

        // [Constraint] continuation and count are deliberately non-default so a decision that rebuilds them is seen.
        internal static CommandFact Fact(CommandIntent intent, CommandStage stage, string attempt = null, ObjectiveResult result = null,
            UncertaintyKind uncertainty = UncertaintyKind.None, EffectReason reason = EffectReason.First, CommandObservations observations = null)
        {
            CommandAdmission admission = new CommandAdmission(Reference(), Meaning(intent), EffectiveClassification.Blocking, Time(1), 3);
            EffectIssuance issuance = attempt == null ? null : new EffectIssuance(attempt, reason, null, 4);
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, ContinuationKind.Stop, 3, 4);
        }

        internal static CommandsView View(CommandFact fact, bool recordingClosed = false, int bound = 100, long highWater = 7, long revision = 9)
        {
            return new CommandsView(ExecutionId, revision, true, 1, highWater, bound, recordingClosed,
                Math.Max(0, fact.SoftFailureCount), fact, fact.Admission.Reference.AdmissionId, true);
        }

        internal static CutView OpenCut() { return new CutView(false); }

        internal static CutView TerminalCut() { return new CutView(true); }
    }
}
