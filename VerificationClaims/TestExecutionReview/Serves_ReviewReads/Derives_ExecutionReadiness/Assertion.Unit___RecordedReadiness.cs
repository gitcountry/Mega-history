//◆ Scope: Checks readiness from recorded source, terminal, work and publication facts.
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

        private static StorageRoot Origin() { return new StorageRoot("C:/test-data/rr33/origin"); }
        private static StorageRoot Elsewhere() { return new StorageRoot("C:/test-data/rr33/published"); }

        //◆ Precondition: Use an activation with an original binding root so the copy comparison is exercised.
        private static ActivationSnapshot ActivationAt(StorageRoot root)
        {
            FrozenPolicyResolution policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "d", null,
                InvalidSettingsReason.None);
            return new ActivationSnapshot(new ExecutionBinding(root, "exec-1", "act-1"), "inv-1", null, null,
                policy, null, null, null, At(1), 1, "digest-1");
        }

        //◆ Invariant:    All finalization duties except publication are established in this arrangement.
        private static ReadinessFacts AwaitingPublication(StorageRoot origin, StorageRoot readRoot,
            PublicationFact localPublication = null, ObservedEffect cleanup = ObservedEffect.Observed)
        {
            return Facts(activation: ActivationAt(origin), terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                localPublication: localPublication, cleanup: cleanup, readRoot: readRoot);
        }

        [Fact]
        public void Derive_ReportsUnknownAcceptanceForACopyReadAwayFromItsOwnOriginRoot()
        {
            Readiness copy = _subject.Derive(AwaitingPublication(Origin(), Elsewhere()));
            Assert.Equal(ReadinessKind.Unavailable, copy.Kind);
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, copy.Unavailable);
            Assert.DoesNotContain(PendingWorkReason.PublishOwed, copy.Pending);

            Readiness origin = _subject.Derive(AwaitingPublication(Origin(), Origin()));
            Assert.Equal(ReadinessKind.TerminalPendingWork, origin.Kind);
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(origin.Pending));

            Readiness unstated = _subject.Derive(AwaitingPublication(Origin(), null));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(unstated.Pending));

            Readiness carried = _subject.Derive(AwaitingPublication(Origin(), Elsewhere(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Published, carried.Kind);

            //◆ Invariant:    A different outstanding duty takes precedence over the copy's unknown acceptance without
            //◆               inventing PublishOwed.
            Readiness alsoOwed = _subject.Derive(AwaitingPublication(Origin(), Elsewhere(),
                cleanup: ObservedEffect.None));
            Assert.Equal(ReadinessKind.TerminalPendingWork, alsoOwed.Kind);
            Assert.Equal(PendingWorkReason.CleanupOwed, Assert.Single(alsoOwed.Pending));

            Readiness damaged = _subject.Derive(Facts(activation: ActivationAt(Origin()),
                commandsStatus: RecordReadStatus.Expired, terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(), readRoot: Elsewhere()));
            Assert.Equal(ReadinessUnavailable.ReadFailed, damaged.Unavailable);
        }

        //◆ Scope:        Vary case and trailing separators on either canonical root. Compare with a genuinely different
        //◆               path.
        [Fact]
        public void Derive_TreatsATrailingDirectorySeparatorAloneAsTheSameOrigin()
        {
            StorageRoot bare = new StorageRoot("C:\\MW\\t\\rr33\\origin");
            StorageRoot slashed = new StorageRoot("C:\\MW\\t\\rr33\\origin/");
            StorageRoot backslashed = new StorageRoot("C:\\MW\\t\\rr33\\origin\\");

            Readiness sameNoTrailing = _subject.Derive(AwaitingPublication(bare, bare));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(sameNoTrailing.Pending));

            Readiness bindingSlashed = _subject.Derive(AwaitingPublication(slashed, bare));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(bindingSlashed.Pending));

            Readiness readRootSlashed = _subject.Derive(AwaitingPublication(bare, slashed));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(readRootSlashed.Pending));

            Readiness bothSlashedDifferentChar = _subject.Derive(AwaitingPublication(slashed, backslashed));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(bothSlashedDifferentChar.Pending));

            Readiness unicodeCase = _subject.Derive(AwaitingPublication(
                new StorageRoot("C:\\MW\\t\\rr33\\ÉVIDENCE"), new StorageRoot("c:\\mw\\t\\rr33\\évidence\\")));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(unicodeCase.Pending));

            Readiness sibling = _subject.Derive(AwaitingPublication(
                new StorageRoot("C:\\MW\\t\\rr33\\origin"), new StorageRoot("C:\\MW\\t\\rr33\\origin2\\")));
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, sibling.Unavailable);

            Readiness genuinelyForeign = _subject.Derive(AwaitingPublication(bare, Elsewhere()));
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, genuinelyForeign.Unavailable);
        }

        private static ReadinessFacts PublishedFacts(TerminalOutcome outcome)
        {
            return Facts(terminal: Terminal(outcome), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(), localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified));
        }

        //◆ Scope:        Vary terminal, closure, jobs, cleanup, finalization and publication independently.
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

            Readiness finalizationFailed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Failed, "disk full")));
            Assert.Equal(ReadinessKind.FinalizationFailed, finalizationFailed.Kind);
        }

        //◆ Scope:        Contrast NoConfiguredCoverage, a known policy outcome, with genuinely failed or unavailable
        //◆               policy resolution on both the Running and established local-publication paths.
        [Fact]
        public void Derive_TreatsNoConfiguredCoverageAsAKnownPolicyDistinctFromUnavailableOrInvalidResolution()
        {
            //◆ Invariant:    A genuine NoConfiguredCoverage resolution carries no terms, digest or invalid reason:
            //◆               the deployed settings file is positively absent, not unread or malformed.
            FrozenPolicyResolution noCoverage = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage,
                null, null, InvalidSettingsReason.None);
            ActivationSnapshot noCoverageActivation = new ActivationSnapshot(null, "inv-1", null, null, noCoverage,
                null, null, null, At(1), 1, "digest-1");

            Readiness running = _subject.Derive(Facts(activation: noCoverageActivation, terminal: null));
            Assert.Equal(ReadinessKind.Running, running.Kind);
            Assert.Equal(ReadinessUnavailable.None, running.Unavailable);

            Readiness published = _subject.Derive(Facts(activation: noCoverageActivation,
                terminal: Terminal(TerminalOutcome.Succeeded), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Published, published.Kind);

            //◆ Invariant:    Invalid and Unavailable policy kinds remain genuine resolution failures, unaffected by
            //◆               the known-absence exclusion above.
            Readiness invalid = _subject.Derive(Facts(activation: Activation(FrozenPolicyKind.Invalid), terminal: null));
            Assert.Equal(ReadinessKind.Unavailable, invalid.Kind);
            Assert.Equal(ReadinessUnavailable.PolicyResolutionFailed, invalid.Unavailable);

            Readiness unavailablePolicy = _subject.Derive(Facts(activation: Activation(FrozenPolicyKind.Unavailable),
                terminal: Terminal(TerminalOutcome.Succeeded), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(),
                localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Unavailable, unavailablePolicy.Kind);
            Assert.Equal(ReadinessUnavailable.PolicyResolutionFailed, unavailablePolicy.Unavailable);
        }

        //◆ Scope:        Distinguish unused absence and lost source facts even beside a verified publication.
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

            Readiness notMasked = _subject.Derive(Facts(evidenceStatus: RecordReadStatus.Absent,
                terminal: Terminal(TerminalOutcome.Succeeded), handoff: Handoff(), captureClosed: Capture(),
                finalized: Finalized(), localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified)));
            Assert.Equal(ReadinessKind.Unavailable, notMasked.Kind);
            Assert.Equal(ReadinessUnavailable.ExpectedRecordMissing, notMasked.Unavailable);
        }

        //◆ Scope:        Feed the classifier the mirrored Absent and Missing source shape used when no fold ran.
        //◆               Contrast it with a located Commands source missing Evidence and with higher-priority read
        //◆               failures.
        [Fact]
        public void Derive_DistinguishesNotLocatedFromExpectedRecordMissingByCommandsStatus()
        {
            Readiness absent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Absent,
                commandsFault: RecordFault.Missing, evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessKind.NotLocated, absent.Kind);
            Assert.Equal(ReadinessUnavailable.None, absent.Unavailable);

            Readiness located = _subject.Derive(Facts(evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessKind.Unavailable, located.Kind);
            Assert.Equal(ReadinessUnavailable.ExpectedRecordMissing, located.Unavailable);

            Readiness expiredOverAbsent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Expired,
                evidenceStatus: RecordReadStatus.Expired));
            Assert.Equal(ReadinessUnavailable.ReadFailed, expiredOverAbsent.Unavailable);

            Readiness incompleteOverAbsent = _subject.Derive(Facts(commandsStatus: RecordReadStatus.Incomplete,
                commandsFault: RecordFault.IncompleteTail, evidenceStatus: RecordReadStatus.Absent,
                evidenceFault: RecordFault.Missing));
            Assert.Equal(ReadinessUnavailable.Incomplete, incompleteOverAbsent.Unavailable);
        }

        [Fact]
        public void Derive_DistinguishesUnestablishedCleanupFromAnObservedFailedAttempt()
        {
            foreach (ObservedEffect cleanup in new[] { ObservedEffect.None, ObservedEffect.Unknown,
                ObservedEffect.Failed, ObservedEffect.Observed })
            {
                Readiness answer = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                    handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(),
                    localPublication: Publication(PublicationScope.Local, PublicationStanding.Verified),
                    cleanup: cleanup));
                bool owed = cleanup == ObservedEffect.None || cleanup == ObservedEffect.Unknown;
                Assert.Equal(owed ? ReadinessKind.TerminalPendingWork : ReadinessKind.Published, answer.Kind);
                Assert.Equal(owed, answer.Pending.Contains(PendingWorkReason.CleanupOwed));
                Assert.Equal(owed ? 1 : 0, answer.Pending.Length);
            }
        }

        //◆ Invariant:    Pending reasons remain distinct and retain actual job identities.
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
            PendingJob onlyPending = Assert.Single(fiveOwed.PendingJobs);
            Assert.Equal("job-outstanding", onlyPending.JobId);
            Assert.Equal(JobStanding.Pending, onlyPending.Standing);
            Assert.Equal("encoding", onlyPending.Reason);

            Assert.DoesNotContain(PendingWorkReason.PublishOwed, fiveOwed.Pending);

            Readiness publishOwed = _subject.Derive(Facts(terminal: Terminal(TerminalOutcome.Succeeded),
                handoff: Handoff(), captureClosed: Capture(), finalized: Finalized(), localPublication: null));
            Assert.Equal(PendingWorkReason.PublishOwed, Assert.Single(publishOwed.Pending));
        }

        //◆ BoundInference:
        //◆   From:       The Failed and Interrupted terminal controls.
        //◆   Warrants:   Either terminal outcome can coexist with Published readiness.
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
