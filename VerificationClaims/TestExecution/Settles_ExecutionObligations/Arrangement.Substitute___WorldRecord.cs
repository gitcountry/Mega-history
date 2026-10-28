// ◆ Consumer-local execution-record neighbour over the world's state: history reads, the catalog traversal and the
//   recovery record's writes, each answering by the record's public Contract and journaled.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldRecord : IExecutionRead, IInvocationRead, IExecutionRecoveryRecord
    {
        private readonly ObligationsWorld _world;

        internal WorldRecord(ObligationsWorld world) { _world = world; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("ReadExecution " + request.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new ReadExecutionResult(ReadExecutionStatus.Expired, null, ReadUnavailableReason.None, RefusalExplanation.None);
                return _world.History(_world.Find(request.Binding));
            }
        }

        // [Constraint] one complete page of every recorded execution, in the order they were recorded.
        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("Enumerate");
                if (_world.Lapsed(request.Cut)) return new EnumerateResult(EnumerateStatus.Expired, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                var items = _world.Catalogued().Where(e => e.Binding.Root.Identity == request.Root.Identity).Select(e => new CatalogItem(e.Binding, null)).ToImmutableArray();
                return new EnumerateResult(EnumerateStatus.Page, items, true, null, ImmutableArray<string>.Empty);
            }
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("ReadActivation is not part of this box's use of the record"); }

        // [Constraint] the record elects Interrupted when no terminal exists (ExistingTerminal otherwise), under the
        //   current Recovery grant only.
        public BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.RecoveryGrant.Binding);
                _world.Note("RecordBoundaryLoss " + execution.Binding.ExecutionId + " epoch " + request.RecoveryGrant.Epoch);
                if (_world.Lapsed(request.Cut)) return new BoundaryLossAnswer(BoundaryLossStatus.Expired, null, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.RecoveryGrant)) return new BoundaryLossAnswer(BoundaryLossStatus.StaleAuthority, null, RefusalExplanation.None);
                if (execution.Terminal != null) return new BoundaryLossAnswer(BoundaryLossStatus.ExistingTerminal, execution.Terminal, RefusalExplanation.None);
                execution.Terminal = new TerminalSnapshot("terminal-" + execution.Lower, TerminalOutcome.Interrupted, 2, ++execution.Revision, request.Observed, null);
                return new BoundaryLossAnswer(BoundaryLossStatus.Elected, execution.Terminal, RefusalExplanation.None);
            }
        }

        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("CloseCommandRecording " + execution.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new CloseRecordingAnswer(CloseRecordingStatus.Expired, null);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new CloseRecordingAnswer(CloseRecordingStatus.StaleAuthority, null);
                if (execution.Closure == null) execution.Closure = new CommandRecordingClosure(++execution.Revision, null);
                return new CloseRecordingAnswer(CloseRecordingStatus.Closed, execution.Closure);
            }
        }

        // [Constraint] an equal fact identity already recorded is ExistingFact; otherwise appended after the terminal
        //   at the next revision.
        public LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RecordRecoveredCleanup " + execution.Binding.ExecutionId + " " + request.Fact.Effect);
                if (_world.Lapsed(request.Cut)) return new LifecycleAnswer(LifecycleStatus.Expired, null, null, 0, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new LifecycleAnswer(LifecycleStatus.StaleAuthority, null, null, 0, RefusalExplanation.None);
                LifecycleFact existing = execution.Events.FirstOrDefault(e => e.Identity == request.Fact.Identity);
                if (existing != null) return new LifecycleAnswer(LifecycleStatus.ExistingFact, existing, execution.Terminal, existing.Revision, RefusalExplanation.None);
                LifecycleFact fact = ObligationsWorld.Cleanup(request.Fact.Identity, request.Fact.Effect, ++execution.Revision);
                execution.Events.Add(fact);
                return new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, fact, execution.Terminal, fact.Revision, RefusalExplanation.None);
            }
        }

        public LifecycleAnswer RecordRecoveredProcessObservation(LifecycleRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RecordRecoveredProcessObservation " + execution.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new LifecycleAnswer(LifecycleStatus.Expired, null, null, 0, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new LifecycleAnswer(LifecycleStatus.StaleAuthority, null, null, 0, RefusalExplanation.None);
                LifecycleFact existing = execution.Events.FirstOrDefault(e => e.Identity == request.Fact.Identity);
                if (existing != null) return new LifecycleAnswer(LifecycleStatus.ExistingFact, existing, execution.Terminal, existing.Revision, RefusalExplanation.None);
                LifecycleFact value = request.Fact;
                var fact = new LifecycleFact(value.Identity, value.Kind, value.Boundary, value.Observation, value.Effect, value.Delivery,
                    value.ParticipantId, value.Participant, value.Command, value.Observed, value.Source, value.OwnClosureBegan,
                    value.ClosureScope, value.ClosureTarget, value.Session, value.AuthorityEnd, ++execution.Revision);
                execution.Events.Add(fact);
                return new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, fact, execution.Terminal, fact.Revision, RefusalExplanation.None);
            }
        }
    }
}
