// ◆ Closed, contract-valid read answers of the three owners for one execution (history, evidence inventory,
//   publication) as Derives_ExecutionReadiness consumes them. Values are asymmetric on purpose (distinct ids,
//   revisions and digests per owner) so a swapped or mis-sourced field cannot pass by coincidence.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal static class ReadAnswers
    {
        internal const string ExecutionId = "exec-9c1";
        internal const string TerminalIdentity = "terminal-7f3";

        private static readonly DateTimeOffset Utc = new DateTimeOffset(2026, 10, 25, 9, 30, 0, TimeSpan.Zero);

        private static ObservationTime At(long tick)
        {
            return new ObservationTime("clock-readiness", true, tick, tick + 3, Disposition.Observed, Utc, Utc.AddSeconds(1), TimeShape.Point, TimeSpan.FromTicks(10));
        }

        private static string Hex(char digit)
        {
            return new string(digit, 64);
        }


        internal static FrozenPolicyResolution Policy(FrozenPolicyKind kind)
        {
            switch (kind)
            {
                case FrozenPolicyKind.Resolved:
                    return new FrozenPolicyResolution(kind, Hex('a'), Terms(), InvalidSettingsReason.None);
                case FrozenPolicyKind.Invalid:
                    return new FrozenPolicyResolution(kind, Hex('b'), null, InvalidSettingsReason.Malformed);
                case FrozenPolicyKind.Incompatible:
                    return new FrozenPolicyResolution(kind, Hex('c'), null, InvalidSettingsReason.None);
                default:
                    return new FrozenPolicyResolution(kind, null, null, InvalidSettingsReason.None);
            }
        }

        private static PolicyTerms Terms()
        {
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(500), 640, 360, 70, 200000, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 40, 6, 900, 50000000, 0, TimeSpan.FromSeconds(2), 100);
            return new PolicyTerms(EvidenceSettingsSchema.Current,
                ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)),
                capture, Specification(), new AdmissionTerms(60, 85, "video-encode", TimeSpan.FromSeconds(30)));
        }

        internal static VideoSpecification Specification()
        {
            return new VideoSpecification(640, 360, 2, 400000, 8000000, 20, 4000000, 3);
        }

        private static ActivationSnapshot Activation(FrozenPolicyKind policy)
        {
            var binding = new ExecutionBinding(new StorageRoot("root-q"), ExecutionId, "activation-4");
            return new ActivationSnapshot(binding, "invocation-31", new ExternalReferences("run-8", "test-5", null),
                new LifecycleSettings(TimeSpan.FromMinutes(7), false, 3, true), Policy(policy),
                new DeadlineCoordinates(1200, "clock-readiness", TimeSpan.FromMinutes(7)), At(100), 2, Hex('d'), 5);
        }

        internal sealed class InventoryRead
        {
            internal InventoryRead(EvidenceAnswer answer, ImmutableArray<PendingJob> pendingJobs)
            { Answer = answer; PendingJobs = pendingJobs; }
            internal EvidenceAnswer Answer { get; }
            internal ImmutableArray<PendingJob> PendingJobs { get; }
        }

        internal static ReadExecutionResult HistoryRunning(FrozenPolicyKind policy = FrozenPolicyKind.Resolved)
        {
            var summary = new ExecutionSummary(Activation(policy), null, null, 0, 0, 0, null, false);
            return new ReadExecutionResult(new ExecutionReadPage(
                new ExecutionHistoryPin(Activation(policy).Binding, 11, 700, Hex('8')),
                ExecutionReadSelection.ForSummary(), summary));
        }

        internal static ReadExecutionResult HistoryTerminal(TerminalOutcome outcome = TerminalOutcome.Failed,
            FrozenPolicyKind policy = FrozenPolicyKind.Resolved)
        {
            var terminal = new TerminalSnapshot(TerminalIdentity, outcome, 6, 41, At(900), new TerminalBasis(BasisKind.Lifecycle, "life-12"));
            var summary = new ExecutionSummary(Activation(policy), terminal, new CommandRecordingClosure(40, At(880)),
                6, 6, 3, null, false);
            return new ReadExecutionResult(new ExecutionReadPage(
                new ExecutionHistoryPin(Activation(policy).Binding, 41, 1100, Hex('9')),
                ExecutionReadSelection.ForSummary(), summary));
        }

        internal static ReadExecutionResult HistoryRead(ReadExecutionStatus status,
            ReadUnavailableReason unavailable = ReadUnavailableReason.None, RefusalExplanation refusal = RefusalExplanation.None)
        {
            return new ReadExecutionResult(status, unavailable, refusal);
        }

        internal static InventoryRead EvidenceRead(EvidenceReadStatus status, SourceReadIssue issue = SourceReadIssue.None)
        {
            return new InventoryRead(new EvidenceAnswer(status, null, null, null, issue), ImmutableArray<PendingJob>.Empty);
        }
        private static EvidenceReference Reference(string itemId, long revision, char digit)
        {
            return new EvidenceReference(ExecutionId, itemId, revision, "gen-" + itemId, 2048 + revision, Hex(digit));
        }

        internal static JobSummary Job(string tag, long acceptedRevision, JobDisposition disposition, PendingReason pending)
        {
            var job = new JobRef(ExecutionId, "job-" + tag, "trigger-" + tag, acceptedRevision);
            var producer = new ProducerRef(ExecutionId, "producer-frames", EvidenceSourceKind.BrowserFrames, 1);
            EvidenceReference frameItem = Reference("frame-" + tag, acceptedRevision, 'e');
            var occurrence = new SourceOccurrence("occ-" + tag, null, At(300 + acceptedRevision), false, new ContentBinding(frameItem.Length, frameItem.Sha256));
            var window = new JobWindow("window-" + tag, At(250), At(350), false, ImmutableArray.Create(new JobFrame(frameItem, occurrence)), ImmutableArray<EvidenceGap>.Empty);
            EvidenceReference output = disposition == JobDisposition.Completed ? Reference("video-" + tag, acceptedRevision + 1, 'f') : null;
            JobFailure failure = disposition == JobDisposition.Irrecoverable ? new JobFailure("encoder refused the frames", 0, At(500)) : null;
            return new JobSummary(job, producer, TriggerClass.BlockingFailure, disposition, pending, output, failure, ImmutableArray.Create(window), Specification(), new AttemptSummary(0, 0, 0, null, null));
        }

        internal static InventoryRead EvidenceFound(EvidenceStage stage, params JobSummary[] jobs)
        {
            var pending = new List<PendingJob>();
            foreach (JobSummary job in jobs)
                if (job.Disposition == JobDisposition.Pending || job.Disposition == JobDisposition.Processing)
                    pending.Add(new PendingJob(job.Job, job.Pending));
            Handoff handoff = stage == EvidenceStage.Open ? null : new Handoff(TerminalIdentity, jobs.Length, 23, 5);
            var summary = new EvidenceSummary(stage, new SampleSeriesReference(12, Hex('1'), 19), handoff,
                stage == EvidenceStage.Sealed ? Hex('2') : null,
                stage == EvidenceStage.Sealed ? Completeness.Complete : Completeness.Unknown,
                new EvidenceReadCounts(1, 0, 0, jobs.Length, pending.Count, 0));
            var pin = new InventoryReadPin(Activation(FrozenPolicyKind.Resolved).Binding, 27 + (int)stage, 900, Hex('7'));
            return new InventoryRead(new EvidenceAnswer(EvidenceReadStatus.Ready,
                new EvidenceReadPage(pin, EvidenceReadSelection.ForSummary(), summary), null, null, SourceReadIssue.None),
                ImmutableArray.CreateRange(pending));
        }
        internal static PublicationAnswer PublicationRead(PublicationReadStatus status)
        {
            return new PublicationAnswer(status, null, null, null, PublicationReadIssue.None);
        }

        internal static PublicationAnswer PublicationFound()
        {
            var published = new PublicationRef(ExecutionId, "ns-review-3", Hex('2'), new PublishedFile("foundation.json", 4096, Hex('4')), 1, PublishedReviewEncoding.PagedBundle);
            return new PublicationAnswer(PublicationReadStatus.Found, published, null, null, PublicationReadIssue.None);
        }

        internal static PublicationFailure Failure()
        {
            return new PublicationFailure(PublicationFailureReason.SourcePayloadMismatch, Hex('2'), 1, new PublishedFile("failure.json", 731, Hex('5')), 2);
        }

        internal static PublicationAnswer PublicationFailed(PublicationFailure failure)
        {
            return new PublicationAnswer(PublicationReadStatus.Failed, null, failure, null, PublicationReadIssue.None);
        }
    }
}
