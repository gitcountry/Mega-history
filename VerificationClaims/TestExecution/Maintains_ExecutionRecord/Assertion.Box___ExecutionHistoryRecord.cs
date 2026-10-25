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
            UncertaintyAnswer uncertain = offer.History.RecordCommandUncertainty(new UncertaintyRequest(grant, command, "attempt-1", UncertaintyKind.DeliveryUnconfirmed, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, uncertain.Status);
            Assert.Equal(CommandStage.Uncertain, uncertain.Fact.Stage);
            ResultAnswer late = offer.History.RecordCommandResult(new ResultRequest(grant, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Refused, late.Status);
            Assert.Equal(RefusalExplanation.Conflict, late.Refusal);
            LifecycleAnswer end = offer.History.RecordLifecycle(new LifecycleRequest(grant, ExecutionRecordSpecimen.Fact("normal-end", LifecycleFactKind.NormalEnd, ObservedEffect.None, 4000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Accepted, end.Status);
            Assert.Equal(TerminalOutcome.Failed, end.Terminal.Outcome);

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, end.Revision, end.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(CommandStage.Uncertain, read.Snapshot.Commands[0].Stage);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, read.Snapshot.Commands[0].Uncertainty);
            Assert.Null(read.Snapshot.Commands[0].Result);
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

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, failed.Receipt.Revision, failed.Receipt.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Single(read.Snapshot.Commands);
            Assert.Equal(TerminalOutcome.Failed, read.Snapshot.Terminal.Outcome);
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

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, issued.Issuance.IssuedRevision, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(issued.Issuance.IssuedRevision, read.Snapshot.Revision);
            Assert.Equal(CommandStage.Issued, read.Snapshot.Commands[0].Stage);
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
            ReadExecutionResult read = fresh.Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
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
            ReadExecutionResult read = fresh.Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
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
            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, 0, deadline.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(2, read.Snapshot.Terminal.AdmittedThroughSequence);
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
                ReadExecutionResult read = reader.Read.ReadExecution(new ReadExecutionRequest(alias, 0, "", _setup.Cut()), CancellationToken.None);
                Assert.Equal(ReadExecutionStatus.Found, read.Status);
                Assert.Equal(CommandStage.Completed, read.Snapshot.Commands.Single().Stage);
                Assert.Equal(binding.ExecutionId, read.Snapshot.Commands.Single().Admission.Reference.ExecutionId);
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

            Assert.NotEqual(ReadExecutionStatus.Found, offer.Read.ReadExecution(new ReadExecutionRequest(otherActivation, 0, "", _setup.Cut()), CancellationToken.None).Status);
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

            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            LifecycleFact stored = read.Snapshot.Events.Single(e => e.Identity == "loss-1");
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
    }
}
