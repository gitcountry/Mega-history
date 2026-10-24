// ◆ Box cases for ExecutionRecoveryRecord through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join. Owed until the decision units are integrated.
using System;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionRecoveryRecordBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] REQ-010/042/034: a live run left with an issued, unestablished command; a Recovery grant at the
        //   live epoch establishes nothing; one above it elects Interrupted (no supported failure is established)
        //   with a LiveAuthorityEnded fact holding both epochs; a retry finds that terminal; then the closure and one
        //   Cleanup fact per change, and nothing but Cleanup.
        [Fact]
        public void RecoveryRecord_ElectsFromEndedLiveAuthority_ThenClosesAndRecordsCleanup()
        {
            ExecutionRecordOffer live = _setup.Compose();
            ExecutionBinding binding = live.Activation.BindInvocation("inv-1");
            WriterGrant liveGrant = _setup.Grant(binding, 2, GrantPurpose.Live);
            live.Activation.Activate(ExecutionRecordSpecimen.Activation(liveGrant, "inv-1", _setup.Cut()), CancellationToken.None);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = live.History.AdmitCommand(new AdmitRequest(liveGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, live.Effects.AuthorizeEffect(new IssueRequest(liveGrant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);

            IExecutionRecoveryRecord recovery = _setup.Compose().Recovery;
            WriterGrant sameEpoch = _setup.Grant(binding, 2, GrantPurpose.Recovery);
            BoundaryLossAnswer refused = recovery.RecordBoundaryLoss(new BoundaryLossRequest(sameEpoch, ExecutionRecordSpecimen.Time(9000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(BoundaryLossStatus.Refused, refused.Status);
            Assert.Equal(RefusalExplanation.UnsupportedLoss, refused.Refusal);

            WriterGrant later = _setup.Grant(binding, 3, GrantPurpose.Recovery);
            BoundaryLossAnswer elected = recovery.RecordBoundaryLoss(new BoundaryLossRequest(later, ExecutionRecordSpecimen.Time(9100), _setup.Cut()), CancellationToken.None);
            Assert.Equal(BoundaryLossStatus.Elected, elected.Status);
            Assert.Equal(TerminalOutcome.Interrupted, elected.Terminal.Outcome);
            Assert.Equal(BoundaryLossStatus.ExistingTerminal, recovery.RecordBoundaryLoss(new BoundaryLossRequest(later, ExecutionRecordSpecimen.Time(9200), _setup.Cut()), CancellationToken.None).Status);

            Assert.Equal(CloseRecordingStatus.Closed, recovery.CloseCommandRecording(new CloseRecordingRequest(later, ExecutionRecordSpecimen.Time(9300), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(LifecycleStatus.Refused, recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("normal", LifecycleFactKind.NormalEnd, ObservedEffect.None, 9400), _setup.Cut()), CancellationToken.None).Status);
            LifecycleAnswer cleanup = recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("cleanup-1", LifecycleFactKind.Cleanup, ObservedEffect.Observed, 9500), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.AppendedAfterTerminal, cleanup.Status);
            Assert.Equal(LifecycleStatus.ExistingFact, recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("cleanup-2", LifecycleFactKind.Cleanup, ObservedEffect.Observed, 9600), _setup.Cut()), CancellationToken.None).Status);

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, 0, elected.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            LifecycleFact ended = read.Snapshot.Events.First(e => e.Observation == BoundaryObservationKind.LiveAuthorityEnded);
            Assert.Equal(2, ended.AuthorityEnd.OriginalEpoch);
            Assert.Equal(3, ended.AuthorityEnd.SupersedingEpoch);
            Assert.Equal(CommandStage.Issued, read.Snapshot.Commands[0].Stage);
            Assert.NotNull(read.Snapshot.RecordingClosure);
        }
    }
}
