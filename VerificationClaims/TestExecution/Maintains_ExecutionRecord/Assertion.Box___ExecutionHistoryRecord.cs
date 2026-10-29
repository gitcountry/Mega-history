// ◆ Box cases for ExecutionHistoryRecord through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] Owed (the producer half of necessary versus expected loss): through the real record and its reads,
    //   an authored EndSession line that Succeeded with its session occurrence, followed by a stop whose Session is
    //   that exact occurrence, leaves the stop recorded and readable unchanged with no terminal and the execution
    //   able to end Succeeded; a stop whose Command names an Uncertain (ProviderLost) line elects Interrupted, and
    //   the same stop with no Command elects nothing. Each case reads the committed command outcomes back from a
    //   fresh composition, so HistoryRevision.Outcomes (EndedSession) is exercised, not a hand-built view.
    public sealed class ExecutionHistoryRecordBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        [Fact]
        public void HistoryRecord_KeepsBoundaryProcessIdentity_ThroughReadbackRetryAndConflictingBirth()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("identity-invocation");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(
                ExecutionRecordSpecimen.Activation(grant, "identity-invocation", _setup.Cut()), CancellationToken.None).Status);
            var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
            var member = new ParticipantIdentity(7001, birth, "BrowserMember");
            var membership = new LifecycleFact("member", LifecycleFactKind.Participant, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, member,
                null, ExecutionRecordSpecimen.Time(1), null, null, OwnClosureScope.None, null, null, null, 0);
            Assert.Equal(LifecycleStatus.Accepted, offer.History.RecordLifecycle(
                new LifecycleRequest(grant, membership, _setup.Cut()), CancellationToken.None).Status);

            LifecycleFact Loss(string identity, ParticipantIdentity participant)
            {
                return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                    BoundaryObservationKind.StopObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                    participant, null, ExecutionRecordSpecimen.Time(20), ExecutionRecordSpecimen.Time(7), null,
                    OwnClosureScope.None, null, new ObservedSession("session-1", 3), null, 0);
            }
            LifecycleAnswer recorded = offer.History.RecordLifecycle(new LifecycleRequest(grant, Loss("loss:1", member),
                _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Accepted, recorded.Status);
            Assert.Null(recorded.Terminal);
            LifecycleAnswer retry = offer.History.RecordLifecycle(new LifecycleRequest(grant,
                Loss("loss:1", new ParticipantIdentity(7001, birth, "BrowserMember")), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.ExistingFact, retry.Status);
            Assert.Equal(recorded.Revision, retry.Revision);
            foreach (ParticipantIdentity changed in new[] { new ParticipantIdentity(7001, birth.AddTicks(1), "BrowserMember"),
                new ParticipantIdentity(7002, birth, "BrowserMember") })
            {
                LifecycleAnswer conflict = offer.History.RecordLifecycle(new LifecycleRequest(grant,
                    Loss("loss:1", changed), _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Refused, conflict.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflict.Refusal);
            }
            Assert.Equal(LifecycleStatus.Accepted, offer.History.RecordLifecycle(
                new LifecycleRequest(grant, Loss("loss:2", null), _setup.Cut()), CancellationToken.None).Status);
            LifecycleAnswer backfill = offer.History.RecordLifecycle(
                new LifecycleRequest(grant, Loss("loss:2", member), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Refused, backfill.Status);
            Assert.Equal(RefusalExplanation.Conflict, backfill.Refusal);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForLifecycle(null), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Lifecycle.End);
            Assert.Equal(3, read.Page.Lifecycle.Items.Length);
            LifecycleFact found = read.Page.Lifecycle.Items.Single(fact => fact.Identity == "loss:1");
            Assert.Equal(recorded.Revision, found.Revision);
            Assert.Equal(LifecycleFactKind.BoundaryObservation, found.Kind);
            Assert.Equal(7001, found.Participant.Pid);
            Assert.Equal(birth.Ticks, found.Participant.StartTime.Ticks);
            Assert.Equal(birth.Offset, found.Participant.StartTime.Offset);
            Assert.Equal("BrowserMember", found.Participant.Role);
            Assert.Null(found.ParticipantId);
            Assert.Null(read.Page.Lifecycle.Items.Single(fact => fact.Identity == "loss:2").Participant);
            Assert.Equal(0, _setup.Authority.Held);
        }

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

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), closed.Closure.Revision, end.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Single(read.Page.Commands.Items);
            Assert.Equal(CommandStage.Completed, read.Page.Commands.Items[0].Stage);
            Assert.Equal("attempt-1", read.Page.Commands.Items[0].Issuance.AttemptId);
            Assert.True(read.Page.Commands.Items[0].Issuance.IssuedRevision < read.Page.Commands.Items[0].Revision);
            Assert.True(end.Terminal.Revision < closed.Closure.Revision);
            Assert.Equal(closed.Closure.Revision, read.Page.Pin.Revision);
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] REQ-021/042: an issued line marked uncertain gains no result for its attempt (Conflict) and is
        //   never replayed; the normal end then elects Failed because a line is unfinished; the line stays Uncertain.
        [Fact]
        public void HistoryRecord_UncertainLineStaysUnknown_AndNormalEndElectsFailed()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            UncertaintyAnswer uncertain = offer.History.RecordCommandUncertainty(new UncertaintyRequest(grant, command, "attempt-1", UncertaintyKind.DeliveryUnconfirmed, null, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, uncertain.Status);
            Assert.Equal(CommandStage.Uncertain, uncertain.Fact.Stage);
            ResultAnswer late = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Refused, late.Status);
            Assert.Equal(RefusalExplanation.Conflict, late.Refusal);
            LifecycleAnswer end = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Accepted, end.Status);
            Assert.Equal(TerminalOutcome.Failed, end.Terminal.Outcome);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), end.Revision, end.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Equal(CommandStage.Uncertain, read.Page.Commands.Items[0].Stage);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, read.Page.Commands.Items[0].Uncertainty);
            Assert.Null(read.Page.Commands.Items[0].Result);
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] REQ-020/023: a Blocking line's Failed result stops at once and elects Failed with that command
        //   as its basis; the terminal then closes new admission (Refused(Closed)).
        [Fact]
        public void HistoryRecord_BlockingFailureStopsAndElectsFailed_ThenRefusesNewAdmission()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            ResultAnswer failed = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Failed, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, failed.Status);
            Assert.Equal(ContinuationKind.Stop, failed.Receipt.Continuation);
            Assert.True(failed.Receipt.TerminalElected);
            Assert.Equal(TerminalOutcome.Failed, failed.Receipt.Terminal.Outcome);
            AdmitResult next = offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, next.Status);
            Assert.Equal(RefusalExplanation.Closed, next.Refusal);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), failed.Receipt.Revision, failed.Receipt.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            ReadExecutionResult header = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForSummary(), failed.Receipt.Revision, failed.Receipt.Terminal.Identity, read.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, header.Status);
            Assert.Single(read.Page.Commands.Items);
            Assert.Equal(TerminalOutcome.Failed, header.Page.Summary.Terminal.Outcome);
        }

        // [Constraint] a result whose committed revision would exceed the admitted commit bound (4 MiB) answers
        //   Refused(Invalid) and publishes nothing: a fresh reader still finds the issued line at the earlier revision.
        [Fact]
        public void HistoryRecord_RefusesAResultOverTheCommitBound_AsInvalid_AndPublishesNothing()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            IssueResult issued = offer.Effects.AuthorizeEffect(new IssueRequest(grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.FreshIssued, issued.Status);
            ObjectiveResult huge = ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000, new string('p', 5 * 1024 * 1024));
            ResultAnswer refused = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", huge, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Refused, refused.Status);
            Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), issued.Issuance.IssuedRevision, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Equal(issued.Issuance.IssuedRevision, read.Page.Pin.Revision);
            Assert.Equal(CommandStage.Issued, read.Page.Commands.Items[0].Stage);
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] damage inside the committed region is never repaired or read past: a fresh box answers
        //   Refused(Corrupt) to an admission and to a read, the closure, whose answer has no refusal field, answers a
        //   bare Refused, and the log and head bytes are left exactly as found.
        [Fact]
        public void HistoryRecord_AnswersCorrupt_ForDamageInsideTheCommittedRegion()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-1", 3), ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(1, _setup.DamageHistoryLogs());
            SortedDictionary<string, byte[]> damaged = _setup.HistoryFiles();

            ExecutionRecordOffer fresh = _setup.Compose();
            AdmitResult admitted = fresh.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, admitted.Status);
            Assert.Equal(RefusalExplanation.Corrupt, admitted.Refusal);
            ReadExecutionResult read = _setup.Read(fresh.Read, binding, ExecutionReadSelection.ForSummary(), 0, "");
            Assert.Equal(ReadExecutionStatus.Refused, read.Status);
            Assert.Equal(RefusalExplanation.Corrupt, read.Refusal);
            Assert.Equal(CloseRecordingStatus.Refused, fresh.History.CloseCommandRecording(new CloseRecordingRequest(grant, ExecutionRecordSpecimen.Time(4000), _setup.Cut()), CancellationToken.None).Status);
            AssertUnchanged(damaged, _setup.HistoryFiles());
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] a log shorter than its published end is Corrupt, never zero-filled: a fresh box traverses the
        //   published region and answers Refused(Corrupt) to a read and to an admission; nothing is written.
        [Fact]
        public void HistoryRecord_AnswersCorrupt_ForALogShorterThanItsPublishedEnd_InAFreshBox()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-1", 3), ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(1, _setup.TruncateHistoryLogs(1));
            SortedDictionary<string, byte[]> shortened = _setup.HistoryFiles();

            ExecutionRecordOffer fresh = _setup.Compose();
            ReadExecutionResult read = _setup.Read(fresh.Read, binding, ExecutionReadSelection.ForSummary(), 0, "");
            Assert.Equal(ReadExecutionStatus.Refused, read.Status);
            Assert.Equal(RefusalExplanation.Corrupt, read.Refusal);
            AdmitResult admitted = fresh.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, admitted.Status);
            Assert.Equal(RefusalExplanation.Corrupt, admitted.Refusal);
            AssertUnchanged(shortened, _setup.HistoryFiles());
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] the writer that last published finds the log shorter than its own published end while
        //   committing (its cached head, no traversal): the commit refuses before any append, Refused(Corrupt), and the
        //   log is neither extended nor further truncated.
        [Fact]
        public void HistoryRecord_RefusesTheCommitAsCorrupt_WhenTheLogShrankUnderTheSameWriter()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-1", 3), ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(1, _setup.TruncateHistoryLogs(1));
            SortedDictionary<string, byte[]> shortened = _setup.HistoryFiles();

            AdmitResult admitted = offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, admitted.Status);
            Assert.Equal(RefusalExplanation.Corrupt, admitted.Refusal);
            AssertUnchanged(shortened, _setup.HistoryFiles());
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] verifies the TerminalSnapshot.AdmittedThroughSequence declaration through the real committer.
        [Fact]
        public void HistoryRecord_FreezesAdmittedThroughSequenceAtElection_AgainstLaterCompletionsAndAdmissions()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-cut");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-cut", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning first = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference firstReference = offer.History.AdmitCommand(new AdmitRequest(grant, first, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, firstReference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(first), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(2500), _setup.Cut()), CancellationToken.None).Status);

            LifecycleAnswer deadline = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("deadline-1", LifecycleFactKind.Deadline, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(2, deadline.Terminal.AdmittedThroughSequence);
            ResultAnswer later = offer.History.RecordCommandResult(new ResultRequest(grant, firstReference, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Failed, 5000), _setup.Cut()), CancellationToken.None);
            AdmitResult afterTerminal = offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-3", 5), ExecutionRecordSpecimen.Time(6000), _setup.Cut()), CancellationToken.None);

            Assert.Equal(ResultStatus.Accepted, later.Status);
            Assert.Equal(AdmitStatus.Refused, afterTerminal.Status);
            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForSummary(), 0, deadline.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(2, read.Page.Summary.Terminal.AdmittedThroughSequence);
            Assert.Equal(0, _setup.Authority.Held);
        }

        [Fact]
        public void HistoryRecord_RecordsZeroAdmittedThroughSequence_WhenTheTerminalIsElectedBeforeAnyAdmission()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-zero");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-zero", _setup.Cut()), CancellationToken.None).Status);

            LifecycleAnswer end = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);

            Assert.Equal(0, end.Terminal.AdmittedThroughSequence);
            Assert.Equal(0, _setup.Authority.Held);
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: through
        //   the public box, an alias grant, command reference, read, selector and a fresh box all reach the one
        //   committed history and catalog entry, and no alias spelling writes a second fact. The activation id and
        //   the admission id stay exact.
        [Fact]
        public void HistoryRecord_TreatsAnAliasSpellingAsOneExecution_AcrossGrantsReferencesReadsAndAFreshBox()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-alias");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-alias", _setup.Cut()), CancellationToken.None).Status);
            var alias = new ExecutionBinding(binding.Root, binding.ExecutionId.ToUpperInvariant(), binding.ActivationId);
            var aliasGrant = new WriterGrant(alias, grant.Holder, grant.Epoch, grant.Fence, grant.Purpose);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);

            AdmitResult admitted = offer.History.AdmitCommand(new AdmitRequest(aliasGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            var aliasCommand = new CommandReference(alias.ExecutionId, admitted.Admission.Reference.AdmissionId, admitted.Admission.Reference.Sequence);
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(aliasGrant, aliasCommand, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            ResultRequest resultRequest = new ResultRequest(aliasGrant, aliasCommand, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut());
            Assert.Equal(ResultStatus.Accepted, offer.History.RecordCommandResult(resultRequest, CancellationToken.None).Status);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();
            byte[] aliasUtf16 = System.Text.Encoding.Unicode.GetBytes(alias.ExecutionId);
            byte[] aliasUtf8 = System.Text.Encoding.UTF8.GetBytes(alias.ExecutionId);
            Assert.NotEqual(binding.ExecutionId, alias.ExecutionId);
            foreach (KeyValuePair<string, byte[]> file in committed) Assert.False(Contains(file.Value, aliasUtf16) || Contains(file.Value, aliasUtf8), file.Key + " carries the alias spelling");

            foreach (ExecutionRecordOffer reader in new[] { offer, _setup.Compose() })
            {
                ReadExecutionResult read = _setup.Read(reader.Read, alias, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
                Assert.Equal(CommandStage.Completed, read.Page.Commands.Items.Single().Stage);
                Assert.Equal(binding.ExecutionId, read.Page.Commands.Items.Single().Admission.Reference.ExecutionId);
                Assert.Equal(ReadActivationStatus.Found, reader.Invocations.ReadActivation(new ReadActivationRequest(alias, "", _setup.Cut()), CancellationToken.None).Status);
                Assert.Equal(binding.ExecutionId, reader.Invocations.EnumerateExecutions(new EnumerateRequest(_setup.Root, new ExecutionSelector(alias.ExecutionId, null), 10, 1 << 20, null, _setup.Cut()), CancellationToken.None).Items.Single().Binding.ExecutionId);
            }
            ExecutionRecordOffer fresh = _setup.Compose();
            Assert.Equal(AdmitStatus.Existing, fresh.History.AdmitCommand(new AdmitRequest(aliasGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(ResultStatus.Existing, fresh.History.RecordCommandResult(resultRequest, CancellationToken.None).Status);
            AssertUnchanged(committed, _setup.HistoryFiles());
            Assert.Equal(new[] { ".catalog", binding.ExecutionId }, Directory.GetDirectories(_setup.RootPath).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.Single(Directory.GetFiles(Path.Combine(_setup.RootPath, ".catalog")));
            Assert.Equal(0, _setup.Authority.Held);
        }

        [Fact]
        public void HistoryRecord_KeepsAnotherActivationIdAndAnotherAdmissionIdDistinct_UnderAnAliasSpelling()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-alias");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-alias", _setup.Cut()), CancellationToken.None).Status);
            var otherActivation = new ExecutionBinding(binding.Root, binding.ExecutionId.ToUpperInvariant(), binding.ActivationId.ToUpperInvariant());
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();

            Assert.NotEqual(ReadExecutionStatus.Ready, _setup.Read(offer.Read, otherActivation, ExecutionReadSelection.ForSummary(), 0, "").Status);
            AdmitResult otherAnswer = offer.History.AdmitCommand(new AdmitRequest(new WriterGrant(otherActivation, grant.Holder, grant.Epoch, grant.Fence, grant.Purpose), meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Refused, otherAnswer.Status);
            Assert.Equal(RefusalExplanation.Foreign, otherAnswer.Refusal);
            Assert.NotEqual(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, new CommandReference(binding.ExecutionId.ToUpperInvariant(), command.AdmissionId.ToUpperInvariant(), command.Sequence), "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            AssertUnchanged(committed, _setup.HistoryFiles());
        }

        private static bool Contains(byte[] bytes, byte[] part)
        {
            for (int at = 0; at + part.Length <= bytes.Length; at++)
            {
                int i = 0;
                while (i < part.Length && bytes[at + i] == part[i]) i++;
                if (i == part.Length) return true;
            }
            return false;
        }

        private static void AssertUnchanged(SortedDictionary<string, byte[]> before, SortedDictionary<string, byte[]> after)
        {
            Assert.Equal(before.Keys, after.Keys);
            foreach (KeyValuePair<string, byte[]> file in before) Assert.True(file.Value.SequenceEqual(after[file.Key]), file.Key + " changed");
        }

        // [Constraint] a lifecycle fact's Session goes through the real record and its reads: recorded once, read back
        //   unchanged by a fresh composition (distinct from the closure target), an exact retry is ExistingFact, and a
        //   fact under the same identity with a changed Session is Refused(Conflict) and publishes nothing.
        [Fact]
        public void HistoryRecord_KeepsALifecycleFactsSession_AcrossAFreshReadExactRetryAndAChangedSession()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-session");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-session", _setup.Cut()), CancellationToken.None).Status);
            LifecycleFact loss = Loss("loss-1", new ObservedSession("other", 2));
            LifecycleAnswer first = offer.History.RecordLifecycle(new LifecycleRequest(grant, loss, _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Accepted, first.Status);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForLifecycle(null), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Lifecycle.End);
            LifecycleFact stored = read.Page.Lifecycle.Items.Single(e => e.Identity == "loss-1");
            Assert.Equal("other", stored.Session.SessionId);
            Assert.Equal(2, stored.Session.Occurrence);
            Assert.Equal("main", stored.ClosureTarget.SessionId);

            Assert.Equal(LifecycleStatus.ExistingFact, offer.History.RecordLifecycle(new LifecycleRequest(grant, Loss("loss-1", new ObservedSession("other", 2)), _setup.Cut()), CancellationToken.None).Status);
            foreach (ObservedSession changed in new[] { null, new ObservedSession("another", 2), new ObservedSession("other", 3) })
            {
                LifecycleAnswer conflict = offer.History.RecordLifecycle(new LifecycleRequest(grant, Loss("loss-1", changed), _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Refused, conflict.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflict.Refusal);
            }
            AssertUnchanged(committed, _setup.HistoryFiles());
        }

        private static LifecycleFact Loss(string identity, ObservedSession session)
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.StopObserved, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, null,
                ExecutionRecordSpecimen.Time(4100), null, null, OwnClosureScope.Session, new ObservedSession("main", 1), session, null, 0);
        }

        private ExecutionRecordOffer Started(string invocation, out ExecutionBinding binding, out WriterGrant grant)
        {
            ExecutionRecordOffer offer = _setup.Compose();
            binding = offer.Activation.BindInvocation(invocation);
            grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, invocation, _setup.Cut()), CancellationToken.None).Status);
            return offer;
        }

        private CommandReference Admit(ExecutionRecordOffer offer, WriterGrant grant, ProtectedCommandMeaning meaning)
        {
            AdmitResult admitted = offer.History.AdmitCommand(new AdmitRequest(grant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            return admitted.Admission.Reference;
        }

        private UncertaintyAnswer MarkUncertain(ExecutionRecordOffer offer, WriterGrant grant, CommandReference command, string attemptId, UncertaintyKind kind)
        {
            return offer.History.RecordCommandUncertainty(new UncertaintyRequest(grant, command, attemptId, kind, null, _setup.Cut()), CancellationToken.None);
        }

        private static LifecycleFact LossNaming(string identity, CommandReference command)
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, command,
                ExecutionRecordSpecimen.Time(4100), null, null, OwnClosureScope.None, null, null, null, 0);
        }

        // [Constraint] the narrow read-only route through the real record: an Admitted verification takes
        //   Uncertain(ProviderLost) with no attempt, issuance or result, read back unchanged by a fresh composition.
        //   The exact retry is Existing, another kind Refused(Conflict), an attempt Refused(Foreign) and a later
        //   completion Refused. Local configuration, a state-changing line, another kind and an attempt are
        //   Refused(Invalid) as before.
        [Fact]
        public void HistoryRecord_RecordsAReadOnlyProviderLost_WithNoIssuance_AndRefusesEveryOtherRoute()
        {
            ExecutionBinding binding;
            WriterGrant grant;
            ExecutionRecordOffer offer = Started("inv-readonly", out binding, out grant);
            CommandReference verify = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-1", 1, CommandIntent.VerifyProperty, WaitIntent.NotAWait));
            CommandReference timeout = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-2", 2, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait));
            CommandReference navigate = Admit(offer, grant, ExecutionRecordSpecimen.Navigate("line-3", 3));

            Assert.Equal(RefusalExplanation.Invalid, MarkUncertain(offer, grant, timeout, null, UncertaintyKind.ProviderLost).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, MarkUncertain(offer, grant, navigate, null, UncertaintyKind.ProviderLost).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, MarkUncertain(offer, grant, verify, null, UncertaintyKind.DeliveryUnconfirmed).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, MarkUncertain(offer, grant, verify, "attempt-1", UncertaintyKind.ProviderLost).Refusal);
            UncertaintyAnswer lost = MarkUncertain(offer, grant, verify, null, UncertaintyKind.ProviderLost);
            Assert.Equal(ResultStatus.Accepted, lost.Status);
            Assert.Equal(CommandStage.Uncertain, lost.Fact.Stage);
            Assert.Equal(UncertaintyKind.ProviderLost, lost.Fact.Uncertainty);
            Assert.Null(lost.Fact.Issuance);
            Assert.Null(lost.Fact.Result);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();

            Assert.Equal(ResultStatus.Existing, MarkUncertain(offer, grant, verify, null, UncertaintyKind.ProviderLost).Status);
            Assert.Equal(RefusalExplanation.Conflict, MarkUncertain(offer, grant, verify, null, UncertaintyKind.DeliveryUnconfirmed).Refusal);
            Assert.Equal(RefusalExplanation.Foreign, MarkUncertain(offer, grant, verify, "attempt-1", UncertaintyKind.ProviderLost).Refusal);
            Assert.Equal(ResultStatus.Refused, offer.History.RecordCommandResult(new ResultRequest(grant, verify, null, ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None).Status);
            AssertUnchanged(committed, _setup.HistoryFiles());

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            CommandFact stored = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == verify.Sequence);
            Assert.Equal(CommandStage.Uncertain, stored.Stage);
            Assert.Equal(UncertaintyKind.ProviderLost, stored.Uncertainty);
            Assert.Null(stored.Issuance);
            Assert.Null(stored.Result);
            Assert.Equal(CommandStage.Admitted, read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == timeout.Sequence).Stage);
        }

        // [Constraint] the election through the real record: the command's own ProviderLost makes NormalEnd
        //   Interrupted with or without a loss recorded before it, while ordinary unknown delivery of an issued line is
        //   Failed. A loss naming the command by its whole reference (also under an alias execution spelling) elects
        //   Interrupted; the same sequence under a foreign execution or a wrong admission, or no Command, is appended
        //   and borrows nothing.
        [Fact]
        public void HistoryRecord_ElectsFromTheCommandsOwnProviderLost_AndKeepsOrdinaryUnknownDeliveryFailed()
        {
            ExecutionBinding binding;
            WriterGrant grant;
            ExecutionRecordOffer offer = Started("inv-election", out binding, out grant);
            CommandReference verify = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-1", 1, CommandIntent.VerifyProperty, WaitIntent.NotAWait));
            Assert.Equal(ResultStatus.Accepted, MarkUncertain(offer, grant, verify, null, UncertaintyKind.ProviderLost).Status);
            foreach (CommandReference unresolved in new[] { null, new CommandReference("other-execution", verify.AdmissionId, verify.Sequence), new CommandReference(verify.ExecutionId, "adm-99", verify.Sequence) })
            {
                LifecycleAnswer appended = offer.History.RecordLifecycle(new LifecycleRequest(grant, LossNaming("loss-" + (unresolved == null ? "none" : unresolved.AdmissionId + unresolved.ExecutionId), unresolved), _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Accepted, appended.Status);
                Assert.Null(appended.Terminal);
            }
            LifecycleAnswer end = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(TerminalOutcome.Interrupted, end.Terminal.Outcome);

            ExecutionBinding ordinaryBinding;
            WriterGrant ordinaryGrant;
            ExecutionRecordOffer ordinary = Started("inv-ordinary", out ordinaryBinding, out ordinaryGrant);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 1);
            CommandReference navigate = Admit(ordinary, ordinaryGrant, meaning);
            Assert.Equal(IssueStatus.FreshIssued, ordinary.Effects.AuthorizeEffect(new IssueRequest(ordinaryGrant, navigate, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(ResultStatus.Accepted, MarkUncertain(ordinary, ordinaryGrant, navigate, "attempt-1", UncertaintyKind.DeliveryUnconfirmed).Status);
            LifecycleAnswer failed = ordinary.History.RecordLifecycle(new LifecycleRequest(ordinaryGrant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(TerminalOutcome.Failed, failed.Terminal.Outcome);

            foreach (string spelling in new[] { null, "upper" })
            {
                ExecutionBinding namedBinding;
                WriterGrant namedGrant;
                ExecutionRecordOffer named = Started("inv-named-" + (spelling ?? "exact"), out namedBinding, out namedGrant);
                CommandReference wait = Admit(named, namedGrant, ExecutionRecordSpecimen.Line("line-1", 1, CommandIntent.WaitCondition, WaitIntent.Neutral));
                Assert.Equal(ResultStatus.Accepted, MarkUncertain(named, namedGrant, wait, null, UncertaintyKind.ProviderLost).Status);
                CommandReference ask = spelling == null ? wait : new CommandReference(wait.ExecutionId.ToUpperInvariant(), wait.AdmissionId, wait.Sequence);
                LifecycleAnswer elected = named.History.RecordLifecycle(new LifecycleRequest(namedGrant, LossNaming("loss-named", ask), _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.Accepted, elected.Status);
                Assert.Equal(TerminalOutcome.Interrupted, elected.Terminal.Outcome);
                Assert.Equal("loss-named", elected.Terminal.Basis.FactId);
            }
        }

        // [Constraint] the narrow pre-issuance route (CommandStages.Complete) through the real record owner: an
        //   Admitted state-changing line whose budget lapsed before issuance commits Completed Failed with no attempt
        //   or issuance, blocks at once (a Blocking Failed elects Failed), retries exactly, and is read back unchanged
        //   by a fresh composition. A claimed success, a reported start, or an issuance that already landed is refused
        //   with nothing committed. The completed line
        //   gains no effect permission: its Blocking Failed elected the terminal in the same revision, so an issue is
        //   Refused(Closed) here. The Completed-stage guard behind that (Refused(Invalid) with an open cut) is not
        //   reachable through the real record, whose classification makes every state-changing line Blocking
        //   (REQ-023); the rule case Complete_RecordsAPreIssuanceFailure_WithNoAttemptOrIssuance_AndGrantsNoEffect
        //   pins it.
        [Fact]
        public void HistoryRecord_CompletesAPreIssuanceFailure_WithNoIssuance_AndRefusesItsNeighbours()
        {
            ExecutionBinding binding;
            WriterGrant grant;
            ExecutionRecordOffer offer = Started("inv-preissue", out binding, out grant);
            CommandReference lapsed = Admit(offer, grant, ExecutionRecordSpecimen.Navigate("line-1", 1));
            CommandReference claimed = Admit(offer, grant, ExecutionRecordSpecimen.Navigate("line-2", 2));
            ProtectedCommandMeaning landedMeaning = ExecutionRecordSpecimen.Navigate("line-3", 3);
            CommandReference landed = Admit(offer, grant, landedMeaning);
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, landed, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(landedMeaning), _setup.Cut()), CancellationToken.None).Status);
            SortedDictionary<string, byte[]> before = _setup.HistoryFiles();

            ResultAnswer success = Complete(offer, grant, claimed, null, new ObjectiveResult(ObjectiveResultKind.Succeeded, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false).Observations));
            ResultAnswer started = Complete(offer, grant, claimed, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, true));
            ResultAnswer afterIssuance = Complete(offer, grant, landed, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false));

            Assert.Equal(RefusalExplanation.Invalid, success.Refusal);
            Assert.Equal(RefusalExplanation.Invalid, started.Refusal);
            Assert.Equal(RefusalExplanation.Foreign, afterIssuance.Refusal);
            AssertUnchanged(before, _setup.HistoryFiles());

            ResultAnswer failed = Complete(offer, grant, lapsed, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false));

            Assert.Equal(ResultStatus.Accepted, failed.Status);
            Assert.Equal(CommandStage.Completed, failed.Receipt.Fact.Stage);
            Assert.Null(failed.Receipt.Fact.Issuance);
            Assert.Equal(ObjectiveResultKind.Failed, failed.Receipt.Fact.Result.Kind);
            Assert.Equal(ContinuationKind.Stop, failed.Receipt.Continuation);
            Assert.True(failed.Receipt.TerminalElected);
            Assert.Equal(TerminalOutcome.Failed, failed.Receipt.Terminal.Outcome);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();
            Assert.Equal(ResultStatus.Existing, Complete(offer, grant, lapsed, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false)).Status);
            Assert.Equal(RefusalExplanation.Conflict, Complete(offer, grant, lapsed, null, ExecutionRecordSpecimen.PreIssuanceFailure(5001, false)).Refusal);
            Assert.Equal(RefusalExplanation.Foreign, Complete(offer, grant, lapsed, "attempt-9", ExecutionRecordSpecimen.PreIssuanceFailure(5000, false)).Refusal);
            IssueResult afterCompletion = offer.Effects.AuthorizeEffect(new IssueRequest(grant, lapsed, "attempt-2", EffectReason.First, null, ExecutionRecordSpecimen.Operation(ExecutionRecordSpecimen.Navigate("line-1", 1)), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.Refused, afterCompletion.Status);
            Assert.Equal(RefusalExplanation.Closed, afterCompletion.Refusal);
            Assert.Null(afterCompletion.Issuance);
            AssertUnchanged(committed, _setup.HistoryFiles());

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            ReadExecutionResult header = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForSummary(), 0, "", read.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, header.Status);
            CommandFact stored = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == lapsed.Sequence);
            Assert.Equal(CommandStage.Completed, stored.Stage);
            Assert.Null(stored.Issuance);
            Assert.Null(stored.Observations);
            Assert.Equal(ObjectiveResultKind.Failed, stored.Result.Kind);
            AssertSameObservations(ExecutionRecordSpecimen.PreIssuanceFailure(5000, false).Observations, stored.Result.Observations);
            Assert.Equal(CommandStage.Admitted, read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == claimed.Sequence).Stage);
            Assert.Equal("attempt-1", read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == landed.Sequence).Issuance.AttemptId);
            Assert.Equal(TerminalOutcome.Failed, header.Page.Summary.Terminal.Outcome);
        }

        // [Constraint] decisions 5 and 6 through the real record and its codec: an issued line's uncertainty and a
        //   read-only line's returned unknown response (CompletionUnobserved, no attempt or issuance) keep their
        //   observations, retry exactly (also from a fresh composition comparing against the decoded record, a null
        //   poll element included) and refuse a changed payload; a read-only line with no returned response is refused
        //   and stays Admitted. A fresh composition reads every observation back unchanged (a missing array still
        //   missing), and a normal end whose only unfinished line is such a read-only unknown elects Failed, not
        //   Interrupted: the kept response claims no loss.
        [Fact]
        public void HistoryRecord_KeepsReturnedObservationsWithUncertainty_AndReadsThemBack_WithoutClaimingLoss()
        {
            ExecutionBinding binding;
            WriterGrant grant;
            ExecutionRecordOffer offer = Started("inv-observed", out binding, out grant);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 1);
            CommandReference navigate = Admit(offer, grant, meaning);
            CommandReference verify = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-2", 2, CommandIntent.VerifyProperty, WaitIntent.NotAWait));
            CommandReference silent = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-3", 3, CommandIntent.VerifyCollection, WaitIntent.NotAWait));
            Assert.Equal(IssueStatus.FreshIssued, offer.Effects.AuthorizeEffect(new IssueRequest(grant, navigate, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);

            UncertaintyAnswer issued = Uncertain(offer, grant, navigate, "attempt-1", UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("issued", 6000));
            UncertaintyAnswer readOnly = Uncertain(offer, grant, verify, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("withdrawn", 7000));
            Assert.Equal(ResultStatus.Accepted, issued.Status);
            Assert.Equal(ResultStatus.Accepted, readOnly.Status);
            Assert.Null(readOnly.Fact.Issuance);
            Assert.Null(readOnly.Fact.Result);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();

            Assert.Equal(ResultStatus.Existing, Uncertain(offer, grant, navigate, "attempt-1", UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("issued", 6000)).Status);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(offer, grant, navigate, "attempt-1", UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("issued", 6001)).Refusal);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(offer, grant, navigate, "attempt-1", UncertaintyKind.CompletionUnobserved, null).Refusal);
            Assert.Equal(ResultStatus.Existing, Uncertain(offer, grant, verify, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("withdrawn", 7000)).Status);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(offer, grant, verify, null, UncertaintyKind.ProviderLost, ExecutionRecordSpecimen.Observations("withdrawn", 7000)).Refusal);
            Assert.Equal(RefusalExplanation.Invalid, Uncertain(offer, grant, silent, null, UncertaintyKind.CompletionUnobserved, null).Refusal);
            ExecutionRecordOffer fresh = _setup.Compose();
            Assert.Equal(ResultStatus.Existing, Uncertain(fresh, grant, navigate, "attempt-1", UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("issued", 6000)).Status);
            Assert.Equal(ResultStatus.Existing, Uncertain(fresh, grant, verify, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("withdrawn", 7000)).Status);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(fresh, grant, verify, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("withdrawn", 7001)).Refusal);
            AssertUnchanged(committed, _setup.HistoryFiles());

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            CommandFact storedIssued = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == navigate.Sequence);
            CommandFact storedReadOnly = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == verify.Sequence);
            CommandFact storedSilent = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == silent.Sequence);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, storedIssued.Uncertainty);
            AssertSameObservations(ExecutionRecordSpecimen.Observations("issued", 6000), storedIssued.Observations);
            Assert.True(storedIssued.Observations.Details.IsDefault);
            Assert.False(storedIssued.Observations.Diagnostics.IsDefault);
            Assert.Equal(CommandStage.Uncertain, storedReadOnly.Stage);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, storedReadOnly.Uncertainty);
            Assert.Null(storedReadOnly.Issuance);
            Assert.Null(storedReadOnly.Result);
            AssertSameObservations(ExecutionRecordSpecimen.Observations("withdrawn", 7000), storedReadOnly.Observations);
            Assert.Equal(CommandStage.Admitted, storedSilent.Stage);
            Assert.Null(storedSilent.Observations);

            ExecutionBinding aloneBinding;
            WriterGrant aloneGrant;
            ExecutionRecordOffer alone = Started("inv-withdrawn", out aloneBinding, out aloneGrant);
            CommandReference wait = Admit(alone, aloneGrant, ExecutionRecordSpecimen.Line("line-1", 1, CommandIntent.WaitCondition, WaitIntent.Neutral));
            Assert.Equal(ResultStatus.Accepted, Uncertain(alone, aloneGrant, wait, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Observations("withdrawn", 7000)).Status);
            LifecycleAnswer end = alone.History.RecordLifecycle(new LifecycleRequest(aloneGrant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 8000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(TerminalOutcome.Failed, end.Terminal.Outcome);
        }

        // [Constraint] CommandObservations.Elapsed through the real record and codec: a returned unknown response with
        //   no closing observation keeps Elapsed absent beside its full diagnostics, provider code, start and flags,
        //   while a measured zero stays a zero; each retries exactly from a fresh composition over the decoded record,
        //   and the other's elapsed is a Conflict, never an equal retry.
        [Fact]
        public void HistoryRecord_KeepsAnUnclosedResponsesAbsentElapsed_DistinctFromAMeasuredZero()
        {
            ExecutionBinding binding;
            WriterGrant grant;
            ExecutionRecordOffer offer = Started("inv-elapsed", out binding, out grant);
            CommandReference unclosed = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-1", 1, CommandIntent.VerifyProperty, WaitIntent.NotAWait));
            CommandReference zero = Admit(offer, grant, ExecutionRecordSpecimen.Line("line-2", 2, CommandIntent.VerifyCollection, WaitIntent.NotAWait));

            Assert.Equal(ResultStatus.Accepted, Uncertain(offer, grant, unclosed, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Returned(9000, false, TimeSpan.Zero)).Status);
            Assert.Equal(ResultStatus.Accepted, Uncertain(offer, grant, zero, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Returned(9100, true, TimeSpan.Zero)).Status);
            SortedDictionary<string, byte[]> committed = _setup.HistoryFiles();

            ExecutionRecordOffer fresh = _setup.Compose();
            Assert.Equal(ResultStatus.Existing, Uncertain(fresh, grant, unclosed, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Returned(9000, false, TimeSpan.Zero)).Status);
            Assert.Equal(ResultStatus.Existing, Uncertain(fresh, grant, zero, null, UncertaintyKind.CompletionUnobserved, ExecutionRecordSpecimen.Returned(9100, true, TimeSpan.Zero)).Status);
            CommandObservations u = ExecutionRecordSpecimen.Returned(9000, false, TimeSpan.Zero);
            var unclosedWithZero = new CommandObservations(u.ProviderCode, u.Details, u.Diagnostics, u.DiagnosticsCollection, u.Polls, u.Session, u.EffectStarted, u.EffectObserved, u.CompletionObserved, TimeSpan.Zero, u.Observed);
            CommandObservations z = ExecutionRecordSpecimen.Returned(9100, true, TimeSpan.Zero);
            var zeroWithAbsent = new CommandObservations(z.ProviderCode, z.Details, z.Diagnostics, z.DiagnosticsCollection, z.Polls, z.Session, z.EffectStarted, z.EffectObserved, z.CompletionObserved, null, z.Observed);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(fresh, grant, unclosed, null, UncertaintyKind.CompletionUnobserved, unclosedWithZero).Refusal);
            Assert.Equal(RefusalExplanation.Conflict, Uncertain(fresh, grant, zero, null, UncertaintyKind.CompletionUnobserved, zeroWithAbsent).Refusal);
            AssertUnchanged(committed, _setup.HistoryFiles());

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            CommandObservations storedUnclosed = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == unclosed.Sequence).Observations;
            CommandObservations storedZero = read.Page.Commands.Items.Single(c => c.Admission.Reference.Sequence == zero.Sequence).Observations;
            Assert.Null(storedUnclosed.Elapsed);
            Assert.Null(storedUnclosed.Observed);
            Assert.Equal("reply-9000", storedUnclosed.ProviderCode);
            Assert.Equal("kept-9000", storedUnclosed.Diagnostics.Single().Message);
            Assert.Equal(3, storedUnclosed.Diagnostics.Single().OmittedBytes);
            Assert.Equal(DiagnosticsCollection.Observed, storedUnclosed.DiagnosticsCollection);
            Assert.Equal(ExecutionRecordSpecimen.Time(9000).ReceiptTick, storedUnclosed.EffectStarted.ReceiptTick);
            Assert.True(storedUnclosed.EffectObserved);
            Assert.True(storedUnclosed.CompletionObserved);
            Assert.Equal(TimeSpan.Zero, storedZero.Elapsed);
            Assert.NotNull(storedZero.Observed);
            AssertSameObservations(ExecutionRecordSpecimen.Returned(9000, false, TimeSpan.Zero), storedUnclosed);
            AssertSameObservations(ExecutionRecordSpecimen.Returned(9100, true, TimeSpan.Zero), storedZero);
        }

        private ResultAnswer Complete(ExecutionRecordOffer offer, WriterGrant grant, CommandReference command, string attemptId, ObjectiveResult result)
        {
            return offer.History.RecordCommandResult(new ResultRequest(grant, command, attemptId, result, _setup.Cut()), CancellationToken.None);
        }

        private UncertaintyAnswer Uncertain(ExecutionRecordOffer offer, WriterGrant grant, CommandReference command, string attemptId, UncertaintyKind kind, CommandObservations observations)
        {
            return offer.History.RecordCommandUncertainty(new UncertaintyRequest(grant, command, attemptId, kind, observations, _setup.Cut()), CancellationToken.None);
        }

        private static void AssertSameObservations(CommandObservations expected, CommandObservations actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.ProviderCode, actual.ProviderCode);
            Assert.Equal(expected.Details.IsDefault, actual.Details.IsDefault);
            Assert.Equal(expected.Details.IsDefault ? 0 : expected.Details.Length, actual.Details.IsDefault ? 0 : actual.Details.Length);
            Assert.Equal(expected.Diagnostics.IsDefault, actual.Diagnostics.IsDefault);
            Assert.Equal(expected.Diagnostics.IsDefault ? 0 : expected.Diagnostics.Length, actual.Diagnostics.IsDefault ? 0 : actual.Diagnostics.Length);
            Assert.Equal(expected.DiagnosticsCollection, actual.DiagnosticsCollection);
            Assert.Equal(expected.Polls.IsDefault, actual.Polls.IsDefault);
            Assert.Equal(expected.Polls.IsDefault ? 0 : expected.Polls.Length, actual.Polls.IsDefault ? 0 : actual.Polls.Length);
            for (int i = 0; !expected.Polls.IsDefault && i < expected.Polls.Length; i++)
            {
                Assert.Equal(expected.Polls[i] == null, actual.Polls[i] == null);
                if (expected.Polls[i] == null) continue;
                Assert.Equal(expected.Polls[i].Index, actual.Polls[i].Index);
                Assert.Equal(expected.Polls[i].Satisfied, actual.Polls[i].Satisfied);
                AssertSameTime(expected.Polls[i].Observed, actual.Polls[i].Observed);
            }
            Assert.Equal(expected.Session == null, actual.Session == null);
            if (expected.Session != null)
            {
                Assert.Equal(expected.Session.SessionId, actual.Session.SessionId);
                Assert.Equal(expected.Session.Occurrence, actual.Session.Occurrence);
            }
            AssertSameTime(expected.EffectStarted, actual.EffectStarted);
            Assert.Equal(expected.EffectObserved, actual.EffectObserved);
            Assert.Equal(expected.CompletionObserved, actual.CompletionObserved);
            Assert.Equal(expected.Elapsed, actual.Elapsed);
            AssertSameTime(expected.Observed, actual.Observed);
        }

        private static void AssertSameTime(Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime expected, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime actual)
        {
            Assert.Equal(expected == null, actual == null);
            if (expected == null) return;
            Assert.Equal(expected.ClockDomain, actual.ClockDomain);
            Assert.Equal(expected.SourceKnown, actual.SourceKnown);
            Assert.Equal(expected.SourceTick, actual.SourceTick);
            Assert.Equal(expected.ReceiptTick, actual.ReceiptTick);
            Assert.Equal(expected.UtcDisposition, actual.UtcDisposition);
            Assert.Equal(expected.UtcBefore, actual.UtcBefore);
            Assert.Equal(expected.UtcAfter, actual.UtcAfter);
            Assert.Equal(expected.Shape, actual.Shape);
            Assert.Equal(expected.Precision, actual.Precision);
        }
    }
}
