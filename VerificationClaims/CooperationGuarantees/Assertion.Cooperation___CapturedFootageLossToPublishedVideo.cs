//◆ Scope: Checks the real browser-loss join through native video publication and public assessment.
//◆ Best-known arts: real-owner integration; interposed fault at a documented bound; positive producer witnesses.
//◇ Minimal sufficiency: existing box offers drive frame delivery and page-loss cases without a runner child.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Real Chrome, ingress, Capture, V7 Record, native video and qualification, later-writer
    //◆               publication and Review, with one real delivery held by the fixture.
    //◆   Excludes:   Measured encoder capacity and durable authorization. The fixture scripts both inputs.
    [Collection("Mega real Chrome provider")]
    public sealed class CapturedFootageLossToPublishedVideoCooperationTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold delivery across several 200 ms cadence points.
        //◇   Because:    The repainting page supplies real traffic throughout a bounded fault.
        private static readonly TimeSpan Hold = TimeSpan.FromSeconds(3);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pass real frames before inducing loss.
        //◇   Because:    The protected extent can then hold accepted frames from the active span.
        private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(800);
        private static readonly TimeSpan RetireStep = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan ReconcileAttempt = TimeSpan.FromSeconds(2);
        private const string CrashTarget = "chrome://crash";
        private const string CrashAttempt = "external-page-crash";

        [Fact]
        public void ObservedPageLossWithoutInterruptionVideoPolicyPublishesNoVideo()
        { PageLossPolicy(false); }

        [Fact]
        public void ObservedPageLossWithInterruptionVideoPolicyPublishesRetainedLeadIn()
        { PageLossPolicy(true); }

        //◆ Scope:        Real Live, Browser, Capture, Record and Recovery, with a fault outside authored dispatch.
        //◆   Excludes:   Shipping entry, exact renderer PID, native worker launch and measured encoder admission.
        //◆ Precondition: Obtain the root run owner's QUIET GO before starting Chrome or the encoder.
        private static void PageLossPolicy(bool includeInterruption)
        {
            var course = new ReadSelectionRecordCourse(includeInterruption ? "crash-video-on" : "crash-video-off");
            course.RetainOwnedInputs();
            course.Run(c => CapturedFootageParticipants.Run(c, participants =>
            {
                string settings = Path.Combine(c.OwnedRoot, "evidence.settings");
                WritePageLossPolicy(settings, includeInterruption);
                IRunControl live = participants.Live(EvidenceSettingsBox.Create(new EvidenceSettingsOptions(
                    settings, c.Clock)), out LiveObligationsOffer obligations);
                ReviewReadsOffer review = c.Reviews(participants.Records.Read);
                var runner = participants.Owned.Read.ReadMembers(participants.Scope).Self;
                Assert.NotNull(runner);
                var activate = new RunActivationRequest(c.InvocationId,
                    new ExternalReferences("page-crash-run", "PageCrash", "attempt-1"), true, Budget,
                    false, 0, runner, null, c.Cut());
                Exception primary = null;
                bool active = false;
                string[] leadIn = null;
                BrowserLoss loss = null;
                try
                {
                    RunActivationAnswer activated = live.Activate(activate, null, CancellationToken.None);
                    active = activated.Status == RunActivationStatus.Activated || activated.Status == RunActivationStatus.Existing;
                    Assert.Equal(RunActivationStatus.Activated, activated.Status);
                    Assert.Equal(FrozenPolicyKind.Resolved, activated.Policy);
                    Assert.Equal(c.Binding.ExecutionId, activated.Binding.ExecutionId);
                    Assert.Equal(c.Binding.ActivationId, activated.Binding.ActivationId);
                    string page = CapturedFootageParticipants.ChangingPage();
                    LineAnswer opened = live.Execute(new ExecuteRequest(c.Binding, "open", Line("open", 1,
                        CommandIntent.EstablishSession, page)), CancellationToken.None);
                    Assert.Equal(LineStatus.Passed, opened.Status);
                    ReviewSlice before = review.Review.ReadReview(c.Rows(), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, before.Status);
                    ObservedSession boundSession = Assert.Single(before.Timeline.Where(row =>
                        row.Command?.Result?.Kind == ObjectiveResultKind.Succeeded)).Command.Result.Observations.Session;
                    Assert.NotNull(boundSession);
                    var session = new SessionRef(c.Binding.ExecutionId, boundSession.SessionId, boundSession.Occurrence);
                    leadIn = WaitFor(() => FrameNames(participants), frames => frames.Length >= 3);
                    Assert.True(leadIn.Length >= 3, "The live execution did not spool three real pre-loss frames.");

                    participants.Browser.Effects.Perform(new PerformRequest(session, CommandIntent.Navigate,
                        CrashTarget, "", ImmutableArray<string>.Empty, participants.Attempt(CrashAttempt, 100),
                        TimeSpan.Zero, participants.Cut(TimeSpan.FromSeconds(10)), NoRead()), CancellationToken.None);
                    BrowserBoundaryReading observed = WaitFor(() => participants.Browser.Sessions.ReadBoundary(
                        new ReadBoundaryRequest(c.Binding, 0, c.Cut()), CancellationToken.None), candidate =>
                        candidate?.Status == BoundaryReadingStatus.Read && !candidate.Losses.IsDefault
                        && candidate.Losses.Any(item => item.Kind == BrowserLossKind.PageClosed));
                    Assert.Equal(BoundaryReadingStatus.Read, observed.Status);
                    loss = Assert.Single(observed.Losses.Where(item => item.Kind == BrowserLossKind.PageClosed));
                    Assert.Equal(ClosureScope.None, loss.ClosureScope);
                    Assert.DoesNotContain(observed.Losses, item => item.Kind == BrowserLossKind.ControlDisconnected);
                    LineAnswer after = live.Execute(new ExecuteRequest(c.Binding, "observe-loss", Line("observe-loss", 2,
                        CommandIntent.VerifyProperty, "#b")), CancellationToken.None);
                    Assert.Equal(LineStatus.Unestablished, after.Status);
                    ReviewSlice consumed = review.Review.ReadReview(c.Rows(), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, consumed.Status);
                    Assert.Contains(consumed.Timeline, row => row.Command?.Uncertainty == UncertaintyKind.ProviderLost
                        && row.Command.Admission.Reference.AdmissionId == "observe-loss");
                    LifecycleFact retained = Assert.Single(consumed.Timeline.Select(row => row.Lifecycle)
                        .Where(fact => fact?.Boundary == BoundaryKind.PageLifecycle && fact.Command != null));
                    Assert.Equal(loss.Received.ReceiptTick, retained.Observed.ReceiptTick);
                    Assert.Equal("observe-loss", retained.Command.AdmissionId);
                    Assert.DoesNotContain(consumed.Timeline, row => row.Lifecycle?.Kind == LifecycleFactKind.NormalEnd);
                }
                catch (Exception error) { primary = error; throw; }
                finally
                {
                    try { EndAndRetire(c, live, obligations, active); }
                    catch (Exception cleanup)
                    {
                        if (primary != null) throw new AggregateException(primary, cleanup);
                        throw;
                    }
                }

                WindowFact[] windows = Evidence(c, participants.Records).Where(row => row.Window != null)
                    .Select(row => row.Window).ToArray();
                if (!includeInterruption) Assert.Empty(windows);
                else
                {
                    Assert.NotEmpty(windows);
                    Assert.All(windows, window => Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, window.TriggerClass));
                    Assert.Contains(windows, window => window.LifecycleFactIdentity != null
                        && window.Mark.ReceiptTick == loss.Received.ReceiptTick
                        && window.Frames.Any(frame => leadIn.Contains(Path.GetFileName(frame.RelativePath))));
                }

                Reconciled(participants, c);
                ReviewAnswer published = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, published.Status);
                Assert.Equal(ReadinessKind.Published, published.Readiness.Kind);
                Assert.Equal(TerminalOutcome.Failed, published.Overview.Terminal.Outcome);
                if (!includeInterruption)
                    Assert.DoesNotContain(Evidence(c, participants.Records), row => row.Job != null);
                else
                {
                    ReadPublished(c, participants, out JobProgress completed, out QualifiedArtifact artifact, out VideoJob job);
                    Assert.Equal(JobStanding.Completed, completed.Standing);
                    Assert.Equal(job.JobId, artifact.JobId);
                    Assert.Contains(windows, window => window.LifecycleFactIdentity != null && job.WindowIds.Contains(window.WindowId));
                    string file = Path.Combine(c.PublicationRoot, c.Binding.ExecutionId.ToLowerInvariant(), artifact.RelativePath);
                    byte[] bytes = File.ReadAllBytes(file);
                    Assert.Equal(artifact.Content.Length, bytes.LongLength);
                    using (SHA256 hash = SHA256.Create())
                        Assert.Equal(artifact.Content.Sha256, string.Concat(hash.ComputeHash(bytes).Select(unit => unit.ToString("x2"))));
                }
            }, facts => new PageCrashAuthorization(c.Binding, facts.Commands), liveScope: true));
        }

        private static void EndAndRetire(ReadSelectionRecordCourse course, IRunControl live,
            LiveObligationsOffer obligations, bool active)
        {
            if (active)
            {
                var endRequest = new EndRequest(course.Binding, "end", course.Cut(), true);
                EndAnswer end = WaitFor(() => live.End(endRequest, CancellationToken.None), answer => answer?.Terminal != null);
                Assert.NotNull(end.Terminal);
                var release = new AwaitReleaseRequest(course.Binding, end.Terminal.Identity, course.Cut());
                Assert.Equal(ReleaseStatus.Released, WaitFor(() => live.AwaitRelease(release, CancellationToken.None),
                    answer => answer?.Status == ReleaseStatus.Released).Status);
            }
            var retire = new RunRetireRequest(course.Cut());
            Assert.Equal(RunRetireStatus.Retired, WaitFor(() => live.Retire(retire, CancellationToken.None),
                answer => answer?.Status == RunRetireStatus.Retired).Status);
            Assert.Equal(KickRetireStatus.Retired, obligations.KickRetirement.Retire(course.Cut(),
                CancellationToken.None).Status);
        }

        private static T WaitFor<T>(Func<T> read, Predicate<T> ready)
        {
            var elapsed = Stopwatch.StartNew();
            T value = read();
            while (!ready(value) && elapsed.Elapsed < TimeSpan.FromSeconds(12))
            {
                Thread.Sleep(50);
                value = read();
            }
            return value;
        }

        private static string[] FrameNames(CapturedFootageParticipants participants)
        {
            string path = participants.ExecutionPath("frames");
            return Directory.Exists(path) ? Directory.GetFiles(path, "frame-*.jpg")
                .Where(file => new FileInfo(file).Length > 0).Select(Path.GetFileName).ToArray() : new string[0];
        }

        private static BrowserReadSelection NoRead()
        { return new BrowserReadSelection(BrowserReadKind.None, null, null, ImmutableArray<string>.Empty); }

        private static AuthoredLine Line(string id, int row, CommandIntent intent, string target)
        {
            bool verify = intent == CommandIntent.VerifyProperty;
            return new AuthoredLine(id, row, intent.ToString(), intent, WaitIntent.NotAWait, null, target,
                verify ? "text" : "", verify ? ImmutableArray.Create("") : ImmutableArray<string>.Empty,
                "Browser", "PageCrash", ImmutableArray.Create(intent.ToString(), target), null,
                verify ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : NoRead());
        }

        private static void WritePageLossPolicy(string path, bool includeInterruption)
        {
            string[] lines = {
                "MEGA-EVIDENCE-SETTINGS-V1", "schema=mega-evidence-terms/v1", "frame-cadence-ms=200",
                "frame-width=800", "frame-height=600", "jpeg-quality=55", "max-jpeg-bytes=196608",
                "lead-in-ms=10000", "active-protection-maximum-ms=90000", "max-frames-per-window=404",
                "max-windows=8", "max-execution-frames=4096", "evidence-byte-bound=805306368",
                "required-reserve-bytes=2097152", "max-owed-records=256", "video-width=800", "video-height=600",
                "video-fps=4", "video-target-bits-per-second=700000", "max-video-bytes=100663296",
                "admission-start-below-cpu-percent=60", "admission-pause-at-cpu-percent=85",
                "admission-exclusion-scope=machine", "admission-worker-idle-bound-ms=30000",
                "obligation=ResourceSeries,Required,run", "obligation=BrowserDiagnostics,Required,run",
                "obligation=LifecycleObservations,Required,run", "obligation=VerificationStills,Optional,run",
                "obligation=FailureVideo,Required,BlockingFailure", "obligation=FailureVideo,Required,ContinuedFailure"
            };
            File.WriteAllLines(path, lines.Concat(includeInterruption
                ? new[] { "obligation=FailureVideo,Optional,InterruptionOrBoundaryLoss", "end" } : new[] { "end" }));
        }

        //◆ Scope: Authorizes exactly one externally induced crash. Ordinary authored effects use real Record.
        private sealed class PageCrashAuthorization : IEffectAuthorization
        {
            private readonly ExecutionBinding _binding;
            private readonly IEffectAuthorization _record;
            private readonly IssuingAuthorization _fault = new IssuingAuthorization();
            private int _issued;
            internal PageCrashAuthorization(ExecutionBinding binding, IEffectAuthorization record)
            { _binding = binding; _record = record; }

            public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
                EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
            {
                if (attemptId == CrashAttempt && command.AdmissionId == "adm-" + CrashAttempt
                    && command.ExecutionId == _binding.ExecutionId && operation.Binding.ActivationId == _binding.ActivationId
                    && operation.Intent == CommandIntent.Navigate && operation.AuthoredTarget == CrashTarget
                    && Interlocked.Exchange(ref _issued, 1) == 0)
                    return _fault.Issue(command, operation, attemptId, reason, justification, cut, cancellation);
                return _record.Issue(command, operation, attemptId, reason, justification, cut, cancellation);
            }
        }

        //◆ Precondition: Obtain the root run owner’s QUIET GO before launching real Chrome and the native encoder.
        [Fact]
        public void AHeldDeliveryThatCostsRealFrames_StillPublishesAVerifiedVideoAndLeavesThePublicAssessmentShort()
        {
            var course = new ReadSelectionRecordCourse("captured-footage-loss");
            //◆ Scope:        Keeps the owned artifact and record root for run-owner inspection.
            course.RetainOwnedInputs();
            course.Run(c => CapturedFootageParticipants.Run(c, participants =>
            {
                ActivationSnapshot activation = participants.Activation();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(participants.Records).Status);
                Assert.Equal(FactWriteStatus.Committed, participants.Records.Commands
                    .Activate(activation, c.Cut(), CancellationToken.None).Status);

                //◆ Precondition: Start Capture before the page consumes its frame binding.
                CaptureClosure closure;
                SessionAnswer session;
                ObservationTime cutoff = null;
                TerminalSnapshot ending = null;
                bool captureRetired = false;
                try
                {
                    Assert.Equal(CaptureStanding.Started, participants.Capture.Control
                        .StartCapture(activation, participants.Cut(Budget), participants.Cut(Budget),
                            CancellationToken.None).Standing);

                    session = participants.Browser.Sessions.EstablishSession(
                        new EstablishSessionRequest(c.Binding, participants.Scope,
                            CapturedFootageParticipants.ChangingPage(), participants.Attempt("establish", 1L),
                            participants.Cut(Budget)), CancellationToken.None);
                    Assert.Equal(SessionStatus.Established, session.Status);

                    var failure = new CommandReference(c.Binding.ExecutionId, "failure-command", 1L);
                    Assert.Equal(CaptureStanding.Protected, participants.Capture.Control
                        .RecordCommandBoundary(failure, BoundaryPhase.Start, null, false,
                            participants.Now(), participants.Cut(Budget),
                            CancellationToken.None).Standing);

                    Thread.Sleep(Settle);
                    participants.Stream.ArmHold();
                    //◆ Precondition: Observe the held delivery before starting the timed fault interval.
                    Assert.True(participants.Stream.AwaitHeldDelivery(Budget),
                        "no real frame delivery was ever held, so no ingress backpressure was exercised");
                    Assert.NotNull(participants.Stream.HeldAt);
                    Thread.Sleep(Hold);
                    participants.Stream.Release();

                    Assert.Equal(CaptureStanding.Recorded, participants.Capture.Control
                        .RecordCommandBoundary(failure, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure,
                            false, participants.Now(), participants.Cut(Budget),
                            CancellationToken.None).Standing);
                    //◆ Invariant:    Stop, boundary and retirement use one observed cutoff and frozen ending.
                    cutoff = participants.Now();
                    ending = Ending(cutoff);
                    Assert.Equal(CaptureStanding.StopRequested,
                        participants.Capture.Control.StopCaptureSources(cutoff).Standing);
                    closure = Retired(participants, c.Binding, ending, cutoff);
                    captureRetired = true;
                }
                finally
                {
                    //◆ Duty:
                    //◆   Actor:      The fixture
                    //◆   Do:         Attempt Capture retirement even when browser establishment fails.
                    participants.Stream.Release();
                    if (!captureRetired)
                    {
                        ObservationTime last = cutoff ?? participants.Now();
                        participants.Capture.Control.StopCaptureSources(last);
                        participants.Capture.Control.RetireCapture(ending ?? Ending(last), last,
                            participants.Cut(Budget), CancellationToken.None);
                    }
                }

                RecordCloseAnswer closed = participants.Records.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                    "the live course did not close both streams: " + closed.Fault);

                //◆ Scope:        Reads the accepted window and losses from the closed Commands/Evidence pair.
                WindowFact window;
                ImmutableArray<GapFact> frameGaps;
                ReadCaptured(c, participants.Records, out window, out frameGaps);

                Assert.NotEmpty(window.Frames);
                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                Assert.Contains(window.WindowId, closure.WindowIds);

                FrameRetireAnswer retirement = participants.Stream.Retirement;
                Assert.NotNull(retirement);
                Assert.Equal(FrameRetireStatus.Retired, retirement.Status);
                Assert.False(retirement.Losses.IsDefault, "the retired stream published no loss summaries");

                //◆ BoundInference:
                //◆   From:       The producer’s ordinary ingress Full summary.
                //◆   Warrants:   A complete positive count of witnessed missed cadence points, with a comparable
                //◆               receipt envelope.
                //◆   LeavesOpen: Surplus-offer count, exact slot occupancy and browser generation time.
                FrameLoss held = Assert.Single(retirement.Losses.Where(each =>
                    each.Stage == FrameLossStage.Ingress && each.Group == FrameLossGroup.Ordinary));
                Assert.Equal(FrameLossReason.Full, held.Reasons & FrameLossReason.Full);
                Assert.True(held.CountComplete && held.KnownCount > 0, "the held delivery's own loss counted "
                    + held.KnownCount + ", complete=" + held.CountComplete);
                Assert.True(held.SourceComplete, "the ordinary ingress loss established no comparable envelope");
                Assert.NotNull(held.FirstSource);
                Assert.NotNull(held.LastSource);
                Assert.Equal(window.From.ClockDomain, held.FirstSource.ClockDomain);
                Assert.Equal(window.From.ClockDomain, held.LastSource.ClockDomain);
                Assert.True(held.LastSource.ReceiptTick >= held.FirstSource.ReceiptTick,
                    "the ordinary ingress envelope ends before it begins");
                //◆ BoundInference:
                //◆   From:       The ordered producer envelope in the window's clock domain.
                //◆   Warrants:   Its start falls inside the protected extent.
                //◆   LeavesOpen: Whether its end exceeds the window. The case does not require clipping.
                Assert.InRange(held.FirstSource.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);

                //◆ Invariant:    Each producer summary must correlate to a distinct durable row through its own
                //◆               observation.
                GapFact[] correlated = retirement.Losses
                    .Select(each => Assert.Single(frameGaps.Where(gap => Observes(gap, each)))).ToArray();
                Assert.Equal(retirement.Losses.Length,
                    correlated.Select(gap => gap.Identity).Distinct(StringComparer.Ordinal).Count());

                //◆ BoundInference:
                //◆   From:       The correlated BrowserFrames row.
                //◆   Warrants:   Carries the producer’s known extent without inventing a command or window association.
                GapFact loss = Assert.Single(frameGaps.Where(gap => Observes(gap, held)));
                Assert.Equal(EvidenceSourceKind.BrowserFrames, loss.Origin);
                Assert.Null(loss.Command);
                Assert.Null(loss.WindowId);
                Assert.NotNull(loss.Extent);
                Assert.Equal(held.FirstSource.ReceiptTick, loss.Extent.From.ReceiptTick);
                Assert.Equal(held.LastSource.ReceiptTick, loss.Extent.To.ReceiptTick);
                Assert.Equal(GapKind.Missing, loss.Kind);

                string[] inputs = window.Frames.Select(frame => participants.ExecutionPath(frame.RelativePath))
                    .ToArray();
                foreach (string input in inputs)
                    Assert.True(File.Exists(input), "a recorded input frame is not at its own path: " + input);

                Assert.Equal(c.RootPath, participants.EncoderScratchRoot);
                Assert.StartsWith(participants.EncoderScratchRoot, participants.ExecutionPath("x"),
                    StringComparison.OrdinalIgnoreCase);

                //◆ Scope:        The real later writer folds the same closed pair, derives a job, encodes and qualifies
                //◆               it, and publishes without replacement.
                ReconcileAnswer settled = Reconciled(participants, c);
                //◆ BoundInference:
                //◆   From:       Settled reconciliation with NativeCustodyOwed.
                //◆   Warrants:   Reconciliation settled. Retire must still confirm both streams closed.
                Assert.True(settled.NativeCustodyOwed, "a settled pass that already cleared its own custody "
                    + "would mean a course closed outside Retire: " + settled.Reason);

                QualifiedArtifact published;
                JobProgress completed;
                VideoJob job;
                ReadPublished(c, participants, out completed, out published, out job);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                Assert.NotNull(published.Content);
                Assert.False(string.IsNullOrEmpty(published.Content.Sha256));

                //◆ Invariant:    The qualified artifact path is relative to the execution root, separate from the
                //◆               staged record-publication destination.
                string file = participants.ExecutionPath(published.RelativePath);
                Assert.True(File.Exists(file), "the published video is not at its own recorded path: " + file);
                Assert.Equal(published.Content.Length, new FileInfo(file).Length);

                //◆ BoundInference:
                //◆   From:       Input files before and after reconciliation.
                //◆   Warrants:   The job completed and the named inputs were absent at the later check.
                //◆   LeavesOpen: The individual removal operations.
                foreach (string input in inputs)
                    Assert.False(File.Exists(input), "an input frame outlived the accepted completion: " + input);

                ReviewReadsOffer review = c.Reviews(participants.Records.Read);
                ReviewAnswer answer = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.True(answer.Status == ReviewStatus.Found, "the public overview answered " + answer.Status
                    + "/" + answer.Fault + ": " + answer.Reason);
                CoverageItem video = answer.Overview.Completeness.Items
                    .SingleOrDefault(item => item.Source == EvidenceSourceKind.FailureVideo);
                //◆ BoundInference:
                //◆   From:       Established producer loss inside a required window.
                //◆   Warrants:   The public video item is Missing even though that job produced an artifact.
                Assert.NotNull(video);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.NotEqual(EvidenceCompleteness.Complete, answer.Overview.Completeness.Completeness);

                //◆ Invariant:    Persisted IDs link the actual file and completion to the accepted window and the
                //◆               reported blocking-failure obligation.
                Assert.Equal(TriggerClass.BlockingFailure, video.TriggerClass);
                Assert.Equal(completed.JobId, published.JobId);
                Assert.Equal(completed.JobId, job.JobId);
                Assert.Contains(window.WindowId, job.WindowIds);

                Assert.Equal(0, session.EndedByLoss);
                Assert.True(participants.Stream.Forwarded > 1,
                    "only the held delivery was ever forwarded, so no healthy progression was observed");

                //◆ Duty:
                //◆   Actor:      The fixture
                //◆   Do:         After all read witnesses, retire recovery and require settled custody before further
                //◆               cleanup. No new read or course opens after retirement.
                ReconcileAnswer retired = participants.Recovery.Retire(participants.Cut(Budget),
                    CancellationToken.None);
                Assert.NotNull(retired);
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.False(retired.NativeCustodyOwed, "the later writer's own retirement left native custody "
                    + "owed: " + retired.Reason);
            }));
        }

        private static TerminalSnapshot Ending(ObservationTime observed)
        {
            return new TerminalSnapshot("captured-footage-terminal", TerminalOutcome.Failed, 1L, 1L, observed,
                new TerminalBasis(BasisKind.Lifecycle, "captured-footage-close"));
        }

        //◆ Duty:
        //◆   Actor:      The retirement pass
        //◆   Do:         Attempt Capture retirement, retire Browser when Capture answers Owed, and retry under the same
        //◆               terminal and original cut.
        private static CaptureClosure Retired(CapturedFootageParticipants participants, ExecutionBinding binding,
            TerminalSnapshot ending, ObservationTime cutoff)
        {
            MonotonicCut retirement = participants.Cut(Budget);
            DateTime bound = DateTime.UtcNow + Budget;
            CaptureAnswer answer;
            string first = null;
            string last = null;
            string browser = "never attempted";
            string observedBrowser = "no prerequisite or fault observed";
            int attempts = 0;
            while (true)
            {
                answer = participants.Capture.Control.RetireCapture(ending, cutoff, retirement,
                    CancellationToken.None);
                attempts++;
                Assert.NotNull(answer);
                if (answer.Standing == CaptureStanding.Retired) break;
                string owed = answer.Standing + "/" + answer.Fault + ": " + answer.Reason;
                if (first == null) first = owed;
                last = owed;
                Assert.True(answer.Standing == CaptureStanding.Owed, "retirement answered " + owed
                    + " on attempt " + attempts + "; first owed " + first + "; browser " + browser);
                BrowserRetireAnswer retiring = participants.Browser.Sessions.RetireBrowser(
                    new RetireBrowserRequest(binding, participants.Scope, retirement), CancellationToken.None);
                browser = retiring == null ? "no answer"
                    : retiring.Status + (retiring.CurrentPrerequisite == null ? ""
                        : "/firstUnmet=" + retiring.CurrentPrerequisite.FirstUnmet);
                if (retiring != null && (retiring.CurrentPrerequisite != null || retiring.LastFault != null))
                    observedBrowser = browser + "/pageUses=" + retiring.PageUsesActing
                        + "/operations=" + retiring.OutstandingOperations
                        + "/lastFault=" + (retiring.LastFault == null ? "none"
                            : retiring.LastFault.Step + "/" + retiring.LastFault.Category);
                Assert.True(DateTime.UtcNow < bound, "retirement stayed Owed for its whole original cut over "
                    + attempts + " attempts; first owed " + first + "; last owed " + last + "; browser "
                    + browser + "; last observed browser prerequisite " + observedBrowser);
                Thread.Sleep(RetireStep);
            }
            Assert.NotNull(answer.Closure);
            //◆ Invariant:    Retrying the settled retirement on the original cut returns the same closure identity.
            CaptureAnswer repeated = participants.Capture.Control.RetireCapture(ending, cutoff, retirement,
                CancellationToken.None);
            Assert.Equal(CaptureStanding.Retired, repeated.Standing);
            Assert.Equal(answer.Closure.Identity, repeated.Closure.Identity);
            return answer.Closure;
        }

        private static void ReadCaptured(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            out WindowFact window, out ImmutableArray<GapFact> frameGaps)
        {
            ImmutableArray<RecordedEvidence> rows = Evidence(course, facts);
            window = Assert.Single(rows.Where(row => row.Window != null).Select(row => row.Window));
            frameGaps = rows.Where(row => row.Gap != null
                && row.Gap.Origin == EvidenceSourceKind.BrowserFrames).Select(row => row.Gap).ToImmutableArray();
            Assert.NotEmpty(frameGaps);
        }

        private static bool Observes(GapFact gap, FrameLoss loss)
        {
            ObservationTime observed = loss.LastReceipt ?? loss.FirstReceipt;
            return gap.Observed != null && observed != null
                && gap.Observed.ClockDomain == observed.ClockDomain
                && gap.Observed.ReceiptTick == observed.ReceiptTick;
        }

        private static void ReadPublished(ReadSelectionRecordCourse course,
            CapturedFootageParticipants participants, out JobProgress completed, out QualifiedArtifact published,
            out VideoJob job)
        {
            ImmutableArray<RecordedEvidence> rows = Evidence(course, participants.Records);
            completed = Assert.Single(rows.Where(row => row.JobProgress != null
                && row.JobProgress.Standing == JobStanding.Completed).Select(row => row.JobProgress));
            job = Assert.Single(rows.Where(row => row.Job != null).Select(row => row.Job));
            Assert.NotNull(completed.Output);
            published = completed.Output;
        }

        private static ImmutableArray<RecordedEvidence> Evidence(ReadSelectionRecordCourse course,
            ExecutionFactsOffer facts)
        {
            SourceRead sources = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, facts.Read.OpenEvidence(course.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, course.Cut(), CancellationToken.None));
            var rows = ImmutableArray.CreateBuilder<RecordedEvidence>();
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(64, sources.Evidence.End, course.Cut(),
                        CancellationToken.None);
                    Assert.NotNull(page);
                    foreach (RecordedEvidence row in page.Facts) if (row != null) rows.Add(row);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(course.Cut(), CancellationToken.None).Status);
            }
            return rows.ToImmutable();
        }

        //◆ Duty:
        //◆   Actor:      The case driver
        //◆   Do:         Redrive reconcile within one monotonic bound. Give each invocation the smaller of its attempt
        //◆               budget and the time remaining.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep distinct statuses and reasons in order.
        //◇   Because:    A final answer alone cannot distinguish repeated work from a change of obligation.
        private static ReconcileAnswer Reconciled(CapturedFootageParticipants participants,
            ReadSelectionRecordCourse course)
        {
            Stopwatch overall = Stopwatch.StartNew();
            var stated = new List<string>();
            ReconcileAnswer answer = null;
            int attempts = 0;
            while (true)
            {
                TimeSpan remaining = Budget - overall.Elapsed;
                if (remaining <= TimeSpan.Zero) break;
                answer = participants.Recovery.ReconcileExecution(new ReconcileRequest(course.Binding,
                    participants.Cut(remaining < ReconcileAttempt ? remaining : ReconcileAttempt)),
                    CancellationToken.None);
                attempts++;
                string said = answer == null ? "no answer" : answer.Status + "/" + answer.Reason;
                if (stated.Count == 0 || stated[stated.Count - 1] != said) stated.Add(said);
                if (answer != null && answer.Status == ReconcileStatus.Settled) return answer;
                Thread.Sleep(100);
            }
            Assert.True(false, "the real later writer never settled this execution over " + attempts
                + " attempts in " + overall.Elapsed + "; its distinct answers, in order, were: "
                + string.Join(" THEN ", stated.ToArray()));
            return answer;
        }
    }
}
