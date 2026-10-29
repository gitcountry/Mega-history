// ◆ Small and large closed input rows for selection/progress controls; typed values pass the actual history codec.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal static class ReadHistoryValues
    {
        internal static CommandFact Command(ExecutionBinding binding, long sequence, string authored, long revision,
            string target = "target", ImmutableArray<string> fields = default(ImmutableArray<string>), ObjectiveResultKind? result = null)
        {
            var meaning = new ProtectedCommandMeaning(authored, 1, CommandIntent.Navigate, "Navigate", target, "group", "session", "digest", WaitIntent.NotAWait,
                "page", fields.IsDefault ? ImmutableArray<string>.Empty : fields, "", TimeSpan.FromSeconds(10), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(new CommandReference(binding.ExecutionId, "admission-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), sequence),
                meaning, EffectiveClassification.Blocking, HistorySpecimen.Time(1), revision);
            ObjectiveResult answer = result.HasValue ? new ObjectiveResult(result.Value, new CommandObservations("provider", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, true, true, TimeSpan.Zero, HistorySpecimen.Time(2))) : null;
            return new CommandFact(admission, answer == null ? CommandStage.Admitted : CommandStage.Completed, null, answer, UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, revision);
        }

        internal static LifecycleFact Fact(string identity, long revision, ObservedEffect effect, LifecycleFactKind kind = LifecycleFactKind.Cleanup,
            ParticipantIdentity participant = null)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None,
                null, participant, null, HistorySpecimen.Time(3), null, null, OwnClosureScope.None, null, null, null, revision);
        }
    }
}
