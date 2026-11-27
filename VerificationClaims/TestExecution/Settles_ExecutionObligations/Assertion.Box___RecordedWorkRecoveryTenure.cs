//◆ Scope: Checks pass-boundary custody, media admission, still progress and lost acknowledgements through Record.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Scope:        Checks what a recovery pass does with its record course through the real Record: it gives the
    //◆               course back at each pass boundary, asks media only with no course held, writes a lost
    //◆               acknowledgement again, and leaves an owed read cursor, or a verification its encoder refused
    //◆               and may keep, to retirement.
    public sealed partial class RecordedWorkRecoveryTest
    {
        //◆ Scope:
        //◆   Covers:     One worker through real dispatch, Record and publication when two stills share a frame and a
        //◆               later still needs its own frame. A later execution uses the same root.
        //◆   Excludes:   Native JPEG decoding and process exit.
        [Fact]
        public void Recovery_PublishesADistinctStill_WhenEarlierRowsShareOneQualifiedFrame()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "shared-still-" + Token());
            string origin = Path.Combine(owned, "origin");
            string destination = Path.Combine(owned, "published");
            Directory.CreateDirectory(origin);
            var root = new StorageRoot(origin);
            ExecutionBinding target = ExecutionIdentity.BindInvocation(root, "invocation-shared-still-" + Token());
            ExecutionBinding successor = ExecutionIdentity.BindInvocation(root, "invocation-later-still-" + Token());
            var producers = new List<IRecordControl>();
            var media = new ExactStillQualification();
            WorkerObligationsOffer worker = null;
            try
            {
                byte[] otherBytes = { 4, 8, 15, 16, 23, 42 };
                FrameReference shared = StillFrame(root, target, "frame-shared.jpg", KnownBytes, 1);
                FrameReference distinct = StillFrame(root, target, "frame-distinct.jpg", otherBytes, 2);
                ExecutionFactsOffer record = HandedOffStills(target, producers, shared, distinct);
                worker = StillWorker(root, owned, destination, record, record.Courses, media);
                DispatchSummary pass = worker.Dispatch.RunDispatch(new RunDispatchRequest(target, Cut()),
                    CancellationToken.None);
                Assert.Equal(DispatchStanding.Pending, pass.Standing);
                Assert.Equal(shared.Content.Sha256, Assert.Single(media.Asked));
                Assert.Empty(ArtifactsOf(record, root, target));

                string laterFrame = Path.Combine(origin, successor.ExecutionId, "frames", "frame-unpromised.jpg");
                ExecutionFactsOffer later = SucceededLeavingAFrame(root, successor, producers, laterFrame);
                for (int sweep = 0; sweep < 8; sweep++)
                {
                    pass = worker.Dispatch.RunDispatch(new RunDispatchRequest(target, Cut()), CancellationToken.None);
                    if (pass.TraversalComplete && pass.Settled == 2) break;
                }

                Assert.NotNull(later.Read.ReadSources(root, successor, Cut(), CancellationToken.None).Finalized);
                Assert.Equal(PublicationStanding.Verified,
                    Scoped(PublicationsOf(later, root, successor), PublicationScope.Configured).Standing);
                QualifiedArtifact[] artifacts = ArtifactsOf(record, root, target);
                Assert.Contains(artifacts, artifact => artifact.RelativePath == shared.RelativePath);
                Assert.True(Array.Exists(artifacts, artifact => artifact.RelativePath == distinct.RelativePath),
                    "the shared frame was recorded as an artifact, but the distinct still never qualified");
                Assert.Equal(2, artifacts.Length);
                Assert.Equal(new[] { shared.Content.Sha256, distinct.Content.Sha256 }, media.Asked);
                Assert.NotNull(record.Read.ReadSources(root, target, Cut(), CancellationToken.None).Finalized);
                Assert.Equal(PublicationStanding.Verified,
                    Scoped(PublicationsOf(record, root, target), PublicationScope.Configured).Standing);
                string published = Path.Combine(destination, target.ExecutionId, "frames");
                Assert.Equal<byte>(KnownBytes, File.ReadAllBytes(Path.Combine(published, "frame-shared.jpg")));
                Assert.Equal<byte>(otherBytes, File.ReadAllBytes(Path.Combine(published, "frame-distinct.jpg")));
                Assert.True(pass.TraversalComplete);
                Assert.Equal(DispatchStanding.Idle, pass.Standing);
                Assert.Equal(2, pass.Settled);
            }
            catch (Exception primary)
            {
                List<string> owed = worker == null ? new List<string>() : Retired(worker);
                owed.AddRange(Closed(producers));
                if (owed.Count > 0)
                    throw new AggregateException("recovery custody remains owed at " + owned, primary,
                        new InvalidOperationException(string.Join("; ", owed)));
                throw;
            }
            List<string> retirement = Retired(worker);
            retirement.AddRange(Closed(producers));
            Removed(owned, retirement);
        }

        //◆ Scope: Checks separate gaps for two qualification refusals of one frame, followed by a distinct still.
        [Fact]
        public void Recovery_PublishesTheDistinctStill_AfterRecordingBothSharedFrameRefusals()
        {
            RefusedStillAliases(false);
        }

        //◆ Scope:
        //◆   Covers:     Real Record rejects the second gap at its spent write cut. The same worker retries that
        //◆               exact gap, then qualifies and publishes the distinct still.
        //◆   Excludes:   Native JPEG decoding and process exit.
        [Fact]
        public void Recovery_PublishesTheDistinctStill_AfterRetryingAnExpiredGapForTheLastAlias()
        {
            RefusedStillAliases(true);
        }

        private static void RefusedStillAliases(bool expireGap)
        {
            const string firstGap = "recovered-still-still-one";
            const string lastGap = "recovered-still-still-two";
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "still-gap-" + Token());
            string origin = Path.Combine(owned, "origin");
            string destination = Path.Combine(owned, "published");
            Directory.CreateDirectory(origin);
            var root = new StorageRoot(origin);
            ExecutionBinding target = ExecutionIdentity.BindInvocation(root, "invocation-still-gap-" + Token());
            var producers = new List<IRecordControl>();
            WorkerObligationsOffer worker = null;
            try
            {
                byte[] otherBytes = { 4, 8, 15, 16, 23, 42 };
                FrameReference shared = StillFrame(root, target, "frame-shared.jpg", KnownBytes, 1);
                FrameReference distinct = StillFrame(root, target, "frame-distinct.jpg", otherBytes, 2);
                ExecutionFactsOffer record = HandedOffStills(target, producers, shared, distinct);
                var replies = new RecordReplies(record.Courses) { ExpiringGap = expireGap ? lastGap : null };
                var media = new ExactStillQualification(shared.Content.Sha256);
                long stamps = 0;
                var host = new NoHostReading(() =>
                {
                    long tick = ++stamps;
                    return new ClockReading(tick, Observed(tick));
                });
                worker = StillWorker(root, owned, destination, record, replies, media, host);
                bool observedExpiry = false;
                DispatchSummary pass = null;
                for (int sweep = 0; sweep < 8; sweep++)
                {
                    pass = worker.Dispatch.RunDispatch(new RunDispatchRequest(target, Cut()), CancellationToken.None);
                    if (!observedExpiry && replies.ExpiredGap != null)
                    {
                        Assert.Equal(DispatchStanding.Expired, pass.Standing);
                        Assert.Equal(firstGap, Assert.Single(StillGaps(record, root, target)).Identity);
                        Assert.Equal(new[] { shared.Content.Sha256, shared.Content.Sha256 }, media.Asked);
                        observedExpiry = true;
                    }
                    if (pass.TraversalComplete && pass.Settled == 1) break;
                }
                Assert.Equal(expireGap, observedExpiry);
                List<GapFact> recorded = StillGaps(record, root, target);
                Assert.Collection(recorded, gap => Assert.Equal(firstGap, gap.Identity),
                    gap => Assert.Equal(lastGap, gap.Identity));
                Assert.All(recorded, gap => Assert.Equal(GapKind.Truncated, gap.Kind));
                if (observedExpiry)
                {
                    Assert.Equal(replies.ExpiredGap.Observed.ReceiptTick, recorded[1].Observed.ReceiptTick);
                    Assert.Equal(replies.ExpiredGap.Observed.ClockDomain, recorded[1].Observed.ClockDomain);
                }
                QualifiedArtifact[] artifacts = ArtifactsOf(record, root, target);
                Assert.True(artifacts.Length == 1 && artifacts[0].RelativePath == distinct.RelativePath,
                    "both shared-frame gaps were accepted, but the distinct still was not the sole artifact");
                Assert.Equal(new[] { shared.Content.Sha256, shared.Content.Sha256, distinct.Content.Sha256 },
                    media.Asked);
                Assert.NotNull(record.Read.ReadSources(root, target, Cut(), CancellationToken.None).Finalized);
                Assert.Equal(PublicationStanding.Verified,
                    Scoped(PublicationsOf(record, root, target), PublicationScope.Configured).Standing);
                string published = Path.Combine(destination, target.ExecutionId, "frames", "frame-distinct.jpg");
                Assert.Equal<byte>(otherBytes, File.ReadAllBytes(published));
                Assert.True(pass.TraversalComplete);
                Assert.Equal(DispatchStanding.Idle, pass.Standing);
            }
            catch (Exception primary)
            {
                List<string> owed = worker == null ? new List<string>() : Retired(worker);
                owed.AddRange(Closed(producers));
                if (owed.Count > 0)
                    throw new AggregateException("recovery custody remains owed at " + owned, primary,
                        new InvalidOperationException(string.Join("; ", owed)));
                throw;
            }
            List<string> retirement = Retired(worker);
            retirement.AddRange(Closed(producers));
            Removed(owned, retirement);
        }

        private static List<GapFact> StillGaps(ExecutionFactsOffer record, StorageRoot root, ExecutionBinding target)
        {
            return EvidenceRows(record, root, target).FindAll(row => row.Gap?.Origin == EvidenceSourceKind.VerificationStills)
                .ConvertAll(row => row.Gap);
        }

        //◆ Precondition:
        //◆   Requires:   The configured publication plus its execution stage fits the platform path limit.
        //◆   By:         The managed acceptance profile's fresh short TEMP.
        private static WorkerObligationsOffer StillWorker(StorageRoot root, string owned, string destination,
            ExecutionFactsOffer record, IRecordCourseFactory courses, IRepresentationQualification media,
            IHostObservation host = null)
        {
            var options = new WorkerOptions(root, Path.Combine(owned, "exclusion"), 16, destination, TimeProvider.System);
            return ExecutionObligationsBox.CreateWorker(options, courses, record.Read, record.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)),
                new UnstartedEncoder(), new UnstartedVideoRetirement(), media, new UnstartedQualificationRetirement(),
                new AssessedCompleteness(), new OwnedSelf(), host ?? new NoHostReading());
        }

        private static FrameReference StillFrame(StorageRoot root, ExecutionBinding binding, string name,
            byte[] bytes, long sequence)
        {
            string folder = Path.Combine(root.Identity, binding.ExecutionId, "frames");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name), bytes);
            ObservationTime seen = Observed(12000000L + sequence * 100000L);
            return new FrameReference(Path.GetFileNameWithoutExtension(name), "frames/" + name, Bound(bytes),
                null, seen, seen, FrameRepresentation.Observed, sequence);
        }

        private static ExecutionFactsOffer HandedOffStills(ExecutionBinding binding, List<IRecordControl> producers,
            FrameReference shared, FrameReference distinct)
        {
            ExecutionFactsOffer record = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(record.Control);
            Assert.Equal(RecordOpenStatus.Opened,
                record.Control.Open(binding, RecordOpenPurpose.Live, Cut(), CancellationToken.None).Status);
            var optional = new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional,
                null);
            ActivationSnapshot template = Activation(binding);
            PolicyTerms terms = template.Policy.Terms;
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "shared-still-policy",
                new PolicyTerms(terms.SchemaVersion, ImmutableArray.Create(optional), terms.Capture, terms.Video,
                    terms.Admission), InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(binding, template.InvocationId, template.ExternalReferences,
                template.Settings, policy, template.Deadline, template.Host, template.Runner, template.Activated,
                template.Revision, template.MeaningDigest);
            Committed("activate", record.Commands.Activate(activation, Cut(), CancellationToken.None));
            Committed("first shared still", record.Capture.RecordStill(new StillFact("still-one", null, optional, shared),
                Cut(), CancellationToken.None));
            Committed("second shared still", record.Capture.RecordStill(new StillFact("still-two", null, optional, shared),
                Cut(), CancellationToken.None));
            Committed("distinct still", record.Capture.RecordStill(new StillFact("still-three", null, optional, distinct),
                Cut(), CancellationToken.None));
            var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
            ObservationTime ended = Observed(70000000L);
            Committed("terminal", record.Commands.RecordLifecycle(BoundaryCause(),
                new TerminalProposal(TerminalOutcome.Failed, 1L, ended, basis), Cut(), CancellationToken.None));
            var closure = new CaptureClosure("shared-still-capture", 1L, ended, CaptureClosureReason.Deadline,
                ImmutableArray<string>.Empty, ImmutableArray.Create("still-one", "still-two", "still-three"),
                ImmutableArray<string>.Empty);
            Committed("capture close", record.Capture.CloseCapture(closure, Cut(), CancellationToken.None));
            Committed("recording close", record.Commands.CloseRecording(new RecordingClosure("shared-still-recording",
                basis, ended), Cut(), CancellationToken.None));
            Committed("handoff", record.Commands.BindHandoff(new HandoffFact("shared-still-handoff", basis,
                ObservedEffect.Observed, TerminalDeliveryStanding.Delivered, closure, null, RecordFault.None,
                activation.Host, ended), Cut(), CancellationToken.None));
            RecordCloseAnswer closed = record.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            return record;
        }

        private sealed class ExactStillQualification : IRepresentationQualification
        {
            private readonly string _refusedDigest;

            internal ExactStillQualification(string refusedDigest = null) { _refusedDigest = refusedDigest; }

            internal List<string> Asked { get; } = new List<string>();

            public QualificationResult QualifyRepresentation(QualificationRequest request,
                CancellationToken cancellation)
            {
                ContentBinding content = Bound(File.ReadAllBytes(request.Locator));
                Assert.Equal(content.Length, request.Binding.Length);
                Assert.Equal(content.Sha256, request.Binding.Sha256);
                Asked.Add(content.Sha256);
                return string.Equals(content.Sha256, _refusedDigest, StringComparison.Ordinal)
                    ? new QualificationResult(QualificationStatus.Refused, QualificationRefusal.Truncated)
                    : new QualificationResult(QualificationStatus.Qualified, QualificationRefusal.None);
            }
        }
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the spent-cut pass a few seconds.
        //◇   Because:    Its open and fold must reach the job definition first, also on a loaded host.
        private static readonly TimeSpan SpentBudget = TimeSpan.FromSeconds(5);

        //◆ Scope:
        //◆   Covers:     Each media request of the real dispatcher's passes, probed from inside the media call by
        //◆               the real deny-writer read of both executions' own files, and each job's verified
        //◆               candidate published on a later pass without a second encode.
        //◆   Excludes:   Native encoding and the later page's own progress beyond its probe.
        [Fact]
        public void Recovery_AsksMediaOnlyWhileItHoldsNoCourse_AndPublishesEachVerifiedCandidateWithoutASecondEncode()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                var probed = new List<string>();
                prepared.Media.Probe = () => probed.Add(
                    Exclusion(prepared, prepared.Target, prepared.TargetRecord).Status + "/"
                    + Exclusion(prepared, prepared.LaterPage, prepared.LaterRecord).Status);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.NotEmpty(probed);
                foreach (string seen in probed)
                    Assert.True(seen == "WriterExcluded/WriterExcluded", "a media call was made while a course"
                        + " of this worker was held (target/later page): " + string.Join(", ", probed));
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.Equal(2, asked.Count);
                Assert.NotEqual(asked[0], asked[1]);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                retired = true;
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     The media gate across courses: while the kicked target's close is unobserved, the later
        //◆               page's deferred encode is not asked; once that close is confirmed it is.
        //◆   Excludes:   Native encoding and what the target owes beyond its close.
        [Fact]
        public void Recovery_AsksNoMediaWhileAnEarlierCoursesCloseIsUnobserved_AndAsksItOnceThatCloseIsConfirmed()
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                replies.HoldClose(prepared.Target);
                for (int sweep = 0; sweep < 6; sweep++) Swept(prepared);
                Assert.True(AskedOf(prepared.Media, prepared.LaterPage).Count == 0, "the later page's encoder was"
                    + " asked while the target's course was still held");
                Assert.True(replies.WithheldCloses > 0, "the target's close was never asked");
                Assert.NotEmpty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                replies.ReleaseClose();
                for (int sweep = 0; sweep < 4 && AskedOf(prepared.Media, prepared.LaterPage).Count == 0; sweep++)
                    Swept(prepared);
                Assert.NotEmpty(AskedOf(prepared.Media, prepared.LaterPage));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                retired = true;
            }
            catch (Exception primary)
            {
                if (replies != null) replies.ReleaseClose();
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A lost acknowledgement of the first artifact write, landed or not: the retained artifact
        //◆               and completion are written again on a later pass, with no second encode and no
        //◆               verification of the published output.
        //◆   Excludes:   Native encoding and the later page's own progress.
        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatDidNotLand_WithoutASecondEncode()
        {
            LostArtifactRetried(false);
        }

        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatLanded_WithoutASecondEncodeOrAVerification()
        {
            LostArtifactRetried(true);
        }

        private static void LostArtifactRetried(bool lands)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                Swept(prepared);
                replies.LoseNextArtifact(lands);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.Equal(1, replies.LostArtifacts);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.True(asked.Count == 2 && asked[0] != asked[1], "each job must be encoded once: "
                    + string.Join(", ", asked));
                Assert.Equal(0, prepared.Media.Verifications);
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                retired = true;
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course and ends at its first job definition on an answer other than
        //◆               Pending: a scripted Unavailable write, the real write after the pass's own cut is spent, and
        //◆               the real write after its request is withdrawn. Right after it returns, no native custody is
        //◆               disclosed and the real deny-writer read of the origin's own file acquires its writer
        //◆               exclusion. The next pass reopens, folds afresh and defines both jobs.
        //◆   Excludes:   Media and the later page, which these direct passes never reach.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenAJobDefinitionAnswersUnavailable()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Unavailable);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsCutIsSpentBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Expired);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsRequestIsWithdrawnBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Cancelled);
        }

        private static void GivenBackAtAJobDefinition(ReconcileStatus ending)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                using (var withdrawn = new CancellationTokenSource())
                {
                    bool reached = false;
                    replies.Defining = asked =>
                    {
                        reached = true;
                        if (ending == ReconcileStatus.Unavailable)
                            return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
                        if (ending == ReconcileStatus.Cancelled) withdrawn.Cancel();
                        else Spent(asked);
                        return null;
                    };
                    var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(),
                        ending == ReconcileStatus.Expired ? SpentBudget : Budget);
                    ReconcileAnswer ended = prepared.Worker.Recovery.ReconcileExecution(
                        new ReconcileRequest(prepared.Target, null, cut), withdrawn.Token);
                    Assert.True(reached, "the pass reached no job definition: " + ended.Status + ": " + ended.Reason);
                    Assert.True(ended.Status == ending && !ended.NativeCustodyOwed, "the pass answered "
                        + ended.Status + ", NativeCustodyOwed=" + ended.NativeCustodyOwed + ": " + ended.Reason);
                }
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended on this answer.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer reopened = prepared.Worker.Recovery.ReconcileExecution(
                    new ReconcileRequest(prepared.Target, null, Cut()), CancellationToken.None);
                Assert.True(reopened.Status == ReconcileStatus.Pending, "the reopened pass answered "
                    + reopened.Status + ": " + reopened.Reason);
                Assert.Equal(2, JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                retired = true;
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case, inside the pass.
        //◆   Do:         Wait until the pass's own cut has ended, so the real write that follows meets a spent cut.
        private static void Spent(MonotonicCut cut)
        {
            long waiting = TimeProvider.System.GetTimestamp();
            while (cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), false) == CutEnd.None)
            {
                if (TimeProvider.System.GetElapsedTime(waiting) > ProgressBound)
                    throw new TimeoutException("the pass's cut did not end within " + ProgressBound);
                Thread.Sleep(10);
            }
        }

        //◆ Scope:
        //◆   Covers:     One worker whose kicked execution keeps a read cursor with an unobserved close, beside a
        //◆               later execution whose video that hold postpones. Its censuses end blocked with nothing
        //◆               pending, also once the read has ended, and its retirement closes the held writer with
        //◆               nothing completed or reclaimed. A later worker composed the supported way then takes both
        //◆               courses, completes their video and reclaims their frames.
        //◆   Excludes:   The worker's process, its exit code and its pacing, which WorkerCourse, ProcessExit and
        //◆               RuntimeCommandEntry own. A real stalled read: the cursor's close is held by the substitute.
        //◇ CiteReliedOnFact:
        //◇   Source:     WorkerCourse.Drain, ProcessExit.AwaitRetirement and RuntimeCommandEntry.RunWorker.
        //◇   Fact:       The case proves the writer was held, is excluded after retirement, the exact video and
        //◇               frames stay owed, and a later composed worker finishes both courses. The worker's exit code 1
        //◇               is traced from the source (WorkerCourse returns Unavailable for a complete trustworthy
        //◇               blocked census with nothing pending; RunWorker waits for ProcessExit in its finally and
        //◇               returns 1 when the drain was Unavailable and every owner's retirement completed without a
        //◇               confirmed retirement failure, which includes owners beyond the two exercised here). It is
        //◇               not a measured process exit.
        [Fact]
        public void Recovery_LeavesAnOwedReadCursorToRetirement_ThenALaterWorkerFinishesBothCourses()
        {
            OwesOneEvidenceClose stalled = null;
            TwoJobRoot prepared = Prepared(reads: inner => stalled = new OwesOneEvidenceClose(inner), framed: true);
            stalled.Hold(prepared.Target);
            bool retired = false;
            WorkerObligationsOffer successor = null;
            bool successorRetired = false;
            try
            {
                string seen;
                Assert.True(Blocked(prepared, 4, out seen), "the first worker's censuses never ended blocked with"
                    + " nothing pending: " + seen);
                Assert.Equal(1, stalled.Owed);
                Assert.Empty(prepared.Media.Asked);
                //◆ BoundInference:
                //◆   From:       A later census still blocked after the stalled read ended, with the kicked
                //◆               execution's writer still held.
                //◆   Warrants:   No ordinary pass closes that cursor. Only retirement does.
                stalled.Ease();
                Assert.True(Blocked(prepared, 1, out seen), "the census after the read ended was not blocked: "
                    + seen);
                Assert.Equal(ReleaseReadStatus.Busy, Exclusion(prepared).Status);

                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.True(closed.Status == ReconcileStatus.Settled && !closed.NativeCustodyOwed,
                    "the first worker's retirement answered " + closed.Status + ": " + closed.Reason);
                retired = true;
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(prepared.Media.Asked);
                //◆ Invariant:    The first worker leaves the accepted video and its frames owed.
                foreach (ExecutionBinding binding in new[] { prepared.Target, prepared.LaterPage })
                {
                    ExecutionFactsOffer record = binding == prepared.Target ? prepared.TargetRecord
                        : prepared.LaterRecord;
                    Assert.Empty(ProgressOf(record, prepared.Root, binding));
                    Assert.Empty(ArtifactsOf(record, prepared.Root, binding));
                    Assert.Empty(AbsencesOf(record, prepared.Root, binding));
                    Assert.Equal(binding == prepared.Target ? 2 : 1, Frames(prepared, binding).Length);
                }

                var media = new EndsOneAttemptThenEncodes();
                successor = Successor(prepared, media);
                for (int at = 0; at < 24 && Completed(prepared) < 3; at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Equal(3, Completed(prepared));
                Assert.Equal(3, media.Asked.Count);
                for (int at = 0; at < 8 && (Frames(prepared, prepared.Target).Length > 0
                    || Frames(prepared, prepared.LaterPage).Length > 0); at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Empty(Frames(prepared, prepared.Target));
                Assert.Empty(Frames(prepared, prepared.LaterPage));
                Assert.Equal(2, AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Single(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                List<string> ended = Retired(successor);
                Assert.True(ended.Count == 0, string.Join("; ", ended));
                successorRetired = true;
            }
            catch (Exception primary)
            {
                List<string> owed = successor != null && !successorRetired
                    ? Retired(successor) : new List<string>();
                stalled.Ease();
                throw Reported(prepared, retired, primary, owed);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Sweep whole censuses as WorkerCourse does, and report whether one ended with blocked work,
        //◆               no pending work and no partial or expired page.
        private static bool Blocked(TwoJobRoot prepared, int censuses, out string seen)
        {
            var told = new List<string>();
            for (int census = 0; census < censuses; census++)
            {
                int pending = 0;
                bool blocked = false;
                bool untrusted = false;
                for (int page = 0; page < 8; page++)
                {
                    DispatchSummary pass = Swept(prepared);
                    told.Add(pass.Standing + "/" + pass.Pending + (pass.Partial ? "/partial" : ""));
                    if (pass.Partial || pass.Standing == DispatchStanding.Expired) untrusted = true;
                    pending += pass.Pending;
                    if (pass.Standing == DispatchStanding.Unavailable) blocked = true;
                    if (pass.TraversalComplete) break;
                }
                if (blocked && !untrusted && pending == 0)
                {
                    seen = string.Join(" ", told);
                    return true;
                }
            }
            seen = string.Join(" ", told);
            return false;
        }

        //◆ Scope:
        //◆   Covers:     One worker whose encoder refuses the kicked execution's verification of its first completed
        //◆               output and keeps that verification until retirement. That verification is asked once, the
        //◆               later execution's healthy media then meets Busy, and the censuses end blocked with nothing
        //◆               pending. Retirement retires the encoder and leaves both writers closed. Across it the accepted
        //◆               completions stand unchanged, no completion or absence is added, and every promised frame is
        //◆               kept. A later worker composed the supported way then verifies, completes every job and
        //◆               reclaims every frame.
        //◆   Excludes:   The worker's process, its exit code and its pacing, as for the owed read cursor. A real
        //◆               encoder keeping a mismatched request: the refusal and its kept slot are the substitute's. A
        //◆               marked course whose own pass then ends before its reclaim loop for a lasting reason, a corrupt
        //◆               or unauthenticated accepted prefix: it keeps its mark and the encoder keeps its delivery, so
        //◆               other executions' media answers Busy while that worker lives. Such a pass answers Unavailable
        //◆               with nothing pending, or Refused, and dispatch counts either as partial, so that worker takes
        //◆               no blocked exit.
        [Fact]
        public void Recovery_LeavesARefusedHeldVerificationToRetirement_ThenALaterWorkerVerifiesAndReclaims()
        {
            var media = new OneSlotEncoder();
            TwoJobRoot prepared = Prepared(framed: true, video: media, videoRetirement: media);
            media.Refuses(prepared.Target, true);
            bool retired = false;
            WorkerObligationsOffer successor = null;
            bool successorRetired = false;
            try
            {
                string seen;
                Assert.True(Blocked(prepared, 12, out seen), "the first worker's censuses never ended blocked with"
                    + " nothing pending: " + seen + " media: " + media.Seen());
                Assert.Equal(1, media.Count(prepared.Target, "Refused"));
                Assert.True(media.Count(prepared.LaterPage, "Busy") > 0, "the later execution's media never met the"
                    + " kept verification: " + media.Seen());
                Assert.Equal(prepared.Target.ExecutionId, media.Holder);
                Assert.Equal(2, Frames(prepared, prepared.Target).Length);
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(media.Count(prepared.LaterPage, "Encoded"), Completed(prepared) - 2);
                Assert.Equal(media.Count(prepared.LaterPage, "Verified"),
                    AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage).Length);
                string[] obstruction = Held(prepared);

                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                Assert.True(closed.Status == ReconcileStatus.Settled && !closed.NativeCustodyOwed,
                    "the first worker's retirement answered " + closed.Status + ": " + closed.Reason);
                retired = true;
                Assert.Equal(1, media.Retirements);
                Assert.Null(media.Holder);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Equal(ReleaseReadStatus.WriterExcluded,
                    Exclusion(prepared, prepared.LaterPage, prepared.LaterRecord).Status);
                Kept(obstruction, prepared);

                var fresh = new OneSlotEncoder();
                ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                successor = Composed(prepared.Root, prepared.Owned, facts, facts.Courses, facts.Read, fresh,
                    new UnassessedCompleteness(), fresh);
                for (int at = 0; at < 32 && (Completed(prepared) < 3 || Frames(prepared, prepared.Target).Length > 0
                    || Frames(prepared, prepared.LaterPage).Length > 0); at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Equal(3, Completed(prepared));
                Assert.Empty(Frames(prepared, prepared.Target));
                Assert.Empty(Frames(prepared, prepared.LaterPage));
                Assert.Equal(2, AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Single(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                Assert.Equal(2, fresh.Count(prepared.Target, "Verified"));

                List<string> ended = Retired(successor);
                Assert.True(ended.Count == 0, string.Join("; ", ended));
                successorRetired = true;
            }
            catch (Exception primary)
            {
                List<string> owed = successor != null && !successorRetired
                    ? Retired(successor) : new List<string>();
                throw Reported(prepared, retired, primary, owed);
            }
            Discarded(prepared, retired);
        }

        //◆ Invariant:    The completions accepted at the obstruction are read again after retirement and are the same
        //◆               payloads. No completion or absence was added for either execution, and every promised frame is
        //◆               kept.
        private static void Kept(string[] obstruction, TwoJobRoot prepared)
        {
            Assert.Equal(obstruction, Held(prepared));
            Assert.Equal(2, Frames(prepared, prepared.Target).Length);
            Assert.Equal(1, AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage).Length
                + Frames(prepared, prepared.LaterPage).Length);
        }

        private static string[] Held(TwoJobRoot prepared)
        {
            var held = new List<string>();
            Held(held, prepared, prepared.Target, prepared.TargetRecord);
            Held(held, prepared, prepared.LaterPage, prepared.LaterRecord);
            return held.ToArray();
        }

        private static void Held(List<string> held, TwoJobRoot prepared, ExecutionBinding binding,
            ExecutionFactsOffer facts)
        {
            foreach (RecordedEvidence row in EvidenceRows(facts, prepared.Root, binding))
                if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null
                    && row.JobProgress.Standing == JobStanding.Completed)
                    held.Add(binding.ExecutionId + " completion " + row.Sequence + " " + Payload(row.JobProgress));
                else if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null)
                    held.Add(binding.ExecutionId + " absence " + row.Sequence);
            string[] frames = Frames(prepared, binding);
            Array.Sort(frames, StringComparer.Ordinal);
            foreach (string frame in frames) held.Add(binding.ExecutionId + " frame " + Path.GetFileName(frame));
        }

        private static string Payload(JobProgress progress)
        {
            QualifiedArtifact output = progress.Output;
            return string.Join("|", progress.JobId, progress.AttemptId, progress.Reason, Who(progress.Worker),
                Who(progress.Encoder), When(progress.Observed), output == null ? "-" : string.Join("|",
                    output.ArtifactId, output.JobId, output.Representation, output.QualificationRule,
                    output.RelativePath, output.Content == null ? "-" : output.Content.Length + ":"
                    + output.Content.Sha256, output.SourceDigest, When(output.Observed)));
        }

        private static string Who(ParticipantIdentity participant)
        {
            return participant == null ? "-"
                : participant.Role + ":" + participant.Pid + ":" + participant.StartTime.UtcTicks;
        }

        private static string When(ObservationTime at)
        {
            return at == null ? "-"
                : at.ClockDomain + ":" + at.ReceiptTick + ":" + at.UtcBefore.UtcTicks + ":" + at.UtcAfter.UtcTicks;
        }

        //◆ Scope:
        //◆   Covers:     One worker over three executions. The encoder refuses the later execution's verification
        //◆               and leaves its slot free, as a request refused for its own inputs would. A third execution's
        //◆               encode then holds the slot on a native tail across one census. In the next census the kicked
        //◆               execution's encode meets Busy before that holder's next ask releases the slot. That census
        //◆               still counts pending work, so it does not end blocked, and the kicked execution's encode
        //◆               proceeds once the slot is free.
        //◆   Excludes:   A real native tail and a real refusal, which are the substitute's. Whether the kicked
        //◆               execution's own pass was counted blocked in that census: the dispatcher reports counts only.
        [Fact]
        public void Recovery_KeepsACensusPending_WhenTheBusyItsKickedEncodeMetIsReleasedInThatCensus()
        {
            var media = new OneSlotEncoder();
            TwoJobRoot prepared = Prepared(framed: true, video: media, videoRetirement: media);
            bool retired = false;
            try
            {
                ExecutionBinding third = ExecutionIdentity.BindInvocation(prepared.Root, "invocation-third-" + Token());
                DepartedWithWindows(prepared.Root, third, prepared.Producers,
                    Framed(prepared.RootPath, third, FirstWindowId, 100L, 600L, 1L));
                media.Refuses(prepared.LaterPage, false);
                media.Delay(prepared.Target);
                media.Delay(third);
                var seen = new List<string>();
                for (int census = 0; census < 12 && media.Count(prepared.LaterPage, "Refused") == 0; census++)
                    Census(prepared, seen);
                Assert.True(media.Count(prepared.LaterPage, "Refused") == 1, "the later execution's verification was"
                    + " not refused: " + string.Join(" ", seen) + " media: " + media.Seen());
                media.HoldNext(third);
                media.Undelay(third);
                Census(prepared, seen);
                Assert.Equal(third.ExecutionId, media.Holder);

                media.Undelay(prepared.Target);
                int busy = media.Count(prepared.Target, "Busy");
                int encoded = media.Count(prepared.Target, "Encoded");
                int pending = Census(prepared, seen);
                Assert.True(media.Count(prepared.Target, "Busy") > busy, "the kicked execution's encode did not meet"
                    + " the held slot: " + media.Seen());
                Assert.Null(media.Holder);
                Assert.True(pending > 0, "the census in which the holder released its slot ended with no pending"
                    + " work or untrusted: " + string.Join(" ", seen));
                for (int census = 0; census < 4 && media.Count(prepared.Target, "Encoded") == encoded; census++)
                    Census(prepared, seen);
                Assert.True(media.Count(prepared.Target, "Encoded") > encoded, "the kicked execution's encode did"
                    + " not proceed once the slot was free: " + media.Seen());
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Sweep one whole census as WorkerCourse does, note each page, and answer its pending count,
        //◆               or -1 when a page was partial or expired.
        private static int Census(TwoJobRoot prepared, List<string> seen)
        {
            int pending = 0;
            bool untrusted = false;
            for (int page = 0; page < 8; page++)
            {
                DispatchSummary pass = Swept(prepared);
                seen.Add(pass.Standing + "/" + pass.Pending + (pass.Partial ? "/partial" : ""));
                if (pass.Partial || pass.Standing == DispatchStanding.Expired) untrusted = true;
                pending += pass.Pending;
                if (pass.TraversalComplete) break;
            }
            seen.Add("|");
            return untrusted ? -1 : pending;
        }

        //◆ Scope:
        //◆   Covers:     One encoder slot the case scripts. An encode writes known bytes to the real scratch locator
        //◆               and answers Verified, and a verification answers Verified for those bytes. The named
        //◆               execution's verification answers Refused, with the slot kept for that exact request until
        //◆               retirement or left free. A delayed execution answers Pending on an I/O failure. The execution
        //◆               named next takes the slot on a native tail at its next ask and releases it at the ask after.
        //◆               While the slot is kept, every other request answers Busy, the same execution's included. Each
        //◆               answer is noted by execution.
        //◆   Excludes:   Reading frames, encoding or decoding a media timeline.
        private sealed class OneSlotEncoder : IVideoProcessing, IVideoRetirement
        {
            private readonly List<string> _delayed = new List<string>();
            private readonly List<string> _answered = new List<string>();
            private string _refused;
            private bool _keeps;
            private string _kept;
            private string _next;

            internal string Holder { get; private set; }

            internal int Retirements { get; private set; }

            internal void Refuses(ExecutionBinding binding, bool keeps)
            {
                _refused = binding.ExecutionId;
                _keeps = keeps;
            }

            internal void Delay(ExecutionBinding binding) { _delayed.Add(binding.ExecutionId); }

            internal void Undelay(ExecutionBinding binding) { _delayed.Remove(binding.ExecutionId); }

            internal void HoldNext(ExecutionBinding binding) { _next = binding.ExecutionId; }

            internal int Count(ExecutionBinding binding, string answer)
            {
                return _answered.FindAll(noted => noted == binding.ExecutionId + ":" + answer).Count;
            }

            internal string Seen() { return string.Join(" ", _answered); }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                VideoProcessingAnswer held = Slot(request.Binding.ExecutionId, null);
                if (held != null) return held;
                File.WriteAllBytes(request.ScratchLocator, KnownBytes);
                _answered.Add(request.Binding.ExecutionId + ":Encoded");
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(request.ScratchLocator, Bound(KnownBytes)), VideoPendingReason.None,
                    null, null);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                VideoProcessingAnswer held = Slot(request.Binding.ExecutionId, string.Join("/",
                    request.Binding.ExecutionId, request.Job.JobId, request.AttemptId, request.OutputRelativePath));
                if (held != null) return held;
                _answered.Add(request.Binding.ExecutionId + ":Verified");
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(request.OutputRelativePath, Bound(KnownBytes)),
                    VideoPendingReason.None, null, null);
            }

            public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                Retirements++;
                Holder = null;
                _kept = null;
                return new VideoRetirement(VideoRetirementStatus.Retired, null, null, null);
            }

            //◆ Invariant:    A delay outranks the slot, the slot outranks the refusal, and the refusal outranks the
            //◆               scripted native tail. Null lets the ask proceed.
            private VideoProcessingAnswer Slot(string asker, string verification)
            {
                VideoProcessingStatus status;
                VideoPendingReason reason = VideoPendingReason.None;
                if (_delayed.Contains(asker))
                {
                    status = VideoProcessingStatus.Pending;
                    reason = VideoPendingReason.IoFailure;
                }
                else if (_kept != null ? verification != _kept : Holder != null && Holder != asker)
                {
                    status = VideoProcessingStatus.Busy;
                    reason = VideoPendingReason.EncoderBusy;
                }
                else if (verification != null && (_kept != null || asker == _refused))
                {
                    status = VideoProcessingStatus.Refused;
                    if (_keeps)
                    {
                        _kept = verification;
                        Holder = asker;
                    }
                }
                else if (asker == _next && Holder == null)
                {
                    status = VideoProcessingStatus.Pending;
                    reason = VideoPendingReason.NativeTail;
                    Holder = asker;
                }
                else
                {
                    if (asker == _next)
                    {
                        Holder = null;
                        _next = null;
                    }
                    return null;
                }
                _answered.Add(asker + ":" + status);
                return new VideoProcessingAnswer(status, null, reason, null, null);
            }
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course beside a torn Evidence tail and whose acquisition of the
        //◆               existing Evidence answers Busy. Right after it returns, no native custody is disclosed, the
        //◆               real deny-writer read of the origin's own file acquires its writer exclusion and the torn
        //◆               bytes stand untouched. The next pass reopens, acquires and preserves the accepted prefix.
        //◆   Excludes:   A real competing Evidence holder. The Busy acquisition is scripted.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsEvidenceAcquisitionAnswersBusy_ThenTheNextPassAcquiresIt()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "torn-busy-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-torn-busy-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                SourceRead accepted = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                string evidencePath = SoleFileOfLength(rootPath, accepted.Evidence.End);
                using (var tail = new FileStream(evidencePath, FileMode.Append, FileAccess.Write, FileShare.None))
                    tail.WriteByte(0);

                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                replies.Acquisition = RecordOpenStatus.Busy;
                ReconcileAnswer busy = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(busy.Status == ReconcileStatus.Busy && !busy.NativeCustodyOwed, "the busy pass answered "
                    + busy.Status + ", NativeCustodyOwed=" + busy.NativeCustodyOwed + ": " + busy.Reason);
                Assert.Null(replies.Acquisition);
                Assert.Empty(recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended Busy.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    accepted.Commands, Cut(), CancellationToken.None).Status);
                Assert.Equal(accepted.Evidence.End + 1, new FileInfo(evidencePath).Length);

                ReconcileAnswer repaired = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(repaired.Status == ReconcileStatus.Pending,
                    "the reopened pass answered " + repaired.Status + ": " + repaired.Reason);
                SourceRead readback = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readback.Status);
                Assert.Equal(accepted.Evidence.LastSequence, readback.Evidence.LastSequence);
                Assert.Equal(accepted.Evidence.ChainDigest, readback.Evidence.ChainDigest);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     The real record read, except that the first Evidence cursor opened for one named execution
        //◆               answers its close Owed, as a read still acting on its handle would, until the case eases
        //◆               it. After that its close reaches the real cursor.
        //◆   Excludes:   Any other cursor or read, which pass through untouched.
        private sealed class OwesOneEvidenceClose : IRecordRead
        {
            private readonly IRecordRead _real;
            private string _named;
            private volatile bool _stalled = true;

            internal OwesOneEvidenceClose(IRecordRead real) { _real = real; }

            internal int Owed { get; private set; }

            internal void Hold(ExecutionBinding binding) { _named = binding.ExecutionId; }

            internal void Ease() { _stalled = false; }

            public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.DiscoverFirstActivation(root, executionId, cut, cancellation); }

            public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.DiscoverActivation(root, executionId, cut, cancellation); }

            public string ExecutionFolderKey(string executionId) { return _real.ExecutionFolderKey(executionId); }

            public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadActivation(readRoot, binding, cut, cancellation); }

            public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadSources(readRoot, binding, cut, cancellation); }

            public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadReleasedHandoff(binding, commands, cut, cancellation); }

            public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
                out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
            { return _real.OpenCommands(readRoot, prefix, out reader, cut, cancellation); }

            public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
                out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut,
                CancellationToken cancellation)
            {
                RecordReadStatus status = _real.OpenEvidence(readRoot, prefix, out reader, out fault, out close, cut,
                    cancellation);
                if (reader == null || _named == null || prefix?.Binding == null
                    || !string.Equals(prefix.Binding.ExecutionId, _named, StringComparison.Ordinal))
                    return status;
                _named = null;
                reader = new StalledCursor(this, reader);
                return status;
            }

            private sealed class StalledCursor : IEvidenceFactReader
            {
                private readonly OwesOneEvidenceClose _owner;
                private readonly IEvidenceFactReader _real;

                internal StalledCursor(OwesOneEvidenceClose owner, IEvidenceFactReader real)
                {
                    _owner = owner;
                    _real = real;
                }

                public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.ReadNext(maximumFacts, maximumBytes, cut, cancellation); }

                public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
                {
                    if (!_owner._stalled) return _real.Close(cut, cancellation);
                    _owner.Owed++;
                    return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
                }
            }
        }

        //◆ Scope:        A later worker over the same root, composed the same supported way with its own real Record.
        private static WorkerObligationsOffer Successor(TwoJobRoot prepared, EndsOneAttemptThenEncodes media)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            return Composed(prepared.Root, prepared.Owned, facts, facts.Courses, facts.Read, media,
                new UnassessedCompleteness());
        }

        private static string[] Frames(TwoJobRoot prepared, ExecutionBinding binding)
        {
            string frames = Path.Combine(prepared.RootPath, binding.ExecutionId.ToLowerInvariant(), "frames");
            return Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0];
        }
    }
}
