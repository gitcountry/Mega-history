// ◆ Box cases for ExecutionActivation through the public box factory over real storage: controlled box evidence with
//   the scripted write authority, not the M1 join.
using System;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionActivationBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        private EnumerateResult Enumerate(ExecutionRecordOffer offer)
        {
            return offer.Invocations.EnumerateExecutions(new EnumerateRequest(_setup.Root, null, 20, 1 << 20, null, _setup.Cut()), CancellationToken.None);
        }

        // [Constraint] REQ-001/033: Accepted only with frozen, discoverable history; an activation whose writes are not
        //   admitted is acknowledged as nothing and leaves nothing discoverable.
        [Fact]
        public void Activate_AcknowledgesOnlyDurablyDiscoverableExecution()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 7, GrantPurpose.Live);
            ActivateResult accepted = offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Accepted, accepted.Status);
            Assert.Equal(7, accepted.Activation.LiveEpoch);
            Assert.Equal(1, accepted.Activation.Revision);
            Assert.Equal(binding.ExecutionId, Enumerate(offer).Items.Single().Binding.ExecutionId);
            ReadExecutionResult read = offer.Read.ReadExecution(new ReadExecutionRequest(binding, 1, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(accepted.Activation.MeaningDigest, read.Snapshot.Activation.MeaningDigest);
            Assert.Equal(0, _setup.Authority.Held);

            ExecutionBinding other = offer.Activation.BindInvocation("inv-2");
            WriterGrant refused = _setup.Grant(other, 3, GrantPurpose.Live);
            _setup.Authority.Closed = true;
            ActivateResult stale = offer.Activation.Activate(ExecutionRecordSpecimen.Activation(refused, "inv-2", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.StaleAuthority, stale.Status);
            Assert.Null(stale.Activation);
            Assert.Single(Enumerate(offer).Items);
            Assert.Equal(ReadExecutionStatus.Absent, offer.Read.ReadExecution(new ReadExecutionRequest(other, 0, "", _setup.Cut()), CancellationToken.None).Status);
        }

        [Fact]
        public void EnumerateExecutions_IncludesAcceptedExecution_WhenOpenedByFreshBoxInstance()
        {
            ExecutionRecordOffer first = _setup.Compose();
            ExecutionBinding binding = first.Activation.BindInvocation("inv-1");
            Assert.Equal(ActivateStatus.Accepted, first.Activation.Activate(ExecutionRecordSpecimen.Activation(_setup.Grant(binding, 2, GrantPurpose.Live), "inv-1", _setup.Cut()), CancellationToken.None).Status);
            EnumerateResult page = Enumerate(_setup.Compose());
            Assert.Equal(EnumerateStatus.Page, page.Status);
            Assert.True(page.TraversalComplete);
            Assert.Equal(binding.ActivationId, page.Items.Single().Binding.ActivationId);
            Assert.Equal("attempt-1", page.Items.Single().ExternalReferences.Attempt);
        }

        // [Constraint] reopened by identity: the same binding, the frozen activation authenticated by its digest, a
        //   foreign digest refused, and an exact retry under the original tenure answered Existing by the fresh box.
        [Fact]
        public void ReadActivation_AnswersFound_WhenAcceptedExecutionReopenedByIdentity()
        {
            ExecutionRecordOffer first = _setup.Compose();
            WriterGrant grant = _setup.Grant(first.Activation.BindInvocation("inv-1"), 4, GrantPurpose.Live);
            ActivationSnapshot accepted = first.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Activation;

            ExecutionRecordOffer fresh = _setup.Compose();
            ExecutionBinding again = fresh.Activation.BindInvocation("inv-1");
            ReadActivationResult found = fresh.Invocations.ReadActivation(new ReadActivationRequest(again, accepted.MeaningDigest, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadActivationStatus.Found, found.Status);
            Assert.Equal(accepted.InvocationId, found.Activation.InvocationId);
            Assert.Equal(accepted.LiveEpoch, found.Activation.LiveEpoch);
            Assert.Equal(accepted.Deadline.ArmedMonotonicTick, found.Activation.Deadline.ArmedMonotonicTick);
            Assert.Equal(RefusalExplanation.DigestMismatch, fresh.Invocations.ReadActivation(new ReadActivationRequest(again, "other-digest", _setup.Cut()), CancellationToken.None).Refusal);
            ActivateResult retry = fresh.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ActivateStatus.Existing, retry.Status);
            Assert.Equal(accepted.MeaningDigest, retry.Activation.MeaningDigest);
        }
    }
}
