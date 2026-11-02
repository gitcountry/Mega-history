//◆ Declares owed readiness from recorded source, terminal, work and publication facts.
//◆ Best-known arts: decision-table testing; explicit uncertainty partitions.
//◇ Minimal sufficiency: Passive facts need no publication store, background work or filesystem fixture.
using System;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public sealed class RecordedReadinessTest
    {
        private readonly IReadinessRules _subject;

        public RecordedReadinessTest()
        {
            UnitFactory.Create(out _, out _subject);
        }

        private static ObservationTime At(long tick)
        {
            DateTimeOffset epoch = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("Test", true, tick, tick, Disposition.Observed, epoch, epoch,
                TimeShape.Point, TimeSpan.Zero);
        }

        private static ActivationSnapshot Activation(FrozenPolicyKind policyKind = FrozenPolicyKind.Resolved)
        {
            FrozenPolicyResolution policy = new FrozenPolicyResolution(policyKind, "d", null, InvalidSettingsReason.None);
            return new ActivationSnapshot(null, "inv-1", null, null, policy, null, null, null, At(1), 1, "digest-1");
        }

        private static TerminalSnapshot Terminal(TerminalOutcome outcome)
        {
            return new TerminalSnapshot("exec-1", outcome, 5, 1, At(2), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
        }

        private static HandoffFact Handoff()
        {
            return new HandoffFact("handoff-1", new TerminalBasis(BasisKind.Lifecycle, "end-1"), ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, null, null, RecordFault.None, null, At(3));
        }

        private static CaptureClosure Capture()
        {
            return new CaptureClosure("capture-1", 10, At(3), CaptureClosureReason.Ended,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
        }

        private static FinalizedFact Finalized()
        {
            return new FinalizedFact("final-1", new TerminalBasis(BasisKind.Lifecycle, "end-1"), null,
                EvidenceCompleteness.Complete, ObservedEffect.Observed, At(4));
        }

        private static PublicationFact Publication(PublicationScope scope, PublicationStanding standing,
            string reason = null)
        {
            return new PublicationFact("pub-1", null, null, scope, "destination", standing, reason, At(4));
        }

        private static ReadinessFacts Facts(
            RecordReadStatus commandsStatus = RecordReadStatus.Read,
            RecordFault commandsFault = RecordFault.None,
            RecordReadStatus evidenceStatus = RecordReadStatus.Read,
            RecordFault evidenceFault = RecordFault.None,
            ActivationSnapshot activation = null,
            TerminalSnapshot terminal = null,
            HandoffFact handoff = null,
            CaptureClosure captureClosed = null,
            ImmutableArray<PendingJob>? pendingJobs = null,
            FinalizedFact finalized = null,
            PublicationFact localPublication = null,
            PublicationFact configuredPublication = null,
            ObservedEffect cleanup = ObservedEffect.Observed,
            StorageRoot readRoot = null)
        {
            return new ReadinessFacts(commandsStatus, commandsFault, evidenceStatus, evidenceFault,
                activation ?? Activation(), terminal, handoff, captureClosed,
                pendingJobs ?? ImmutableArray<PendingJob>.Empty, null, finalized, localPublication,
                configuredPublication, cleanup, readRoot);
        }

        private static StorageRoot Origin() { return new StorageRoot("C:/MW/t/rr33/origin"); }
        private static StorageRoot Elsewhere() { return new StorageRoot("C:/MW/t/rr33/published"); }

        //◆ An activation actually bound to a root, so the persisted provenance a copy carries is present to
        //◆  compare against. The default Activation() binds none, which is why it is not reused here.
        private static ActivationSnapshot ActivationAt(StorageRoot root)
        {
            FrozenPolicyResolution policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "d", null,
                InvalidSettingsReason.None);
            return new ActivationSnapshot(new ExecutionBinding(root, "exec-1", "act-1"), "inv-1", null, null,
                policy, null, null, null, At(1), 1, "digest-1");
        }

        //◆ Everything a finalized execution owes, satisfied, except the publication report itself.
        private static ReadinessFacts AwaitingPublication(StorageRoot origin, StorageRoot readRoot,
            PublicationFact localPublication = null, ObservedEffect cleanup = ObservedEffect.Observed)
        {
            return Facts(activation: ActivationAt(origin), terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                localPublication: localPublication, cleanup: cleanup, readRoot: readRoot);
        }

        //◆ A finalized pair read at a root other than the one its binding was persisted for is a portable copy
        //◆ read without its origin. The origin appends its publication report after the finalized boundary, so a
        //◆ copy taken at that boundary cannot carry it and its absence says nothing about the origin's own
        //◆ acknowledgement: that is unestablished acceptance, never this copy's outstanding work. At the origin's
        //◆ own root the same absence stays truthfully owed, a recorded report stays evidence at either location,
        //◆ and any other genuinely unsatisfied duty still decides the answer ahead of this unknown.
        [Fact]
        public void Derive_ReportsUnknownAcceptanceForACopyReadAwayFromItsOwnOriginRoot()
        {
            Readiness copy = _subject.Derive(AwaitingPublication(Origin(), Elsewhere()));
            Assert.Equal(ReadinessKind.Unavailable, copy.Kind);
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, copy.Unavailable);
            Assert.DoesNotContain(PendingWorkReason.PublishOwed, copy.Pending);

            //◆ The origin itself: the identical facts, read where the binding says they were persisted. Nothing
            //◆ is unknown here, so the missing report is this execution's own outstanding publishing work.
            Readiness origin = _subject.Derive(AwaitingPublication(Origin(), Origin()));
            Assert.Equal(ReadinessKind.TerminalPendingWork, origin.Kind);
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(origin.Pending));

            //◆ An unsupplied read root leaves every existing answer exactly as it was.
            Readiness unstated = _subject.Derive(AwaitingPublication(Origin(), null));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(unstated.Pending));

            //◆ A report that IS recorded stays evidence at either location: the copy reads it and is published.
            Readiness carried = _subject.Derive(AwaitingPublication(Origin(), Elsewhere(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Published, carried.Kind);

            //◆ Precedence: another genuinely unsatisfied duty still answers ahead of the unknown acceptance, and
            //◆ publication is not reported owed beside it, because at this root it is not known to be owed.
            Readiness alsoOwed = _subject.Derive(AwaitingPublication(Origin(), Elsewhere(),
                cleanup: ObservedEffect.None));
            Assert.Equal(ReadinessKind.TerminalPendingWork, alsoOwed.Kind);
            Assert.Equal(PendingWorkReason.CleanupOwed, Assert.Single(alsoOwed.Pending));

            //◆ A genuine read failure outranks both, at either root: this is not a route around real damage.
            Readiness damaged = _subject.Derive(Facts(activation: ActivationAt(Origin()),
                commandsStatus: RecordReadStatus.Expired, terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(), readRoot: Elsewhere()));
            Assert.Equal(ReadinessUnavailable.ReadFailed, damaged.Unavailable);
        }

        //◆ Canonical origin roots retain PublishOwed despite trailing separators or ordinal case differences.
        [Fact]
        public void Derive_TreatsATrailingDirectorySeparatorAloneAsTheSameOrigin()
        {
            StorageRoot bare = new StorageRoot("C:\\MW\\t\\rr33\\origin");
            StorageRoot slashed = new StorageRoot("C:\\MW\\t\\rr33\\origin/");
            StorageRoot backslashed = new StorageRoot("C:\\MW\\t\\rr33\\origin\\");

            Readiness sameNoTrailing = _subject.Derive(AwaitingPublication(bare, bare));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(sameNoTrailing.Pending));

            //◆ The persisted binding carries the separator; the read root does not. Still the same origin.
            Readiness bindingSlashed = _subject.Derive(AwaitingPublication(slashed, bare));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(bindingSlashed.Pending));

            //◆ The read root carries it instead; the binding does not. Still the same origin.
            Readiness readRootSlashed = _subject.Derive(AwaitingPublication(bare, slashed));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(readRootSlashed.Pending));

            //◆ Both carry it, and the two separator characters themselves differ. Still the same origin.
            Readiness bothSlashedDifferentChar = _subject.Derive(AwaitingPublication(slashed, backslashed));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(bothSlashedDifferentChar.Pending));

            Readiness unicodeCase = _subject.Derive(AwaitingPublication(
                new StorageRoot("C:\\MW\\t\\rr33\\ÉVIDENCE"), new StorageRoot("c:\\mw\\t\\rr33\\évidence\\")));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(unicodeCase.Pending));

            Readiness sibling = _subject.Derive(AwaitingPublication(
                new StorageRoot("C:\\MW\\t\\rr33\\origin"), new StorageRoot("C:\\MW\\t\\rr33\\origin2\\")));
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, sibling.Unavailable);

            //◆ A genuinely different path, trailing separator aside, stays genuinely unknown: this is a
            //◆ same-origin exemption, never a general tolerance for any two paths that merely resemble each
            //◆ other.
            Readiness genuinelyForeign = _subject.Derive(AwaitingPublication(bare, Elsewhere()));
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, genuinelyForeign.Unavailable);
        }

        private static ReadinessFacts PublishedFacts(TerminalOutcome outcome)
        {
            return Facts(terminal: Terminal(outcome), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(), localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified));
        }

        //◆ Independently vary terminal, closure, jobs, cleanup, finalization and publication; a path is not proof.
        [Fact]
        public void Derive_DistinguishesRunningTerminalPendingPublishedAndFinalizationFailure()
        {
            Readiness running = _subject.Derive(Facts(terminal: null));
            Assert.Equal(ReadinessKind.Running, running.Kind);

            Readiness handoffOwed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: null, captureClosed: Capture(), finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.TerminalPendingWork, handoffOwed.Kind);
            Assert.Equal(PendingWorkReason.HandoffOwed, Assert.Single(handoffOwed.Pending));

            Readiness captureOwed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: null, finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(PendingWorkReason.CaptureOwed, Assert.Single(captureOwed.Pending));

            Readiness jobsPending = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified),
                pendingJobs: ImmutableArray.Create(new PendingJob("job-1", JobStanding.Processing, "encoding"))));
            Assert.Equal(PendingWorkReason.JobsPending, Assert.Single(jobsPending.Pending));

            Readiness published = _subject.Derive(PublishedFacts(TerminalOutcome.Succeeded));
            Assert.Equal(ReadinessKind.Published, published.Kind);

            //◆ A typed local Failed publication wins even though every other step already resolved.
            Readiness finalizationFailed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Failed, "disk full")));
            Assert.Equal(ReadinessKind.FinalizationFailed, finalizationFailed.Kind);
        }

        //◆ Unused absence and lost promised data differ; no published marker masks missing required source facts.
        [Fact]
        public void Derive_PreservesMissingCorruptChangingAndAcceptanceUnknownSources()
        {
            Readiness missing = _subject.Derive(Facts(evidenceStatus: RecordReadStatus.Absent));
            Assert.Equal(ReadinessKind.Unavailable, missing.Kind);
            Assert.Equal(ReadinessUnavailable.ExpectedRecordMissing, missing.Unavailable);

            Readiness corrupt = _subject.Derive(Facts(commandsFault: RecordFault.Corrupt));
            Assert.Equal(ReadinessUnavailable.Corrupt, corrupt.Unavailable);

            Readiness changing = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Changed));
            Assert.Equal(ReadinessUnavailable.Changing, changing.Unavailable);

            Readiness acceptanceUnknown = _subject.Derive(Facts(evidenceFault: RecordFault.Unestablished));
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, acceptanceUnknown.Unavailable);

            //◆ A verified local publication cannot mask a missing required evidence source.
            Readiness notMasked = _subject.Derive(Facts(evidenceStatus: RecordReadStatus.Absent,
                terminal: Terminal(TerminalOutcome.Succeeded), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(), localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Unavailable, notMasked.Kind);
            Assert.Equal(ReadinessUnavailable.ExpectedRecordMissing, notMasked.Unavailable);
        }

        //◆ A positively Absent execution is NotLocated, never ExpectedRecordMissing: the real producer
        //◆ (ReviewRetrieval.Standing) mirrors the same Absent/Missing source answer into BOTH Commands and
        //◆ Evidence when no fold ran, so an unguarded Evidence-first check can never let CommandsStatus ==
        //◆ Absent's own NotLocated branch be reached at all. A genuinely located Commands prefix with its own
        //◆ missing Evidence prefix is a materially different fact and must still answer ExpectedRecordMissing,
        //◆ and every genuine read failure ahead of both in the stated priority order must still win over either.
        [Fact]
        public void Derive_DistinguishesNotLocatedFromExpectedRecordMissingByCommandsStatus()
        {
            //◆ The real producer shape for an execution that was never found at all: both streams answer the
            //◆ identical Absent/Missing pair, because no fold ever ran to tell them apart.
            Readiness absent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Absent,
                commandsFault: RecordFault.Missing, evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessKind.NotLocated, absent.Kind);
            Assert.Equal(ReadinessUnavailable.None, absent.Unavailable);

            //◆ A located Commands prefix (Read) whose own Evidence prefix is genuinely missing is the materially
            //◆ different, already-covered case above: still ExpectedRecordMissing, unaffected by the guard.
            Readiness located = _subject.Derive(Facts(evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessKind.Unavailable, located.Kind);
            Assert.Equal(ReadinessUnavailable.ExpectedRecordMissing, located.Unavailable);

            //◆ A genuine read failure on the absent execution's own Commands stream must still win over NotLocated:
            //◆ Expired is broken-read, checked before the Absent guard is ever reached, and nothing here invents
            //◆ a NotLocated out of a cut-short or damaged read.
            Readiness expiredOverAbsent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Expired,
                evidenceStatus: RecordReadStatus.Expired));
            Assert.Equal(ReadinessUnavailable.ReadFailed, expiredOverAbsent.Unavailable);

            //◆ An incomplete tail on the absent execution's own Commands stream must still win over NotLocated too,
            //◆ by the same existing priority, now exercised on an Absent-shaped pair rather than a Read one.
            Readiness incompleteOverAbsent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Incomplete,
                commandsFault: RecordFault.IncompleteTail, evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessUnavailable.Incomplete, incompleteOverAbsent.Unavailable);
        }

        //◆ Handoff, capture, jobs, cleanup, finalize and publish remain separate reasons with actual job identities.
        [Fact]
        public void Derive_PreservesEveryActualPendingReasonWithoutInventedProgress()
        {
            PendingJob outstanding = new PendingJob("job-outstanding", JobStanding.Pending, "encoding");
            PendingJob done = new PendingJob("job-done", JobStanding.Completed, null);

            Readiness fiveOwed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: null, captureClosed: null, finalized: null, localPublication: null,
                cleanup: ObservedEffect.None,
                pendingJobs: ImmutableArray.Create(outstanding, done)));

            Assert.Equal(ReadinessKind.TerminalPendingWork, fiveOwed.Kind);
            Assert.Equal(new[]
            {
                PendingWorkReason.HandoffOwed, PendingWorkReason.CaptureOwed, PendingWorkReason.JobsPending,
                PendingWorkReason.CleanupOwed, PendingWorkReason.FinalizeOwed
            }, fiveOwed.Pending);
            //◆ Only the genuinely outstanding job is reported, with its own real identity and reason.
            PendingJob onlyPending = Assert.Single(fiveOwed.PendingJobs);
            Assert.Equal("job-outstanding", onlyPending.JobId);
            Assert.Equal(JobStanding.Pending, onlyPending.Standing);
            Assert.Equal("encoding", onlyPending.Reason);

            //◆ Finalize already owed takes precedence; publish is not separately claimed owed on top of it.
            Assert.DoesNotContain(PendingWorkReason.PublishOwed, fiveOwed.Pending);

            Readiness publishOwed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(), localPublication: null));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(publishOwed.Pending));
        }

        //◆ Published evidence does not imply automation success; Failed/Interrupted may still be inspectable.
        [Fact]
        public void Derive_CanPublishEvidenceForFailedOrInterruptedAutomation()
        {
            Readiness failed = _subject.Derive(PublishedFacts(TerminalOutcome.Failed));
            Assert.Equal(ReadinessKind.Published, failed.Kind);

            Readiness interrupted = _subject.Derive(PublishedFacts(TerminalOutcome.Interrupted));
            Assert.Equal(ReadinessKind.Published, interrupted.Kind);
        }
    }
}
