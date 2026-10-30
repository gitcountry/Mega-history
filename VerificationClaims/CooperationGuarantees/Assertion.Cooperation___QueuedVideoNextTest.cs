// ◆ Cooperates real live control, capture, inventory, dispatch, reconciliation and encoding over one root: the next
//   test runs while predecessor video is queued or processing, then the video completes. QueuedVideoHost and
//   FailACommand disclose the composition and line stand-ins; shipping launch and line proofs remain separate.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class QueuedVideoNextTestCooperationTest
    {
        private static readonly RunnerPredecessor NoPredecessor = new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null);
        private readonly ITestOutputHelper _output;

        public QueuedVideoNextTestCooperationTest(ITestOutputHelper output)
        {
            _output = output;
        }

        // [Constraint] One exact frozen profile and real accepted JPEG inputs reach actual durable Irrecoverable
        //   through the public composition. The Unit's actual native pair is separate, linked by producer DLLs;
        //   no public reason string supplies that pair, and the declared frame/runner/stop/kick stand-ins remain.
        [Fact]
        public void InitialConfiguredRepresentationRejection_IsDurablyIrrecoverable_AndRetainsAcceptedInputs()
        {
            var profile = new VideoSpecification(960, 600, int.MaxValue, 700000, 100663296, 64, 64000000, 4);
            var participants = new QueuedVideoParticipants(false, profile);
            Exception primary = null;
            try
            {
                Assert.Equal("a104af17f6e4ffcc2c1f7cbfcf00cc2f972a98f343f6cbb5f0ec51dd30bd5db9",
                    BytesDigest(new QueuedVideoParticipants(false).SettingsBytes()));
                Assert.Equal("2dd3bfddf1d13cac27d96cf2aa803b7bee4a7dbfeb1d6417a2b505bc7453e4be",
                    BytesDigest(new QueuedVideoParticipants(true).SettingsBytes()));
                participants.Prepare();
                FirstTest first = RunFirstTest(participants, false);
                JobSummary pending = OnlyJob(first.Host, first.Binding);
                Assert.Equal(JobDisposition.Pending, pending.Disposition);
                Assert.Equal(PendingReason.NotStarted, pending.Pending);
                AssertVideoProfile(profile, pending.Specification);
                JobFrame[] frames = pending.Windows.SelectMany(window => window.Frames).ToArray();
                Assert.NotEmpty(frames);
                byte[][] original = frames.Select(frame => ReadInput(first.Host, first.Binding, frame.Item)).ToArray();

                QueuedVideoHost worker = participants.NewHost("representation-worker");
                DispatchSummary dispatched;
                using (var bound = new CancellationTokenSource(TimeSpan.FromSeconds(120)))
                    dispatched = worker.Obligations.Dispatch.RunDispatch(DispatchRequest(participants, first.Binding), bound.Token);
                Assert.True(dispatched.Exit == DispatchExit.Idle && dispatched.LastSweepPending == 0L,
                    "the representation refusal did not settle: " + DispatchState(first, dispatched));
                JobSummary failed = OnlyJob(first.Host, first.Binding);
                Assert.Equal(JobDisposition.Irrecoverable, failed.Disposition);
                Assert.Null(failed.VerifiedOutput);
                Assert.NotNull(failed.Failure);
                Assert.NotNull(failed.Failure.Observed);
                AssertVideoProfile(profile, failed.Specification);
                Assert.Equal(pending.Job.ExecutionId, failed.Job.ExecutionId);
                Assert.Equal(pending.Job.JobId, failed.Job.JobId);
                Assert.Equal(pending.Job.TriggerId, failed.Job.TriggerId);
                Assert.Equal(pending.Job.AcceptedRevision, failed.Job.AcceptedRevision);

                QueuedVideoHost rereader = participants.NewHost("representation-fresh-reader");
                JobSummary reread = OnlyJob(rereader, first.Binding);
                Assert.Equal(JobDisposition.Irrecoverable, reread.Disposition);
                Assert.Null(reread.VerifiedOutput);
                Assert.Equal(failed.Failure.Reason, reread.Failure.Reason);
                Assert.Equal(failed.Failure.Observed.ClockDomain, reread.Failure.Observed.ClockDomain);
                Assert.Equal(failed.Failure.Observed.ReceiptTick, reread.Failure.Observed.ReceiptTick);
                JobFrame[] kept = reread.Windows.SelectMany(window => window.Frames).ToArray();
                Assert.Equal(frames.Length, kept.Length);
                for (int i = 0; i < frames.Length; i++)
                {
                    AssertSameInput(frames[i].Item, kept[i].Item);
                    Assert.Equal(original[i], ReadInput(rereader, first.Binding, kept[i].Item));
                }
                _output.WriteLine("durable representation refusal: " + first.Binding.ExecutionId + "/" + first.Binding.ActivationId
                    + "; job " + failed.Job.JobId + "; accepted inputs " + kept.Length + "; first failure " + failed.Failure.Reason);
            }
            catch (Exception failure) { primary = failure; }
            Conclude(primary, participants, true);
        }

        private static void AssertVideoProfile(VideoSpecification expected, VideoSpecification actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.Equal(expected.FramesPerSecond, actual.FramesPerSecond);
            Assert.Equal(expected.TargetBitsPerSecond, actual.TargetBitsPerSecond);
            Assert.Equal(expected.MaxVideoBytes, actual.MaxVideoBytes);
            Assert.Equal(expected.QueueFrames, actual.QueueFrames);
            Assert.Equal(expected.QueueBytes, actual.QueueBytes);
            Assert.Equal(expected.MaxVideoJobs, actual.MaxVideoJobs);
        }

        private static void AssertSameInput(EvidenceReference expected, EvidenceReference actual)
        {
            Assert.Equal(expected.ExecutionId, actual.ExecutionId);
            Assert.Equal(expected.ItemId, actual.ItemId);
            Assert.Equal(expected.InventoryRevision, actual.InventoryRevision);
            Assert.Equal(expected.Generation, actual.Generation);
            Assert.Equal(expected.Length, actual.Length);
            Assert.Equal(expected.Sha256, actual.Sha256);
        }

        private static byte[] ReadInput(QueuedVideoHost host, ExecutionBinding binding, EvidenceReference item)
        {
            PayloadAnswer read = host.Inventory.Read.ReadPayload(new PayloadRequest(binding, item, 0, item.Length,
                host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(PayloadStatus.Bytes, read.Status);
            Assert.Equal(item.Length, read.TotalLength);
            Assert.Equal(item.Sha256, read.Sha256);
            byte[] bytes = read.Bytes.ToArray();
            Assert.Equal(item.Length, bytes.LongLength);
            Assert.Equal(item.Sha256, BytesDigest(bytes));
            return bytes;
        }

        private static string BytesDigest(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        // [Constraint] The first test fails a command with real frames flowing and then runs to its execution timeout,
        //   so its window becomes one accepted video job (Pending, not started). Naming it as the unreleased
        //   predecessor is refused (PredecessorUnsettled) while its release is unconfirmed, which calibrates the gate.
        //   Once it is released the next test activates, ends and is released while that job is still Pending and
        //   unencoded, and a fresh reader host reads that job and every accepted input byte-identical; the release
        //   kicked the shared worker for the first execution.
        //   Only then does the worker's real dispatch (reconciliation, the real encoder, the verified output) encode
        //   the video, settle the first execution and go idle.
        [Fact]
        public void NextTestRelease_ReleasesAndRunsTheNextTest_WhilePredecessorVideoIsQueued_ThenTheWorkerEncodesIt()
        {
            var participants = new QueuedVideoParticipants();
            Exception primary = null;
            try
            {
                participants.Prepare();
                FirstTest first = RunFirstTest(participants, true);
                JobSummary queued = OnlyJob(first.Host, first.Binding);
                Assert.Equal(JobDisposition.Pending, queued.Disposition);
                Assert.Equal(PendingReason.NotStarted, queued.Pending);
                JobFrame[] frames = queued.Windows.SelectMany(window => window.Frames).ToArray();
                Assert.NotEmpty(frames);
                byte[][] original = frames.Select(frame => ReadInput(first.Host, first.Binding, frame.Item)).ToArray();

                QueuedVideoHost next = RunNextTest(participants, first);
                QueuedVideoHost reader = participants.NewHost("queued-fresh-reader");
                JobSummary stillQueued = OnlyJob(reader, first.Binding);
                Assert.Equal(JobDisposition.Pending, stillQueued.Disposition);
                Assert.Equal(queued.Job.JobId, stillQueued.Job.JobId);
                AssertDurableInputs(reader, first.Binding, frames, original, stillQueued);

                QueuedVideoHost worker = participants.NewHost("shared-worker-host");
                DispatchSummary dispatched;
                using (var bound = new CancellationTokenSource(TimeSpan.FromSeconds(120)))
                    dispatched = worker.Obligations.Dispatch.RunDispatch(DispatchRequest(participants, first.Binding), bound.Token);
                string state = DispatchState(first, dispatched);
                Assert.True(dispatched.Exit == DispatchExit.Idle && dispatched.LastSweepPending == 0L, "the worker did not go idle: " + state);
                JobSummary completed = OnlyJob(first.Host, first.Binding);
                Assert.True(completed.Disposition == JobDisposition.Completed, "the queued video was not completed: " + state);
                PublicationAnswer published = BoundedCooperationReads.Publication(first.Host.Publication.Read,
                    new ReadPublicationRequest(first.Binding, first.Host.PublicationWork, null, first.Host.Cut(TimeSpan.FromSeconds(30))));
                Assert.Equal(PublicationReadStatus.Found, published.Status);
                Assert.NotNull(completed.VerifiedOutput);
                RecordEncoderOutcome(first.Host, first.Binding, completed.VerifiedOutput);
            }
            catch (Exception failure) { primary = failure; }
            Conclude(primary, participants);
        }

        // [Constraint] The failed-command window with the host's own boundary readings (QJ-1): a command that fails
        //   after the lead-in's footage is delivered as a window at its ending and becomes one accepted video job under
        //   the command's BlockingFailure trigger, pinning the frames sampled in its window with none missing, whose
        //   pending reason is visible; the execution is then ended and released.
        [Fact]
        public void FailedCommandWindow_ReachesAnAcceptedVideoJob_WithTheHostsOwnBoundaryReadings()
        {
            var participants = new QueuedVideoParticipants(false);
            Exception primary = null;
            try
            {
                participants.Prepare();
                QueuedVideoHost host = participants.NewHost("failed-command-host");
                RunActivationAnswer activation = host.Run.Activate(host.Activation("queued-video-failed-command", NoPredecessor, TimeSpan.FromSeconds(60)), host.Stop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activation.Status);
                host.Binding = activation.Binding;
                FailACommand(host, true);
                JobSummary job = OnlyJob(host, host.Binding);
                Assert.Equal(TriggerClass.BlockingFailure, job.TriggerClass);
                Assert.Equal(JobDisposition.Pending, job.Disposition);
                Assert.Equal(PendingReason.NotStarted, job.Pending);
                JobWindow window = Assert.Single(job.Windows);
                Assert.NotEmpty(window.Frames);
                Assert.Empty(window.Missing);
            }
            catch (Exception failure) { primary = failure; }
            Conclude(primary, participants);
        }

        // [Constraint] The cutoff window with the host's own readings (QJ-1): a command still running when the
        //   execution deadline lapses has its window closed at the lapse's cutoff under the timeout trigger and becomes
        //   one accepted video job (the settings owe footage for an execution timeout), with the frames of its window
        //   and none missing.
        // [Constraint] Every job assertion names what the live control told capture at retirement (terminal, basis
        //   kind and fact id, class) and capture's answer, beside the elected terminal, and every job capture asked the
        //   inventory to accept with its answer: a red names whether the inputs, the decision or the acceptance failed.
        [Fact]
        public void CutoffWindow_ACommandInFlightAtTheTimeout_ReachesAnAcceptedVideoJob_WithTheHostsOwnReadings()
        {
            var participants = new QueuedVideoParticipants(true);
            Exception primary = null;
            try
            {
                participants.Prepare();
                QueuedVideoHost host = participants.NewHost("in-flight-command-host", null, null, true);
                TimeSpan duration = TimeSpan.FromSeconds(20);
                RunActivationAnswer activation = host.Run.Activate(host.Activation("queued-video-in-flight", NoPredecessor, duration), host.Stop, CancellationToken.None);
                _output.WriteLine("cutoff activation: " + activation.Status + "; refusal " + activation.Refusal +
                    "; duration override " + duration);
                Assert.Equal(RunActivationStatus.Activated, activation.Status);
                host.Binding = activation.Binding;
                StartCommand(host, "queued-video-command-1");
                TerminalSnapshot elected = AwaitElectedTerminal(host);
                Assert.Equal(TerminalOutcome.Failed, elected.Outcome);
                EndAnswer ended = End(host, "end-in-flight");
                Assert.Equal(EndStatus.TerminalReported, ended.Status);
                ReleaseAnswer released = AwaitReleased(host, ended.Terminal.Identity);
                Assert.True(released.Status == ReleaseStatus.Released, "the timed-out test was not released: " + released.Status + " [" + string.Join(",", released.Blockers) + "]");
                host.Released = true;
                string told = "elected " + elected.Identity + " " + elected.Outcome + " basis " +
                    (elected.Basis == null ? "none" : elected.Basis.Kind + "/" + (elected.Basis.FactId ?? "none")) +
                    "; capture was told: " + host.CaptureRecord.Retirements() + "; capture asked: " + host.CaptureJobsRecord.Accepts();
                _output.WriteLine("cutoff retirement: " + told);
                JobSummary job;
                try { job = OnlyJob(host, host.Binding); }
                catch (Exception missing) { throw new Xunit.Sdk.XunitException(missing.Message + "; " + told, missing); }
                Assert.True(job.TriggerClass == TriggerClass.ExecutionTimeout, "job trigger " + job.TriggerClass + "; " + told);
                Assert.True(job.Disposition == JobDisposition.Pending, "job " + job.Disposition + "; " + told);
                Assert.True(job.Windows.Length == 1, "job windows " + job.Windows.Length + "; " + told);
                JobWindow window = job.Windows[0];
                Assert.True(window.Frames.Length > 0, "the window has no frames; " + told);
                Assert.True(window.Missing.IsEmpty, "the window has " + window.Missing.Length + " missing; " + told);
            }
            catch (Exception failure) { primary = failure; }
            Conclude(primary, participants);
        }

        // [Constraint] The arrangement owns its collaborators even when a case fails early: a host whose execution the
        //   case left activated, neither ended nor released, is ended and released by Cleanup through the public End
        //   and AwaitRelease course, so the live control retires (Retired, not Owed), every owner reports its
        //   retirement established and the owned root is removed. Without that step the live control still owns the
        //   execution (its release is owed) and the root is kept and reported.
        [Fact]
        public void Cleanup_EndsAndReleasesAnExecutionTheCaseLeftActivated_SoTheLiveControlRetiresRetired()
        {
            var participants = new QueuedVideoParticipants();
            Exception primary = null;
            try
            {
                participants.Prepare();
                QueuedVideoHost left = participants.NewHost("left-activated-host");
                RunActivationAnswer activation = left.Run.Activate(left.Activation("queued-video-left", NoPredecessor, TimeSpan.FromSeconds(30)), left.Stop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.Activated, activation.Status);
                left.Binding = activation.Binding;
            }
            catch (Exception failure) { primary = failure; }
            Conclude(primary, participants);
            Assert.False(System.IO.Directory.Exists(participants.Root), "the owned root remained");
        }

        // [Constraint] The same first test, but the worker is already encoding its video when the next test starts: the
        //   encoder's Processing commit is durable (the job is Processing with an open attempt) and the encoder's call
        //   is held inside the port (HoldingVideoJobs: a slow reply from storage, not a product hook). While it is held
        //   the next test activates, ends and is released, and a fresh reader host finds the first test's job still
        //   Processing with every accepted input byte-identical; only after the hold is released does the encode run
        //   to a verified output and the worker go idle.
        [Fact]
        public void NextTestRelease_ReleasesAndRunsTheNextTest_WhilePredecessorVideoIsProcessing_ThenTheEncodeCompletes()
        {
            var participants = new QueuedVideoParticipants();
            HoldingVideoJobs holding = null;
            Thread dispatching = null;
            DispatchSummary dispatched = null;
            Exception dispatchFailure = null;
            Exception primary = null;
            try
            {
                participants.Prepare();
                FirstTest first = RunFirstTest(participants, false);
                QueuedVideoHost worker = participants.NewHost("shared-worker-host", jobs => holding = new HoldingVideoJobs(jobs));
                holding.Arm();
                dispatching = new Thread(() =>
                {
                    try
                    {
                        // [Constraint] A local test watchdog, as in the queued case; the worker's operation budgets
                        //   remain unchanged. A broken setup/control must return before this thread's owned join.
                        using (var bound = new CancellationTokenSource(TimeSpan.FromSeconds(120)))
                            dispatched = worker.Obligations.Dispatch.RunDispatch(DispatchRequest(participants, first.Binding), bound.Token);
                    }
                    catch (Exception failure) { dispatchFailure = failure; }
                }) { Name = "Mega cooperation shared worker", IsBackground = true };
                dispatching.Start();
                Assert.True(holding.AwaitHeld(TimeSpan.FromSeconds(60)), "the worker's encoder never recorded its Processing attempt: " + (dispatchFailure == null ? "dispatch still running" : dispatchFailure.ToString()));

                JobSummary processing = OnlyJob(first.Host, first.Binding);
                Assert.Equal(JobDisposition.Processing, processing.Disposition);
                Assert.Equal(AttemptState.Open, processing.Attempts.Latest.State);

                JobFrame[] frames = processing.Windows.SelectMany(window => window.Frames).ToArray();
                byte[][] original = frames.Select(frame => ReadInput(first.Host, first.Binding, frame.Item)).ToArray();
                QueuedVideoHost next = RunNextTest(participants, first);
                QueuedVideoHost reader = participants.NewHost("processing-fresh-reader");
                JobSummary stillProcessing = OnlyJob(reader, first.Binding);
                Assert.Equal(JobDisposition.Processing, stillProcessing.Disposition);
                AssertDurableInputs(reader, first.Binding, frames, original, stillProcessing);

                holding.Release();
                Assert.True(dispatching.Join(TimeSpan.FromSeconds(120)), "the worker's dispatch did not return after the hold was released");
                Assert.False(holding.Expired, "the hold's own bound, not the case, released the encoder");
                Assert.Null(dispatchFailure);
                Assert.True(dispatched.Exit == DispatchExit.Idle && dispatched.LastSweepPending == 0L, "the worker did not go idle: " + DispatchState(first, dispatched));
                JobSummary completed = OnlyJob(first.Host, first.Binding);
                Assert.True(completed.Disposition == JobDisposition.Completed, "the held video was not completed: " + DispatchState(first, dispatched));
                PublicationAnswer published = BoundedCooperationReads.Publication(first.Host.Publication.Read,
                    new ReadPublicationRequest(first.Binding, first.Host.PublicationWork, null, first.Host.Cut(TimeSpan.FromSeconds(30))));
                Assert.Equal(PublicationReadStatus.Found, published.Status);
                Assert.NotNull(completed.VerifiedOutput);
                RecordEncoderOutcome(first.Host, first.Binding, completed.VerifiedOutput);
            }
            catch (Exception failure) { primary = failure; }
            if (holding != null) holding.Release();
            bool joined = dispatching == null || (dispatching.ThreadState & ThreadState.Unstarted) != 0 || dispatching.Join(TimeSpan.FromSeconds(120));
            if (!joined) primary = QueuedVideoParticipants.Combine(primary, new InvalidOperationException("the worker's dispatch thread did not join; its held-port waits remain owned until that call ends"));
            if (joined && holding != null)
            {
                try { holding.Dispose(); }
                catch (Exception failure) { primary = QueuedVideoParticipants.Combine(primary, failure); }
            }
            Conclude(primary, participants);
        }

        // [Constraint] The same first test, but the worker's real encoder is held inside a native owner-thread call:
        //   its first frame payload read from the real inventory is kept (HoldingPayloadRead) until that reconciliation's
        //   own cut has lapsed, so the producer's call outlives its caller. While it is held the next test activates,
        //   ends and is released within NextTestBound, and a fresh reader host finds the first job durably Processing
        //   with one open attempt and every accepted input byte-identical. After release the same worker's later
        //   reconciliation resumes that attempt under a new cut (a later payload read carries another cut), opens no
        //   second attempt, completes the verified output and goes idle.
        [Fact]
        public void NextTestRelease_RunsTheNextTest_WhileThePredecessorEncodersNativeCallOutlivesItsCut_ThenTheSameAttemptCompletes()
        {
            var participants = new QueuedVideoParticipants();
            HoldingPayloadRead holding = null;
            Thread dispatching = null;
            DispatchSummary dispatched = null;
            Exception dispatchFailure = null;
            Exception primary = null;
            try
            {
                participants.Prepare();
                FirstTest first = RunFirstTest(participants, false);
                JobSummary queued = OnlyJob(first.Host, first.Binding);
                JobFrame[] frames = queued.Windows.SelectMany(window => window.Frames).ToArray();
                Assert.NotEmpty(frames);
                byte[][] original = frames.Select(frame => ReadInput(first.Host, first.Binding, frame.Item)).ToArray();

                QueuedVideoHost worker = participants.NewHost("shared-worker-host", null, read => holding = new HoldingPayloadRead(read));
                holding.Arm();
                dispatching = new Thread(() =>
                {
                    try
                    {
                        // [Constraint] A local test watchdog; the reconciliation budget is this case's short operation
                        //   cut, so the held native call outlives it. The worker's other bounds are unchanged.
                        using (var bound = new CancellationTokenSource(TimeSpan.FromSeconds(150)))
                            dispatched = worker.Obligations.Dispatch.RunDispatch(DispatchRequest(participants, first.Binding, HeldReconciliationBudget), bound.Token);
                    }
                    catch (Exception failure) { dispatchFailure = failure; }
                }) { Name = "Mega cooperation shared worker", IsBackground = true };
                dispatching.Start();
                Assert.True(holding.AwaitHeld(TimeSpan.FromSeconds(60)), "the worker's encoder never read a frame payload: " + (dispatchFailure == null ? "dispatch still running" : dispatchFailure.ToString()));

                QueuedVideoHost next = RunNextTest(participants, first);
                MonotonicCut heldCut = holding.HeldCut;
                Assert.True(heldCut.Bound > TimeSpan.Zero && heldCut.Bound <= HeldReconciliationBudget, "the held read did not carry the dispatch's reconciliation cut: " + heldCut.Bound);
                DateTime lapse = DateTime.UtcNow + HeldReconciliationBudget + TimeSpan.FromSeconds(10);
                while (!heldCut.Lapsed(TimeProvider.System.GetElapsedTime(heldCut.EntryTimestamp)) && DateTime.UtcNow < lapse) Thread.Sleep(100);
                Assert.True(heldCut.Lapsed(TimeProvider.System.GetElapsedTime(heldCut.EntryTimestamp)), "the held read's cut did not lapse within its own bound");

                QueuedVideoHost reader = participants.NewHost("held-fresh-reader");
                JobSummary processing = OnlyJob(reader, first.Binding);
                Assert.Equal(JobDisposition.Processing, processing.Disposition);
                Assert.Equal(AttemptState.Open, processing.Attempts.Latest.State);
                Assert.Equal(1, processing.Attempts.AttemptsOpened);
                AssertDurableInputs(reader, first.Binding, frames, original, processing);

                holding.Release();
                Assert.True(dispatching.Join(TimeSpan.FromSeconds(150)), "the worker's dispatch did not return after the hold was released");
                Assert.False(holding.Expired, "the hold's own bound, not the case, released the encoder");
                Assert.Null(dispatchFailure);
                Assert.True(dispatched.Exit == DispatchExit.Idle && dispatched.LastSweepPending == 0L, "the worker did not go idle: " + DispatchState(first, dispatched));
                JobSummary completed = OnlyJob(first.Host, first.Binding);
                Assert.True(completed.Disposition == JobDisposition.Completed, "the held video was not completed: " + DispatchState(first, dispatched));
                Assert.Equal(1, completed.Attempts.AttemptsOpened);
                MonotonicCut[] cuts = holding.Cuts();
                Assert.Contains(cuts, cut => cut.Bound > TimeSpan.Zero && cut.EntryTimestamp != heldCut.EntryTimestamp);
                PublicationAnswer published = BoundedCooperationReads.Publication(first.Host.Publication.Read,
                    new ReadPublicationRequest(first.Binding, first.Host.PublicationWork, null, first.Host.Cut(TimeSpan.FromSeconds(30))));
                Assert.Equal(PublicationReadStatus.Found, published.Status);
                Assert.NotNull(completed.VerifiedOutput);
                RecordEncoderOutcome(first.Host, first.Binding, completed.VerifiedOutput);
                _output.WriteLine("held native read: payload reads " + cuts.Length + ", held cut " + heldCut.EntryTimestamp + "; " + DispatchState(first, dispatched));
            }
            catch (Exception failure) { primary = failure; }
            if (holding != null) holding.Release();
            bool joined = dispatching == null || (dispatching.ThreadState & ThreadState.Unstarted) != 0 || dispatching.Join(TimeSpan.FromSeconds(150));
            if (!joined) primary = QueuedVideoParticipants.Combine(primary, new InvalidOperationException("the worker's dispatch thread did not join; its held read remains owned until that call ends"));
            if (joined && holding != null)
            {
                try { holding.Dispose(); }
                catch (Exception failure) { primary = QueuedVideoParticipants.Combine(primary, failure); }
            }
            Conclude(primary, participants);
        }

        // [Constraint] The reconciliation budget of the held-native case: long enough for one ordinary encode of the
        //   first test's window on this host, short enough that the case's hold outlives it.
        private static readonly TimeSpan HeldReconciliationBudget = TimeSpan.FromSeconds(15);

        // [Constraint] Accepted work is durable while its video is pending or processing: the job a fresh host reads
        //   keeps the same identity and the same inputs, and each input reads back byte-identical from disk.
        private static void AssertDurableInputs(QueuedVideoHost reader, ExecutionBinding binding, JobFrame[] frames, byte[][] original, JobSummary job)
        {
            JobFrame[] kept = job.Windows.SelectMany(window => window.Frames).ToArray();
            Assert.Equal(frames.Length, kept.Length);
            for (int i = 0; i < frames.Length; i++)
            {
                AssertSameInput(frames[i].Item, kept[i].Item);
                Assert.Equal(original[i], ReadInput(reader, binding, kept[i].Item));
            }
        }

        // [Constraint] What the worker left, for a failure message: how its dispatch ended and the first execution's
        //   job as the inventory holds it (disposition, pending reason, attempts, and the recorded failure of an
        //   irrecoverable job).
        private static string DispatchState(FirstTest first, DispatchSummary dispatched)
        {
            JobSummary job = OnlyJob(first.Host, first.Binding);
            return "dispatch " + (dispatched == null ? "unfinished" : dispatched.Exit + ", reconciliation attempts " + (dispatched.Reconciled.HasValue ? dispatched.Reconciled.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown") + ", last sweep pending " + (dispatched.LastSweepPending.HasValue ? dispatched.LastSweepPending.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown")) + "; job " + job.Disposition + "/" + job.Pending + ", attempts " + job.Attempts.AttemptsOpened + ", latest " + (job.Attempts.Latest == null ? "none" : job.Attempts.Latest.State.ToString()) + ", failure " + (job.Failure == null ? "none" : job.Failure.Reason) + "; window frame receipt intervals (ms) " + string.Join(",", job.Windows.SelectMany(window => { long[] ticks = window.Frames.Select(frame => frame.Occurrence.Captured.ReceiptTick).ToArray(); return ticks.Skip(1).Select((tick, index) => ((tick - ticks[index]) / TimeSpan.TicksPerMillisecond).ToString()); }));
        }

        private sealed class FirstTest
        {
            internal QueuedVideoHost Host;
            internal ExecutionBinding Binding;
            internal RunnerPredecessor Predecessor;
        }

        // [Constraint] The first test, to its release: it activates, fails a command, runs to its timeout, ends and is
        //   released with the handoff bound and the shared worker kicked for it. With calibrate, a second host naming
        //   it as the unreleased predecessor before its release must be refused (PredecessorUnsettled).
        private FirstTest RunFirstTest(QueuedVideoParticipants participants, bool calibrate)
        {
            QueuedVideoHost host = participants.NewHost("first-test-host");
            RunActivationAnswer activation = host.Run.Activate(host.Activation("queued-video-first", NoPredecessor, TimeSpan.FromSeconds(24)), host.Stop, CancellationToken.None);
            Assert.Equal(RunActivationStatus.Activated, activation.Status);
            host.Binding = activation.Binding;
            FailACommand(host);

            TerminalSnapshot elected = AwaitElectedTerminal(host);
            Assert.Equal(TerminalOutcome.Failed, elected.Outcome);
            EndAnswer ended = End(host, "end-first");
            Assert.Equal(EndStatus.TerminalReported, ended.Status);
            var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "queued-video-first", host.Binding, ended.Terminal.Identity, true, null);

            if (calibrate)
            {
                QueuedVideoHost early = participants.NewHost("early-next-host");
                RunActivationAnswer refused = early.Run.Activate(early.Activation("queued-video-early", predecessor, TimeSpan.FromSeconds(30)), early.Stop, CancellationToken.None);
                Assert.Equal(RunActivationStatus.PredecessorUnsettled, refused.Status);
            }

            ReleaseAnswer released = AwaitReleased(host, ended.Terminal.Identity);
            Assert.True(released.Status == ReleaseStatus.Released, "the first test was not released: " + released.Status + " [" + string.Join(",", released.Blockers) + "]");
            host.Released = true;
            Assert.Contains(host.Kick.Kicked, kicked => kicked.ExecutionId == host.Binding.ExecutionId && kicked.ActivationId == host.Binding.ActivationId && kicked.Root.Identity == host.Binding.Root.Identity);
            return new FirstTest { Host = host, Binding = host.Binding, Predecessor = predecessor };
        }

        // [Constraint] How long the next test may take from its activation to its release while its predecessor's video
        //   is queued or being encoded. The test itself takes about 0.1 s (policy, capture start, end, handoff,
        //   release) and the encoder holds the machine for tens of seconds, so 5 s keeps a loaded machine from failing
        //   the case while still failing a gate that waits for the video even briefly (a 20 s wait at the gate, the
        //   mutant, takes 20 s).
        private static readonly TimeSpan NextTestBound = TimeSpan.FromSeconds(5);

        // [Constraint] The next test naming the first as its unreleased predecessor: it must activate (the gate read
        //   the predecessor Settled), end normally and be released within NextTestBound, whatever its predecessor's
        //   video is doing: it is neither conditioned on the video nor does it wait for it.
        private static QueuedVideoHost RunNextTest(QueuedVideoParticipants participants, FirstTest first)
        {
            QueuedVideoHost next = participants.NewHost("next-test-host");
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            RunActivationAnswer activation = next.Run.Activate(next.Activation("queued-video-next", first.Predecessor, TimeSpan.FromSeconds(30)), next.Stop, CancellationToken.None);
            Assert.Equal(RunActivationStatus.Activated, activation.Status);
            next.Binding = activation.Binding;
            EndAnswer ended = End(next, "end-next");
            Assert.Equal(EndStatus.TerminalReported, ended.Status);
            ReleaseAnswer released = AwaitReleased(next, ended.Terminal.Identity);
            Assert.True(released.Status == ReleaseStatus.Released, "the next test was not released: " + released.Status + " [" + string.Join(",", released.Blockers) + "]");
            next.Released = true;
            elapsed.Stop();
            Assert.True(elapsed.Elapsed <= NextTestBound, "the next test took " + elapsed.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s from its activation to its release, past the " + NextTestBound.TotalSeconds + " s bound: it waited");
            return next;
        }

        // [Constraint] The real encoder's outcome as the inventory holds it: the verified output's length and SHA-256
        //   (the owner-issued reference), and the container facts read from the accepted bytes themselves, returned by
        //   the inventory's payload read after its digest check: major brand, the sample entry's codec code, the movie
        //   duration and the video track's sample count. The reference's digest must equal the bytes' digest. These are
        //   recorded in the test output as the first real encoder evidence; only that the video has a codec, a duration
        //   and samples is asserted.
        private void RecordEncoderOutcome(QueuedVideoHost host, ExecutionBinding binding, EvidenceReference output)
        {
            PayloadAnswer payload = host.Inventory.Read.ReadPayload(new PayloadRequest(binding, output, 0, output.Length, host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(PayloadStatus.Bytes, payload.Status);
            byte[] bytes = payload.Bytes.ToArray();
            Assert.Equal(output.Length, bytes.LongLength);
            string digest;
            using (var sha = System.Security.Cryptography.SHA256.Create()) digest = string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
            Assert.Equal(output.Sha256, digest, StringComparer.OrdinalIgnoreCase);
            Mp4Facts facts = Mp4Facts.Read(bytes);
            _output.WriteLine("ENCODER OUTCOME: length " + output.Length + " bytes, sha256 " + digest + ", major brand " + facts.Brand + ", codec " + facts.Codec + ", duration " + facts.DurationSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " s, samples " + facts.Samples + ", item " + output.ItemId + ", revision " + output.InventoryRevision);
            Assert.False(string.IsNullOrEmpty(facts.Codec), "the accepted MP4 names no sample codec");
            Assert.True(facts.DurationSeconds > 0 && facts.Samples > 0, "the accepted MP4 has no duration or no samples");
        }

        private static RunDispatchRequest DispatchRequest(QueuedVideoParticipants participants, ExecutionBinding kicked)
        {
            return DispatchRequest(participants, kicked, TimeSpan.FromSeconds(60));
        }

        private static RunDispatchRequest DispatchRequest(QueuedVideoParticipants participants, ExecutionBinding kicked, TimeSpan reconciliationBudget)
        {
            return new RunDispatchRequest(participants.Storage, TimeSpan.FromMilliseconds(1500), TimeSpan.FromSeconds(10), reconciliationBudget, kicked);
        }

        // [Constraint] No browser runs, so no authored line does: this case stands in for the line owner's calls to
        //   capture for one command, with the live grant the real authority answers Existing to the live control's own
        //   holder (the same grant the control holds) and, exactly as the shipping line owner does, the real host's own
        //   clock readings (receipt-only, SourceKnown false) as the boundary times. The line owner's own use of capture
        //   and the command's records stay separate proofs. The command starts once the real source has offered the
        //   whole lead-in's footage. Three differences from the real line owner are stand-in limits: the
        //   CommandReference is invented, not the record's admitted command, so the record holds no command for the
        //   job's window; the first test's Failed terminal is elected by the execution deadline, not by the blocking
        //   failure's own receipt; and the in-flight command of the cutoff case never sends its late ending after the
        //   deadline, as an intervened line would.
        private static WriterGrant StartCommand(QueuedVideoHost host, string name)
        {
            AcquireResult acquired = host.Writer.Authority.Acquire(new AcquireRequest(host.Binding, host.Holder, GrantPurpose.Live, host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(AcquireStatus.Existing, acquired.Status);
            AwaitFrames(host, LeadInFrames);
            BoundaryAnswer started = host.Capture.RecordCommandBoundary(new BoundaryRequest(acquired.Grant, Command(host, name), BoundaryPhase.Start, null, false, TimeSpan.FromSeconds(30), Reading(host), host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(BoundaryStatus.Protected, started.Status);
            return acquired.Grant;
        }

        // [Constraint] The command fails after a few more admitted frames. One immutable ending/observation/cut
        //   drives only WindowOwed until Delivered; no new window or budget is issued. One case holds an admitted
        //   callback before its sink call, positively requiring this permitted pending course before releasing it.
        private void FailACommand(QueuedVideoHost host, bool holdAdmittedOffer = false)
        {
            WriterGrant grant = StartCommand(host, "queued-video-command-1");
            long target = holdAdmittedOffer ? host.Frames.HoldAfterOffers(6) : host.Frames.Offered + 6;
            try
            {
                DateTime wait = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                while (host.Frames.Offered < target && DateTime.UtcNow < wait) Thread.Sleep(100);
                Assert.True(host.Frames.Offered >= target, "the frame source offered no frames during the command");
                if (holdAdmittedOffer) Assert.True(host.Frames.AwaitHeldOffer(TimeSpan.FromSeconds(30)), "the admitted callback was not held");
                var request = new BoundaryRequest(grant, Command(host, "queued-video-command-1"), BoundaryPhase.EndFailed, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.BlockingFailure, false, TimeSpan.FromSeconds(30), Reading(host), host.Cut(TimeSpan.FromSeconds(30)));
                BoundaryAnswer ended = host.Capture.RecordCommandBoundary(request, CancellationToken.None);
                BoundaryStatus initial = ended.Status;
                _output.WriteLine("failed boundary initial " + initial + "; held admitted callback " + holdAdmittedOffer + "; original cut " + request.Cut.EntryTimestamp);
                if (holdAdmittedOffer) Assert.Equal(BoundaryStatus.WindowOwed, initial);
                host.Frames.ReleaseHeldOffer();
                int redrives = 0;
                while (ended.Status == BoundaryStatus.WindowOwed && !request.Cut.Lapsed(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp)))
                {
                    TimeSpan remaining = request.Cut.Remaining(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp));
                    if (remaining <= TimeSpan.Zero) break;
                    Thread.Sleep(remaining < TimeSpan.FromMilliseconds(50) ? remaining : TimeSpan.FromMilliseconds(50));
                    if (request.Cut.Lapsed(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp))) break;
                    ended = host.Capture.RecordCommandBoundary(request, CancellationToken.None);
                    redrives++;
                }
                _output.WriteLine("failed boundary final " + ended.Status + "; re-drives " + redrives + "; original cut " + request.Cut.EntryTimestamp);
                if (holdAdmittedOffer) Assert.True(redrives > 0, "the held pending boundary was not re-driven");
                Assert.True(ended.Status == BoundaryStatus.WindowDelivered, "the failed command's window was not delivered: " + ended.Status + "; " + Describe(host));
            }
            finally { host.Frames.ReleaseHeldOffer(); }
        }

        private static CommandReference Command(QueuedVideoHost host, string name)
        {
            return new CommandReference(host.Binding.ExecutionId, name, 1);
        }

        // [Constraint] The real host's own clock reading as the shipping line owner passes it: receipt-only.
        private static ObservationTime Reading(QueuedVideoHost host)
        {
            ClockReading reading = host.Host.ReadClock();
            Assert.NotNull(reading);
            Assert.NotNull(reading.Observed);
            return reading.Observed;
        }

        private const int LeadInFrames = 44;

        // [Constraint] AwaitRelease answers Owed with its blockers while the ending is unfinished and is asked again,
        //   as a runner would, within a bound; the last answer is returned.
        private static ReleaseAnswer AwaitReleased(QueuedVideoHost host, string terminalIdentity)
        {
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(90);
            ReleaseAnswer answer;
            do
            {
                answer = host.Run.AwaitRelease(new AwaitReleaseRequest(host.Binding, terminalIdentity, host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
                if (answer.Status == ReleaseStatus.Released) return answer;
                Thread.Sleep(500);
            } while (DateTime.UtcNow < end);
            return answer;
        }

        // [Constraint] The window starts a fixed 10 s lead-in before the command, so the command starts only once the
        //   real source has offered footage for that whole lead-in (44 frames at 4 per second is 10.5 s): otherwise the
        //   window would honestly record its unfilled start as missing footage, which is a different case.
        private static void AwaitFrames(QueuedVideoHost host, int count)
        {
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            while (host.Frames.Offered < count && DateTime.UtcNow < end) Thread.Sleep(100);
            Assert.True(host.Frames.Offered >= count, "the frame source offered only " + host.Frames.Offered + " frames");
        }

        // [Constraint] Bounded polling of the durable record, the actual external condition, until the first test's
        //   deadline course has elected and saved its terminal; End is called only afterwards, so it can only report
        //   the deadline course (an End received before the lapse would be the normal end and no timeout).
        private static TerminalSnapshot AwaitElectedTerminal(QueuedVideoHost host)
        {
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            do
            {
                ExecutionSummary summary = null;
                ReadExecutionResult read = BoundedCooperationReads.History(host.Record.Read,
                    new ReadExecutionRequest(host.Binding, null, ExecutionReadSelection.ForSummary(),
                        new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64), null,
                        host.Cut(TimeSpan.FromSeconds(30))), page => summary = page.Summary);
                if (read.Status == ReadExecutionStatus.Ready && summary != null && summary.Terminal != null) return summary.Terminal;
                Thread.Sleep(250);
            } while (DateTime.UtcNow < end);
            throw new InvalidOperationException("the deadline course saved no terminal within 60 s");
        }

        // [Constraint] Polls End (whose receipt is its first act) within a bound until it reports the terminal.
        private static EndAnswer End(QueuedVideoHost host, string requestId)
        {
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            EndAnswer answer;
            do
            {
                answer = host.Run.End(new EndRequest(host.Binding, requestId, host.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
                if (answer.Status == EndStatus.TerminalReported) return answer;
                Thread.Sleep(250);
            } while (DateTime.UtcNow < end);
            return answer;
        }

        // [Constraint] A fresh current traversal may be retried on Changing; each complete traversal keeps its one
        //   pin/cut and releases every issued cursor. No partial row set is used as a settled observation.
        private static EvidenceReadPage ReadSummary(QueuedVideoHost host, ExecutionBinding binding)
        {
            var cut = host.Cut(TimeSpan.FromSeconds(30));
            do
            {
                EvidenceReadPage summary = null;
                EvidenceAnswer read = BoundedCooperationReads.Evidence(host.Inventory.Read,
                    new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForSummary(), 0,
                        new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, cut),
                    page => summary = page);
                if (read.Status != EvidenceReadStatus.Changing)
                {
                    Assert.Equal(EvidenceReadStatus.Ready, read.Status);
                    Assert.NotNull(summary);
                    Assert.NotNull(summary.Summary);
                    return summary;
                }
                Thread.Sleep(100);
            } while (!cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp)));
            throw new InvalidOperationException("queued-video summary remained Changing within its original read cut");
        }

        private static JobSummary OnlyJob(QueuedVideoHost host, ExecutionBinding binding)
        {
            var cut = host.Cut(TimeSpan.FromSeconds(30));
            do
            {
                JobSummary only = null;
                int count = 0;
                EvidenceAnswer read = BoundedCooperationReads.Evidence(host.Inventory.Read,
                    new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForJobs(), 0,
                        new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, cut), page =>
                        {
                            Assert.False(page.Jobs.IsDefault, "job ledger knowledge is missing");
                            foreach (JobSummary job in page.Jobs)
                            {
                                Assert.True(++count <= 2, "the one-job fixture acquired additional accepted jobs");
                                if (only == null) only = job;
                            }
                        });
                if (read.Status != EvidenceReadStatus.Changing)
                {
                    Assert.Equal(EvidenceReadStatus.Ready, read.Status);
                    Assert.True(count == 1, "expected one accepted job, found " + count + "; frames offered " + host.Frames.Offered);
                    return only;
                }
                Thread.Sleep(100);
            } while (!cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp)));
            throw new InvalidOperationException("queued-video job traversal remained Changing within its original read cut");
        }

        // [Constraint] What the inventory and the frame source report, for a failure message: a failed expectation
        //   about accepted work says what was actually recorded and offered.
        private static string Describe(QueuedVideoHost host)
        {
            EvidenceReadPage page = ReadSummary(host, host.Binding);
            EvidenceSummary summary = page.Summary;
            return "stage " + summary.Stage + "; items " + (summary.Counts.Items.HasValue ? summary.Counts.Items.Value.ToString() : "unknown")
                + "; producers " + (summary.Counts.Producers.HasValue ? summary.Counts.Producers.Value.ToString() : "unknown")
                + "; gaps " + (summary.Counts.Gaps.HasValue ? summary.Counts.Gaps.Value.ToString() : "unknown")
                + "; pin " + page.Pin.Revision + "; handoff " + (summary.Handoff != null) + "; frames offered " + host.Frames.Offered
                + ", not accepted " + host.Frames.NotAccepted + ", source failure " + (host.Frames.Failure == null ? "none" : host.Frames.Failure.Message);
        }

        private void Conclude(Exception primary, QueuedVideoParticipants participants, bool retainEvidence = false)
        {
            Exception cleanup = participants.Cleanup(primary != null || retainEvidence);
            if (primary != null || cleanup != null) _output.WriteLine("failed-case evidence root: " + participants.Root);
            else if (retainEvidence) _output.WriteLine("retained-case evidence root: " + participants.Root);
            Exception failure = QueuedVideoParticipants.Combine(primary, cleanup);
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
