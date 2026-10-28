// ◆ Emitted multi-revision bytes and independently assembled expected values for selective history reads.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryQuerySpecimen
    {
        internal HistoryQuerySpecimen()
        {
            Binding = HistorySpecimen.Binding("C:\\history-query", "exec-query");
            HistoryRecord rich = HistorySpecimen.Full(Binding, 7);
            CommandFact first = At(rich.Commands[0], 7, 2);
            CommandFact other = At(rich.Commands[2], 42, 4);
            CommandFact replacement = At(rich.Commands[1], 7, 5);
            LifecycleFact firstEvent = HistorySpecimen.FactDelta("repeat", 3).Appended;
            LifecycleFact lastEvent = new LifecycleFact("repeat", LifecycleFactKind.Cleanup, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.Failed, TerminalDeliveryStanding.None, null, null,
                null, HistorySpecimen.Time(41), null, null, OwnClosureScope.Execution, null, null, null, 6);
            Deltas = new[] {
                HistorySpecimen.ActivationDelta(Binding, "query"),
                new HistoryDelta(null, first, 9000, null, null, null),
                new HistoryDelta(null, null, 0, firstEvent, null, null),
                new HistoryDelta(null, other, 42, null, null, null),
                new HistoryDelta(null, replacement, 7, null, null, null),
                new HistoryDelta(null, null, 0, lastEvent, null, null),
                new HistoryDelta(null, null, 0, null, rich.Terminal, rich.RecordingClosure)
            };
            Log = HistorySpecimen.Chain(Binding, Deltas, out Head);
            Expected = new HistoryRecord(Binding, 7, Deltas[0].Activation, ImmutableArray.Create(replacement, other),
                9000, ImmutableArray.Create(firstEvent, lastEvent), rich.Terminal, rich.RecordingClosure);
        }

        internal readonly ExecutionBinding Binding;
        internal readonly HistoryDelta[] Deltas;
        internal readonly byte[] Log;
        internal readonly HistoryHead Head;
        internal readonly HistoryRecord Expected;

        private CommandFact At(CommandFact source, long sequence, long revision)
        {
            CommandAdmission a = source.Admission;
            var admission = new CommandAdmission(new CommandReference(Binding.ExecutionId, "adm-" + sequence, sequence),
                a.Meaning, a.Classification, a.Started, revision);
            return new CommandFact(admission, source.Stage, source.Issuance, source.Result, source.Uncertainty,
                source.Observations, source.Continuation, source.SoftFailureCount, revision);
        }
    }
}
