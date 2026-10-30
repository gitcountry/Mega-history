// ◆ Box cases for RetireInputs through the public box factory on a real store: inputs kept while any accepted job or
//   other use needs them, deletion only once established, owed deletions, retries, authority, lapses and the seal.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the IVideoJobs.RetireInputs and IRetentionRules Constraints, REQ-028 (source
    //   JPEGs remain until verified success permits removal; admitted stills may remain), the committer's RetireInputs
    //   protocol and ManifestEntry.ReviewCopy. The execution read, write tail and qualification are scripted; the
    //   store, rules and committer are real, and every deletion is observed on the real payload file.
    public sealed class RetireInputsBoxTest : IDisposable
    {
        private static readonly byte[] FrameA = { 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 };
        private static readonly byte[] FrameB = { 0xFF, 0xD8, 4, 5, 6, 0xFF, 0xD9 };
        private static readonly byte[] Video = { 0, 0, 0, 24, 102, 116, 121, 112, 105, 115, 111, 109, 7, 7, 7, 7 };
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private RetireInputsAnswer Retire(VideoWorkSetup work, JobRef job, EvidenceReference output, ImmutableArray<EvidenceReference> inputs, EvidenceInventoryOffer offer = null, Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut? cut = null)
        {
            return (offer ?? work.Offer).Jobs.RetireInputs(new RetireInputsRequest(_box.Grant, job, output, inputs, cut ?? _box.Cut()), CancellationToken.None);
        }

        private static ItemSummary Recorded(ImmutableArray<ItemSummary> items, EvidenceReference item)
        { return items.Single(i => i.Item.ItemId == item.ItemId); }

        [Fact]
        public void RetireInputs_NeverRemovesAnInput_WhenAnotherAcceptedJobStillNeedsIt()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame shared = work.Frame(FrameA, "frame-1", "w-1", "w-2");
            JobRef done = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), shared)));
            work.Accepted(work.Job("job-2", VideoWorkSetup.Window("w-2", VideoWorkSetup.NoMissing(), shared)));
            EvidenceReference output = work.Complete(done, Video);
            work.RetireProducer();
            long log = _box.LogLength;
            int begun = _box.Tail.Begun;

            RetireInputsAnswer answer = Retire(work, done, output, ImmutableArray.Create(shared.Item));

            Assert.Equal(RetireInputsStatus.Partial, answer.Status);
            Assert.Empty(answer.Retired);
            Assert.Empty(answer.DeletionOwed);
            KeptInput kept = answer.Kept.Single();
            Assert.Equal(shared.Item.ItemId, kept.Input.ItemId);
            Assert.Equal(KeepReason.PinnedByNonTerminalJob, kept.Reason);
            PayloadAnswer payload = work.Payload(shared.Item);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            Assert.Equal(FrameA, payload.Bytes.ToArray());
            Assert.False(Recorded(work.Items(), shared.Item).RetirementMarked);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(begun, _box.Tail.Begun);
        }

        [Fact]
        public void RetireInputs_RetiresTheVerifiedJobsInputs_OnlyOnceTheirDeletionIsEstablished_AndARetryWritesNothing()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobFrame b = work.Frame(FrameB, "frame-2", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a, b)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();
            long revision = work.Point().Pin.Revision;

            RetireInputsAnswer answer = Retire(work, job, output, ImmutableArray.Create(a.Item, b.Item));
            EvidenceReadPage point = work.Point();
            ImmutableArray<ItemSummary> items = work.Items(point.Pin);
            long log = _box.LogLength;
            int begun = _box.Tail.Begun;
            RetireInputsAnswer retry = Retire(work, job, output, ImmutableArray.Create(a.Item, b.Item), _box.Compose());

            Assert.Equal(RetireInputsStatus.Retired, answer.Status);
            Assert.Equal(new[] { a.Item.ItemId, b.Item.ItemId }, answer.Retired.Select(r => r.ItemId));
            Assert.Empty(answer.DeletionOwed);
            Assert.Empty(answer.Kept);
            Assert.False(File.Exists(_box.PayloadPath(a.Item.Generation)));
            Assert.False(File.Exists(_box.PayloadPath(b.Item.Generation)));
            Assert.Equal(revision + 2, point.Pin.Revision);
            Assert.True(Recorded(items, a.Item).RetirementMarked);
            Assert.True(Recorded(items, a.Item).DeletionEstablished);
            Assert.True(Recorded(items, b.Item).DeletionEstablished);
            Assert.Equal(PayloadStatus.Retired, work.Payload(a.Item).Status);
            Assert.Equal(Video, work.Payload(output).Bytes.ToArray());
            Assert.Equal(RetireInputsStatus.Retired, retry.Status);
            Assert.Equal(2, retry.Retired.Length);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(begun, _box.Tail.Begun);
        }

        [Fact]
        public void RetireInputs_KeepsAnInputOfARegisteredProducer_AndAnAdmittedStill_WritingNothing()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobFrame still = work.Frame(FrameB, "frame-2", "w-1");
            var stillUse = new CandidateRequest(_box.Grant, _box.Producer(), ImmutableArray.Create(FrameB), CandidateKind.Jpeg, still.Occurrence,
                new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, new CommandReference(MaintainsEvidenceInventorySetup.ExecutionId, "adm-3", 3), null, null), _box.Cut());
            Assert.Equal(AcceptStatus.Existing, work.Offer.Intake.AcceptCandidate(stillUse, CancellationToken.None).Status);
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a, still)));
            EvidenceReference output = work.Complete(job, Video);
            long log = _box.LogLength;

            RetireInputsAnswer registered = Retire(work, job, output, ImmutableArray.Create(a.Item, still.Item));
            long afterRegistered = _box.LogLength;
            work.RetireProducer();
            RetireInputsAnswer retired = Retire(work, job, output, ImmutableArray.Create(a.Item, still.Item));

            Assert.Equal(RetireInputsStatus.Partial, registered.Status);
            Assert.Equal(new[] { KeepReason.ProducerNotRetired, KeepReason.AdmittedStill }, registered.Kept.Select(k => k.Reason));
            Assert.Empty(registered.Retired);
            Assert.Equal(log, afterRegistered);
            Assert.Equal(RetireInputsStatus.Partial, retired.Status);
            Assert.Equal(a.Item.ItemId, retired.Retired.Single().ItemId);
            Assert.Equal(KeepReason.AdmittedStill, retired.Kept.Single().Reason);
            Assert.True(File.Exists(_box.PayloadPath(still.Item.Generation)));
            Assert.False(File.Exists(_box.PayloadPath(a.Item.Generation)));
            Assert.False(Recorded(work.Items(), still.Item).RetirementMarked);
        }

        [Fact]
        public void RetireInputs_OwesTheDeletion_WhileAReaderHoldsThePayload_FencesNewUses_ThenConvergesToRetired()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();
            string payload = _box.PayloadPath(a.Item.Generation);

            RetireInputsAnswer owed;
            using (new FileStream(payload, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                owed = Retire(work, job, output, ImmutableArray.Create(a.Item));
            }
            ImmutableArray<ItemSummary> marked = work.Items();
            AcceptAnswer newUse = work.Offer.Intake.AcceptCandidate(_box.Candidate(FrameA, "frame-1", "w-9"), CancellationToken.None);
            RetireInputsAnswer converged = Retire(work, job, output, ImmutableArray.Create(a.Item));

            Assert.Equal(RetireInputsStatus.Partial, owed.Status);
            Assert.Empty(owed.Retired);
            Assert.Empty(owed.Kept);
            Assert.Equal(a.Item.ItemId, owed.DeletionOwed.Single().ItemId);
            Assert.True(Recorded(marked, a.Item).RetirementMarked);
            Assert.False(Recorded(marked, a.Item).DeletionEstablished);
            Assert.Equal(AcceptStatus.Refused, newUse.Status);
            Assert.Equal(EvidenceRefusal.InputRetired, newUse.Refusal);
            Assert.Equal(RetireInputsStatus.Retired, converged.Status);
            Assert.False(File.Exists(payload));
            Assert.True(Recorded(work.Items(), a.Item).DeletionEstablished);
        }

        [Fact]
        public void RetireInputs_AnswersExpiredWithoutStartingWrite_WhenAttemptAlreadyExpiredAndTimerCallbackUndelivered()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();
            var cut = _box.Cut(5);
            _box.Clock.Advance(TimeSpan.FromSeconds(6));
            long log = _box.LogLength;
            int begun = _box.Tail.Begun;

            RetireInputsAnswer answer = Retire(work, job, output, ImmutableArray.Create(a.Item), cut: cut);

            Assert.Equal(RetireInputsStatus.Expired, answer.Status);
            Assert.Empty(answer.Retired);
            Assert.Equal(begun, _box.Tail.Begun);
            Assert.Equal(log, _box.LogLength);
            Assert.True(File.Exists(_box.PayloadPath(a.Item.Generation)));
        }

        // [Constraint] the operation's write tails in order: the mark commit, the delete, the confirmation commit. Time
        //   moved after the n-th is given back lapses the cut exactly after that step.
        private RetireInputsAnswer RetireLapsingAfter(VideoWorkSetup work, JobRef job, EvidenceReference output, EvidenceReference input, int tail)
        {
            int givenBack = 0;
            _box.Tail.AfterGiveBack = n => { if (++givenBack == tail) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };
            try
            {
                return Retire(work, job, output, ImmutableArray.Create(input));
            }
            finally
            {
                _box.Tail.AfterGiveBack = null;
            }
        }

        [Fact]
        public void RetireInputs_IsUncertainNeverRetired_WhenTheDeletionHappenedButItsConfirmationCommitPublishedAfterTheCut()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();

            RetireInputsAnswer late = RetireLapsingAfter(work, job, output, a.Item, 3);
            bool gone = !File.Exists(_box.PayloadPath(a.Item.Generation));
            long log = _box.LogLength;
            RetireInputsAnswer retry = Retire(work, job, output, ImmutableArray.Create(a.Item));

            Assert.Equal(RetireInputsStatus.Uncertain, late.Status);
            Assert.Empty(late.Retired);
            Assert.True(gone);
            Assert.Equal(RetireInputsStatus.Retired, retry.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.True(Recorded(work.Items(), a.Item).DeletionEstablished);
        }

        [Fact]
        public void RetireInputs_IsExpiredWhenTheCutLapsesAfterTheDelete_AndUncertainWhenTheMarkPublishesAfterIt_ThenConverges()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobFrame b = work.Frame(FrameB, "frame-2", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a, b)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();

            RetireInputsAnswer afterDelete = RetireLapsingAfter(work, job, output, a.Item, 2);
            ImmutableArray<ItemSummary> owed = work.Items();
            RetireInputsAnswer afterMark = RetireLapsingAfter(work, job, output, b.Item, 1);
            ImmutableArray<ItemSummary> marked = work.Items();
            bool keptAfterMark = File.Exists(_box.PayloadPath(b.Item.Generation));
            RetireInputsAnswer converged = Retire(work, job, output, ImmutableArray.Create(a.Item, b.Item));

            Assert.Equal(RetireInputsStatus.Expired, afterDelete.Status);
            Assert.False(File.Exists(_box.PayloadPath(a.Item.Generation)));
            Assert.True(Recorded(owed, a.Item).RetirementMarked);
            Assert.False(Recorded(owed, a.Item).DeletionEstablished);
            Assert.Equal(RetireInputsStatus.Uncertain, afterMark.Status);
            Assert.True(Recorded(marked, b.Item).RetirementMarked);
            Assert.True(keptAfterMark);
            Assert.Equal(RetireInputsStatus.Retired, converged.Status);
            Assert.Equal(new[] { a.Item.ItemId, b.Item.ItemId }, converged.Retired.Select(r => r.ItemId));
            Assert.False(File.Exists(_box.PayloadPath(b.Item.Generation)));
        }

        [Fact]
        public void RetireInputs_UnderASupersededGrant_IsStaleAuthority_AndNeitherMarksNorDeletes()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();
            long log = _box.LogLength;

            _box.Tail.Current = new WriterGrant(_box.Binding, "recovery-holder", 4, "fence-4", GrantPurpose.Recovery);
            RetireInputsAnswer answer = Retire(work, job, output, ImmutableArray.Create(a.Item));
            _box.Tail.Current = _box.Grant;

            Assert.Equal(RetireInputsStatus.StaleAuthority, answer.Status);
            Assert.Equal(log, _box.LogLength);
            Assert.True(File.Exists(_box.PayloadPath(a.Item.Generation)));
            Assert.False(Recorded(work.Items(), a.Item).RetirementMarked);
        }

        [Fact]
        public void RetireInputs_RefusesOutputMismatch_ForAnIrrecoverableJobOrAnotherOutput()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1", "w-2");
            JobRef failed = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            Assert.Equal(AcceptStatus.Accepted, work.Offer.Jobs.RecordWorkProgress(work.Failed(failed, "frames unreadable"), CancellationToken.None).Status);
            JobRef verified = work.Accepted(work.Job("job-2", VideoWorkSetup.Window("w-2", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(verified, Video);
            work.RetireProducer();
            var forged = new EvidenceReference(output.ExecutionId, output.ItemId, output.InventoryRevision, output.Generation, output.Length, MaintainsEvidenceInventorySetup.Sha(new byte[] { 1 }));

            RetireInputsAnswer irrecoverable = Retire(work, failed, output, ImmutableArray.Create(a.Item));
            RetireInputsAnswer otherOutput = Retire(work, verified, forged, ImmutableArray.Create(a.Item));

            Assert.Equal(RetireInputsStatus.Refused, irrecoverable.Status);
            Assert.Equal(EvidenceRefusal.OutputMismatch, irrecoverable.Refusal);
            Assert.Equal(RetireInputsStatus.Refused, otherOutput.Status);
            Assert.Equal(EvidenceRefusal.OutputMismatch, otherOutput.Refusal);
            Assert.True(File.Exists(_box.PayloadPath(a.Item.Generation)));
            Assert.Equal(RetireInputsStatus.Retired, Retire(work, verified, output, ImmutableArray.Create(a.Item)).Status);
        }

        [Fact]
        public void TheSeal_AfterRetirement_SealsTheRetiredInputRetiredAndNoReviewCopy_AndTheVerifiedOutputPresent()
        {
            var work = new VideoWorkSetup(_box);
            JobFrame a = work.Frame(FrameA, "frame-1", "w-1");
            JobRef job = work.Accepted(work.Job("job-1", VideoWorkSetup.Window("w-1", VideoWorkSetup.NoMissing(), a)));
            EvidenceReference output = work.Complete(job, Video);
            work.RetireProducer();
            Assert.Equal(RetireInputsStatus.Retired, Retire(work, job, output, ImmutableArray.Create(a.Item)).Status);
            _box.History.Terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Failed, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            _box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            _box.History.Revision = 8;
            Assert.Equal(HandoffStatus.Bound, work.Offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, "terminal-1", true, _box.Cut()), CancellationToken.None).Status);

            SealAnswer sealedSource = work.Offer.Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), CancellationToken.None);

            Assert.Equal(SealStatus.Sealed, sealedSource.Status);
            ImmutableArray<ManifestEntry> entries = EvidenceSelections.SourceRows(work.Offer.Read, sealedSource.Manifest,
                SealedSourceList.Entries, page => page.Entries, _box.Cut());
            ManifestEntry input = entries.Single(e => e.Item.ItemId == a.Item.ItemId);
            ManifestEntry video = entries.Single(e => e.Item.ItemId == output.ItemId);
            Assert.Equal(SealedPayload.Retired, input.Payload);
            Assert.False(input.ReviewCopy);
            Assert.Equal(SealedPayload.Present, video.Payload);
            Assert.True(video.ReviewCopy);
            Assert.Equal(output.ItemId, EvidenceSelections.SourceRows(work.Offer.Read, sealedSource.Manifest,
                SealedSourceList.Jobs, page => page.Jobs, _box.Cut()).Single().VerifiedOutput.ItemId);
        }
    }
}
