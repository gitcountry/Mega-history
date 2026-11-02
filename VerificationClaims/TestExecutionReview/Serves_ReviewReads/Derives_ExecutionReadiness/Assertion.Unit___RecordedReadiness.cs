//◆ Declares owed readiness from recorded source, terminal, work and publication facts.
//◆ Best-known arts: decision-table testing; explicit uncertainty partitions.
//◇ Minimal sufficiency: Passive facts need no publication store, background work or filesystem fixture.
using System;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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
            ObservedEffect cleanup = ObservedEffect.Observed)
        {
            return new ReadinessFacts(commandsStatus, commandsFault, evidenceStatus, evidenceFault,
                activation ?? Activation(), terminal, handoff, captureClosed,
                pendingJobs ?? ImmutableArray<PendingJob>.Empty, null, finalized, localPublication,
                configuredPublication, cleanup);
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
