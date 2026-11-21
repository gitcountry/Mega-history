//◆ Scope: Checks real frame-ingress loss through native video publication and public assessment.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Real Chrome, ingress, Capture, Record, native video and qualification, later-writer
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
        private static readonly TimeSpan RetireStep = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan ReconcileAttempt = TimeSpan.FromSeconds(2);

        //◆ Precondition: Use the declared pinned Chrome provider and encoder capacity on the owner's native proof
        //◆               route.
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
                Assert.Equal(CaptureStanding.Started, participants.StartCapture(activation, participants.Cut(Budget),
                    participants.Cut(Budget), CancellationToken.None).Standing);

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

                long forwarded = participants.Stream.Forwarded;
                var forwarding = Stopwatch.StartNew();
                while (participants.Stream.Forwarded <= forwarded)
                {
                    Assert.True(forwarding.Elapsed < Budget,
                        "no real frame delivery reached Capture before the ingress hold");
                    Thread.Sleep(RetireStep);
                }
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
                TerminalSnapshot ending = participants.EndNormally();
                ObservationTime cutoff = participants.CaptureCutoff;
                Assert.Equal(CaptureStanding.StopRequested,
                    participants.Capture.Control.StopCaptureSources(cutoff).Standing);
                closure = Retired(participants, c.Binding, ending, cutoff);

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

                //◆ Invariant:    Each stage-and-group summary has its own durable row. Its observation may be absent
                //◆               or shared with another cause; it is not a row identity.
                GapFact[] correlated = retirement.Losses
                    .Select(each => Assert.Single(frameGaps.Where(gap =>
                        gap.Identity == "gap-frames-" + each.Stage + "-" + each.Group))).ToArray();
                Assert.Equal(retirement.Losses.Length,
                    correlated.Select(gap => gap.Identity).Distinct(StringComparer.Ordinal).Count());
                for (int i = 0; i < retirement.Losses.Length; i++)
                {
                    ObservationTime reported = retirement.Losses[i].LastReceipt
                        ?? retirement.Losses[i].FirstReceipt;
                    if (reported == null) Assert.Null(correlated[i].Observed);
                    else
                    {
                        Assert.NotNull(correlated[i].Observed);
                        Assert.Equal(reported.ClockDomain, correlated[i].Observed.ClockDomain);
                        Assert.Equal(reported.ReceiptTick, correlated[i].Observed.ReceiptTick);
                    }
                }

                //◆ BoundInference:
                //◆   From:       The correlated BrowserFrames row.
                //◆   Warrants:   Carries the producer’s known extent without inventing a command or window association.
                GapFact loss = Assert.Single(frameGaps.Where(gap =>
                    gap.Identity == "gap-frames-Ingress-Ordinary"));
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
                //◆   From:       Settled reconciliation without NativeCustodyOwed, then the origin's own deny-writer
                //◆               read acquiring.
                //◆   Warrants:   Reconciliation settled and gave its record course back. Retire must still confirm
                //◆               its media owners closed.
                Assert.False(settled.NativeCustodyOwed, "a settled pass gives its record course back, so it must "
                    + "disclose no remaining native custody: " + settled.Reason);
                SourceRead origin = participants.Records.Read.ReadSources(c.Root, c.Binding, c.Cut(),
                    CancellationToken.None);
                Assert.True(origin.Status == RecordReadStatus.Read,
                    "the record's own source read answered " + origin.Status + "/" + origin.Fault);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, participants.Records.Read.ReadReleasedHandoff(
                    c.Binding, origin.Commands, c.Cut(), CancellationToken.None).Status);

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

        //◆ Scope:
        //◆   Covers:     A real unnumbered candidate at an observed failure, its immutable window warning, native
        //◆               encoding, later-writer publication and the public description on the same Record.
        //◆   Excludes:   Coverage standing, default-cadence incidence, decoded pixels and encoding capacity.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Freeze a thirty-second cadence for this course.
        //◇   Because:    A repaint can remain pending while the failure is recorded, without sleeping for a cadence.
        [Fact]
        public void PendingIngressAtFailure_KeepsItsWindowUncertain_WhileTheRealVideoPublishes()
        {
            var course = new ReadSelectionRecordCourse("pending-ingress-window");
            course.Run(c => CapturedFootageParticipants.Run(c, participants =>
            {
                ActivationSnapshot activation = participants.Activation(TimeSpan.FromSeconds(30));
                Assert.Equal(RecordOpenStatus.Opened, c.Open(participants.Records).Status);
                Assert.Equal(FactWriteStatus.Committed, participants.Records.Commands
                    .Activate(activation, c.Cut(), CancellationToken.None).Status);
                Assert.Equal(CaptureStanding.Started, participants.StartCapture(activation, participants.Cut(Budget),
                    participants.Cut(Budget), CancellationToken.None).Standing);
                SessionAnswer session = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(
                    c.Binding, participants.Scope, CapturedFootageParticipants.ChangingPage(),
                    participants.Attempt("establish-pending", 1L), participants.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionStatus.Established, session.Status);
                var watch = Stopwatch.StartNew();
                FrameAdmissionSnapshot admission;
                do
                {
                    admission = participants.Stream.ReadAdmission(c.Binding);
                    if (participants.Stream.Forwarded > 0 && admission.AdmittedThrough > 0
                        && admission.UnnumberedImageMayRemain) break;
                    Assert.True(watch.Elapsed < Budget,
                        "the real stream never established both a delivered image and pending admission");
                    Thread.Sleep(RetireStep);
                }
                while (true);
                var failure = new CommandReference(c.Binding.ExecutionId, "pending-failure", 1L);
                Assert.Equal(CaptureStanding.Protected, participants.Capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.Start, null, false, participants.Now(), participants.Cut(Budget),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Recorded, participants.Capture.Control.RecordCommandBoundary(failure,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, participants.Now(),
                    participants.Cut(Budget), CancellationToken.None).Standing);
                TerminalSnapshot ending = participants.EndNormally();
                ObservationTime cutoff = participants.CaptureCutoff;
                Assert.Equal(CaptureStanding.StopRequested,
                    participants.Capture.Control.StopCaptureSources(cutoff).Standing);
                Retired(participants, c.Binding, ending, cutoff);
                Assert.False(participants.Stream.ReadAdmission(c.Binding).UnnumberedImageMayRemain);
                RecordCloseAnswer closed = participants.Records.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                WindowFact window = Assert.Single(Evidence(c, participants.Records)
                    .Where(row => row.Window != null).Select(row => row.Window));
                Assert.NotEmpty(window.Frames);
                MissingExtent span = Assert.Single(window.Missing);
                Assert.Equal(window.From.ReceiptTick, span.From.ReceiptTick);
                Assert.Equal(window.To.ReceiptTick, span.To.ReceiptTick);
                Assert.Contains("an arrived image had no number", span.Reason);
                ReconcileAnswer reconciled = Reconciled(participants, c);
                Assert.False(reconciled.NativeCustodyOwed, reconciled.Reason);
                ReadPublished(c, participants, out JobProgress completed, out QualifiedArtifact published, out _);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                string output = participants.ExecutionPath(published.RelativePath);
                Assert.True(File.Exists(output), output);
                Assert.Equal(published.Content.Length, new FileInfo(output).Length);
                ReviewAnswer review = c.Reviews(participants.Records.Read).Review.OpenReview(
                    new OpenReviewRequest(c.Binding, c.Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, review.Status);
                CoverageItem video = Assert.Single(review.Overview.Completeness.Items
                    .Where(item => item.Source == EvidenceSourceKind.FailureVideo));
                Assert.Contains("an arrived image had no number", video.Reason);
                ReconcileAnswer retired = participants.Recovery.Retire(participants.Cut(Budget), CancellationToken.None);
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.False(retired.NativeCustodyOwed, retired.Reason);
            }));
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
                answer = participants.Recovery.ReconcileExecution(new ReconcileRequest(course.Binding, null,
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
