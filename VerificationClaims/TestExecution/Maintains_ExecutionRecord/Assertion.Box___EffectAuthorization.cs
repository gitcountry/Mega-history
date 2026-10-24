// ◆ Box cases for EffectAuthorization through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join. Owed until the decision units are integrated.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class EffectAuthorizationBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] REQ-036: an actual operation unlike the admitted meaning is refused; FreshIssued is answered
        //   once for the attempt; asking again never permits a second effect; a grant the authority does not admit
        //   commits nothing.
        [Fact]
        public void AuthorizeEffect_IssuesOnceForMatchingOperation_AndNeverAgain()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;

            var mismatch = new OperationBinding(meaning.Intent, meaning.SessionId, "https://example.test/other", meaning.ProtectedInputDigest);
            IssueResult refused = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, mismatch, _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.Refused, refused.Status);
            Assert.Equal(RefusalExplanation.OperationMismatch, refused.Refusal);

            var stranger = new WriterGrant(binding, "live-holder", 2, "other-fence", GrantPurpose.Live);
            Assert.Equal(IssueStatus.StaleAuthority, offer.Effects.AuthorizeEffect(new IssueRequest(stranger, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);

            IssueResult fresh = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.FreshIssued, fresh.Status);
            IssueResult again = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.NotEqual(IssueStatus.FreshIssued, again.Status);
            IssueResult other = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-2", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.NotEqual(IssueStatus.FreshIssued, other.Status);
        }
    }
}
