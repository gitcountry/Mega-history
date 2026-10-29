// ◆ Recovery's actual finite held-state union: no new acquisition at capacity, retained routes survive and clear.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class RecoveryAdmissionUnitTest
    {
        private static ReconcileRequest Request(RecoveryWorld world, ExecutionBinding binding = null)
        { return new ReconcileRequest(binding ?? RecoveryFacts.Binding(), world.RequestCut); }

        private static ReadExecutionResult Absent()
        { return new ReadExecutionResult(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None); }

        [Fact]
        public void Admission_RefusesInvalidCapacity_BeforeAnyCall_AndHealthyProgressLeavesNoRoute()
        {
            foreach (int capacity in new[] { 0, -1, 1 })
            {
                var world = new RecoveryWorld { ActiveBindingCapacity = capacity };
                world.History.OnRead = read => Absent();
                LaterWriterReconciliation subject = world.Subject();
                Assert.Equal(capacity > 0 ? ReconcileStatus.Settled : ReconcileStatus.Unavailable,
                    subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Empty(subject.ReadRetainedBindings());
                if (capacity <= 0) Assert.Empty(world.Calls.All);
                else Assert.Single(world.Calls.Requests<AcquireRequest>("Acquire"));
            }
        }

        [Fact]
        public void Admission_AcquireFailureReleasesItsEmptyReservation_WithoutChangingThePrimaryException()
        {
            var world = new RecoveryWorld { ActiveBindingCapacity = 1 };
            var fault = new InvalidOperationException("acquisition failed before returning a grant");
            world.Authority.OnAcquire = request => { throw fault; };
            LaterWriterReconciliation subject = world.Subject();
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None)));
            Assert.Empty(subject.ReadRetainedBindings());
            world.Authority.OnAcquire = world.AcquireAnswer;
            world.History.OnRead = read => Absent();
            AssertCanClearAndAdmit(world, subject);
        }

        [Fact]
        public void PendingHandoff_ReportsReleaseOwed_WithoutAnyActualHeldMemory()
        {
            var world = new RecoveryWorld { ActiveBindingCapacity = 1 };
            world.Finalization.OnBind = request => new HandoffAnswer(HandoffStatus.Owed, null,
                HandoffOwedReason.ProducersNotRetired, EvidenceRefusal.None);
            LaterWriterReconciliation subject = world.Subject();
            ReconcileAnswer answer = subject.ReconcileExecution(Request(world), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, answer.Status);
            Assert.Equal(new[] { ReconcilePending.ReleaseOwed }, answer.Pending.ToArray());
            Assert.Null(world.Held);
            Assert.Empty(subject.ReadRetainedBindings());
            Assert.Single(world.Calls.Requests<HandoffRequest>("BindHandoff"));
        }

        [Fact]
        public void Admission_GrantOrScopeAloneKeepsTheSlot_UntilItsConfirmedClearance()
        {
            foreach (bool scope in new[] { false, true })
            {
                var world = new RecoveryWorld { ActiveBindingCapacity = 1 };
                bool retained = true;
                if (scope) world.Processes.OnRetire = request => new RetireOwnedResult(retained ? RetireOwnedStatus.Owed : RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                else
                {
                    world.History.OnRead = read => Absent();
                    world.NextRelease = AuthorityReleaseStatus.Owed;
                }
                LaterWriterReconciliation subject = world.Subject();
                Assert.Equal(ReconcileStatus.Pending, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
                Assert.Single(subject.ReadRetainedBindings());
                AssertBlocked(world, subject);
                retained = false;
                AssertCanClearAndAdmit(world, subject);
            }
        }

        [Fact]
        public void Admission_JobAndGrantShareOneSlot_AndClearingTheGrantDoesNotLoseTheJobRoute()
        {
            var world = new RecoveryWorld { ActiveBindingCapacity = 1, NextRelease = AuthorityReleaseStatus.Owed };
            var fault = new InvalidOperationException("acting job failed");
            world.Video.OnProcess = request => { throw fault; };
            LaterWriterReconciliation subject = world.Subject();
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None)));
            Assert.Single(subject.ReadRetainedBindings());
            Assert.NotNull(world.Held);
            AssertBlocked(world, subject);
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None)));
            Assert.Null(world.Held);
            Assert.Single(subject.ReadRetainedBindings());
            AssertBlocked(world, subject);
            world.Video.OnProcess = request => world.Complete(request.Job);
            AssertCanClearAndAdmit(world, subject);
        }

        [Fact]
        public void Admission_ExceptionalFirstFindingRemainsAnActualRoute_AndRetriesTheExactFrozenPayload()
        {
            var world = new RecoveryWorld { ActiveBindingCapacity = 1 };
            var host = new ParticipantIdentity(7301, RecoveryFacts.Start.AddMinutes(-3), "RuntimeHost");
            var unknown = new ObservationTime("finder", false, 0, 0, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var association = new LifecycleFact("actual-host", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None, TerminalDeliveryStanding.None,
                null, host, null, unknown, unknown, unknown, OwnClosureScope.None, null, null, null, 12);
            world.Snapshot = RecoveryFacts.History(RecoveryFacts.Terminal(), new CommandRecordingClosure(10, null),
                RecoveryFacts.Cleanup(ObservedEffect.Observed, 11), association);
            world.Observation.OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found,
                ImmutableArray.Create(new ProcessStanding(request.Processes[0], ProcessState.Exited,
                    new Measured<int>(Disposition.Unavailable, 0), unknown, unknown)));
            var fault = new InvalidOperationException("finding write failed");
            world.Recovery.OnProcessObservation = request => { throw fault; };
            LaterWriterReconciliation subject = world.Subject();
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => subject.ReconcileExecution(Request(world), CancellationToken.None)));
            LifecycleFact frozen = Assert.Single(world.Calls.Requests<LifecycleRequest>("RecordRecoveredProcessObservation")).Fact;
            Assert.Null(world.Held);
            Assert.Single(subject.ReadRetainedBindings());
            AssertBlocked(world, subject);
            world.Recovery.OnProcessObservation = request => new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal,
                request.Fact, RecoveryFacts.Terminal(), 13, RefusalExplanation.None);
            world.Calls.Clear();
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Same(frozen, Assert.Single(world.Calls.Requests<LifecycleRequest>("RecordRecoveredProcessObservation")).Fact);
            Assert.Empty(world.Calls.Requests<ObserveProcessesRequest>("ObserveProcesses"));
            Assert.Empty(subject.ReadRetainedBindings());
            AssertCanClearAndAdmit(world, subject);
        }

        private static void AssertBlocked(RecoveryWorld world, LaterWriterReconciliation subject)
        {
            world.Calls.Clear();
            var next = new ExecutionBinding(RecoveryFacts.Binding().Root, "execution-2", "activation-2");
            Func<AcquireRequest, AcquireResult> acquire = world.Authority.OnAcquire;
            Func<ReleaseRequest, ReleaseResult> release = world.Authority.OnRelease;
            Func<ReadExecutionRequest, ReadExecutionResult> history = world.History.OnRead;
            world.Authority.OnAcquire = request => request.Binding.ExecutionId == next.ExecutionId
                ? new AcquireResult(AcquireStatus.Acquired, new WriterGrant(request.Binding, request.Holder, 17,
                    "new-binding-fence", GrantPurpose.Recovery), AuthorityRefusal.None) : acquire(request);
            world.Authority.OnRelease = request => request.Grant.Binding.ExecutionId == next.ExecutionId
                ? new ReleaseResult(AuthorityReleaseStatus.Released, 0) : release(request);
            world.History.OnRead = read => read.Binding.ExecutionId == next.ExecutionId ? Absent() : history(read);
            Assert.Equal(ReconcileStatus.Unavailable, subject.ReconcileExecution(Request(world, next), CancellationToken.None).Status);
            Assert.Empty(world.Calls.All);
            Assert.Equal("execution-1", Assert.Single(subject.ReadRetainedBindings()).ExecutionId);
        }

        private static void AssertCanClearAndAdmit(RecoveryWorld world, LaterWriterReconciliation subject)
        {
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world), CancellationToken.None).Status);
            Assert.Empty(subject.ReadRetainedBindings());
            world.Calls.Clear();
            var next = new ExecutionBinding(RecoveryFacts.Binding().Root, "execution-2", "activation-2");
            world.Authority.OnAcquire = request => new AcquireResult(AcquireStatus.Acquired,
                new WriterGrant(request.Binding, request.Holder, 17, "new-binding-fence", GrantPurpose.Recovery), AuthorityRefusal.None);
            world.Authority.OnRelease = request => new ReleaseResult(AuthorityReleaseStatus.Released, 0);
            world.History.OnRead = read => Absent();
            Assert.Equal(ReconcileStatus.Settled, subject.ReconcileExecution(Request(world, next), CancellationToken.None).Status);
            Assert.Same(next, Assert.Single(world.Calls.Requests<AcquireRequest>("Acquire")).Binding);
            Assert.Empty(subject.ReadRetainedBindings());
        }
    }
}
