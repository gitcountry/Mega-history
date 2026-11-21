//◆ Scope: Checks recovery retirement, course release and frame reclamation against controlled offers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed partial class FactDrivenRecoveryTest
    {

        //◆ Scope:
        //◆   Covers:     A released course whose retirement reopen first answers Busy stays owed with no handle
        //◆               held: Pending with CleanupOwed alone. A later retirement call reopens it, sweeps once and
        //◆               closes the reopened writer.
        //◆   Excludes:   Real elapsed time. An advanceable clock ends the cuts.
        [Fact]
        public void Retire_TriesABusyReleasedCourseAgain_AndSweepsItOnceWhenItOpens()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup, clock);
            Reached(recovery, new ReconcileRequest(Binding("exec-01", "activation-01"), ReleasedHost, Cut(clock)));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer owed = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending, owed.Status + ": " + owed.Reason);
            Assert.False(owed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, owed.Pending);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);

            clock.Advance(TimeSpan.FromSeconds(5));
            offers.ScriptOpen(ScriptedCourse.Opened());
            ReconcileAnswer retired = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(retired.Status == ReconcileStatus.Settled, retired.Status + ": " + retired.Reason);
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal(RecordOpenPurpose.Recovery, offers.Created[2].OpenedPurpose);
            Assert.Equal(1, offers.Created[2].Closes);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:
        //◆   Covers:     A released course whose reopen keeps answering Busy is tried again inside its first Busy
        //◆               call's cut and once more after that cut has ended, then withheld, although that last call
        //◆               falls inside the second Busy call's own cut: Unavailable with CleanupOwed, nothing swept, no
        //◆               handle held, and no later retirement call tries it again.
        //◆   Excludes:   Real elapsed time. An advanceable clock places the calls at 0, 6 and 11 seconds against
        //◆               10-second cuts.
        [Fact]
        public void Retire_WithholdsAReleasedCoursesSweep_WhenItStillAnswersBusyAfterItsFirstBusyCallsCut()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup, clock);
            Reached(recovery, new ReconcileRequest(Binding("exec-01", "activation-01"), ReleasedHost, Cut(clock)));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer owed = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(owed.Status == ReconcileStatus.Pending, owed.Status + ": " + owed.Reason);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, owed.Pending);
            Assert.Equal(2, offers.Created.Count);

            clock.Advance(TimeSpan.FromSeconds(6));
            ReconcileAnswer inside = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(inside.Status == ReconcileStatus.Pending, inside.Status + ": " + inside.Reason);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, inside.Pending);
            Assert.Equal(3, offers.Created.Count);

            clock.Advance(TimeSpan.FromSeconds(5));
            ReconcileAnswer withheld = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(withheld.Status == ReconcileStatus.Unavailable, withheld.Status + ": " + withheld.Reason);
            Assert.False(withheld.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, withheld.Pending);
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(1, offers.Created[3].Opens);

            ReconcileAnswer after = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(after.Status == ReconcileStatus.Unavailable, after.Status + ": " + after.Reason);
            Assert.Equal(4, offers.Created.Count);
            Assert.Empty(cleanup.Swept);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:
        //◆   Covers:     Two released courses and a retirement call whose cut ends while the first is reopened.
        //◆               That reopen answers Expired and the second is not reached; both stay owed with no handle
        //◆               held. The next call reopens both, sweeps both and withholds neither.
        //◆   Excludes:   Real elapsed time. The clock is advanced as the first reopen's course is made, so that open
        //◆               is scripted Expired, as the real open answers when its cut has ended before it acquires
        //◆               anything; later opens are scripted Opened. Both releases are placed in custody as a
        //◆               concluding close leaves them.
        [Fact]
        public void Retire_KeepsAnUnreachedReleasedCourseOwed_AndSweepsItOnTheNextCall()
        {
            var clock = new AdvanceableRecoveryClock();
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, custody, new ScriptedRecordRead(), cleanup, clock);
            ReleasedUnder(custody, Binding("exec-01", "activation-01"));
            ReleasedUnder(custody, Binding("exec-02", "activation-01"));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Expired, RecordFault.None));
            offers.Constructing = () =>
            {
                offers.Constructing = null;
                clock.Advance(RetirementCut + TimeSpan.FromSeconds(1));
            };
            ReconcileAnswer first = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(first.Status == ReconcileStatus.Pending, first.Status + ": " + first.Reason);
            Assert.False(first.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, first.Pending);
            ScriptedCourse expired = Assert.Single(offers.Created);
            Assert.Equal("exec-01", expired.OpenedBinding.ExecutionId);
            Assert.Equal(1, expired.Closes);
            Assert.Empty(cleanup.Swept);

            offers.ScriptOpen(ScriptedCourse.Opened());
            ReconcileAnswer second = recovery.Retire(Cut(clock), CancellationToken.None);
            Assert.True(second.Status == ReconcileStatus.Settled, second.Status + ": " + second.Reason);
            Assert.Equal(3, offers.Created.Count);
            Assert.Equal("exec-01", offers.Created[1].OpenedBinding.ExecutionId);
            Assert.Equal("exec-02", offers.Created[2].OpenedBinding.ExecutionId);
            Assert.Equal(2, cleanup.Swept.Count);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Scope:        A released course whose retirement reopen names another activation host is not the
        //◆               execution that was released: cleanup is withheld, nothing is swept and the reopened
        //◆               writer is closed.
        [Fact]
        public void Retire_WithholdsTheSweep_WhenTheReopenedCourseNamesAnotherActivationHost()
        {
            var offers = new RecordCourseOffers();
            var cleanup = new ScriptedFrameCleanup();
            IRecovery recovery = Concluding(offers, new RecoveryCustody(), new ScriptedRecordRead(), cleanup,
                TimeProvider.System);
            Reached(recovery, Request(Binding("exec-01", "activation-01"), ReleasedHost));
            offers.ScriptActivationHost(LaterHost);
            ReconcileAnswer withheld = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.True(withheld.Status == ReconcileStatus.Unavailable, withheld.Status + ": " + withheld.Reason);
            Assert.False(withheld.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, withheld.Pending);
            Assert.Equal(1, offers.Created[1].Closes);
            Assert.Empty(cleanup.Swept);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_DisclosesEveryUnclosedCourseWithoutClearingTimedOutNativeCustody()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            ScriptedCourse held = offers.Created[0];
            ScriptedCourse healthy = offers.Created[1];
            healthy.ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.NativeCustodyOwed }, disclosed.Pending);
            //◆ BoundInference:
            //◆   From:       An independent healthy close beside a held one.
            //◆   Warrants:   Only the held course stays in custody. A later exact both-closed observation clears it.
            Assert.Equal(2, healthy.Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Lapsed, CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), withdrawn.Token).Status);
            }
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            held.ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_WithholdsFrameSweepAfterMediaFailureAndReportsIndependentDebtFirst()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            var encoder = new ScriptedVideoRetirement();
            var qualifier = new ScriptedQualificationRetirement();
            encoder.ScriptStatus(VideoRetirementStatus.Failed);
            qualifier.ScriptStatus(QualificationRetirement.Owed);
            Settling(read, StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, encoder, qualifier);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            //◆ BoundInference:
            //◆   From:       Two courses, the first of them already closed.
            //◆   Warrants:   This pass reached its releasable branch and gave its own course back, and the
            //◆               media attempt it still holds crossed to a replacement constructed unopened.
            //◆               The course retirement must close is that replacement, not the one taken here.
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Closes);
            ScriptedCourse course = offers.Created[1];
            course.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));

            ReconcileAnswer owed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.True(owed.NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);

            course.ScriptClose(ScriptedCourse.BothClosed());
            Assert.True(recovery.Retire(Healthy(), CancellationToken.None).NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());

            qualifier.ScriptStatus(QualificationRetirement.Retired);
            ReconcileAnswer residue = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, residue.Status);
            Assert.False(residue.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, residue.Pending);
            Assert.Empty(cleanup.Swept);
        }

        [Fact]
        public void Retire_SweepsNothingWithoutItsPrerequisites_ThenTheExactPromisedMembership()
        {
            var owedOffers = new RecordCourseOffers();
            var owedRead = new ScriptedRecordRead();
            var owedCleanup = new ScriptedFrameCleanup();
            var owedEncoder = new ScriptedVideoRetirement();
            owedEncoder.ScriptStatus(VideoRetirementStatus.Owed);
            Settling(owedRead, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery owedRecovery = Recovery(owedOffers, new RecoveryCustody(), owedRead, Union(), Assessed(),
                new ScriptedWorkFiles(), owedCleanup, owedEncoder, new ScriptedQualificationRetirement());
            owedOffers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(owedRecovery, Request(Binding("exec-01", "activation-01")));
            owedOffers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Pending,
                owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(owedCleanup.Swept);
            Assert.Single(owedRecovery.ReadRetainedBindings());
            Assert.Equal(1, owedOffers.Created[0].Closes);
            owedEncoder.ScriptStatus(VideoRetirementStatus.Retired);
            Assert.Equal(ReconcileStatus.Settled, owedRecovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(owedCleanup.Swept));
            Assert.Empty(owedRecovery.ReadRetainedBindings());

            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            //◆ Scope:        Check retirement performs one cleanup sweep naming deduplicated promised window frames and
            //◆               retained stills, and closes its own additional read.
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Equal(2, read.Opened.Count);
            Assert.Equal(1, read.Opened[1].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        [Fact]
        public void Retire_RetriesTheSameEvidencePrefixAfterAnOwedCursorClose()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(binding));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());

            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(cleanup.Swept);
            Assert.Equal(1, offers.Created[0].Closes);
            RecordPrefix original = read.LastEvidencePrefix;
            Assert.NotNull(original);
            int sourceReads = read.SourceReads;

            var later = new RecordPrefix(binding, RecordStream.Evidence, original.SourceId,
                original.End + 64, original.LastSequence + 1, "later-chain");
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(binding, RecordStream.Commands), later, null, null));
            read.Opened[1].NextClose = ScriptedEvidenceCursor.Retired();
            read.ScriptClose(ScriptedEvidenceCursor.Retired());

            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(sourceReads, read.SourceReads);
            Assert.Same(original, read.LastEvidencePrefix);
            Assert.Equal(3, read.Opened.Count);
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
        }

        [Fact]
        public void Retire_WithholdsSweepWhenTheBoundPrefixChanges()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));

            read.ScriptOpen(RecordReadStatus.Unavailable, true);
            read.EvidenceBindFault = RecordFault.Busy;
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(cleanup.Swept);
            int discoveryReads = read.SourceReads;

            read.ScriptOpen(RecordReadStatus.Changed, true);
            read.EvidenceBindClose = ScriptedEvidenceCursor.Unreturned(RecordFault.IoFailure);
            offers.Created[0].ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Assert.True(recovery.Retire(Healthy(), CancellationToken.None).NativeCustodyOwed);
            Assert.Single(recovery.ReadRetainedBindings());

            read.ScriptOpen(RecordReadStatus.Read, false);
            read.EvidenceBindClose = ScriptedEvidenceCursor.Retired();
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());
            ReconcileAnswer residue = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, residue.Status);
            Assert.False(residue.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, residue.Pending);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
            Assert.Equal(discoveryReads, read.SourceReads);
            Assert.Single(read.Opened);
        }

        [Fact]
        public void Retire_ClosesTheCourseAndWithholdsSweepWhenEvidenceDiscoveryFails()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.Created[0].ScriptClose(ScriptedCourse.BothClosed());

            read.ScriptSources(new SourceRead(RecordReadStatus.Unavailable, RecordFault.IoFailure,
                null, null, null, null));
            ReconcileAnswer result = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, result.Status);
            Assert.False(result.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, result.Pending);
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
        }

        //◆ Scope:
        //◆   Covers:     Check courses whose scripted Open refused or supplied no answer remain logically retained
        //◆               until retirement observes their scripted close. These courses have no established activation
        //◆               or cleanup membership; only the opened independent course is swept.
        //◆   Excludes:   Physical stream exclusion or native handle release.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the never-opened and accepted-open paths distinct.
        //◇   Because:    Invented cleanup debt could turn a closed, never-opened course into an unfinishable
        //◇               retirement. A genuinely unsafe read after an accepted Open still withholds cleanup.
        [Fact]
        public void Retire_ClosesTheNeverOpenedCourse_WithNoSweepAndNoCleanupDebt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());

            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            ReconcileAnswer refused = recovery.ReconcileExecution(Request(Binding("exec-01", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, refused.Status);
            Assert.True(refused.NativeCustodyOwed);
            offers.ScriptOpen(null);
            ReconcileAnswer unanswered = recovery.ReconcileExecution(Request(Binding("exec-02", "activation-01")),
                CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, unanswered.Status);
            Assert.True(unanswered.NativeCustodyOwed);
            offers.ScriptOpen(ScriptedCourse.Opened());
            Reached(recovery, Request(Binding("exec-03", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02", "exec-03" },
                Executions(recovery.ReadRetainedBindings()));
            foreach (ScriptedCourse made in offers.Created) made.ScriptClose(ScriptedCourse.BothClosed());

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created[1].Closes);
            Assert.Equal(2, offers.Created[2].Closes);
            Assert.Equal(0, offers.Created[3].Opens);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Equal(2, read.Opened.Count);
            Assert.Equal(ReconcileStatus.Settled, retired.Status);
            Assert.False(retired.NativeCustodyOwed);
            Assert.Empty(retired.Pending);
        }

        //◆ Scope:
        //◆   Covers:     Check an accepted scripted activation with unavailable policy and no capture terms closes
        //◆               without authorizing a frame sweep. A separate healthy course still sweeps its own membership.
        //◆   Excludes:   Physical Commands exclusion. The tests observe scripted Open/Close and exact sweep requests.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep missing terms distinct from an explicitly empty promised set.
        //◇   Because:    An empty set can authorize removal of every unpromised frame. Whether a term-less execution
        //◇               can be proven to hold no frames remains unresolved, so the case expects reported cleanup debt.
        [Fact]
        public void Retire_EndsTheCourseWhoseActivationFrozeNoCaptureTerms_WithoutSweepingOnUnknownMembership()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var cleanup = new ScriptedFrameCleanup();
            Settling(read, ProgressRow(4, "job-1", "attempt-1", JobStanding.Completed),
                StillRow(5, "still-1", "frame-b"));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(), Assessed(),
                new ScriptedWorkFiles(), cleanup, new ScriptedVideoRetirement(),
                new ScriptedQualificationRetirement());

            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            offers.ScriptUnresolvedPolicy(true);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            offers.ScriptUnresolvedPolicy(false);
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(4, offers.Created.Count);
            Assert.Equal(1, offers.Created[0].Opens);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Equal(1, offers.Created[2].Opens);
            Assert.Equal(0, offers.Created[3].Opens);
            foreach (ScriptedCourse made in offers.Created) made.ScriptClose(ScriptedCourse.BothClosed());

            ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(2, offers.Created[0].Closes);
            Assert.Equal(2, offers.Created[2].Closes);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Equal(new[] { "frame-a", "frame-b" }, Assert.Single(cleanup.Swept));
            Assert.Equal(ReconcileStatus.Unavailable, retired.Status);
            Assert.Equal(new[] { ReconcilePending.CleanupOwed }, retired.Pending);
        }

        [Fact]
        public void Retire_WithNoRetainedCourseDoesNotInventCleanupResidueAfterMediaFailure()
        {
            var cleanup = new ScriptedFrameCleanup();
            var encoder = new ScriptedVideoRetirement();
            encoder.ScriptStatus(VideoRetirementStatus.Failed);
            IRecovery recovery = Recovery(new RecordCourseOffers(), new RecoveryCustody(),
                new ScriptedRecordRead(), Union(), Assessed(), new ScriptedWorkFiles(),
                cleanup, encoder, new ScriptedQualificationRetirement());

            ReconcileAnswer result = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Settled, result.Status);
            Assert.False(result.NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());
            Assert.Empty(cleanup.Swept);
        }

        //◆ Scope:
        //◆   Covers:     A reserved pass when retirement skips a frame sweep for failed media or withheld cleanup.
        //◆   Excludes:   Native encoder and file retirement, whose answers are controlled here.
        [Fact]
        public void Retire_LeavesTheExactCourseToItsActingPass_WhenTheFrameSweepIsSkipped()
        {
            foreach (bool mediaFailed in new[] { true, false })
            {
                var custody = new RecoveryCustody();
                var cleanup = new ScriptedFrameCleanup();
                var encoder = new ScriptedVideoRetirement();
                if (mediaFailed) encoder.ScriptStatus(VideoRetirementStatus.Failed);
                IRecovery recovery = Recovery(new RecordCourseOffers(), custody, new ScriptedRecordRead(), Union(),
                    Assessed(), new ScriptedWorkFiles(), cleanup, encoder, new ScriptedQualificationRetirement());
                ExecutionBinding binding = Binding("exec-01", "activation-01");
                ReconcileAnswer overlapping = null;
                var course = new ScriptedCourse(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy),
                    ScriptedCourse.BothClosed());
                course.BeforeOpenAnswer = () => overlapping = recovery.Retire(Healthy(), CancellationToken.None);
                custody.Retain(binding, course, course, course);
                if (!mediaFailed) custody.CleanupIsWithheld(binding, course, true);

                Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(Request(binding),
                    CancellationToken.None).Status);
                Assert.Equal(ReconcileStatus.Pending, overlapping.Status);
                Assert.True(overlapping.NativeCustodyOwed);
                Assert.Equal(1, course.Closes);
                Assert.Empty(recovery.ReadRetainedBindings());

                ReconcileAnswer retired = recovery.Retire(Healthy(), CancellationToken.None);
                Assert.Equal(1, course.Closes);
                Assert.False(retired.NativeCustodyOwed);
                Assert.Equal(mediaFailed ? ReconcileStatus.Settled : ReconcileStatus.Unavailable, retired.Status);
                Assert.Equal(mediaFailed ? new ReconcilePending[0] : new[] { ReconcilePending.CleanupOwed },
                    retired.Pending);
                Assert.Empty(recovery.ReadRetainedBindings());
                Assert.Empty(cleanup.Swept);
            }
        }
    }
}
