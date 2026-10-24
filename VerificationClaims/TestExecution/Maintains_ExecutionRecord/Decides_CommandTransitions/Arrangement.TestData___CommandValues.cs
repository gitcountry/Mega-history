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
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.Zero);
        }

        internal static ProtectedCommandMeaning Meaning(CommandIntent intent)
        {
            return new ProtectedCommandMeaning("line-7", 7, intent, "cmd", Target, "group", Session, Digest, WaitIntent.NotAWait,
                "page", ImmutableArray<string>.Empty, "", TimeSpan.FromSeconds(10), "default");
        }

        internal static CommandReference Reference() { return new CommandReference(ExecutionId, AdmissionId, 7); }

        internal static OperationBinding Binding(CommandIntent intent, string session = Session, string target = Target, string digest = Digest)
        {
            return new OperationBinding(intent, session, target, digest);
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind)
        {
            return new ObjectiveResult(kind, true, true, "code", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Time(5), TimeSpan.FromSeconds(1), Time(6));
        }

        // [Constraint] continuation and count are deliberately non-default so a decision that rebuilds them is seen.
        internal static CommandFact Fact(CommandIntent intent, CommandStage stage, string attempt = null, ObjectiveResult result = null,
            UncertaintyKind uncertainty = UncertaintyKind.None, EffectReason reason = EffectReason.First)
        {
            CommandAdmission admission = new CommandAdmission(Reference(), Meaning(intent), EffectiveClassification.Blocking, Time(1), 3);
            EffectIssuance issuance = attempt == null ? null : new EffectIssuance(attempt, reason, null, 4);
            return new CommandFact(admission, stage, issuance, result, uncertainty, ContinuationKind.Stop, 3, 4);
        }

        internal static CommandsView View(CommandFact fact, bool recordingClosed = false)
        {
            return new CommandsView(ExecutionId, 9, ImmutableArray.Create(fact), 7, 100, recordingClosed);
        }

        internal static CutView OpenCut() { return new CutView(false, 0); }
    }
}
