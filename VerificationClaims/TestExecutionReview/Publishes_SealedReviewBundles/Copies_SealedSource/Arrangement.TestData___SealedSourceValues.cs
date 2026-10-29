// ◆ Closed sealed-source values for the bundle cases: a foundation and samples that set every field to a distinct
//   value (unpaired surrogates, offsets, NaN, null beside empty), and payload references bound to their bytes.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ReviewRows
    {
        internal ReviewRows(ContentKind content, ExecutionSpine spine, ImmutableArray<TimelineEntry> timeline,
            ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers,
            ImmutableArray<EvidenceGap> gaps, string digest)
        { Content = content; Spine = spine; Timeline = timeline; Index = index; Jobs = jobs; Triggers = triggers; Gaps = gaps; SourceManifestDigest = digest; }
        internal ContentKind Content { get; }
        internal ExecutionSpine Spine { get; }
        internal ImmutableArray<TimelineEntry> Timeline { get; }
        internal ImmutableArray<IndexEntry> Index { get; }
        internal ImmutableArray<SealedJob> Jobs { get; }
        internal ImmutableArray<TriggerFact> Triggers { get; }
        internal ImmutableArray<EvidenceGap> Gaps { get; }
        internal string SourceManifestDigest { get; }
    }

    internal static class SealedSourceValues
    {
        internal const string ExecutionId = "exec-1";
        internal const string ManifestDigest = "manifest-digest-1";

        internal static ObservationTime Time(int n)
        {
            return new ObservationTime("clock-" + n + "\uD800", n % 2 == 0, 1000 + n, 2000 + n, (Disposition)(n % 3),
                new DateTimeOffset(630822816000000000 + n, TimeSpan.FromMinutes(n % 5 * 30 - 60)), new DateTimeOffset(630822816000000000 + 2 * n, TimeSpan.Zero),
                (TimeShape)(n % 2), TimeSpan.FromTicks(n + 1));
        }

        internal static string Sha(byte[] bytes)
        {
            using (var sha = new SHA256Managed())
            {
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            }
        }

        internal static EvidenceReference Item(string itemId, byte[] bytes)
        {
            return new EvidenceReference(ExecutionId, itemId, 11, "gen-" + itemId, bytes.Length, Sha(bytes));
        }

        internal static MachineSample Sample(int n)
        {
            var scope = new OwnedScope("scope-" + n, (OwnedScopeKind)(n % 2));
            var own = new OwnProcessSample(new ProcessRef(4000 + n, new DateTimeOffset(630822816000000000 + n, TimeSpan.FromHours(2)), n % 3 == 0 ? null : scope),
                new Measured<double>(Disposition.Observed, n == 2 ? double.NaN : 0.25 * n), new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(7 * n)),
                new Measured<long>(Disposition.Unavailable, -n), new Measured<long>(Disposition.Observed, long.MaxValue - n), new Measured<long>(Disposition.Observed, n));
            return new MachineSample(new Measured<double>(Disposition.Observed, 12.5 + n), new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(10 + n)), new Measured<long>(Disposition.Observed, 256 + n), new Measured<long>(Disposition.Unavailable, 0),
                new Measured<long>(Disposition.Observed, long.MinValue + n), n % 2 == 0 ? ImmutableArray.Create(own, null) : ImmutableArray<OwnProcessSample>.Empty, n % 4 == 3 ? null : Time(n));
        }

        internal static ImmutableArray<MachineSample> Samples(int count)
        {
            var samples = new MachineSample[count];
            for (int i = 0; i < count; i++) samples[i] = Sample(i);
            return ImmutableArray.Create(samples);
        }

        internal static ReviewRows Foundation(string manifestDigest, SampleSeriesReference series, ImmutableArray<IndexEntry> index)
        {
            var command = new CommandReference(ExecutionId, "admission-1", 4);
            var session = new ObservedSession("session-1", 2);
            var meaning = new ProtectedCommandMeaning("authored-1", 9, CommandIntent.WaitCondition, "wait", "#target", null, "session-1", "input-digest",
                WaitIntent.Verification, "page", ImmutableArray.Create("f1", null, ""), null, TimeSpan.FromSeconds(30), "settings", new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty));
            var cells = ImmutableArray.Create(new ComparisonCell(1, "col", "exp", Disposition.Absent, null, "matcher", true), null);
            var observations = new CommandObservations("provider-code", ImmutableArray.Create(new CommandDetail("d1", null, "stage", Disposition.Unavailable, Time(3), cells)),
                ImmutableArray.Create(new ResultDiagnostic("kind", "message \uDC00", 5, null)), DiagnosticsCollection.Interrupted,
                ImmutableArray.Create(new ResultPoll(0, false, Time(4)), new ResultPoll(1, true, null)), session, Time(5), true, false, TimeSpan.FromMilliseconds(1500), Time(6));
            var bare = new CommandObservations(null, default(ImmutableArray<CommandDetail>), ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                default(ImmutableArray<ResultPoll>), null, null, false, true, null, null);
            var fact = new CommandFact(new CommandAdmission(command, meaning, EffectiveClassification.ContinuationPermitted, Time(1), 17), CommandStage.Completed,
                new EffectIssuance("attempt-1", EffectReason.ProvenIdempotent, "because", 18), new ObjectiveResult(ObjectiveResultKind.WaitExpired, observations),
                UncertaintyKind.ProviderLost, bare, ContinuationKind.Stop, 3, 19);
            var lifecycle = new LifecycleFact("life-1", LifecycleFactKind.Participant, BoundaryKind.Encoder, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown,
                TerminalDeliveryStanding.Undeliverable, "participant-1", new ParticipantIdentity(321, new DateTimeOffset(630822816000000000, TimeSpan.FromHours(-5)), "role"),
                command, Time(7), Time(8), Time(16), OwnClosureScope.Session, session, null, new LiveAuthorityEnd(2, 3), 20);
            var bareLifecycle = new LifecycleFact(null, LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, null, null, null, null, null, OwnClosureScope.None, null, null, null, 21);
            var timeline = ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Command, fact, null), new TimelineEntry(TimelineEntryKind.Lifecycle, null, lifecycle),
                new TimelineEntry(TimelineEntryKind.Lifecycle, null, bareLifecycle), null);
            var obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.EvidenceDegradation);
            var terms = new PolicyTerms("mega-evidence-terms/v1", ImmutableArray.Create(obligation, new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Required, null), null),
                new CaptureTerms(TimeSpan.FromMilliseconds(200), 1280, 720, 80, 500000, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(30), 100, 5, 1000, 1L << 33, 1L << 30, TimeSpan.FromSeconds(1), 64),
                new VideoSpecification(1280, 720, 5, 800000, 1L << 31, 50, 1L << 26, 4), new AdmissionTerms(30, 90, "scope", TimeSpan.FromMinutes(5)));
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "policy-digest", terms, InvalidSettingsReason.OldFormat);
            var terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Interrupted, 4, 22, Time(9), new TerminalBasis(BasisKind.Lifecycle, "life-1"));
            var spine = new ExecutionSpine(ExecutionId, new ExternalReferences("run", null, "attempt"), terminal, series, policy, Completeness.Incomplete);
            var gap = new EvidenceGap("gap-1", obligation, EvidenceRequirement.Required, GapKind.ProducerLost, "stage", Time(10), null, "diagnostics");
            var producer = new ProducerRef(ExecutionId, "producer-1", EvidenceSourceKind.BrowserFrames, 6);
            var occurrence = new SourceOccurrence("occurrence-1", session, Time(11), true, new ContentBinding(42, "binding-sha"));
            var frameItem = new EvidenceReference(ExecutionId, "frame-1", 12, "gen", 42, "frame-sha");
            var job = new JobRef(ExecutionId, "job-1", "trigger-1", 13);
            var windows = ImmutableArray.Create(new JobWindow("window-1", Time(12), Time(13), true, ImmutableArray.Create(new JobFrame(frameItem, occurrence), new JobFrame(null, null)),
                ImmutableArray.Create(gap)), null);
            var jobs = ImmutableArray.Create(new SealedJob(job, producer, TriggerClass.ExecutionTimeout, JobDisposition.Irrecoverable, null, new JobFailure("reason", 7, Time(14)), windows, Attempts()),
                new SealedJob(null, null, TriggerClass.ContinuedFailure, JobDisposition.Completed, frameItem, null, default(ImmutableArray<JobWindow>), null));
            var triggers = ImmutableArray.Create(new TriggerFact("trigger-1", TriggerClass.BlockingFailure, new TriggerSource(TriggerSourceKind.VideoJob, "job-1"), command, Time(15),
                ContinuationKind.Continue, true, EvidenceRequirement.Optional, ImmutableArray.Create(job), "footage-gap", null),
                new TriggerFact("trigger-2", TriggerClass.EvidenceDegradation, null, null, null, null, false, null, ImmutableArray<JobRef>.Empty, null, "coverage-gap"));
            return new ReviewRows(ContentKind.FailureOrInterruption, spine, timeline, index, jobs, triggers, ImmutableArray.Create(gap, null), manifestDigest);
        }

        // [Constraint] a nontrivial bounded summary whose every field differs, so a codec that drops, reorders or
        //   shares a field cannot round-trip it: distinct counts, a latest Open attempt with no finding, and a
        //   different last found-unclosed one whose FoundAt is present.
        internal static AttemptSummary Attempts()
        {
            return new AttemptSummary(3, 2, 1,
                new AttemptFact(3, "attempt-3", 4242, new DateTimeOffset(2026, 10, 27, 22, 12, 35, 396, TimeSpan.Zero), Time(71), AttemptState.Open, null),
                new AttemptFact(2, "attempt-2", 1717, new DateTimeOffset(2026, 10, 27, 21, 1, 2, 3, TimeSpan.FromHours(2)), Time(72), AttemptState.FoundUnclosed, Time(73)));
        }

        internal static IndexEntry Entry(EvidenceReference item, SealedPayload payload, bool reviewCopy)
        {
            var use = new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, new CommandReference(ExecutionId, "admission-1", 4), "window-1", TriggerClass.ContinuationThreshold);
            var bare = new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Optional, null, null, null);
            return new IndexEntry(item, new ProducerRef(ExecutionId, "producer-2", EvidenceSourceKind.VerificationStills, 1),
                new SourceOccurrence("occurrence-" + item.ItemId, null, null, false, null), new ItemUseSummary(item, ItemUseSetStanding.Present, 3, true, false), payload, reviewCopy);
        }
    }
}
