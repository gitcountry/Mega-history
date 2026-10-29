// ◆ M1 Pair: ExecutionRecord's use of the write authority it receives, with the actual SingleExecutionWriter, the
//   actual decision units and the actual activation, catalog and history stores on one owned root.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionRecordWriteAuthorityPairTest : IDisposable
    {
        private readonly ExecutionRecordPairSetup _setup = new ExecutionRecordPairSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: with
        //   the actual authority and record, an alias spelling is the same holder's tenure, the same real directories
        //   and the same history from a fresh composition, and writes no second fact.
        [Fact]
        public void ExecutionRecord_TreatsAnAliasSpellingAsOneExecution_AcrossTheRealAuthorityAndAFreshComposition()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding binding = record.Activation.BindInvocation("inv-alias");
            var alias = new ExecutionBinding(binding.Root, binding.ExecutionId.ToUpperInvariant(), binding.ActivationId);
            AcquireResult acquired = _setup.Acquire(writer, binding, "live-holder", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, acquired.Status);
            WriterGrant live = acquired.Grant;
            var aliasGrant = new WriterGrant(alias, live.Holder, live.Epoch, live.Fence, live.Purpose);

            AcquireResult again = _setup.Acquire(writer, alias, "live-holder", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Existing, again.Status);
            Assert.Same(live, again.Grant);
            Assert.Equal(AuthorityStanding.Valid, writer.Read.ReadAuthority(new ReadAuthorityRequest(alias, live, _setup.Cut()), CancellationToken.None).Standing);
            Assert.Equal(AuthorityStanding.Valid, writer.Read.ReadAuthority(new ReadAuthorityRequest(binding, aliasGrant, _setup.Cut()), CancellationToken.None).Standing);

            Assert.Equal(ActivateStatus.Accepted, record.Activation.Activate(ExecutionRecordSpecimen.Activation(aliasGrant, "inv-alias", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(aliasGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            var aliasCommand = new CommandReference(alias.ExecutionId, admitted.Admission.Reference.AdmissionId, admitted.Admission.Reference.Sequence);
            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(new IssueRequest(live, aliasCommand, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            ResultRequest resultRequest = new ResultRequest(aliasGrant, aliasCommand, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut());
            ResultAnswer result = record.History.RecordCommandResult(resultRequest, CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, result.Status);
            byte[] log = File.ReadAllBytes(_setup.HistoryFile(binding, "log"));
            byte[] head = File.ReadAllBytes(_setup.HistoryFile(binding, "head"));

            SingleExecutionWriterOffer restartedWriter = _setup.ComposeWriter();
            ExecutionRecordOffer restarted = _setup.ComposeRecord(restartedWriter);
            ReadExecutionResult read = _setup.Read(restarted.Read, alias, ExecutionReadSelection.ForSummary(), result.Receipt.Revision, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(binding.ExecutionId, read.Page.Summary.Activation.Binding.ExecutionId);
            Assert.Equal(ResultStatus.Existing, record.History.RecordCommandResult(resultRequest, CancellationToken.None).Status);
            Assert.Equal(log, File.ReadAllBytes(_setup.HistoryFile(binding, "log")));
            Assert.Equal(head, File.ReadAllBytes(_setup.HistoryFile(binding, "head")));
            Assert.Equal(new[] { ".catalog", binding.ExecutionId }, Directory.GetDirectories(_setup.RootPath).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, aliasGrant).Status);
            Assert.Equal(AdmitStatus.StaleAuthority, record.History.AdmitCommand(new AdmitRequest(aliasGrant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3500), _setup.Cut()), CancellationToken.None).Status);
        }


        // [Constraint] REQ-034/010/042: activate, write a line and read it under a real Live grant; after the real
        //   release a fresh writer and record (new instances, same durable root, nothing carried in memory) read the
        //   same revision; the ended Live grant is refused StaleAuthority by both compositions and commits nothing; a
        //   real Recovery grant above the live epoch elects Interrupted and closes recording; a third fresh composition
        //   reads that settled history.
        [Fact]
        public void ExecutionRecord_ReadsTheSameHistoryAfterRestart_AndRefusesTheEndedLiveGrant()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding binding = record.Activation.BindInvocation("inv-1");
            AcquireResult acquired = _setup.Acquire(writer, binding, "live-holder", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, acquired.Status);
            WriterGrant live = acquired.Grant;
            Assert.Equal(ActivateStatus.Accepted, record.Activation.Activate(ExecutionRecordSpecimen.Activation(live, "inv-1", _setup.Cut()), CancellationToken.None).Status);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            CommandReference command = admitted.Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(new IssueRequest(live, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            ResultAnswer result = record.History.RecordCommandResult(new ResultRequest(live, command, "attempt-1", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, result.Status);
            long written = result.Receipt.Revision;
            ReadExecutionResult before = _setup.Read(record.Read, binding, ExecutionReadSelection.ForSummary(), written, "");
            Assert.Equal(ReadExecutionStatus.Ready, before.Status);
            Assert.Equal(written, before.Page.Pin.Revision);

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live).Status);
            Assert.Equal(AdmitStatus.StaleAuthority, record.History.AdmitCommand(new AdmitRequest(live, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3500), _setup.Cut()), CancellationToken.None).Status);

            SingleExecutionWriterOffer restartedWriter = _setup.ComposeWriter();
            ExecutionRecordOffer restarted = _setup.ComposeRecord(restartedWriter);
            ReadExecutionResult after = _setup.Read(restarted.Read, binding, ExecutionReadSelection.ForCommands(), written, "");
            Assert.Equal(ReadExecutionStatus.Ready, after.Status);
            Assert.Equal(ExecutionPageEnd.Complete, after.Page.Commands.End);
            Assert.Equal(written, after.Page.Pin.Revision);
            Assert.Single(after.Page.Commands.Items);
            Assert.Equal(CommandStage.Completed, after.Page.Commands.Items[0].Stage);
            Assert.Equal("attempt-1", after.Page.Commands.Items[0].Issuance.AttemptId);
            Assert.Equal(ObjectiveResultKind.Succeeded, after.Page.Commands.Items[0].Result.Kind);
            Assert.Equal(TenureStanding.Ended, restartedWriter.Read.ReadTenure(new ReadTenureRequest(binding, live.Epoch, _setup.Cut()), CancellationToken.None).Standing);
            Assert.Equal(AdmitStatus.StaleAuthority, restarted.History.AdmitCommand(new AdmitRequest(live, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3600), _setup.Cut()), CancellationToken.None).Status);

            AcquireResult recovered = _setup.Acquire(restartedWriter, binding, "recovery-holder", GrantPurpose.Recovery);
            Assert.Equal(AcquireStatus.Acquired, recovered.Status);
            WriterGrant recovery = recovered.Grant;
            Assert.True(recovery.Epoch > live.Epoch);
            BoundaryLossAnswer elected = restarted.Recovery.RecordBoundaryLoss(new BoundaryLossRequest(recovery, ExecutionRecordSpecimen.Time(9000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(BoundaryLossStatus.Elected, elected.Status);
            Assert.Equal(TerminalOutcome.Interrupted, elected.Terminal.Outcome);
            CloseRecordingAnswer closed = restarted.Recovery.CloseCommandRecording(new CloseRecordingRequest(recovery, ExecutionRecordSpecimen.Time(9100), _setup.Cut()), CancellationToken.None);
            Assert.Equal(CloseRecordingStatus.Closed, closed.Status);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(restartedWriter, recovery).Status);

            ReadExecutionResult settled = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), closed.Closure.Revision, elected.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, settled.Status);
            Assert.Equal(ExecutionPageEnd.Complete, settled.Page.Commands.End);
            ReadExecutionResult settledHeader = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForSummary(), closed.Closure.Revision, elected.Terminal.Identity, settled.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, settledHeader.Status);
            Assert.Equal(closed.Closure.Revision, settled.Page.Pin.Revision);
            Assert.Equal(TerminalOutcome.Interrupted, settledHeader.Page.Summary.Terminal.Outcome);
            ReadExecutionResult events = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding,
                ExecutionReadSelection.ForLifecycle(null), closed.Closure.Revision, elected.Terminal.Identity, settled.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, events.Status);
            Assert.Equal(ExecutionPageEnd.Complete, events.Page.Lifecycle.End);
            LifecycleFact ended = events.Page.Lifecycle.Items.Single(e => e.Observation == BoundaryObservationKind.LiveAuthorityEnded);
            Assert.Equal(live.Epoch, ended.AuthorityEnd.OriginalEpoch);
            Assert.Equal(recovery.Epoch, ended.AuthorityEnd.SupersedingEpoch);
            Assert.Single(settled.Page.Commands.Items);
        }

        // [Constraint] 244 lost reply, landed (PRODUCT invariant 7): the issuance's real rename lands, and the logical
        //   cut lapses at the committer's first elapsed reading after it, so the first answer is Uncertain, no
        //   effect permission. The exact retry by the same participant reads back head r with the remembered digest
        //   and answers FreshIssued once, the only permission; it neither re-decides nor appends. A further retry is
        //   UncertainIssued. The durable record holds one issuance at revision r.
        [Fact]
        public void AuthorizeEffect_SettlesALandedLostReplyOnce_ForTheSameParticipant()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding binding = record.Activation.BindInvocation("inv-1");
            WriterGrant live = Live(writer, record, binding);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            var issue = new Func<IssueResult>(() => record.Effects.AuthorizeEffect(new IssueRequest(live, admitted.Admission.Reference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None));
            int freshPermissions = 0;

            _setup.Clock.ArmLapseAfterPublication(_setup.HistoryFile(binding, "head.tmp"), TimeSpan.FromMinutes(5));
            IssueResult first = issue();
            Assert.Equal(IssueStatus.Uncertain, first.Status);
            Assert.Equal(1, _setup.Clock.Lapses);
            byte[] landed = File.ReadAllBytes(_setup.HistoryFile(binding, "head"));
            long logLength = new FileInfo(_setup.HistoryFile(binding, "log")).Length;
            ReadExecutionResult visible = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, visible.Status);
            Assert.Equal(ExecutionPageEnd.Complete, visible.Page.Commands.End);
            Assert.Equal(CommandStage.Issued, visible.Page.Commands.Items[0].Stage);
            long issuedRevision = visible.Page.Pin.Revision;
            Assert.Equal(admitted.Admission.Reference.Sequence, visible.Page.Commands.Items[0].Admission.Reference.Sequence);

            IssueResult settled = issue();
            if (settled.Status == IssueStatus.FreshIssued) freshPermissions++;
            Assert.Equal(IssueStatus.FreshIssued, settled.Status);
            Assert.Equal(issuedRevision, settled.Issuance.IssuedRevision);
            IssueResult again = issue();
            if (again.Status == IssueStatus.FreshIssued) freshPermissions++;
            Assert.Equal(IssueStatus.UncertainIssued, again.Status);
            Assert.Equal(1, freshPermissions);
            Assert.True(landed.SequenceEqual(File.ReadAllBytes(_setup.HistoryFile(binding, "head"))), "the settlement re-published the head");
            Assert.Equal(logLength, new FileInfo(_setup.HistoryFile(binding, "log")).Length);

            ReadExecutionResult read = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), issuedRevision, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Equal(issuedRevision, read.Page.Pin.Revision);
            Assert.Single(read.Page.Commands.Items);
            Assert.Equal("attempt-1", read.Page.Commands.Items[0].Issuance.AttemptId);
            Assert.Equal(issuedRevision, read.Page.Commands.Items[0].Issuance.IssuedRevision);
        }

        // [Constraint] 244 lost reply, landed, then a restart: the first participant's answer was Uncertain, no
        //   effect permission; after the real release a fresh writer and record (no memory of the unsettled commit)
        //   under a new real Live grant read head r and answer the exact retry UncertainIssued with the recorded
        //   issuance, never FreshIssued; nothing is appended and no second effect permission is ever given.
        [Fact]
        public void AuthorizeEffect_NeverReissuesALandedLostReply_AfterRestartOnAFreshParticipant()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding binding = record.Activation.BindInvocation("inv-1");
            WriterGrant live = Live(writer, record, binding);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            _setup.Clock.ArmLapseAfterPublication(_setup.HistoryFile(binding, "head.tmp"), TimeSpan.FromMinutes(5));
            Assert.Equal(IssueStatus.Uncertain, record.Effects.AuthorizeEffect(new IssueRequest(live, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(1, _setup.Clock.Lapses);
            byte[] landed = File.ReadAllBytes(_setup.HistoryFile(binding, "head"));
            long logLength = new FileInfo(_setup.HistoryFile(binding, "log")).Length;
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live).Status);

            SingleExecutionWriterOffer freshWriter = _setup.ComposeWriter();
            ExecutionRecordOffer fresh = _setup.ComposeRecord(freshWriter);
            AcquireResult again = _setup.Acquire(freshWriter, binding, "live-holder-2", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, again.Status);
            Assert.True(again.Grant.Epoch > live.Epoch);
            IssueResult retry = fresh.Effects.AuthorizeEffect(new IssueRequest(again.Grant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.UncertainIssued, retry.Status);
            Assert.Equal("attempt-1", retry.Existing.Issuance.AttemptId);
            Assert.True(landed.SequenceEqual(File.ReadAllBytes(_setup.HistoryFile(binding, "head"))), "the retry re-published the head");
            Assert.Equal(logLength, new FileInfo(_setup.HistoryFile(binding, "log")).Length);
            ReadExecutionResult read = _setup.Read(fresh.Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Single(read.Page.Commands.Items);
            Assert.Equal(CommandStage.Issued, read.Page.Commands.Items[0].Stage);
            Assert.Equal(read.Page.Pin.Revision, read.Page.Commands.Items[0].Issuance.IssuedRevision);
        }

        // [Constraint] 244 C6 returning false with the temporary head still present: established as not committed. A
        //   real holder of the head without delete sharing makes the real rename fail with the cut open; the store's
        //   read-back finds head r-1 and the answer is Unavailable, never Committed or Uncertain, no permission. After
        //   the holder closes, the exact retry decides again, truncates the unpublished bytes and commits once.
        [Fact]
        public void AuthorizeEffect_AnswersUnavailableForARenameThatDidNotLand_ThenCommitsOnceOnRetry()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding binding = record.Activation.BindInvocation("inv-1");
            WriterGrant live = Live(writer, record, binding);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            var issue = new Func<IssueResult>(() => record.Effects.AuthorizeEffect(new IssueRequest(live, admitted.Admission.Reference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None));
            string head = _setup.HistoryFile(binding, "head");
            byte[] prior = File.ReadAllBytes(head);
            long publishedLength = new FileInfo(_setup.HistoryFile(binding, "log")).Length;
            int freshPermissions = 0;

            IssueResult refused;
            using (new FileStream(head, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Write)) refused = issue();
            Assert.Equal(IssueStatus.Unavailable, refused.Status);
            Assert.True(prior.SequenceEqual(File.ReadAllBytes(head)), "the head changed although the rename failed");
            Assert.True(File.Exists(_setup.HistoryFile(binding, "head.tmp")), "the temporary head is gone, so the failure is not established");
            long unpublished = new FileInfo(_setup.HistoryFile(binding, "log")).Length;
            Assert.True(unpublished > publishedLength, "the refused commit appended nothing past the published end");
            ReadExecutionResult before = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, before.Status);
            Assert.Equal(ExecutionPageEnd.Complete, before.Page.Commands.End);
            Assert.Equal(admitted.Admission.Revision, before.Page.Pin.Revision);
            Assert.Equal(CommandStage.Admitted, before.Page.Commands.Items[0].Stage);

            IssueResult committed = issue();
            if (committed.Status == IssueStatus.FreshIssued) freshPermissions++;
            Assert.Equal(IssueStatus.FreshIssued, committed.Status);
            Assert.Equal(admitted.Admission.Revision + 1, committed.Issuance.IssuedRevision);
            Assert.Equal(1, freshPermissions);
            Assert.Equal(unpublished, new FileInfo(_setup.HistoryFile(binding, "log")).Length);
            ReadExecutionResult after = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), committed.Issuance.IssuedRevision, "");
            Assert.Equal(ReadExecutionStatus.Ready, after.Status);
            Assert.Equal(ExecutionPageEnd.Complete, after.Page.Commands.End);
            Assert.Equal(committed.Issuance.IssuedRevision, after.Page.Pin.Revision);
            Assert.Single(after.Page.Commands.Items);
            Assert.Equal(CommandStage.Issued, after.Page.Commands.Items[0].Stage);
        }

        // [Constraint] REQ-034 / 244: the record's commit holds a real admitted tail across a real stalled native open
        //   of its log under that tail (a file-open oplock released only by the case; real-time watchdogs). Release of
        //   that writer answers Owed with one acting tail and closes admission; another execution under the same real
        //   authority keeps committing; the stalled commit completes once the stall ends. The real authority then
        //   answers Closed to a tail for the closing grant, and the record answers StaleAuthority without writing,
        //   before and after the second release, which answers Released.
        [Fact]
        public void Release_WaitsForTheAdmittedNativeTail_WhileAnotherExecutionProgresses_ThenRefusesTheClosedAuthority()
        {
            TimeSpan watchdog = TimeSpan.FromSeconds(20);
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            using (var delivery = new AdmissionDeliveryTail(writer.WriteTail))
            {
                // [Constraint] two simultaneous writer calls require both worst-case decode/derived reservations.
                //   This explicit fixture allowance is not a shipping profile or a measured process peak.
                ExecutionRecordOffer record = _setup.ComposeRecord(delivery, 256L * 1024 * 1024);
                ExecutionBinding stalledExecution = record.Activation.BindInvocation("inv-1");
                ExecutionBinding otherExecution = record.Activation.BindInvocation("inv-2");
                WriterGrant stalledGrant = Live(writer, record, stalledExecution, "inv-1");
                WriterGrant otherGrant = Live(writer, record, otherExecution, "inv-2");
                ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
                AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(stalledGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, admitted.Status);

                Task<IssueResult> stalled = null;
                AdmitResult progressed;
                delivery.ArmOplockAfterNextAdmission(_setup.HistoryFile(stalledExecution, "log"));
                Exception primary = null;
                try
                {
                    stalled = Task.Run(() => record.Effects.AuthorizeEffect(new IssueRequest(stalledGrant, admitted.Admission.Reference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None));
                    Assert.True(delivery.WaitOplockBreak(watchdog), "the commit's open of its log never reached the held file");
                    ReleaseResult owed = _setup.Release(writer, stalledGrant);
                    Assert.Equal(AuthorityReleaseStatus.Owed, owed.Status);
                    Assert.Equal(1, owed.Acting);
                    progressed = record.History.AdmitCommand(new AdmitRequest(otherGrant, ExecutionRecordSpecimen.Navigate("other-1", 3), ExecutionRecordSpecimen.Time(2100), _setup.Cut()), CancellationToken.None);
                    Assert.Equal(AdmitStatus.Accepted, progressed.Status);
                    Assert.False(stalled.IsCompleted, "the stalled commit returned while its native open was held");
                    delivery.CloseOplock();
                    Assert.True(stalled.Wait(watchdog), "the stalled commit did not return after the stall ended");
                }
                catch (Exception failure) { primary = failure; throw; }
                finally
                {
                    delivery.CloseOplock();
                    JoinIssue(stalled, watchdog, primary);
                }
                Assert.Equal(IssueStatus.FreshIssued, stalled.Result.Status);

                IWriteTail tail;
                Assert.Equal(BeginTailStatus.Closed, writer.WriteTail.BeginTail(new BeginTailRequest(stalledGrant), out tail));
                Assert.Null(tail);
                long revision = stalled.Result.Issuance.IssuedRevision;
                Assert.Equal(AdmitStatus.StaleAuthority, record.History.AdmitCommand(new AdmitRequest(stalledGrant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3000), _setup.Cut()), CancellationToken.None).Status);
                Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, stalledGrant).Status);
                Assert.Equal(BeginTailStatus.Closed, writer.WriteTail.BeginTail(new BeginTailRequest(stalledGrant), out tail));
                Assert.Equal(AdmitStatus.StaleAuthority, record.History.AdmitCommand(new AdmitRequest(stalledGrant, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3100), _setup.Cut()), CancellationToken.None).Status);

                ReadExecutionResult read = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, stalledExecution, ExecutionReadSelection.ForCommands(), revision, "");
                Assert.Equal(ReadExecutionStatus.Ready, read.Status);
                Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
                Assert.Equal(revision, read.Page.Pin.Revision);
                Assert.Single(read.Page.Commands.Items);
                Assert.Equal(CommandStage.Issued, read.Page.Commands.Items[0].Stage);
                Assert.Equal(ReadExecutionStatus.Ready, _setup.Read(record.Read, otherExecution, ExecutionReadSelection.ForSummary(), progressed.Admission.Revision, "").Status);
            }
        }

        // [Constraint] 248 case 1: a landed lost reply leaves this record instance remembering an own unsettled
        //   issuance; once the real authority has released the Live grant, the exact retry with that ended grant and a
        //   fresh cut is refused StaleAuthority by the real admission, never FreshIssued, and nothing is appended.
        [Fact]
        public void AuthorizeEffect_NeverPermitsTheOwnSettlement_WithTheEndedGrant_OnTheSameInstance()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, lost.Grant).Status);

            IssueResult retry = record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.StaleAuthority, retry.Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] 248 case 2: while the original Live grant is current, a copy with its holder, epoch, fence or
        //   purpose changed (binding, command and attempt kept) is refused by the real authority and never yields
        //   FreshIssued; it reads the recorded issuance as UncertainIssued, and neither it nor an unrelated attempt
        //   consumes the holder's pending settlement: the original grant's exact retry is then FreshIssued once,
        //   then UncertainIssued, with nothing appended.
        [Fact]
        public void AuthorizeEffect_NeverPermitsTheOwnSettlement_ToAChangedGrant_AndKeepsItForTheOriginal()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            WriterGrant g = lost.Grant;
            var changed = new[]
            {
                new WriterGrant(g.Binding, g.Holder + "-other", g.Epoch, g.Fence, g.Purpose),
                new WriterGrant(g.Binding, g.Holder, g.Epoch + 1, g.Fence, g.Purpose),
                new WriterGrant(g.Binding, g.Holder, g.Epoch, g.Fence + "-other", g.Purpose),
                new WriterGrant(g.Binding, g.Holder, g.Epoch, g.Fence, GrantPurpose.Recovery),
            };
            foreach (WriterGrant presented in changed)
            {
                IWriteTail tail;
                Assert.Equal(BeginTailStatus.Stale, writer.WriteTail.BeginTail(new BeginTailRequest(presented), out tail));
                IssueResult forged = record.Effects.AuthorizeEffect(lost.Request(presented, _setup.Cut()), CancellationToken.None);
                Assert.Equal(IssueStatus.UncertainIssued, forged.Status);
            }
            lost.AssertNothingAppended();
            IssueResult unrelated = record.Effects.AuthorizeEffect(new IssueRequest(g, lost.Command, "attempt-2", EffectReason.First, null, ExecutionRecordSpecimen.Operation(lost.Meaning), _setup.Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.Refused, unrelated.Status);
            Assert.Equal(RefusalExplanation.Invalid, unrelated.Refusal);

            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(lost.Request(g, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(g, _setup.Cut()), CancellationToken.None).Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] 248 case 3: after the original grant ends, a different valid tenure acquired from the same real
        //   authority, Live or Recovery, is not the original pending permission: on the SAME record instance, which
        //   still remembers the unsettled issuance, the exact retry reads it as UncertainIssued, never FreshIssued.
        [Fact]
        public void AuthorizeEffect_NeverPermitsTheOwnSettlement_ToALaterTenure_OnTheSameInstance()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, lost.Grant).Status);

            AcquireResult later = _setup.Acquire(writer, lost.Binding, "live-holder-later", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, later.Status);
            Assert.True(later.Grant.Epoch > lost.Grant.Epoch);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(later.Grant, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, later.Grant).Status);

            AcquireResult recovery = _setup.Acquire(writer, lost.Binding, "recovery-holder", GrantPurpose.Recovery);
            Assert.Equal(AcquireStatus.Acquired, recovery.Status);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(recovery.Grant, _setup.Cut()), CancellationToken.None).Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] 248 case 5 (real participants): the exact retry's read-back of the head is stalled by a real
        //   file-open oplock while its cut lapses (logical time moved during the stall; real-time watchdogs); the
        //   settlement decision after the load uses that original cut, so the answer is Expired, never FreshIssued,
        //   and the pending settlement survives: a later healthy exact retry is FreshIssued once, then UncertainIssued.
        [Fact]
        public void AuthorizeEffect_DecidesTheOwnSettlementAtTheOriginalCut_WhenItLapsesDuringTheReadBack()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            Task<IssueResult> stalled;
            using (FileOpenOplock oplock = FileOpenOplock.Open(_setup.HistoryFile(lost.Binding, "head")))
            {
                stalled = Task.Run(() => record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None));
                Assert.True(oplock.WaitBreak(Watchdog), "the retry's read-back never reached the held head");
                _setup.Clock.Advance(TimeSpan.FromMinutes(1));
                oplock.Close();
                Assert.True(stalled.Wait(Watchdog), "the retry did not return after the stall ended");
            }
            Assert.Equal(IssueStatus.Expired, stalled.Result.Status);
            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] 248 case 5, withdrawal: the same stalled read-back, with the call's cancellation withdrawn
        //   during the stall: Cancelled, never FreshIssued; the later healthy exact retry is FreshIssued once.
        [Fact]
        public void AuthorizeEffect_DecidesTheOwnSettlementWithTheOriginalCancellation_WhenWithdrawnDuringTheReadBack()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            Task<IssueResult> stalled;
            using (var withdrawal = new CancellationTokenSource())
            using (FileOpenOplock oplock = FileOpenOplock.Open(_setup.HistoryFile(lost.Binding, "head")))
            {
                CancellationToken token = withdrawal.Token;
                stalled = Task.Run(() => record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), token));
                Assert.True(oplock.WaitBreak(Watchdog), "the retry's read-back never reached the held head");
                withdrawal.Cancel();
                oplock.Close();
                Assert.True(stalled.Wait(Watchdog), "the retry did not return after the stall ended");
            }
            Assert.Equal(IssueStatus.Cancelled, stalled.Result.Status);
            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] 248 case 5, after admission (controlled delivery at the real admission boundary): the exact
        //   retry's presented grant is admitted by the real writer tail, and the original cut then lapses before the
        //   answer. The settlement answers Expired and keeps the entry; the still-current holder's healthy exact retry
        //   is FreshIssued once, then UncertainIssued; nothing is appended.
        [Fact]
        public void AuthorizeEffect_KeepsTheOwnSettlement_WhenTheCutLapsesAfterTheRealAdmission()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            var delivery = new AdmissionDeliveryTail(writer.WriteTail);
            ExecutionRecordOffer record = _setup.ComposeRecord(delivery);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            delivery.ArmAfterNextAdmission(() => _setup.Clock.Advance(TimeSpan.FromMinutes(1)));

            Assert.Equal(IssueStatus.Expired, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(IssueStatus.FreshIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(IssueStatus.UncertainIssued, record.Effects.AuthorizeEffect(lost.Request(lost.Grant, _setup.Cut()), CancellationToken.None).Status);
            lost.AssertNothingAppended();
        }

        // [Constraint] the narrow pre-issuance route's causal guard (CommandStages.Complete, decided from the committed
        //   stage) through the real committer, store, decision units and authority (the committer's unit cases run
        //   without the decision units, MEGA003). After a lost issuance reply whose publication landed after the cut
        //   lapsed (Uncertain, no permission), a pre-issuance Failed with a null attempt is never completed. While the
        //   head is unreadable it is Unavailable; once readable, the committed Issued stage refuses it as Foreign.
        //   Nothing is appended either way. The permission-free execution read then shows the original attempt issued,
        //   and the result under that attempt is Accepted.
        [Fact]
        public void PreIssuanceFailure_AfterALandedLostIssuance_IsNeverCompleted_AndTheIssuedAttemptCompletes()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            LostReply lost = LandLostReply(writer, record, "inv-1");
            var noIssuance = new ResultRequest(lost.Grant, lost.Command, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false), _setup.Cut());

            ResultAnswer unreadable;
            using (new FileStream(_setup.HistoryFile(lost.Binding, "head"), FileMode.Open, FileAccess.Read, FileShare.None)) unreadable = record.History.RecordCommandResult(noIssuance, CancellationToken.None);
            Assert.Equal(ResultStatus.Unavailable, unreadable.Status);
            Assert.Null(unreadable.Receipt);
            lost.AssertNothingAppended();
            ResultAnswer refused = record.History.RecordCommandResult(noIssuance, CancellationToken.None);
            Assert.Equal(ResultStatus.Refused, refused.Status);
            Assert.Equal(RefusalExplanation.Foreign, refused.Refusal);
            lost.AssertNothingAppended();

            ReadExecutionResult read = _setup.Read(record.Read, lost.Binding, ExecutionReadSelection.ForCommands(), 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            CommandFact issued = read.Page.Commands.Items.Single();
            Assert.Equal(CommandStage.Issued, issued.Stage);
            Assert.Equal(lost.Command.AdmissionId, issued.Admission.Reference.AdmissionId);
            Assert.Equal(lost.Command.Sequence, issued.Admission.Reference.Sequence);
            Assert.Equal("attempt-1", issued.Issuance.AttemptId);
            lost.AssertNothingAppended();

            ResultAnswer completed = record.History.RecordCommandResult(new ResultRequest(lost.Grant, lost.Command, "attempt-1", ExecutionRecordSpecimen.PreIssuanceFailure(5000, false), _setup.Cut()), CancellationToken.None);
            Assert.Equal(ResultStatus.Accepted, completed.Status);
            Assert.Equal(CommandStage.Completed, completed.Receipt.Fact.Stage);
            Assert.Equal("attempt-1", completed.Receipt.Fact.Issuance.AttemptId);
            Assert.Equal(ObjectiveResultKind.Failed, completed.Receipt.Fact.Result.Kind);
        }

        // [Constraint] the same guard when the issuance did not land. The issuing commit's rename meets the head held
        //   by a real handle without sharing, and its read-back cannot read that head, so the store ends unestablished:
        //   Uncertain, no permission, the head unchanged. While the head stays unreadable, a pre-issuance Failed with a
        //   null attempt is Unavailable and completes nothing. Once it is readable, the committed stage is still
        //   Admitted and the unsettled issuance is known not to have landed, so the narrow route completes Failed with
        //   no issuance. That Blocking Failed elects the terminal, so a later issue of the original attempt is
        //   Refused(Closed), never FreshIssued, and a fresh composition reads no issuance.
        [Fact]
        public void PreIssuanceFailure_AfterAnUnestablishedIssuanceThatDidNotLand_CompletesWithNoIssuance()
        {
            SingleExecutionWriterOffer writer = _setup.ComposeWriter();
            using (var delivery = new AdmissionDeliveryTail(writer.WriteTail))
            {
                ExecutionRecordOffer record = _setup.ComposeRecord(delivery);
                ExecutionBinding binding = record.Activation.BindInvocation("inv-1");
                WriterGrant live = Live(writer, record, binding);
                ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
                AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, admitted.Status);
                var lost = new LostReply(_setup, binding, live, admitted.Admission.Reference, meaning);
                string head = _setup.HistoryFile(binding, "head");
                byte[] prior = File.ReadAllBytes(head);
                var noIssuance = new ResultRequest(live, lost.Command, null, ExecutionRecordSpecimen.PreIssuanceFailure(5000, false), _setup.Cut());

                IssueResult unestablished;
                ResultAnswer unreadable;
                FileStream holder = null;
                try
                {
                    delivery.ArmOplockAfterNextAdmission(_setup.HistoryFile(binding, "log"));
                    Task<IssueResult> issuing = null;
                    Exception primary = null;
                    try
                    {
                        issuing = Task.Run(() => record.Effects.AuthorizeEffect(lost.Request(live, _setup.Cut()), CancellationToken.None));
                        Assert.True(delivery.WaitOplockBreak(Watchdog), "the issuing commit never opened its log");
                        holder = new FileStream(head, FileMode.Open, FileAccess.Read, FileShare.None);
                        delivery.CloseOplock();
                        Assert.True(issuing.Wait(Watchdog), "the issuing commit did not return");
                        unestablished = issuing.Result;
                    }
                    catch (Exception failure) { primary = failure; throw; }
                    finally
                    {
                        delivery.CloseOplock();
                        JoinIssue(issuing, Watchdog, primary);
                    }
                    unreadable = record.History.RecordCommandResult(noIssuance, CancellationToken.None);
                }
                finally
                {
                    if (holder != null) holder.Dispose();
                }
                Assert.Equal(IssueStatus.Uncertain, unestablished.Status);
                Assert.Null(unestablished.Issuance);
                Assert.True(File.Exists(_setup.HistoryFile(binding, "head.tmp")), "the rename did not fail, so nothing was unestablished");
                Assert.Equal(ResultStatus.Unavailable, unreadable.Status);
                Assert.Null(unreadable.Receipt);
                Assert.True(prior.SequenceEqual(File.ReadAllBytes(head)), "the issuance's head was published");

                ResultAnswer failed = record.History.RecordCommandResult(noIssuance, CancellationToken.None);
                Assert.Equal(ResultStatus.Accepted, failed.Status);
                Assert.Equal(CommandStage.Completed, failed.Receipt.Fact.Stage);
                Assert.Null(failed.Receipt.Fact.Issuance);
                Assert.Equal(ObjectiveResultKind.Failed, failed.Receipt.Fact.Result.Kind);
                Assert.True(failed.Receipt.TerminalElected);
                IssueResult later = record.Effects.AuthorizeEffect(lost.Request(live, _setup.Cut()), CancellationToken.None);
                Assert.Equal(IssueStatus.Refused, later.Status);
                Assert.Equal(RefusalExplanation.Closed, later.Refusal);

                ReadExecutionResult read = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForCommands(), 0, "");
                Assert.Equal(ReadExecutionStatus.Ready, read.Status);
                Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
                ReadExecutionResult readHeader = _setup.Read(_setup.ComposeRecord(_setup.ComposeWriter()).Read, binding, ExecutionReadSelection.ForSummary(), 0, "", read.Page.Pin);
                Assert.Equal(ReadExecutionStatus.Ready, readHeader.Status);
                CommandFact stored = read.Page.Commands.Items.Single();
                Assert.Equal(CommandStage.Completed, stored.Stage);
                Assert.Null(stored.Issuance);
                Assert.Equal(TerminalOutcome.Failed, readHeader.Page.Summary.Terminal.Outcome);
            }
        }

        private static void JoinIssue(Task<IssueResult> task, TimeSpan watchdog, Exception primary)
        {
            if (task == null) return;
            try
            {
                if (!task.Wait(watchdog)) throw new InvalidOperationException("owned issue task did not join after its oplock closed");
            }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException("owned issue cleanup failed beside the original assertion", primary, cleanup);
                throw;
            }
        }

        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);

        // [Constraint] a real landed lost reply on this record instance: activate under a real Live grant, admit one
        //   line, and issue it with the clock armed to lapse just after the real rename lands (answer Uncertain); the
        //   landed head and log length are captured for the no-append oracle.
        private LostReply LandLostReply(SingleExecutionWriterOffer writer, ExecutionRecordOffer record, string invocation)
        {
            ExecutionBinding binding = record.Activation.BindInvocation(invocation);
            WriterGrant live = Live(writer, record, binding, invocation);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(live, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            var lost = new LostReply(_setup, binding, live, admitted.Admission.Reference, meaning);
            _setup.Clock.ArmLapseAfterPublication(_setup.HistoryFile(binding, "head.tmp"), TimeSpan.FromMinutes(5));
            Assert.Equal(IssueStatus.Uncertain, record.Effects.AuthorizeEffect(lost.Request(live, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(1, _setup.Clock.Lapses);
            lost.CaptureLanded();
            return lost;
        }

        private sealed class LostReply
        {
            private readonly ExecutionRecordPairSetup _setup;
            private byte[] _head;
            private long _log;

            internal LostReply(ExecutionRecordPairSetup setup, ExecutionBinding binding, WriterGrant grant, CommandReference command, ProtectedCommandMeaning meaning)
            {
                _setup = setup;
                Binding = binding;
                Grant = grant;
                Command = command;
                Meaning = meaning;
            }

            internal ExecutionBinding Binding { get; }
            internal WriterGrant Grant { get; }
            internal CommandReference Command { get; }
            internal ProtectedCommandMeaning Meaning { get; }

            internal IssueRequest Request(WriterGrant grant, Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut)
            {
                return new IssueRequest(grant, Command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(Meaning), cut);
            }

            internal void CaptureLanded()
            {
                _head = File.ReadAllBytes(_setup.HistoryFile(Binding, "head"));
                _log = new FileInfo(_setup.HistoryFile(Binding, "log")).Length;
            }

            internal void AssertNothingAppended()
            {
                Assert.True(_head.SequenceEqual(File.ReadAllBytes(_setup.HistoryFile(Binding, "head"))), "the head was re-published");
                Assert.Equal(_log, new FileInfo(_setup.HistoryFile(Binding, "log")).Length);
            }
        }

        private WriterGrant Live(SingleExecutionWriterOffer writer, ExecutionRecordOffer record, ExecutionBinding binding, string invocation = "inv-1")
        {
            AcquireResult acquired = _setup.Acquire(writer, binding, "live-holder-" + invocation, GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, acquired.Status);
            Assert.Equal(ActivateStatus.Accepted, record.Activation.Activate(ExecutionRecordSpecimen.Activation(acquired.Grant, invocation, _setup.Cut()), CancellationToken.None).Status);
            return acquired.Grant;
        }
    }
}
