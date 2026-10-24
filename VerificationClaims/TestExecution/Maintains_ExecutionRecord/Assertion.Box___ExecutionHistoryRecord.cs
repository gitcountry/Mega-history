// ◆ Box cases for ExecutionHistoryRecord through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join. Owed until the decision units are integrated.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionHistoryRecordBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] one supported line end to end, each step its own committed revision: admission, fresh issuance,
        //   the first objective result with its continuation, a normal end electing Succeeded (PRODUCT outcome
        //   vocabulary: a truthful normal completion with no supported-operation failure), then the closure, after
        //   which nothing is admitted; a fresh box reads the same history.
        [Fact]
        public void HistoryRecord_CommitsLineToTerminalAndClosure_ThenRefusesAdmission()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            CommandReference command = admitted.Admission.Reference;
            IssueResult issued = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.FreshIssued, issued.Status);
            ResultAnswer result = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, result.Status);
            Assert.Equal(ContinuationKind.Continue, result.Receipt.Continuation);
            Assert.False(result.Receipt.TerminalElected);
            Assert.Equal(ResultStatus.Existing, offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None).Status);
            LifecycleAnswer end = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Accepted, end.Status);
            Assert.Equal(TerminalOutcome.Succeeded, end.Terminal.Outcome);
            CloseRecordingAnswer closed = offer.History.CloseCommandRecording(new CloseRecordingRequest(grant, ExecutionRecordSpecimen.Time(5000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(CloseRecordingStatus.Closed, closed.Status);
            AdmitResult late = offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(6000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, late.Status);
            Assert.Equal(RefusalExplanation.RecordingClosed, late.Refusal);

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, closed.Closure.Revision, end.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Single(read.Snapshot.Commands);
            Assert.Equal(CommandStage.Completed, read.Snapshot.Commands[0].Stage);
            Assert.Equal("attempt-1", read.Snapshot.Commands[0].Issuance.AttemptId);
            Assert.True(read.Snapshot.Commands[0].Issuance.IssuedRevision < read.Snapshot.Commands[0].Revision);
            Assert.True(end.Terminal.Revision < closed.Closure.Revision);
            Assert.Equal(closed.Closure.Revision, read.Snapshot.Revision);
            Assert.Equal(0, _setup.Authority.Held);
        }
    }
}
