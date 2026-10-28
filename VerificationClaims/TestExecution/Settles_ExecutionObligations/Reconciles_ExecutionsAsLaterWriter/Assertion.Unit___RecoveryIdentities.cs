// ◆ Unit cases for the later writer's derived identities under the ExecutionId case rule: an alias spelling names the
//   same execution, while root, activation and issued scope ids keep their exact spelling.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class RecoveryIdentitiesUnitTest
    {
        // [Constraint] all producers use the same declared tuple. The Runner literal is independently encoded from
        //   its published framing, not calculated by this helper; UTC birth is an instant, not an offset spelling.
        [Fact]
        public void ProcessObservationIdentity_SeparatesKindsAndExactProcess_WhileFoldingExecutionCaseAndBirthOffset()
        {
            var birth = new DateTimeOffset(639287605230000004L, TimeSpan.Zero);
            var runner = new ParticipantIdentity(4242, birth, "Runner");
            string exited = RecoveryIdentities.ProcessObservationIdentity("exec-az", runner, BoundaryObservationKind.ProcessExitObserved);
            Assert.Equal("9196ed68be03cb45c49f338eb487f17ecd6a4ada73ff344e72082cd44b46f932", exited);

            string associated = RecoveryIdentities.ProcessObservationIdentity("exec-az", runner, BoundaryObservationKind.ProcessIdentityObserved);
            string notPresent = RecoveryIdentities.ProcessObservationIdentity("exec-az", runner, BoundaryObservationKind.ProcessNotPresent);
            Assert.NotEqual(associated, exited);
            Assert.NotEqual(associated, notPresent);
            Assert.NotEqual(exited, notPresent);
            Assert.NotEqual(exited, RecoveryIdentities.ProcessObservationIdentity("exec-az", new ParticipantIdentity(4242, birth, "RuntimeHost"), BoundaryObservationKind.ProcessExitObserved));
            Assert.NotEqual(exited, RecoveryIdentities.ProcessObservationIdentity("exec-az", new ParticipantIdentity(4243, birth, "Runner"), BoundaryObservationKind.ProcessExitObserved));
            Assert.NotEqual(exited, RecoveryIdentities.ProcessObservationIdentity("exec-az", new ParticipantIdentity(4242, birth.AddTicks(1), "Runner"), BoundaryObservationKind.ProcessExitObserved));
            Assert.Equal(exited, RecoveryIdentities.ProcessObservationIdentity("ExEc-AZ", runner, BoundaryObservationKind.ProcessExitObserved));

            DateTimeOffset offsetBirth = birth.ToOffset(TimeSpan.FromMinutes(330));
            Assert.NotEqual(birth.Ticks, offsetBirth.Ticks);
            Assert.Equal(birth.UtcTicks, offsetBirth.UtcTicks);
            Assert.Equal(exited, RecoveryIdentities.ProcessObservationIdentity("exec-az", new ParticipantIdentity(4242, offsetBirth, "Runner"), BoundaryObservationKind.ProcessExitObserved));
        }

        // [Constraint] ExecutionIds differing only in ASCII case are one execution: an alias spelling yields the same
        //   ProducerLost GapId (the literal, independently computed one), binding key and new scope name; a root or
        //   activation id differing only in case is a different binding.
        [Fact]
        public void DerivedIdentities_FoldOnlyTheExecutionId()
        {
            Assert.Equal(RecoveryFacts.ProducerLostGeneration2, RecoveryIdentities.ProducerLost(new ProducerRef("EXECUTION-1", "capture-1", EvidenceSourceKind.BrowserFrames, 2)).GapId);
            Assert.NotEqual(RecoveryFacts.ProducerLostGeneration2, RecoveryIdentities.ProducerLost(new ProducerRef("execution-1", "Capture-1", EvidenceSourceKind.BrowserFrames, 2)).GapId);
            Assert.Equal("execution-1/recovery-7-1", RecoveryIdentities.AdoptionScope("Execution-1", 7, 1).ScopeId);

            string key = RecoveryIdentities.BindingKey(new ExecutionBinding(new StorageRoot("root-1"), "execution-1", "activation-1"));
            Assert.Equal(key, RecoveryIdentities.BindingKey(new ExecutionBinding(new StorageRoot("root-1"), "Execution-1", "activation-1")));
            Assert.NotEqual(key, RecoveryIdentities.BindingKey(new ExecutionBinding(new StorageRoot("root-1"), "execution-1", "Activation-1")));
            Assert.NotEqual(key, RecoveryIdentities.BindingKey(new ExecutionBinding(new StorageRoot("Root-1"), "execution-1", "activation-1")));
        }

        // [Constraint] the retained grant left by an attempt under one spelling is drained by the next attempt under an
        //   alias spelling (the same retained entry: Release comes before any Acquire); a binding whose activation id
        //   differs only in case has no retained entry and goes straight to its own Acquire.
        [Fact]
        public void RetainedOwnership_IsSharedByAnAlias_ButNotByACaseDistinctActivation()
        {
            var world = new RecoveryWorld { NextRelease = AuthorityReleaseStatus.Owed };
            var subject = world.Subject();
            ReconcileAnswer first = subject.ReconcileExecution(new ReconcileRequest(new ExecutionBinding(new StorageRoot("root-1"), "EXECUTION-1", "activation-1"), world.RequestCut), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, first.Status);

            world.Calls.Clear();
            world.NextRelease = AuthorityReleaseStatus.Owed;
            subject.ReconcileExecution(new ReconcileRequest(new ExecutionBinding(new StorageRoot("root-1"), "execution-1", "Activation-1"), world.RequestCut), CancellationToken.None);
            Assert.Equal("Acquire", world.Calls.Operations[0]);

            world.Calls.Clear();
            world.NextRelease = AuthorityReleaseStatus.Released;
            subject.ReconcileExecution(new ReconcileRequest(new ExecutionBinding(new StorageRoot("root-1"), "execution-1", "activation-1"), world.RequestCut), CancellationToken.None);
            Assert.Equal("Release", world.Calls.Operations[0]);
        }
    }
}
