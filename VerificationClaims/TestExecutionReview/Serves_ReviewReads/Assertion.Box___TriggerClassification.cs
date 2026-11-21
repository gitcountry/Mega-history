//◆ Scope: Compares public row triggers and overview coverage over the same typed Record facts.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class TriggerClassificationBoxTest
    {
        private const string Execution = "exec-classification";
        private static readonly TriggerClass[] VideoClasses =
        {
            TriggerClass.BlockingFailure, TriggerClass.ContinuedFailure, TriggerClass.ContinuationThreshold,
            TriggerClass.ExecutionTimeout, TriggerClass.InterruptionOrBoundaryLoss
        };

        //◆ Scope:
        //◆   Covers:     Both real classifiers behind Review's composition, with literal class and count expectations.
        //◆               Separate prefixes keep mutually terminal command courses apart. The soft edge is 3, then 4.
        //◆   Excludes:   Record-byte validation, physical source loss, or video availability. Record rows are supplied.
        [Fact]
        public void RowsAndCoverage_ClassifyTheSameSupportedFailures_AtTheFrozenSoftMaximum()
        {
            Agrees("blocking", new[] { Result(1, EffectiveClassification.Blocking, 0) }, false,
                TriggerClass.BlockingFailure);
            Agrees("at-soft-maximum", new[] { Soft(1), Soft(2), Soft(3) }, false,
                TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure);
            Agrees("past-soft-maximum", new[] { Soft(1), Soft(2), Soft(3), Soft(4) }, false,
                TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure, TriggerClass.ContinuedFailure,
                TriggerClass.ContinuationThreshold);
            Agrees("deadline", new[] { Life(1, LifecycleFactKind.Deadline, BoundaryKind.None, false) }, false,
                TriggerClass.ExecutionTimeout);
            Agrees("chrome-loss", new[] { Life(1, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                false) }, false, TriggerClass.InterruptionOrBoundaryLoss);
            //◆ BoundInference: The resource gap supplies the degradation; owned close and worker exit add none.
            Agrees("owned-close-and-worker-exit", new[]
            {
                Life(1, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, true),
                Life(2, LifecycleFactKind.BoundaryObservation, BoundaryKind.SharedVideoWorker, false)
            }, true, TriggerClass.EvidenceDegradation);
        }

        private static void Agrees(string name, RecordedCommand[] commands, bool resourceMissing,
            params TriggerClass[] expected)
        {
            new LocateWaitRoot("trigger-agreement-" + name).Run(root =>
            {
                var binding = new ExecutionBinding(root.Physical, Execution, "activation-01");
                var record = new BoxRecordSource();
                var commandPrefix = new RecordPrefix(binding, RecordStream.Commands, "commands", 4096,
                    commands.Length, "commands-chain");
                var evidencePrefix = new RecordPrefix(binding, RecordStream.Evidence, "evidence", 4096, 0,
                    "evidence-chain");
                var obligations = VideoClasses.Select(kind => new EvidenceObligation(EvidenceSourceKind.FailureVideo,
                    EvidenceRequirement.Required, kind)).ToImmutableArray();
                var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 640, 480, 55, 196608,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152,
                    TimeSpan.FromSeconds(1), 256);
                var terms = new PolicyTerms("mega-evidence-terms/v1", obligations, capture,
                    new VideoSpecification(640, 480, 4, 700000, 100663296),
                    new AdmissionTerms(100, 100, "machine", TimeSpan.Zero));
                var policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "profile-classification", terms,
                    InvalidSettingsReason.None);
                var activation = new ActivationSnapshot(binding, "invocation-01", null,
                    new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false), policy, null, null, null,
                    At(0), 0, "meaning-classification");
                var activationRow = new RecordedCommand(0, CommandFactKind.Activation, activation, null, null,
                    null, null, null, null, null);
                var gap = new GapFact("resource-gap", "resource", EvidenceSourceKind.ResourceSeries,
                    resourceMissing ? GapKind.Missing : GapKind.Unknown, "the supplied resource interval",
                    null, null, new MissingExtent(At(0), At(1), "the supplied resource interval"),
                    new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null), At(1));
                record.SetSource(Execution, root.Physical, commandPrefix, evidencePrefix);
                record.SetCommandRows(commandPrefix, new[] { activationRow }.Concat(commands).ToArray());
                record.SetEvidenceRows(evidencePrefix, new RecordedEvidence(0, EvidenceFactKind.Gap, null, null,
                    null, null, gap, null, null, null, null));

                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record,
                    new ReviewReadLimits(2, 64, 50, 8 * 65536, 16, 65536), TimeProvider.System);
                root.RegisterRetirements(offer.Retirements);
                var filter = new ReviewFilter(0, 0, default, false, null, null, default, default, default, default);
                ReviewSlice rows = offer.Review.ReadReview(new ReadReviewRequest(binding, filter, 50, 1 << 20,
                    null, Cut()), CancellationToken.None);
                ReviewAnswer overview = offer.Review.OpenReview(new OpenReviewRequest(binding, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, rows.Status);
                Assert.Equal(ReviewFault.None, rows.Fault);
                Assert.Null(rows.After);
                Assert.Equal(ReviewStatus.Found, overview.Status);
                Assert.Equal(ReviewFault.None, overview.Fault);
                Assert.Equal(expected.OrderBy(kind => kind), rows.Triggers.Select(trigger => trigger.Class)
                    .OrderBy(kind => kind));

                CoverageItem[] video = overview.Overview.Completeness.Items
                    .Where(item => item.Source == EvidenceSourceKind.FailureVideo).ToArray();
                Assert.Equal(expected.Where(kind => kind != TriggerClass.EvidenceDegradation).Distinct()
                    .OrderBy(kind => kind), video.Select(item => item.TriggerClass.Value)
                    .OrderBy(kind => kind));
                foreach (CoverageItem item in video)
                    Assert.Equal((long)expected.Count(kind => kind == item.TriggerClass), item.Expected);
                CoverageItem resources = Assert.Single(overview.Overview.Completeness.Items,
                    item => item.Source == EvidenceSourceKind.ResourceSeries);
                Assert.Equal(resourceMissing ? CoverageStanding.Missing : CoverageStanding.Pending,
                    resources.Standing);
            });
        }

        private static RecordedCommand Soft(int count)
        {
            return Result(count, EffectiveClassification.ContinuationPermitted, count);
        }

        private static RecordedCommand Result(int sequence, EffectiveClassification classification, int softCount)
        {
            var reference = new CommandReference(Execution, "admission-" + sequence, sequence);
            var admission = new CommandAdmission(reference, null, classification, At(sequence), sequence);
            var result = new CommandFact(admission, CommandStage.Completed, null,
                new ObjectiveResult(ObjectiveResultKind.Failed, null), UncertaintyKind.None, null,
                classification == EffectiveClassification.Blocking || softCount > 3
                    ? ContinuationKind.Stop : ContinuationKind.Continue,
                softCount, sequence);
            return new RecordedCommand(sequence, CommandFactKind.Result, null, result, null, null, null, null, null, null);
        }

        private static RecordedCommand Life(int sequence, LifecycleFactKind kind, BoundaryKind boundary, bool ownClose)
        {
            var fact = new LifecycleFact("lifecycle-" + sequence, kind, boundary,
                kind == LifecycleFactKind.Deadline ? BoundaryObservationKind.None
                    : BoundaryObservationKind.ProcessExitObserved,
                ObservedEffect.Observed, TerminalDeliveryStanding.None,
                null, null, null, At(sequence), At(sequence), ownClose ? At(0) : null,
                ownClose ? OwnClosureScope.Execution : OwnClosureScope.None, null, null, sequence);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, null, null, null, null, null);
        }

        private static ObservationTime At(long tick)
        {
            return new ObservationTime("host-monotonic", true, tick, tick + 1, Disposition.Absent,
                default, default, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
