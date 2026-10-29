// ◆ Box cases for EffectAuthorization through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join.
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
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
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
            Assert.Equal(IssueStatus.UncertainIssued, again.Status);
            Assert.Equal("attempt-1", again.Existing.Issuance.AttemptId);
            IssueResult other = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-2", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.Refused, other.Status);
            Assert.Equal(RefusalExplanation.Invalid, other.Refusal);
        }

        // [Constraint] REQ-021: another attempt on an issued line is permitted only with a repeat reason and a
        //   recorded justification, and the record then names that attempt; once a result is established every
        //   further request answers ExistingResult with that result, never a fresh effect.
        [Fact]
        public void AuthorizeEffect_PermitsAJustifiedRepeatOnly_AndAnswersExistingResultAfterCompletion()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            OperationBinding operation = ExecutionRecordSpecimen.Operation(meaning);
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, operation, _setup.Cut()), CancellationToken.None).Status);
            IssueResult unjustified = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-2", EffectReason.ProvenIdempotent, null, operation, _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.Refused, unjustified.Status);
            Assert.Equal(RefusalExplanation.Invalid, unjustified.Refusal);
            IssueResult repeat = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-2", EffectReason.ProvenIdempotent, "navigation is idempotent for this target", operation, _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.FreshIssued, repeat.Status);
            Assert.Equal("attempt-2", repeat.Issuance.AttemptId);

            ResultAnswer result = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-2", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, result.Status);
            IssueResult after = _setup.Compose().Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-2", EffectReason.First, null, operation, _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.ExistingResult, after.Status);
            Assert.Equal(ObjectiveResultKind.Succeeded, after.Existing.Result.Kind);
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] an authority that answers Closed admits no tail: the request answers StaleAuthority and nothing
        //   is committed; the line stays Admitted for a fresh reader.
        [Fact]
        public void AuthorizeEffect_AnswersStaleAuthority_WhenTheAuthorityIsClosed()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            _setup.Authority.Closed = true;
            Assert.Equal(IssueStatus.StaleAuthority, offer.Effects.AuthorizeEffect(new IssueRequest(grant, admitted.Admission.Reference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Equal(CommandStage.Admitted, read.Page.Commands.Items[0].Stage);
            Assert.Equal(0, _setup.Authority.Held);
        }
    }
}
