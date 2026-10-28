// ◆ Closed release-fact values for the live-handoff unit: one execution's binding and grant, history revisions with
//   their terminal, closure and lifecycle facts, and inventory handoffs, built from production Data constructors.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal static class ReleaseFacts
    {
        internal const string TerminalId = "terminal-1";
        internal const long LiveEpoch = 5;

        internal static ExecutionBinding Binding() { return new ExecutionBinding(new StorageRoot("root-1"), "execution-1", "activation-1"); }

        internal static WriterGrant Grant() { return new WriterGrant(Binding(), "holder-1", LiveEpoch, "fence-1", GrantPurpose.Live); }

        internal static ActivationSnapshot Activation() { return new ActivationSnapshot(Binding(), "invocation-1", null, null, null, null, null, 1, "meaning-1", LiveEpoch); }

        internal static TerminalSnapshot Terminal(string identity) { return new TerminalSnapshot(identity, TerminalOutcome.Failed, 3, 6, null, null); }

        internal static CommandRecordingClosure Closure() { return new CommandRecordingClosure(8, null); }

        internal static LifecycleFact Cleanup(ObservedEffect effect, long revision)
        {
            return new LifecycleFact("cleanup-" + revision, LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, null, null, null, OwnClosureScope.Execution, null, null, null, revision);
        }

        internal static LifecycleFact Delivery(TerminalDeliveryStanding standing, long revision)
        {
            return new LifecycleFact("delivery-" + revision, LifecycleFactKind.TerminalDelivery, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, standing, null, null, null, null, null, null, OwnClosureScope.None, null, null, null, revision);
        }

        internal static ExecutionSummary Summary(ActivationSnapshot activation, TerminalSnapshot terminal, CommandRecordingClosure closure, params LifecycleFact[] events)
        {
            LifecycleFact latest = events.Where(f => f != null && f.Kind == LifecycleFactKind.Cleanup).OrderByDescending(f => f.Revision).FirstOrDefault();
            bool delivery = events.Any(f => f != null && f.Kind == LifecycleFactKind.TerminalDelivery
                && (f.Delivery == TerminalDeliveryStanding.Delivered || f.Delivery == TerminalDeliveryStanding.Undeliverable));
            return new ExecutionSummary(activation, terminal, closure, 0, 0, events.Length, latest == null ? (ObservedEffect?)null : latest.Effect, delivery);
        }

        // [Constraint] every release fact durable: terminal, recording closure, Cleanup Observed, delivery Delivered.
        internal static ExecutionSummary Releasable()
        {
            return Summary(Activation(), Terminal(TerminalId), Closure(), Cleanup(ObservedEffect.Observed, 9), Delivery(TerminalDeliveryStanding.Delivered, 10));
        }

        internal static ReadExecutionResult Found(ExecutionSummary summary)
        { return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(Binding(), 11, 256, new string('a', 64)), ExecutionReadSelection.ForSummary(), summary)); }

        internal static ReadExecutionResult Read(ReadExecutionStatus status, ReadUnavailableReason unavailable)
        {
            return new ReadExecutionResult(status, unavailable, status == ReadExecutionStatus.Refused ? RefusalExplanation.Corrupt : RefusalExplanation.None);
        }

        // [Constraint] a zero-video handoff: no frozen job, finite Seal and Publish work.
        internal static Handoff ZeroVideoHandoff(string terminal, long boundEpoch)
        {
            return new Handoff(terminal, 0, ImmutableArray.Create(new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty), new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty)), 4, boundEpoch);
        }

        internal static HandoffAnswer Bind(HandoffStatus status, Handoff handoff, HandoffOwedReason owed)
        {
            return new HandoffAnswer(status, handoff, owed, status == HandoffStatus.Refused ? EvidenceRefusal.Conflict : EvidenceRefusal.None);
        }

        internal static EvidenceAnswer Inventory(Handoff handoff)
        {
            var snapshot = new EvidenceSnapshot(4, handoff == null ? EvidenceStage.Open : EvidenceStage.HandoffBound, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<EvidenceGap>.Empty, null, ImmutableArray<JobSummary>.Empty, handoff, null, Completeness.Unknown, ImmutableArray<string>.Empty, ImmutableArray<CleanupDuty>.Empty);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        internal static EvidenceAnswer Inventory(EvidenceReadStatus status) { return new EvidenceAnswer(status, null, EvidenceRefusal.None); }

        internal static ProcessRef Host() { return new ProcessRef(4100, new DateTimeOffset(2026, 10, 25, 6, 0, 0, TimeSpan.Zero), new OwnedScope("runtime-host", OwnedScopeKind.Execution)); }

        internal static ObserveProcessesResult Observed(ProcessRef process, ProcessState state)
        {
            return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(new ProcessStanding(process, state, new Measured<int>(Disposition.Unavailable, 0), null, null)));
        }

        internal static ObserveProcessesResult Observed(ReadingStatus status) { return new ObserveProcessesResult(status, ImmutableArray<ProcessStanding>.Empty); }
    }
}
