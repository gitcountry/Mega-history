//◆ Declares the real join from a browser-captured frame loss to a published video and the public assessment.
//◆ Best-known arts: real-owner integration; interposed fault at a documented bound; positive producer witnesses.
//◇ Minimal sufficiency: one held delivery and one blocking boundary drive the whole slice without a runner child.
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
    //◆ Everything on this path is the real owner: the pinned Chrome and its screencast delivery, the frame
    //◆  ingress queue, Capture and its temporary pool, the durable v4 Record, the native encode, its
    //◆  qualification, the later-writer recovery with its no-replace publication and input reclamation, and the
    //◆  public review. Two things are test-side: WHEN one real delivery is forwarded, and the ENCODER'S OWN
    //◆  CAPACITY reading, which this case's arrangement declares rather than measures, for the reason stated
    //◆  there. The native encode itself is real; nothing here claims real resource admission was proved.
    //◆ The fault is backpressure the ingress queue already documents: its two JPEG slots fill while one real
    //◆  delivery is held and the page keeps repainting, so the frames it then refuses are refused by that real
    //◆  queue at its own bound and reported in its own final summaries. No bound is widened, no frame is
    //◆  injected, no gap is authored and the failing participant is never replaced.
    [Collection("Mega real Chrome provider")]
    public sealed class CapturedFootageLossToPublishedVideoCooperationTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        //◆ Long enough for the 200 ms cadence to overrun two slots several times over, and bounded so a held
        //◆  delivery can never outlive the case.
        private static readonly TimeSpan Hold = TimeSpan.FromSeconds(3);
        //◆ Real footage is let through inside the protected extent before the fault, so accepted frames come
        //◆  from the active span by construction rather than from whatever the lead-in happened to retain.
        private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(800);
        //◆ The pacing between retirement attempts on the one original cut; the owner joins nothing itself.
        private static readonly TimeSpan RetireStep = TimeSpan.FromMilliseconds(50);
        //◆ One reconcile invocation's own admission, well under the overall Budget so the continuation is
        //◆  actually driven; it bounds a call, never this execution's own lifetime.
        private static readonly TimeSpan ReconcileAttempt = TimeSpan.FromSeconds(2);

        //◆ The one owed native claim of this slice, driven end to end over one execution identity.
        //◇ Root's QUIET GO owns execution: this case launches a real browser and a real encoder.
        [Fact]
        public void AHeldDeliveryThatCostsRealFrames_StillPublishesAVerifiedVideoAndLeavesThePublicAssessmentShort()
        {
            var course = new ReadSelectionRecordCourse("captured-footage-loss");
            //◆ The produced artifact and the whole evidence root are kept for the run owner to inspect the
            //◆  rendered footage; nothing here reads the MP4's pixels.
            course.RetainOwnedInputs();
            course.Run(c => CapturedFootageParticipants.Run(c, participants =>
            {
                ActivationSnapshot activation = participants.Activation();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(participants.Records).Status);
                Assert.Equal(FactWriteStatus.Committed, participants.Records.Commands
                    .Activate(activation, c.Cut(), CancellationToken.None).Status);

                //◆ Capture starts BEFORE the session, which is the shipping order: ExecutionLifecycle starts
                //◆  capture when it acknowledges the activation, and EstablishSession is an authored line that
                //◆  runs afterwards. PageLifecycle reads the frame subscription only after opening the page and
                //◆  attaches solely on Active bounds, so a session established before the stream was bound can
                //◆  only answer NotConfigured.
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
                    Assert.Equal(CaptureAttachment.Attached, session.Capture);

                    var failure = new CommandReference(c.Binding.ExecutionId, "failure-command", 1L);
                    Assert.Equal(CaptureStanding.Protected, participants.Capture.Control
                        .RecordCommandBoundary(failure, BoundaryPhase.Start, null, false,
                            TimeSpan.FromSeconds(3), participants.Now(), participants.Cut(Budget),
                            CancellationToken.None).Standing);

                    //◆ Armed only after real footage has been let through inside the protected extent, so the
                    //◆  accepted frames and the refused ones both belong to this window by construction. Every
                    //◆  offer before this point was forwarded at once.
                    Thread.Sleep(Settle);
                    participants.Stream.ArmHold();
                    //◆ The fault, positively witnessed: a real delivery is actually being held before the hold
                    //◆  is timed at all, so the case never assumes its own intervention landed.
                    Assert.True(participants.Stream.AwaitHeldDelivery(Budget),
                        "no real frame delivery was ever held, so no ingress backpressure was exercised");
                    Assert.NotNull(participants.Stream.HeldAt);
                    Thread.Sleep(Hold);
                    participants.Stream.Release();

                    Assert.Equal(CaptureStanding.Recorded, participants.Capture.Control
                        .RecordCommandBoundary(failure, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure,
                            false, TimeSpan.FromSeconds(3), participants.Now(), participants.Cut(Budget),
                            CancellationToken.None).Standing);
                    //◆ One observed cutoff and one frozen ending serve the stop, the whole retirement
                    //◆  continuation and any cleanup attempt, so the losses the record holds are final.
                    cutoff = participants.Now();
                    ending = Ending(cutoff);
                    Assert.Equal(CaptureStanding.StopRequested,
                        participants.Capture.Control.StopCaptureSources(cutoff).Standing);
                    closure = Retired(participants, c.Binding, ending, cutoff);
                    captureRetired = true;
                }
                finally
                {
                    //◆ Capture starts before the session, so a failed session leaves this lifecycle holding.
                    //◆  Release the held delivery first, then stop and retire on every path, on the same ending.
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

                //◆ Read back from the closed v4 streams; nothing below is kept from the live owners.
                WindowFact window;
                ImmutableArray<GapFact> frameGaps;
                ReadCaptured(c, participants.Records, out window, out frameGaps);

                //◆ Real accepted footage: the window holds frames the real pool actually retained from the real
                //◆  provider.
                Assert.NotEmpty(window.Frames);
                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                Assert.Contains(window.WindowId, closure.WindowIds);

                //◆ The real stream's own published answer, retained by the forwarder exactly as returned, so
                //◆  the loss this case reasons about is the one the producer actually summarised.
                FrameRetireAnswer retirement = participants.Stream.Retirement;
                Assert.NotNull(retirement);
                Assert.Equal(FrameRetireStatus.Retired, retirement.Status);
                Assert.False(retirement.Losses.IsDefault, "the retired stream published no loss summaries");

                //◆ The loss this case's own hold caused, typed from the producer's summary and never from its
                //◆  reason text: the ingress tally's ordinary group, refusing for want of room while both slots
                //◆  were full. Its represented envelope is a KNOWN loss of represented sample points -- the
                //◆  ingress queue turns each offer's receipt point into a known represented sample in the same
                //◆  domain before tallying it -- which is not knowledge of browser generation time.
                FrameLoss held = Assert.Single(retirement.Losses.Where(each =>
                    each.Stage == FrameLossStage.Ingress && each.Group == FrameLossGroup.Ordinary));
                Assert.Equal(FrameLossReason.Full, held.Reasons & FrameLossReason.Full);
                Assert.True(held.CountComplete && held.KnownCount > 0, "the held delivery's own loss counted "
                    + held.KnownCount + ", complete=" + held.CountComplete);
                Assert.True(held.SourceComplete, "the ordinary ingress loss established no comparable envelope");
                Assert.NotNull(held.FirstSource);
                Assert.NotNull(held.LastSource);
                //◆ One comparable envelope: both endpoints in the window's own clock domain and ordered.
                Assert.Equal(window.From.ClockDomain, held.FirstSource.ClockDomain);
                Assert.Equal(window.From.ClockDomain, held.LastSource.ClockDomain);
                Assert.True(held.LastSource.ReceiptTick >= held.FirstSource.ReceiptTick,
                    "the ordinary ingress envelope ends before it begins");
                //◆ The envelope REACHES this window: its start falls inside the protected extent, which is what
                //◆  arming the hold after the boundary secured. Its end deliberately is not required to, because
                //◆  this tally covers the whole source cause until retirement while the window is the lead-in
                //◆  plus this operation's own bound; the recovery passes whole-prefix losses with no window
                //◆  filter and leaves the interval judgment to the frame disclosure. Clipping the producer's
                //◆  envelope to the window here would assert a contract that does not exist.
                Assert.InRange(held.FirstSource.ReceiptTick, window.From.ReceiptTick, window.To.ReceiptTick);

                //◆ Every summary the stream published has its own durable row, correlated by that summary's own
                //◆  recorded observation, and no two rows are the same: the ordinary cause and the cutoff cause
                //◆  are both preserved with their own identities rather than one being taken as "the" gap.
                GapFact[] correlated = retirement.Losses
                    .Select(each => Assert.Single(frameGaps.Where(gap => Observes(gap, each)))).ToArray();
                Assert.Equal(retirement.Losses.Length,
                    correlated.Select(gap => gap.Identity).Distinct(StringComparer.Ordinal).Count());

                //◆ The held cause's own durable row: no member association invented, the producer's own
                //◆  represented envelope carried through, and a KNOWN loss of this window's footage.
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

                //◆ The composition scope, witnessed before an hour of status guessing: the encoder's
                //◆  attempt-scratch scope is this record's own root, so a locator WorkFiles names under
                //◆  <root>/<execution> is in scope. A disjoint scope makes every recovery-named attempt
                //◆  unencodable and is reported only as a repeated media status, never as the mismatch it is.
                Assert.Equal(c.RootPath, participants.EncoderScratchRoot);
                Assert.StartsWith(participants.EncoderScratchRoot, participants.ExecutionPath("x"),
                    StringComparison.OrdinalIgnoreCase);

                //◆ The real later writer, over this same closed record: it folds the evidence, defines the job
                //◆  its own shared union derives, runs the REAL native encode, qualifies the candidate,
                //◆  publishes no-replace and commits Completed before any input is reclaimed.
                ReconcileAnswer settled = Reconciled(participants, c);
                //◆ Settled is the business result -- reconciled, finalized and published -- and nothing more.
                //◆  Custody is owed from the moment this execution's course is retained until a Close has
                //◆  actually observed both streams closed, which only Retire asks for, so it is still owed here
                //◆  and demanding otherwise would reject an ordinary correct answer. The cleanup proof is taken
                //◆  at its own moment, below, once every witness that reads this record has been taken.
                Assert.True(settled.NativeCustodyOwed, "a settled pass that already cleared its own custody "
                    + "would mean a course closed outside Retire: " + settled.Reason);

                QualifiedArtifact published;
                JobProgress completed;
                VideoJob job;
                ReadPublished(c, participants, out completed, out published, out job);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                Assert.NotNull(published.Content);
                Assert.False(string.IsNullOrEmpty(published.Content.Sha256));

                //◆ The actual published file, at the path and length the record holds for it: an MF-completed,
                //◆  qualified, no-replace publication, not a seeded artifact row.
                //◆ RelativePath is EXECUTION-relative: PublishNoReplace composes its destination under
                //◆  <record root>/<execution>/ and returns only the leaf namespace and name, so it resolves the
                //◆  same way a recorded frame path does. It is not relative to the staged publication
                //◆  destination, which is a different operation's namespace.
                string file = participants.ExecutionPath(published.RelativePath);
                Assert.True(File.Exists(file), "the published video is not at its own recorded path: " + file);
                Assert.Equal(published.Content.Length, new FileInfo(file).Length);

                //◆ Input frames are reclaimed only after that accepted completion, which the order above is the
                //◆  whole point of: they stood before the reconcile and are gone after it.
                foreach (string input in inputs)
                    Assert.False(File.Exists(input), "an input frame outlived the accepted completion: " + input);

                //◆ The public answer: a published video does not make this execution complete, because the
                //◆  footage it was built from is short by the real loss above.
                ReviewReadsOffer review = c.Reviews(participants.Records.Read);
                ReviewAnswer answer = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.True(answer.Status == ReviewStatus.Found, "the public overview answered " + answer.Status
                    + "/" + answer.Fault + ": " + answer.Reason);
                CoverageItem video = answer.Overview.Completeness.Items
                    .SingleOrDefault(item => item.Source == EvidenceSourceKind.FailureVideo);
                //◆ A known loss of represented samples inside this window's own extent, so the required video
                //◆  is Missing, not merely unestablished -- the honest consequence of the producer actually
                //◆  establishing that envelope.
                Assert.NotNull(video);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.NotEqual(EvidenceCompleteness.Complete, answer.Overview.Completeness.Completeness);

                //◆ Linked to that exact file and that exact source, through the record's own rows: the published
                //◆  artifact names the completed job, that job covers this window, the loss overlaps this
                //◆  window's own bounds (above), and the item the review reports short is the obligation this
                //◆  window was accepted for. No step of that chain is inferred from the file's existence.
                Assert.Equal(TriggerClass.BlockingFailure, video.TriggerClass);
                Assert.Equal(completed.JobId, published.JobId);
                Assert.Equal(completed.JobId, job.JobId);
                Assert.Contains(window.WindowId, job.WindowIds);

                //◆ Healthy progress, not a stalled or replayed run: the one session ended by no loss, the
                //◆  stream forwarded more frames than the one it held, and the browser's own boundary reports no
                //◆  page closure of its own.
                Assert.Equal(0, session.EndedByLoss);
                Assert.True(participants.Stream.Forwarded > 1,
                    "only the held delivery was ever forwarded, so no healthy progression was observed");

                //◆ The cleanup proof, at the one moment that means it and after every witness that reads this
                //◆  record: Retire asks the global encoder and qualifier retirements first and answers Settled
                //◆  only when both answered Retired and no record course, owed read cursor or held media
                //◆  attempt remains. Admission closes here, so nothing below may open a course or a cursor.
                //◇ The arrangement's own disposal still asks every owner again; a settled retirement answers
                //◇ Settled again, so that check stays honest rather than becoming a second chance.
                ReconcileAnswer retired = participants.Recovery.Retire(participants.Cut(Budget),
                    CancellationToken.None);
                Assert.NotNull(retired);
                Assert.Equal(ReconcileStatus.Settled, retired.Status);
                Assert.False(retired.NativeCustodyOwed, "the later writer's own retirement left native custody "
                    + "owed: " + retired.Reason);
            }));
            //◇ The owned root is deliberately retained for inspection, so its absence is NOT asserted here;
            //◇ the course's own confirmed cleanup still reports any owner it could not retire.
        }

        //◆ This execution's own terminal proposal at an observed ending.
        private static TerminalSnapshot Ending(ObservationTime observed)
        {
            return new TerminalSnapshot("captured-footage-terminal", TerminalOutcome.Failed, 1L, 1L, observed,
                new TerminalBasis(BasisKind.Lifecycle, "captured-footage-close"));
        }

        //◆ The retirement pass this capture's own contract requires: "Retry on the existing pass with the same
        //◆ terminal", and it retires the BROWSER in that same pass. The frame delivery cannot end while the
        //◆ provider's own screencast reservation stands -- RetireFrames closes the queue, finds it unsealed and
        //◆ answers Owed at the Callbacks stage, so JoinSources reports that delivery has not ended and this
        //◆ capture stays Owed permanently, not transiently. Its contract names the resolving actor: a stream
        //◆ whose provider RetireBrowser already ended reaches Retired from that actual end. ExecutionLifecycle's
        //◆ own pass does exactly this -- capture, then browser, then re-drive.
        //◆ ONE original cut bounds the whole pass and is never renewed, so an attempt made after it has ended
        //◆ reports that end rather than buying more time. Only Owed may precede Retired.
        //◇ The first and last Owed answers and the browser's own last status are retained for the failure
        //◇ message, because an Expired answer carries none of the preceding reasons.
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
            //◆ A settled retirement is reported, not redone: the same cut answers Retired again with the same
            //◆ frozen closure, so the continuation above re-joined and re-appended nothing.
            CaptureAnswer repeated = participants.Capture.Control.RetireCapture(ending, cutoff, retirement,
                CancellationToken.None);
            Assert.Equal(CaptureStanding.Retired, repeated.Standing);
            Assert.Equal(answer.Closure.Identity, repeated.Closure.Identity);
            return answer.Closure;
        }

        //◆ The one window and EVERY browser-frame loss this execution durably recorded -- the ingress queue
        //◆  keeps a separate tally per stage and group, so more than one legitimate cause row is normal.
        private static void ReadCaptured(ReadSelectionRecordCourse course, ExecutionFactsOffer facts,
            out WindowFact window, out ImmutableArray<GapFact> frameGaps)
        {
            ImmutableArray<RecordedEvidence> rows = Evidence(course, facts);
            window = Assert.Single(rows.Where(row => row.Window != null).Select(row => row.Window));
            frameGaps = rows.Where(row => row.Gap != null
                && row.Gap.Origin == EvidenceSourceKind.BrowserFrames).Select(row => row.Gap).ToImmutableArray();
            Assert.NotEmpty(frameGaps);
        }

        //◆ Whether this durable row is the one that carries that loss summary, by the observation the summary
        //◆  itself recorded. Typed coordinates only: no reason text is read and no row is taken by position.
        private static bool Observes(GapFact gap, FrameLoss loss)
        {
            ObservationTime observed = loss.LastReceipt ?? loss.FirstReceipt;
            return gap.Observed != null && observed != null
                && gap.Observed.ClockDomain == observed.ClockDomain
                && gap.Observed.ReceiptTick == observed.ReceiptTick;
        }

        //◆ The accepted job, its own completion and the artifact that completion published, read back the same
        //◆ way, so the published file is reached only through the rows the record itself holds.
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
            IEvidenceFactReader reader;
            Assert.Equal(RecordReadStatus.Read, facts.Read.OpenEvidence(course.Root, sources.Evidence,
                out reader, out _, out _, course.Cut(), CancellationToken.None));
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

        //◆ Re-drives the real reconcile until it settles or this case's own overall bound passes, exactly as a
        //◆  worker root does; the last answer either way is what the case states.
        //◆ SCHEDULING, not budget: the overall deadline is unchanged, measured on one monotonic stopwatch, and
        //◆  each invocation is admitted for the lesser of ReconcileAttempt and what actually remains of it.
        //◆  Giving every attempt the whole overall budget let the first one consume the loop, so the
        //◆  continuation this method exists to drive was never exercised at all. ReconcileExecution's cut is
        //◆  its own admission budget -- an ended cut takes no course and opens nothing, and each pass is
        //◆  reserved and released around itself -- so a shorter invocation defers work instead of damaging it.
        //◆  No product lifetime is reset or extended, and no oracle changes.
        //◇ Each distinct status/reason answer is kept once, in order, beside the attempt count: one final
        //◇ answer cannot tell a repeated tail from a transition into one.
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
