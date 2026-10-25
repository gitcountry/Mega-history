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
            ReadExecutionResult before = record.Read.ReadExecution(new ReadExecutionRequest(binding, written, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, before.Status);
            Assert.Equal(written, before.Snapshot.Revision);

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(writer, live).Status);
            Assert.Equal(AdmitStatus.StaleAuthority, record.History.AdmitCommand(new AdmitRequest(live, ExecutionRecordSpecimen.Navigate("line-2", 4), ExecutionRecordSpecimen.Time(3500), _setup.Cut()), CancellationToken.None).Status);

            SingleExecutionWriterOffer restartedWriter = _setup.ComposeWriter();
            ExecutionRecordOffer restarted = _setup.ComposeRecord(restartedWriter);
            ReadExecutionResult after = restarted.Read.ReadExecution(new ReadExecutionRequest(binding, written, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, after.Status);
            Assert.Equal(written, after.Snapshot.Revision);
            Assert.Single(after.Snapshot.Commands);
            Assert.Equal(CommandStage.Completed, after.Snapshot.Commands[0].Stage);
            Assert.Equal("attempt-1", after.Snapshot.Commands[0].Issuance.AttemptId);
            Assert.Equal(ObjectiveResultKind.Succeeded, after.Snapshot.Commands[0].Result.Kind);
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

            ReadExecutionResult settled = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(binding, closed.Closure.Revision, elected.Terminal.Identity, _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, settled.Status);
            Assert.Equal(closed.Closure.Revision, settled.Snapshot.Revision);
            Assert.Equal(TerminalOutcome.Interrupted, settled.Snapshot.Terminal.Outcome);
            LifecycleFact ended = settled.Snapshot.Events.Single(e => e.Observation == BoundaryObservationKind.LiveAuthorityEnded);
            Assert.Equal(live.Epoch, ended.AuthorityEnd.OriginalEpoch);
            Assert.Equal(recovery.Epoch, ended.AuthorityEnd.SupersedingEpoch);
            Assert.Single(settled.Snapshot.Commands);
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
            ReadExecutionResult visible = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, visible.Status);
            Assert.Equal(CommandStage.Issued, visible.Snapshot.Commands[0].Stage);
            long issuedRevision = visible.Snapshot.Revision;
            Assert.Equal(admitted.Admission.Reference.Sequence, visible.Snapshot.Commands[0].Admission.Reference.Sequence);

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

            ReadExecutionResult read = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(binding, issuedRevision, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(issuedRevision, read.Snapshot.Revision);
            Assert.Single(read.Snapshot.Commands);
            Assert.Equal("attempt-1", read.Snapshot.Commands[0].Issuance.AttemptId);
            Assert.Equal(issuedRevision, read.Snapshot.Commands[0].Issuance.IssuedRevision);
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
            ReadExecutionResult read = fresh.Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
            Assert.Single(read.Snapshot.Commands);
            Assert.Equal(CommandStage.Issued, read.Snapshot.Commands[0].Stage);
            Assert.Equal(read.Snapshot.Revision, read.Snapshot.Commands[0].Issuance.IssuedRevision);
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
            ReadExecutionResult before = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(admitted.Admission.Revision, before.Snapshot.Revision);
            Assert.Equal(CommandStage.Admitted, before.Snapshot.Commands[0].Stage);

            IssueResult committed = issue();
            if (committed.Status == IssueStatus.FreshIssued) freshPermissions++;
            Assert.Equal(IssueStatus.FreshIssued, committed.Status);
            Assert.Equal(admitted.Admission.Revision + 1, committed.Issuance.IssuedRevision);
            Assert.Equal(1, freshPermissions);
            Assert.Equal(unpublished, new FileInfo(_setup.HistoryFile(binding, "log")).Length);
            ReadExecutionResult after = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(binding, committed.Issuance.IssuedRevision, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, after.Status);
            Assert.Equal(committed.Issuance.IssuedRevision, after.Snapshot.Revision);
            Assert.Single(after.Snapshot.Commands);
            Assert.Equal(CommandStage.Issued, after.Snapshot.Commands[0].Stage);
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
            ExecutionRecordOffer record = _setup.ComposeRecord(writer);
            ExecutionBinding stalledExecution = record.Activation.BindInvocation("inv-1");
            ExecutionBinding otherExecution = record.Activation.BindInvocation("inv-2");
            WriterGrant stalledGrant = Live(writer, record, stalledExecution, "inv-1");
            WriterGrant otherGrant = Live(writer, record, otherExecution, "inv-2");
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(stalledGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);

            Task<IssueResult> stalled;
            AdmitResult progressed;
            using (FileOpenOplock oplock = FileOpenOplock.Open(_setup.HistoryFile(stalledExecution, "log")))
            {
                stalled = Task.Run(() => record.Effects.AuthorizeEffect(new IssueRequest(stalledGrant, admitted.Admission.Reference, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None));
                Assert.True(oplock.WaitBreak(watchdog), "the commit's open of its log never reached the held file");
                ReleaseResult owed = _setup.Release(writer, stalledGrant);
                Assert.Equal(AuthorityReleaseStatus.Owed, owed.Status);
                Assert.Equal(1, owed.Acting);
                progressed = record.History.AdmitCommand(new AdmitRequest(otherGrant, ExecutionRecordSpecimen.Navigate("other-1", 3), ExecutionRecordSpecimen.Time(2100), _setup.Cut()), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, progressed.Status);
                Assert.False(stalled.IsCompleted, "the stalled commit returned while its native open was held");
                oplock.Close();
                Assert.True(stalled.Wait(watchdog), "the stalled commit did not return after the stall ended");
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

            ReadExecutionResult read = _setup.ComposeRecord(_setup.ComposeWriter()).Read.ReadExecution(new ReadExecutionRequest(stalledExecution, revision, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(revision, read.Snapshot.Revision);
            Assert.Single(read.Snapshot.Commands);
            Assert.Equal(CommandStage.Issued, read.Snapshot.Commands[0].Stage);
            Assert.Equal(ReadExecutionStatus.Found, record.Read.ReadExecution(new ReadExecutionRequest(otherExecution, progressed.Admission.Revision, "", _setup.Cut()), CancellationToken.None).Status);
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
