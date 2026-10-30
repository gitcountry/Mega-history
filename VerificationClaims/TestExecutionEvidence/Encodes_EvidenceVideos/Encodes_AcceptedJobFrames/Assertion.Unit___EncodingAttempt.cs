//◆ EncodingAttempt over scripted collaborators: admission across calls, the commit before any scratch, slices with
//◆  pause and deferral, the decode-back verdict, terminal and refused courses, retirement; and real native encodes.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public sealed class EncodingAttemptUnitTest
    {
        private readonly ITestOutputHelper _output;
        public EncodingAttemptUnitTest(ITestOutputHelper output) { _output = output; }
        private static readonly CancellationToken None = CancellationToken.None;

        [Fact]
        public void TermsAndInventoryPins_AllowAsciiAliases_WithoutUnicodeCaseBorrowing()
        {
            foreach (bool inventory in new[] { false, true })
            foreach (bool ascii in new[] { true, false })
            {
                var p = new AttemptParts();
                string requested = ascii ? "exec-a" : "\u00c9xec-a";
                string returned = ascii ? "EXEC-A" : "\u00e9xec-a";
                JobRef job = AttemptParts.Job(requested, "ascii-pin");
                p.Accept(job);
                if (inventory)
                {
                    p.Read.OnRead = read =>
                    {
                        EvidenceAnswer model = p.Read.ReadModel(read);
                        var owner = new ExecutionBinding(read.Binding.Root, returned, read.Binding.ActivationId);
                        return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(
                            new InventoryReadPin(owner, model.Page.Pin.Revision, model.Page.Pin.CommittedEndOffset, model.Page.Pin.TailDigest),
                            read.Selection, 0, model.Page.Jobs, SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
                    };
                }
                else
                {
                    p.History.OnRead = read =>
                    {
                        ReadExecutionResult model = p.History.ReadModel(read);
                        var owner = new ExecutionBinding(read.Binding.Root, returned, read.Binding.ActivationId);
                        return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(owner, model.Page.Pin.Revision,
                            model.Page.Pin.CommittedEndOffset, model.Page.Pin.TailDigest), read.Selection, model.Page.Summary));
                    };
                }
                Assert.Equal(ascii ? VideoProcessingStatus.Pending : VideoProcessingStatus.Unavailable, p.Attempt.ProcessVideo(p.Request(job), None).Status);
                Assert.Equal(0, p.Encoder.Count("Begin"));
                Assert.Empty(p.Jobs.Requests());
            }
        }

        [Fact]
        public void InventoryJobScan_UsesTheFullQualifiedReference_AndReleasesBeforePriming()
        {
            var p = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "inventory-scan");
            p.Accept(job);
            var cursor = new EvidenceReadCursor("encoder-job-scan");
            int reads = 0;
            p.Read.OnRead = read => ++reads == 1 ? new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None) : p.Read.ReadModel(read);
            ProcessVideoRequest request = p.Request(job);
            Assert.Equal(VideoProcessingStatus.Pending, p.Attempt.ProcessVideo(request, None).Status);
            Assert.Same(cursor, Assert.Single(p.Read.Released));
            Assert.All(p.Read.Requests, read =>
            {
                Assert.Equal(EvidenceReadKind.Job, read.Selection.Kind);
                Assert.Same(job, read.Selection.Job);
                Assert.Equal(request.Cut, read.Cut);
                Assert.Same(p.InventoryPageBudget, read.PageBudget);
                Assert.Same(p.InventoryWorkBudget, read.WorkBudget);
            });
            Assert.Same(cursor, p.Read.Requests[1].Continuation);
            Assert.Equal(0, p.Encoder.Count("Begin"));
            Assert.Empty(p.Jobs.Requests());
        }

        [Fact]
        public void QualifiedJobMismatch_IsNeverBorrowed_AndTheCorrectJobCanPrimeLater()
        {
            var p = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "qualified");
            p.Accept(new JobRef(job.ExecutionId, job.JobId, "other-trigger", job.AcceptedRevision));
            Assert.Equal(VideoProcessingStatus.Unavailable, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(0, p.Encoder.Count("Begin"));
            Assert.Empty(p.Jobs.Requests());
            p.Accept(job);
            Assert.Equal(VideoProcessingStatus.Pending, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(0, p.Encoder.Count("Begin"));
        }

        [Fact]
        public void TerminalCleanupPressure_RemovesNothing_AndFreshQualifiedRetryCanFinish()
        {
            var p = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "cleanup-pressure");
            p.Accept(job, JobDisposition.Completed, PendingReason.None, p.Jobs.VerifiedOutput);
            p.Read.Open(new CleanupDuty("cleanup-pressure-duty", CleanupKind.EncoderScratch, job, p.Locator(job), false));
            p.Read.OnRead = read => read.Selection.Kind == EvidenceReadKind.JobCleanup
                ? new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ReaderCapacity)
                : p.Read.ReadModel(read);
            Assert.Equal(VideoProcessingStatus.Unavailable, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(0, p.Encoder.Count("RemoveScratch"));
            Assert.Equal(0, p.Encoder.Count("Begin"));
            p.Read.OnRead = null;
            Assert.Equal(VideoProcessingStatus.Completed, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(1, p.Encoder.Count("RemoveScratch"));
            Assert.Equal(0, p.Encoder.Count("Begin"));
            Assert.All(p.Read.Requests.Where(read => read.Selection.Kind == EvidenceReadKind.JobCleanup), read =>
            {
                Assert.NotNull(read.Expected.ExactPin);
                Assert.Same(job, read.Selection.Job);
            });
        }

        [Fact]
        public void InventoryScanCancellation_ReleasesItsCursor_AndAFreshCallCanPrime()
        {
            var p = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "inventory-cancel");
            p.Accept(job);
            var cursor = new EvidenceReadCursor("encoder-job-cancel");
            using (var cancelled = new CancellationTokenSource())
            {
                p.Read.OnRead = read =>
                {
                    cancelled.Cancel();
                    return new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                        new EvidenceReadProgress(0, 80, cursor), SourceReadIssue.None);
                };
                Assert.Equal(VideoProcessingStatus.Cancelled, p.Attempt.ProcessVideo(p.Request(job), cancelled.Token).Status);
            }
            Assert.Same(cursor, Assert.Single(p.Read.Released));
            Assert.Equal(0, p.Encoder.Count("Begin"));
            Assert.Empty(p.Jobs.Requests());
            p.Read.OnRead = null;
            Assert.Equal(VideoProcessingStatus.Pending, p.Attempt.ProcessVideo(p.Request(job), None).Status);
        }

        [Fact]
        public void TerminalCleanupAtAnotherPin_IsNotRemovedOrReportedComplete()
        {
            var p = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "cleanup-pin");
            p.Accept(job, JobDisposition.Completed, PendingReason.None, p.Jobs.VerifiedOutput);
            var duty = new CleanupDuty("pin-duty", CleanupKind.EncoderScratch, job, p.Locator(job), false);
            p.Read.Open(duty);
            p.Read.OnRead = read => read.Selection.Kind == EvidenceReadKind.JobCleanup
                ? new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(
                    new InventoryReadPin(read.Binding, 4, 300, new string('b', 64)), read.Selection, 0,
                    ImmutableArray.Create(duty), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None)
                : p.Read.ReadModel(read);
            Assert.Equal(VideoProcessingStatus.Unavailable, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(0, p.Encoder.Count("RemoveScratch"));
            Assert.Equal(0, p.Encoder.Count("Begin"));
            p.Read.OnRead = null;
            Assert.Equal(VideoProcessingStatus.Completed, p.Attempt.ProcessVideo(p.Request(job), None).Status);
            Assert.Equal(1, p.Encoder.Count("RemoveScratch"));
        }

        [Fact]
        public void Terms_ScansToFrozenSummaryBeforePriming_AndReleasesAtTheOriginalCut()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "terms-scan");
            parts.Accept(job);
            ProcessVideoRequest request = parts.Request(job);
            var cursor = new ExecutionReadCursor("encoder-terms-scan");
            int reads = 0;
            parts.History.OnRead = read => ++reads == 1 ? new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ScriptedHistory.Pin(read.Binding), 0, 80, cursor)) : parts.History.ReadModel(read);
            VideoProcessingAnswer answer = parts.Attempt.ProcessVideo(request, None);
            Assert.Equal(VideoProcessingStatus.Pending, answer.Status);
            Assert.Equal(PendingReason.NotStarted, answer.Pending);
            Assert.Same(cursor, Assert.Single(parts.History.Released));
            Assert.All(parts.History.Requests, read =>
            {
                Assert.Equal(ExecutionReadKind.Summary, read.Selection.Kind);
                Assert.Same(request.Grant.Binding, read.Binding);
                Assert.Equal(request.Cut, read.Cut);
                Assert.Same(parts.PageBudget, read.PageBudget);
                Assert.Same(parts.WorkBudget, read.WorkBudget);
            });
            Assert.Same(cursor, parts.History.Requests[1].Continuation);
            Assert.Equal(0, parts.Encoder.Count("Begin"));
            Assert.Empty(parts.Jobs.Requests());
        }

        [Fact]
        public void Terms_ReaderPressureLeavesTheJobUntouched_AndHealthyRetryCanPrime()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "terms-capacity");
            parts.Accept(job);
            parts.History.Status = ReadExecutionStatus.Unavailable;
            parts.History.Unavailable = ReadUnavailableReason.ReaderCapacity;
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Empty(parts.Jobs.Requests());
            Assert.Equal(0, parts.Encoder.Count("Begin"));
            parts.History.Status = ReadExecutionStatus.Ready;
            Assert.Equal(VideoProcessingStatus.Pending, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Empty(parts.Jobs.Requests());
            Assert.Equal(0, parts.Encoder.Count("Begin"));
        }

        [Fact]
        public void Terms_ScanLapseReleasesState_AndAFreshCallCanPrimeWithoutEncoding()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "terms-expiry");
            parts.Accept(job);
            var cursor = new ExecutionReadCursor("encoder-terms-expired");
            parts.History.OnRead = read =>
            {
                ((ManualClock)parts.Clock).Advance(read.Cut.Bound);
                return new ReadExecutionResult(ReadExecutionStatus.Scanning,
                    new ExecutionReadProgress(ScriptedHistory.Pin(read.Binding), 0, 80, cursor));
            };
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Same(cursor, Assert.Single(parts.History.Released));
            Assert.Empty(parts.Jobs.Requests());
            parts.History.OnRead = null;
            Assert.Equal(VideoProcessingStatus.Pending, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Null(parts.History.Requests[1].Continuation);
            Assert.Equal(0, parts.Encoder.Count("Begin"));
        }

        [Fact]
        public void FirstCallPrimes_NextCallStarts_CommitsBeforeBegin_EncodesDecodesHandsOver_AndRemovesItsScratch()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            string locator = parts.Locator(job);
            int recordedAtBegin = -1;
            parts.Encoder.OnBegin = () => recordedAtBegin = parts.Jobs.Requests().Length;
            parts.Encoder.RemoveAnswers.Enqueue(CleanupOutcome.AlreadyAbsent);
            parts.Encoder.RemoveAnswers.Enqueue(CleanupOutcome.Removed);

            VideoProcessingAnswer primed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, primed.Status);
            Assert.Equal(PendingReason.NotStarted, primed.Pending);
            Assert.Empty(parts.Jobs.Requests());
            Assert.Empty(parts.Encoder.Calls());
            Assert.Empty(parts.Admission.Inputs());
            Assert.Single(parts.Admission.Released());
            Assert.Same(parts.Admission.Acquired()[0], parts.Admission.Released()[0]);
            Assert.Equal(AttemptParts.Scope, parts.Admission.Acquired()[0].Scope);

            VideoProcessingAnswer done = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Completed, done.Status);
            Assert.Same(parts.Jobs.VerifiedOutput, done.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Removed, done.Scratch);
            Assert.Equal(new[] { "RemoveScratch:" + locator, "Begin:exec-a/job-1", "EncodeFor", "EncodeFor", "EncodeFor", "Finalize", "DecodeBack", "RemoveScratch:" + locator }, parts.Encoder.Calls());
            Assert.Equal(1, recordedAtBegin);

            ProgressRequest[] progress = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed }, progress.Select(p => p.Kind).ToArray());
            Assert.Equal(locator, progress[0].ScratchLocator);
            Assert.Equal(64, progress[0].Opening.AttemptId.Length);
            Assert.Null(progress[0].Opening.PredecessorAttemptId);
            Assert.Equal(parts.Self.Self.Pid, progress[0].Opening.ProcessId);
            Assert.Equal(parts.Self.Self.StartTime, progress[0].Opening.ProcessStart);
            Assert.Equal(locator, progress[1].Candidate.ScratchLocator);
            Assert.Equal(new string('a', 64), progress[1].Candidate.Binding.Sha256);
            Assert.Same(job, progress[1].Job);

            EncodeJob begun = parts.Encoder.Begun().Single();
            Assert.Same(job, begun.Job);
            Assert.Equal(locator, begun.ScratchLocator);
            Assert.Same(parts.History.Terms.Capture, begun.Capture);

            ScriptedAdmission.Decided[] decided = parts.Admission.Inputs();
            Assert.Equal(new[] { false, true, true }, decided.Select(d => d.Running).ToArray());
            Assert.All(decided, d => Assert.Equal(parts.Video.MaxVideoBytes, d.MaxOutputBytes));
            var samples = parts.Machine.Samples();
            var requests = parts.Machine.Requests();
            Assert.Null(requests[0].Previous);
            for (int i = 1; i < requests.Length; i++) Assert.Same(samples[i - 1], requests[i].Previous);
            Assert.All(requests, r => Assert.Equal(AttemptParts.ScratchRoot, r.StorageRoot));
            Assert.Same(samples[1], decided[0].Sample);
            Assert.Equal(2, parts.Admission.Released().Length);
            Assert.Same(parts.Admission.Acquired()[1], parts.Admission.Released()[1]);
        }

        [Fact]
        public void ScratchLocator_IsDerivedFromExecutionAndJob_AndStaysUnderTheRoot()
        {
            string a1 = AttemptNames.ScratchLocator("C:\\root", AttemptParts.Job("exec-a", "job-1"));
            Assert.Equal(a1, AttemptNames.ScratchLocator("C:\\root\\", new JobRef("exec-a", "job-1", "another-trigger", 9)));
            Assert.NotEqual(a1, AttemptNames.ScratchLocator("C:\\root", AttemptParts.Job("exec-b", "job-1")));
            Assert.NotEqual(a1, AttemptNames.ScratchLocator("C:\\root", AttemptParts.Job("exec-a", "job-2")));
            string traversal = AttemptNames.ScratchLocator("C:\\root", AttemptParts.Job("exec-a", "..\\..\\escape"));
            Assert.StartsWith("C:\\root\\", traversal);
            Assert.Matches("^C:\\\\root\\\\[0-9a-f]{64}\\.mp4$", traversal);
            Assert.Null(AttemptNames.ScratchLocator("", AttemptParts.Job("exec-a", "job-1")));
        }

        //◇ Its twin's resent commit is Accepted, so the same opening proceeds to Begin.
        [Fact]
        public void ProcessingCommit_Uncertain_IsResentVerbatim_AndNoScratchIsCreatedUntilItIsEstablished()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest[] sent = parts.Jobs.Requests();
            Assert.Equal(2, sent.Length);
            Assert.Same(sent[0], sent[1]);
            Assert.Equal(0, parts.Encoder.Count("Begin"));

            var twin = new AttemptParts();
            twin.Accept(job);
            twin.Attempt.ProcessVideo(twin.Request(job), None);
            twin.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Completed, twin.Attempt.ProcessVideo(twin.Request(job), None).Status);
            ProgressRequest[] resent = twin.Jobs.Requests();
            Assert.Same(resent[0], resent[1]);
            Assert.Equal(1, twin.Encoder.Count("Begin"));
        }

        [Fact]
        public void Deferrals_RecordTheirReasonOnce_OpenNoAttempt_AndReleaseTheExclusion()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Defer, PendingReason.CpuBusy));
            VideoProcessingAnswer busy = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, busy.Status);
            Assert.Equal(PendingReason.CpuBusy, busy.Pending);
            ProgressRequest deferred = parts.Jobs.Requests().Single();
            Assert.Equal(ProgressKind.Pending, deferred.Kind);
            Assert.Equal(PendingReason.CpuBusy, deferred.Pending);
            Assert.Null(deferred.Opening);

            parts.Accept(job, JobDisposition.Pending, PendingReason.CpuBusy);
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Defer, PendingReason.CpuBusy));
            Assert.Equal(PendingReason.CpuBusy, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);
            Assert.Single(parts.Jobs.Requests());

            parts.Machine.Statuses.Enqueue(Mega.TestExecution.Observes_HostMachine.ReadingStatus.Unavailable);
            Assert.Equal(PendingReason.ResourcesUnknown, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);
            parts.Self.Self = null;
            Assert.Equal(PendingReason.ResourcesUnknown, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);
            parts.Accept(job, JobDisposition.Pending, PendingReason.ResourcesUnknown);
            parts.Self.Self = new ScriptedSelf().Self;
            parts.Machine.ClockAbsent = true;
            Assert.Equal(PendingReason.ResourcesUnknown, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);

            Assert.Equal(new[] { PendingReason.CpuBusy, PendingReason.ResourcesUnknown, PendingReason.ResourcesUnknown }, parts.Jobs.Requests().Select(p => p.Pending).ToArray());
            Assert.All(parts.Jobs.Requests(), p => Assert.Null(p.Opening));
            Assert.Equal(0, parts.Encoder.Count("Begin"));
            Assert.Equal(0, parts.Encoder.Count("RemoveScratch"));
            Assert.Equal(parts.Admission.Acquired(), parts.Admission.Released());
        }

        [Fact]
        public void RepeatedPauses_ThenAQuietInterval_TheJobCompletes_AndNoPauseBecomesIrrecoverable()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var atAbandon = new System.Collections.Generic.List<int[]>();
            parts.Encoder.OnAbandon = () => atAbandon.Add(new[] { parts.Jobs.Requests().Length, parts.Admission.Released().Length });
            var answers = new VideoProcessingAnswer[3];
            for (int call = 0; call < 3; call++)
            {
                parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Start, PendingReason.None));
                if (call < 2) parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Pause, PendingReason.Paused));
                answers[call] = parts.Attempt.ProcessVideo(parts.Request(job), None);
            }
            Assert.Equal(VideoProcessingStatus.Pending, answers[0].Status);
            Assert.Equal(PendingReason.Paused, answers[0].Pending);
            Assert.Equal(PendingReason.Paused, answers[1].Pending);
            Assert.Equal(VideoProcessingStatus.Completed, answers[2].Status);

            ProgressRequest[] progress = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending, ProgressKind.Processing, ProgressKind.Pending, ProgressKind.Processing, ProgressKind.Completed }, progress.Select(p => p.Kind).ToArray());
            Assert.Equal(PendingReason.Paused, progress[1].Pending);
            Assert.Same(progress[0].Opening, progress[1].Opening);
            Assert.Same(progress[2].Opening, progress[3].Opening);
            Assert.Equal(3, progress.Where(p => p.Kind == ProgressKind.Processing).Select(p => p.Opening.AttemptId).Distinct().Count());
            Assert.DoesNotContain(progress, p => p.Kind == ProgressKind.Irrecoverable);
            Assert.Equal(2, parts.Encoder.Count("Abandon"));
            Assert.Equal(3, parts.Encoder.Count("Begin"));
            string[] calls = parts.Encoder.Calls();
            int firstAbandon = Array.IndexOf(calls, "Abandon");
            Assert.Equal("EncodeFor", calls[firstAbandon - 1]);
            Assert.Equal(new[] { 1, 1 }, atAbandon[0]);
            Assert.Equal(new[] { 3, 2 }, atAbandon[1]);
            Assert.Equal(parts.Admission.Acquired().Length, parts.Admission.Released().Length);
        }

        [Fact]
        public void EncoderFailures_BeginSliceFinalizeAndUndecodable_AreIrrecoverableWithTheirReason()
        {
            AssertIrrecoverable(p => p.Encoder.BeginAnswers.Enqueue(EncodeStatus.Failed), "the encoder refused the job's inputs before encoding", 0);
            AssertIrrecoverable(p => p.Encoder.SliceAnswers.Enqueue(EncodeStatus.Failed), "scripted failure", 1);
            AssertIrrecoverable(p => p.Encoder.FinalizeAnswers.Enqueue(EncodeStatus.Failed), "scripted failure", 0);
            AssertIrrecoverable(p => p.Encoder.DecodeAnswers.Enqueue(new DecodeBackOutcome(DecodeBackStatus.Undecodable, 0, null, default(ImmutableArray<DecodedSample>), 0)), "the encoded output could not be decoded back", 0);
        }

        //◇ Twin of the failed transformations: StartupFailed is not one, so it stays Pending, never Irrecoverable.
        [Fact]
        public void StartupFailed_StaysPending_NeverIrrecoverable_AndTheNextCallStartsOver()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Encoder.BeginAnswers.Enqueue(EncodeStatus.StartupFailed);
            VideoProcessingAnswer failed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, failed.Status);
            Assert.Equal(PendingReason.StartupFailed, failed.Pending);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending }, parts.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(PendingReason.StartupFailed, parts.Jobs.Requests()[1].Pending);
            Assert.Same(parts.Jobs.Requests()[0].Opening, parts.Jobs.Requests()[1].Opening);
            Assert.Equal(2, parts.Admission.Released().Length);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(2, parts.Encoder.Count("Begin"));
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Irrecoverable);
        }

        [Fact]
        public void UnfinishedFinalizeOrDecode_KeepsTheSlotAndExclusion_TheNextCallResumesAndCompletes()
        {
            foreach (bool decode in new[] { false, true })
            {
                var parts = new AttemptParts();
                JobRef job = AttemptParts.Job("exec-a", "job-1");
                JobRef other = AttemptParts.Job("exec-b", "job-1");
                parts.Accept(job);
                parts.Accept(other);
                parts.Attempt.ProcessVideo(parts.Request(job), None);
                if (decode) parts.Encoder.DecodeAnswers.Enqueue(new DecodeBackOutcome(DecodeBackStatus.Unfinished, 0, null, default(ImmutableArray<DecodedSample>), 0));
                else parts.Encoder.FinalizeAnswers.Enqueue(EncodeStatus.Unfinished);
                Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Single(parts.Admission.Released());
                Assert.Single(parts.Jobs.Requests());
                Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(other), None).Status);

                Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
                Assert.Equal(1, parts.Encoder.Count("Begin"));
                Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Processing);
                Assert.Equal(2, parts.Admission.Released().Length);
                string[] calls = parts.Encoder.Calls();
                if (decode)
                {
                    int first = Array.IndexOf(calls, "DecodeBack");
                    Assert.Equal("DecodeBack", calls[first + 1]);
                }
                else Assert.Equal(new[] { "Finalize", "EncodeFor", "DecodeBack" }, calls.Skip(Array.IndexOf(calls, "Finalize")).Take(3).ToArray());
            }
        }

        [Fact]
        public void PortException_PropagatesUnchanged_AndLeavesTheSlotOwned()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Accept(AttemptParts.Job("exec-b", "job-1"));
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var fault = new InvalidOperationException("owner-thread fault");
            parts.Encoder.SliceFault = fault;
            Assert.Same(fault, Record.Exception(() => parts.Attempt.ProcessVideo(parts.Request(job), None)));
            Assert.Single(parts.Admission.Released());
            Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(AttemptParts.Job("exec-b", "job-1")), None).Status);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(1, parts.Encoder.Count("Begin"));

            var twin = new AttemptParts();
            twin.Accept(job);
            var readFault = new InvalidOperationException("read fault");
            twin.Read.Fault = readFault;
            Assert.Same(readFault, Record.Exception(() => twin.Attempt.ProcessVideo(twin.Request(job), None)));
            Assert.Equal(twin.Admission.Acquired(), twin.Admission.Released());
            Assert.Equal(PendingReason.NotStarted, twin.Attempt.ProcessVideo(twin.Request(job), None).Pending);
        }

        private static void AssertIrrecoverable(Action<AttemptParts> script, string reason, int abandons)
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            script(parts);
            VideoProcessingAnswer failed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, failed.Status);
            Assert.Equal(reason, failed.IrrecoverableReason);
            Assert.Equal(CleanupOutcome.AlreadyAbsent, failed.Scratch);
            ProgressRequest[] progress = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, progress.Select(p => p.Kind).ToArray());
            Assert.Equal(reason, progress[1].Failure.Reason);
            Assert.Equal(ScriptedMachine.Domain, progress[1].Failure.Observed.ClockDomain);
            Assert.Equal(abandons, parts.Encoder.Count("Abandon"));
            Assert.Equal(2, parts.Encoder.Count("RemoveScratch"));
            Assert.Equal(2, parts.Admission.Released().Length);
        }

        [Fact]
        public void RunningDeferral_Abandons_AnUnfinishedAbandonmentIsResumed_AndRecordsTheSameReason()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Start, PendingReason.None));
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Defer, PendingReason.DiskInsufficient));
            parts.Encoder.AbandonAnswers.Enqueue(EncodeStatus.Unfinished);
            VideoProcessingAnswer unjoined = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, unjoined.Status);
            Assert.Equal(PendingReason.DiskInsufficient, unjoined.Pending);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending }, parts.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Null(parts.Jobs.Requests()[1].Opening);
            Assert.Single(parts.Admission.Released());

            VideoProcessingAnswer resumed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, resumed.Status);
            Assert.Equal(PendingReason.DiskInsufficient, resumed.Pending);
            ProgressRequest[] progress = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending, ProgressKind.Pending }, progress.Select(p => p.Kind).ToArray());
            Assert.Equal(PendingReason.DiskInsufficient, progress[2].Pending);
            Assert.Same(progress[0].Opening, progress[2].Opening);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(2, parts.Admission.Released().Length);
        }

        [Fact]
        public void KeyedDeferral_RefusedAsConflict_AnswersRefused_WithoutRebuildingOrResending()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Start, PendingReason.None));
            parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Pause, PendingReason.Paused));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Refusal(EvidenceRefusal.Conflict));
            Assert.Equal(VideoProcessingStatus.Refused, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            ProgressRequest[] progress = parts.Jobs.Requests();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending }, progress.Select(p => p.Kind).ToArray());
            Assert.Same(progress[0].Opening, progress[1].Opening);
            Assert.Equal(2, parts.Admission.Released().Length);
            Assert.Equal(1, parts.Encoder.Count("Abandon"));
        }

        [Fact]
        public void TerminalJobs_AreNeverEncodedAgain_OnlyTheirOpenScratchDutyIsRemoved()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            var verified = new EvidenceReference("exec-a", "out", 5, "g1", 10, new string('c', 64));
            parts.Accept(job, JobDisposition.Completed, PendingReason.None, verified);
            parts.Read.Open(new CleanupDuty("duty-other", CleanupKind.EncoderScratch, AttemptParts.Job("exec-a", "job-2"), "C:\\encoder-scratch-root\\other.mp4", false));
            parts.Read.Open(new CleanupDuty("duty-1", CleanupKind.EncoderScratch, job, "C:\\encoder-scratch-root\\job-1.mp4", false));
            parts.Encoder.RemoveAnswers.Enqueue(CleanupOutcome.Removed);
            VideoProcessingAnswer completed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Completed, completed.Status);
            Assert.Same(verified, completed.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Removed, completed.Scratch);
            Assert.Equal(new[] { "RemoveScratch:C:\\encoder-scratch-root\\job-1.mp4" }, parts.Encoder.Calls());
            Assert.Empty(parts.Jobs.Requests());

            var twin = new AttemptParts();
            twin.Accept(job, JobDisposition.Irrecoverable, PendingReason.None, null, new JobFailure("recorded reason", 0, null));
            VideoProcessingAnswer irrecoverable = twin.Attempt.ProcessVideo(twin.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, irrecoverable.Status);
            Assert.Equal("recorded reason", irrecoverable.IrrecoverableReason);
            Assert.Null(irrecoverable.Scratch);
            Assert.Empty(twin.Encoder.Calls());
            Assert.Empty(twin.Jobs.Requests());
            Assert.Empty(twin.Machine.Requests());
        }

        //◆ The scripted changing interpretation proves custody mechanics, not real model resolution.
        [Fact]
        public void DecodedTimeline_UnestablishedOrInteriorTimingMismatch_IsUncertain_AndRechecksOnlyTheRetainedCandidate()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var samples = ImmutableArray.Create(new DecodedSample(0, 1), new DecodedSample(1, 1), new DecodedSample(2, 1));
            parts.Encoder.Decoded = new DecodeBackOutcome(DecodeBackStatus.Decoded, 3, new ContentBinding(10, new string('a', 64)), samples, 0);
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(new[] { ProgressKind.Processing }, parts.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(1, parts.Encoder.Count("RemoveScratch"));
            Assert.Equal(2, parts.Admission.Released().Length);
            int calls = parts.Encoder.Calls().Length;
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(calls + 1, parts.Encoder.Calls().Length);
            Assert.Single(parts.Jobs.Requests());

            var twin = new AttemptParts();
            JobSummary accepted = twin.Accept(job);
            twin.Attempt.ProcessVideo(twin.Request(job), None);
            var binding = new ContentBinding(10, new string('a', 64));
            var interior = ImmutableArray.Create(new DecodedSample(0, 1200000), new DecodedSample(1200000, 800000), new DecodedSample(2000000, 1000000));
            twin.Encoder.Decoded = new DecodeBackOutcome(DecodeBackStatus.Decoded, 3, binding, interior, 10000000);
            Assert.Equal(TimelineVerdict.TimingDiffers, EncodeTimeline.Compare(EncodeTimeline.Represented(accepted.Windows), twin.Encoder.Decoded));
            Assert.Equal(3000000, interior.Sum(s => s.Duration));
            Assert.Equal(VideoProcessingStatus.Uncertain, twin.Attempt.ProcessVideo(twin.Request(job), None).Status);
            Assert.Equal(VideoProcessingStatus.Uncertain, twin.Attempt.ProcessVideo(twin.Request(job), None).Status);
            Assert.Equal(new[] { ProgressKind.Processing }, twin.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(1, twin.Encoder.Count("RemoveScratch"));
            Assert.Equal(1, twin.Encoder.Count("Begin"));
            Assert.Equal(1, twin.Encoder.Count("Finalize"));

            int beforeExpired = twin.Encoder.Calls().Length;
            Assert.Equal(VideoProcessingStatus.Expired, twin.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("exec-a"), job, twin.Cut(TimeSpan.Zero)), None).Status);
            Assert.Equal(beforeExpired, twin.Encoder.Calls().Length);

            twin.Encoder.DecodeAnswers.Enqueue(new DecodeBackOutcome(DecodeBackStatus.Unfinished, 0, null, default(ImmutableArray<DecodedSample>), 0));
            twin.Encoder.OnDecode = () => ((ManualClock)twin.Clock).Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(VideoProcessingStatus.Expired, twin.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("exec-a"), job, twin.Cut(TimeSpan.FromSeconds(1))), None).Status);
            twin.Encoder.OnDecode = null;
            var healthy = ImmutableArray.Create(new DecodedSample(0, 1000000), new DecodedSample(1000000, 1000000), new DecodedSample(2000000, 1000000));
            twin.Encoder.Decoded = new DecodeBackOutcome(DecodeBackStatus.Decoded, 3, new ContentBinding(11, new string('b', 64)), healthy, 10000000);
            Assert.Equal(VideoProcessingStatus.Uncertain, twin.Attempt.ProcessVideo(twin.Request(job), None).Status);
            Assert.Single(twin.Jobs.Requests());
            Assert.Equal(1, twin.Encoder.Count("Begin"));
            Assert.Equal(1, twin.Encoder.Count("RemoveScratch"));

            twin.Encoder.Decoded = new DecodeBackOutcome(DecodeBackStatus.Decoded, 3, binding, healthy, 10000000);
            Assert.Equal(VideoProcessingStatus.Completed, twin.Attempt.ProcessVideo(twin.Request(job), None).Status);
            ProgressRequest recorded = twin.Jobs.Requests().Last();
            Assert.Equal(ProgressKind.Completed, recorded.Kind);
            Assert.Equal(twin.Locator(job), recorded.Candidate.ScratchLocator);
            Assert.Same(binding, recorded.Candidate.Binding);
            Assert.Equal(1, twin.Encoder.Count("Begin"));
            Assert.Equal(1, twin.Encoder.Count("Finalize"));
            Assert.Equal(2, twin.Encoder.Count("RemoveScratch"));
        }

        [Fact]
        public void UnverifiedTimingCandidate_DoesNotHoldTheEncoderOrStarveAnotherHealthyAcceptedJob()
        {
            var parts = new AttemptParts();
            JobRef a = AttemptParts.Job("exec-a", "unknown-model");
            JobRef b = AttemptParts.Job("exec-a", "healthy");
            parts.Accept(a);
            parts.Accept(b);
            parts.Attempt.ProcessVideo(parts.Request(a), None);
            var wrong = new DecodeBackOutcome(DecodeBackStatus.Decoded, 3, new ContentBinding(10, new string('a', 64)),
                ImmutableArray.Create(new DecodedSample(0, 1200000), new DecodedSample(1200000, 800000), new DecodedSample(2000000, 1000000)), 10000000);
            parts.Encoder.Decoded = wrong;
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);
            Assert.Equal(2, parts.Admission.Released().Length);
            parts.Encoder.Decoded = null;
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(b), None).Status);
            Assert.Single(parts.Jobs.Requests(), p => p.Job.JobId == b.JobId && p.Kind == ProgressKind.Completed);
            parts.Encoder.Decoded = wrong;
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);
            Assert.Single(parts.Encoder.Begun(), e => e.Job.JobId == a.JobId);
            Assert.DoesNotContain(parts.Jobs.Requests(), p => p.Job.JobId == a.JobId && p.Kind != ProgressKind.Processing);
        }

        [Fact]
        public void UnconfirmedCompletion_KeepsTheFinalizedCandidate_IsNotReEncoded_WhileAnotherJobCompletes()
        {
            var parts = new AttemptParts();
            JobRef a = AttemptParts.Job("exec-a", "job-1");
            JobRef b = AttemptParts.Job("exec-a", "job-2");
            parts.Accept(a);
            parts.Accept(b);
            parts.Attempt.ProcessVideo(parts.Request(a), None);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);
            Assert.Equal(2, parts.Admission.Released().Length);

            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(b), None).Status);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);

            Assert.Equal(1, parts.Encoder.Count("Begin:exec-a/job-1"));
            Assert.Equal(1, parts.Encoder.Count("Begin:exec-a/job-2"));
            Assert.Equal(2, parts.Encoder.Count("DecodeBack"));
            ProgressRequest[] forA = parts.Jobs.Requests().Where(p => p.Job == a).ToArray();
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed, ProgressKind.Completed, ProgressKind.Completed }, forA.Select(p => p.Kind).ToArray());
            Assert.All(forA.Skip(1), p => Assert.Same(forA[1].Candidate.Binding, p.Candidate.Binding));
            Assert.Equal(2, parts.Encoder.Count("RemoveScratch:" + parts.Locator(a)));
        }

        [Fact]
        public void InitialImmutableInputRefusal_PreservesTheBoundedEncoderReasonInTheTerminalRecord()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            //◇ the priming call released its assessment
            Assert.Single(parts.Admission.Released());
            const string reason = "accepted window times cannot form a representable timeline";
            parts.Encoder.BeginOutcomes.Enqueue(new EncodeOutcome(EncodeStatus.Failed, null, reason, null, null));
            VideoProcessingAnswer answer = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, answer.Status);
            Assert.Equal(reason, answer.IrrecoverableReason);
            Assert.Equal(reason, parts.Jobs.Requests().Last().Failure.Reason);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, parts.Jobs.Requests().Select(p => p.Kind));
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(0, parts.Encoder.Count("DecodeBack"));
            //◇ prime and failed attempt each release
            Assert.Equal(2, parts.Admission.Released().Length);
        }

        [Fact]
        public void SameJobCall_DuringTheSettlementCommit_IsBusy_AndOpensNothing()
        {
            foreach (bool fail in new[] { false, true })
            {
                var parts = new AttemptParts();
                JobRef job = AttemptParts.Job("exec-a", "job-1");
                parts.Accept(job);
                parts.Attempt.ProcessVideo(parts.Request(job), None);
                if (fail) parts.Encoder.BeginAnswers.Enqueue(EncodeStatus.Failed);
                VideoProcessingAnswer during = null;
                bool entered = false;
                ProgressKind settling = fail ? ProgressKind.Irrecoverable : ProgressKind.Completed;
                parts.Jobs.OnRecord = p =>
                {
                    if (p.Kind != settling || entered) return;
                    entered = true;
                    during = parts.Attempt.ProcessVideo(parts.Request(job), None);
                };
                VideoProcessingAnswer first = parts.Attempt.ProcessVideo(parts.Request(job), None);
                Assert.Equal(fail ? VideoProcessingStatus.Irrecoverable : VideoProcessingStatus.Completed, first.Status);
                Assert.Equal(VideoProcessingStatus.Busy, during.Status);
                Assert.Equal(1, parts.Encoder.Count("Begin"));
                Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Processing);
                Assert.Equal(2, parts.Encoder.Count("RemoveScratch"));
            }
        }

        [Fact]
        public void SettlementDecode_AndTerminalRemoval_HoldTheExclusion()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Encoder.DecodeAnswers.Enqueue(new DecodeBackOutcome(DecodeBackStatus.Unavailable, 0, null, default(ImmutableArray<DecodedSample>), 0));
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            parts.Admission.Exclusions.Enqueue(ExclusionStatus.Busy);
            Assert.Equal(VideoProcessingStatus.Busy, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(1, parts.Encoder.Count("DecodeBack"));
            int heldDuringDecode = -1;
            VideoProcessingAnswer during = null;
            bool inDecode = false;
            parts.Encoder.OnDecode = () =>
            {
                if (inDecode) return;
                inDecode = true;
                heldDuringDecode = parts.Admission.Acquired().Count(a => a.Status == ExclusionStatus.Held) - parts.Admission.Released().Length;
                during = parts.Attempt.ProcessVideo(parts.Request(job), None);
            };
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(1, heldDuringDecode);
            Assert.Equal(VideoProcessingStatus.Busy, during.Status);
            Assert.Equal(parts.Admission.Acquired().Count(a => a.Status == ExclusionStatus.Held), parts.Admission.Released().Length);
            Assert.Equal(1, parts.Encoder.Count("Begin"));

            var terminal = new AttemptParts();
            terminal.Accept(job);
            terminal.Attempt.ProcessVideo(terminal.Request(job), None);
            terminal.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            terminal.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            terminal.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, terminal.Attempt.ProcessVideo(terminal.Request(job), None).Status);
            terminal.Accept(job, JobDisposition.Completed, PendingReason.None, terminal.Jobs.VerifiedOutput);
            terminal.Read.Open(new CleanupDuty("duty-1", CleanupKind.EncoderScratch, job, terminal.Locator(job), false));
            int heldAtRemoval = -1;
            terminal.Encoder.OnRemove = () => heldAtRemoval = terminal.Admission.Acquired().Length - terminal.Admission.Released().Length;
            Assert.Equal(VideoProcessingStatus.Completed, terminal.Attempt.ProcessVideo(terminal.Request(job), None).Status);
            Assert.Equal(1, heldAtRemoval);
            Assert.Equal(terminal.Admission.Acquired().Length, terminal.Admission.Released().Length);
        }

        [Fact]
        public void SettlementTerminalRemoval_ThatThrows_ReleasesTheExclusion_AndStaysOwed()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Uncertain, CandidateRejection.None));
            Assert.Equal(VideoProcessingStatus.Uncertain, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            parts.Accept(job, JobDisposition.Completed, PendingReason.None, parts.Jobs.VerifiedOutput);
            parts.Read.Open(new CleanupDuty("duty-1", CleanupKind.EncoderScratch, job, parts.Locator(job), false));
            var fault = new InvalidOperationException("removal fault");
            parts.Encoder.OnRemove = () => throw fault;
            int acquired = parts.Admission.Acquired().Length;
            Assert.Same(fault, Record.Exception(() => parts.Attempt.ProcessVideo(parts.Request(job), None)));
            Assert.Equal(acquired + 1, parts.Admission.Acquired().Length);
            Assert.Equal(parts.Admission.Acquired().Length, parts.Admission.Released().Length);
            parts.Encoder.OnRemove = null;
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(parts.Admission.Acquired().Length, parts.Admission.Released().Length);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
        }

        [Fact]
        public void ExceptionDuringTheFirstSettlement_KeepsItOwed_TheNextCallOnlyRecordsAgain()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var fault = new InvalidOperationException("record fault");
            bool thrown = false;
            parts.Jobs.OnRecord = p =>
            {
                if (p.Kind != ProgressKind.Completed || thrown) return;
                thrown = true;
                throw fault;
            };
            Assert.Same(fault, Record.Exception(() => parts.Attempt.ProcessVideo(parts.Request(job), None)));
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Single(parts.Jobs.Requests(), p => p.Kind == ProgressKind.Processing);
            Assert.Equal(2, parts.Jobs.Requests().Count(p => p.Kind == ProgressKind.Completed));
            Assert.Equal(parts.Admission.Acquired().Length, parts.Admission.Released().Length);
        }

        [Fact]
        public void MissingClock_Recovers_PositivelyOverBoundOutput_IsTerminal_AnUnprovedOverBoundStaysOwed()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            var samples = ImmutableArray.Create(new DecodedSample(0, 1), new DecodedSample(1, 1));
            parts.Encoder.Decoded = new DecodeBackOutcome(DecodeBackStatus.Decoded, 2, new ContentBinding(10, new string('a', 64)), samples, 10000000);
            parts.Encoder.OnBegin = () => parts.Machine.ClockAbsent = true;
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(job), None).Status);
            Assert.Single(parts.Jobs.Requests());
            parts.Machine.ClockAbsent = false;
            VideoProcessingAnswer failed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, failed.Status);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, parts.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(1, parts.Encoder.Count("Begin"));
            Assert.Equal(1, parts.Encoder.Count("DecodeBack"));

            var over = new AttemptParts();
            over.Accept(job);
            over.Attempt.ProcessVideo(over.Request(job), None);
            over.Encoder.DecodedLength = over.Video.MaxVideoBytes + 1;
            VideoProcessingAnswer terminal = over.Attempt.ProcessVideo(over.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, terminal.Status);
            Assert.Equal("the encoded output exceeds the job's output bound", terminal.IrrecoverableReason);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, over.Jobs.Requests().Select(p => p.Kind).ToArray());

            var unproved = new AttemptParts();
            unproved.Accept(job);
            unproved.Attempt.ProcessVideo(unproved.Request(job), None);
            unproved.Encoder.DecodedLength = unproved.Video.MaxVideoBytes;
            unproved.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            unproved.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Refused, CandidateRejection.OverBound));
            Assert.Equal(VideoProcessingStatus.Refused, unproved.Attempt.ProcessVideo(unproved.Request(job), None).Status);
            Assert.Equal(VideoProcessingStatus.Completed, unproved.Attempt.ProcessVideo(unproved.Request(job), None).Status);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed, ProgressKind.Completed }, unproved.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(1, unproved.Encoder.Count("Begin"));
        }

        [Fact]
        public void DecodeThatDidNotRun_ReleasesNativeResources_KeepsTheOutputOwed_AndDecodesItLater()
        {
            var parts = new AttemptParts();
            JobRef a = AttemptParts.Job("exec-a", "job-1");
            JobRef b = AttemptParts.Job("exec-a", "job-2");
            parts.Accept(a);
            parts.Accept(b);
            parts.Attempt.ProcessVideo(parts.Request(a), None);
            parts.Encoder.DecodeAnswers.Enqueue(new DecodeBackOutcome(DecodeBackStatus.Unavailable, 0, null, default(ImmutableArray<DecodedSample>), 0));
            Assert.Equal(VideoProcessingStatus.Unavailable, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);
            Assert.Equal(2, parts.Admission.Released().Length);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(b), None).Status);
            Assert.Equal(VideoProcessingStatus.Completed, parts.Attempt.ProcessVideo(parts.Request(a), None).Status);
            Assert.Equal(1, parts.Encoder.Count("Begin:exec-a/job-1"));
            Assert.Single(parts.Jobs.Requests(), p => p.Job == a && p.Kind == ProgressKind.Processing);
            Assert.Equal(3, parts.Encoder.Count("DecodeBack"));
        }

        [Fact]
        public void CandidateRejections_ContentFailsTheJob_ARaceStaysRetryable()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Attempt.ProcessVideo(parts.Request(job), None);
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            parts.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Refused, CandidateRejection.Malformed));
            VideoProcessingAnswer malformed = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, malformed.Status);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed, ProgressKind.Irrecoverable }, parts.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(2, parts.Encoder.Count("RemoveScratch"));

            var twin = new AttemptParts();
            twin.Accept(job);
            twin.Attempt.ProcessVideo(twin.Request(job), None);
            twin.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Accepted, CandidateRejection.None));
            twin.Jobs.Answers.Enqueue(ScriptedVideoJobs.Answer(AcceptStatus.Refused, CandidateRejection.Changed));
            VideoProcessingAnswer race = twin.Attempt.ProcessVideo(twin.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Pending, race.Status);
            Assert.Null(race.Scratch);
            Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Completed }, twin.Jobs.Requests().Select(p => p.Kind).ToArray());
            Assert.Equal(1, twin.Encoder.Count("RemoveScratch"));
        }

        [Fact]
        public void ExclusionBusy_AnswersBusyBeforeReadingTheJob_AndHoldsNothing()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            parts.Admission.Exclusions.Enqueue(ExclusionStatus.Busy);
            VideoProcessingAnswer busy = parts.Attempt.ProcessVideo(parts.Request(job), None);
            Assert.Equal(VideoProcessingStatus.Busy, busy.Status);
            Assert.Equal(PendingReason.EncoderBusy, busy.Pending);
            Assert.Equal(0, parts.Read.Reads);
            Assert.Empty(parts.Admission.Released());
            Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(parts.Request(job), None).Pending);
            Assert.Equal(1, parts.Read.Reads);
        }

        [Fact]
        public void Retire_MapsTheEncodersAnswer_AndLaterCallsAreBusyWithoutReading()
        {
            var parts = new AttemptParts();
            JobRef acting = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(acting);
            parts.Encoder.Retirement = new EncoderRetirement(EncoderRetirementStatus.Owed, acting);
            VideoRetirement owed = parts.Attempt.Retire(parts.Cut(TimeSpan.FromSeconds(5)), None);
            Assert.Equal(VideoRetirementStatus.Owed, owed.Status);
            Assert.Same(acting, owed.Acting);
            VideoProcessingAnswer later = parts.Attempt.ProcessVideo(parts.Request(acting), None);
            Assert.Equal(VideoProcessingStatus.Busy, later.Status);
            Assert.Equal(PendingReason.EncoderBusy, later.Pending);
            Assert.Equal(0, parts.History.Reads);
            parts.Encoder.Retirement = new EncoderRetirement(EncoderRetirementStatus.Retired, null);
            VideoRetirement retired = parts.Attempt.Retire(parts.Cut(TimeSpan.FromSeconds(5)), None);
            Assert.Equal(VideoRetirementStatus.Retired, retired.Status);
            Assert.Null(retired.Acting);
        }

        [Fact]
        public void ForeignOrMalformedRequests_AreRefused_AnElapsedCutIsExpired_BeforeAnyEffect()
        {
            var parts = new AttemptParts();
            JobRef job = AttemptParts.Job("exec-a", "job-1");
            parts.Accept(job);
            Assert.Equal(VideoProcessingStatus.Refused, parts.Attempt.ProcessVideo(null, None).Status);
            Assert.Equal(VideoProcessingStatus.Refused, parts.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("exec-b"), job, parts.Cut(TimeSpan.FromMinutes(1))), None).Status);
            Assert.Equal(VideoProcessingStatus.Expired, parts.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("exec-a"), job, parts.Cut(TimeSpan.Zero)), None).Status);
            Assert.Equal(VideoProcessingStatus.Refused, parts.Attempt.ProcessVideo(new ProcessVideoRequest(AttemptParts.Grant("EXEC-A"), new JobRef("exec-a", null, "t", 1), parts.Cut(TimeSpan.FromMinutes(1))), None).Status);
            Assert.Equal(0, parts.History.Reads);
            Assert.Empty(parts.Admission.Acquired());
        }

        [Fact]
        public void RealEncoder_EncodesTheJobIntoItsOwnScratch_DecodesBackMatching_HandsOverAndRemovesIt()
        {
            using (var scratch = new EncoderScratchSetup())
            {
                var parts = new AttemptParts(TimeProvider.System, scratch.Encoder, Path.Combine(scratch.Root, "scratch"));
                JobRef job = new JobRef(EncoderScratchSetup.Execution, "real-job", "trigger-real", 7);
                EvidenceReference red = scratch.Image("red", 320, 200, Color.Red);
                EvidenceReference blue = scratch.Image("blue", 320, 200, Color.Blue);
                var windows = ImmutableArray.Create(EncoderScratchSetup.Window("w1", 0, 7500000, EncoderScratchSetup.Frame(red, 0, false), EncoderScratchSetup.Frame(blue, 2500000, false)), EncoderScratchSetup.Window("w2", 10000000, 15000000, EncoderScratchSetup.Frame(red, 10000000, true)));
                parts.Accept(job, windows: windows);
                var grant = new WriterGrant(scratch.Binding, "holder", 1, "fence", GrantPurpose.Live);
                var request = new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60)));
                Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(request, None).Pending);

                VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None);
                ProgressRequest handed = parts.Jobs.Requests().Last();
                Assert.Equal(VideoProcessingStatus.Completed, done.Status);
                Assert.Equal(ProgressKind.Completed, handed.Kind);
                Assert.Equal(parts.Locator(job), handed.Candidate.ScratchLocator);
                Assert.True(handed.Candidate.Binding.Length > 0);
                Assert.Matches("^[0-9a-f]{64}$", handed.Candidate.Binding.Sha256);
                Assert.Equal(CleanupOutcome.Removed, done.Scratch);
                Assert.False(File.Exists(parts.Locator(job)));
                Assert.Contains(scratch.Evidence.Requests(), r => r.Item.ItemId == "blue");
            }
        }

        //◇ Sampling the not-yet-created scratch root itself would answer path-not-found Unavailable, which admission's
        //◇  table answers ResourcesUnknown on every pass.
        [Fact]
        public void RealEncoder_AFreshRootWithoutItsScratchDirectory_SamplesTheScratchVolume_AndCompletesItsFirstEncode()
        {
            using (var scratch = new EncoderScratchSetup())
            {
                string root = Path.Combine(scratch.Root, "scratch");
                var parts = new AttemptParts(TimeProvider.System, scratch.Encoder, root);
                parts.Machine.DiskAt = EncoderScratchSetup.FreeDisk;
                JobRef job = new JobRef(EncoderScratchSetup.Execution, "fresh-job", "trigger-fresh", 7);
                parts.Accept(job);
                var grant = new WriterGrant(scratch.Binding, "holder", 1, "fence", GrantPurpose.Live);
                Assert.False(Directory.Exists(root));
                Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None).Pending);
                Assert.True(Directory.Exists(root));

                VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None);
                Assert.True(VideoProcessingStatus.Completed == done.Status, "answered " + done.Status + " " + done.Pending + ": " + done.IrrecoverableReason);
                Assert.All(parts.Machine.Requests(), r => Assert.Equal(root, r.StorageRoot));
                Assert.All(parts.Machine.Samples(), s => Assert.True(s.FreeDiskBytes.Disposition == Disposition.Observed && s.FreeDiskBytes.Value > 0, "free disk " + s.FreeDiskBytes.Disposition + " " + s.FreeDiskBytes.Value));
                Assert.NotEmpty(parts.Admission.Inputs());
                Assert.Equal(CleanupOutcome.Removed, done.Scratch);
                Assert.False(File.Exists(parts.Locator(job)));
            }
        }

        //◆ Settings admit Int32.MaxValue fps, which does not establish provider support; the record port is scripted,
        //◆  not durable proof.
        [Fact]
        public void RealEncoder_SettingsAdmittedUpperFps_RequiresObservedInitialRefusalForIrrecoverable_OrKeepsStartupPending()
        {
            var scratch = new EncoderScratchSetup();
            Exception primary = null, cleanup = null;
            try
            {
                _output.WriteLine("retained upper-profile evidence root: " + scratch.Root);
                var video = new VideoSpecification(320, 200, int.MaxValue, 300000, 50000000, 64, 64000000, 4);
                var observed = new ObservedEncoder(scratch.Encoder);
                var parts = new AttemptParts(TimeProvider.System, observed, Path.Combine(scratch.Root, "scratch"), video);
                JobRef job = new JobRef(EncoderScratchSetup.Execution, "upper-fps-job", "trigger-upper-fps", 7);
                JobSummary accepted = parts.Accept(job);
                var grant = new WriterGrant(scratch.Binding, "holder", 1, "fence", GrantPurpose.Live);
                Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None).Pending);
                var cut = EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60));
                VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, cut), None);
                Assert.Equal(1, observed.BeginCalls);
                Assert.Same(job, observed.BeginJob.Job);
                Assert.Same(grant.Binding, observed.BeginJob.Binding);
                Assert.Same(video, observed.BeginJob.Specification);
                Assert.Equal(accepted.Windows.ToArray(), observed.BeginJob.Windows.ToArray());
                Assert.Equal(parts.Locator(job), observed.BeginJob.ScratchLocator);
                Assert.Equal(cut.EntryTimestamp, observed.BeginCut.EntryTimestamp);
                Assert.Equal(cut.Bound, observed.BeginCut.Bound);
                Assert.Equal(None, observed.BeginCancellation);
                EncodeOutcome opening = observed.BeginOutcome;
                Assert.NotNull(opening);
                _output.WriteLine("settings-admitted video-fps=" + int.MaxValue + "; actual Begin=" + opening.Status
                    + "; native call=" + (opening.NativeCall ?? "absent") + "; HRESULT="
                    + (opening.NativeHResult.HasValue ? "0x" + opening.NativeHResult.Value.ToString("x8") : "absent")
                    + "; typed status=" + done.Status + "; progress=" + string.Join(",", parts.Jobs.Requests().Select(p => p.Kind)));
                ProgressRequest[] progress = parts.Jobs.Requests();
                if (opening.Status == EncodeStatus.Failed)
                {
                    Assert.Null(observed.BeginSession);
                    Assert.Equal("SetInputMediaType", opening.NativeCall);
                    Assert.Equal(unchecked((int)0xc00d36b4), opening.NativeHResult);
                    Assert.Equal(VideoProcessingStatus.Irrecoverable, done.Status);
                    Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Irrecoverable }, progress.Select(p => p.Kind).ToArray());
                    Assert.Same(job, progress[1].Job);
                    Assert.NotNull(progress[1].Failure);
                    Assert.NotNull(progress[1].Failure.Observed);
                    Assert.Equal(progress[1].Failure.Reason, done.IrrecoverableReason);
                    Assert.Null(progress[1].Candidate);
                    Assert.True(done.Scratch == CleanupOutcome.Removed || done.Scratch == CleanupOutcome.AlreadyAbsent);
                    Assert.False(File.Exists(parts.Locator(job)));
                }
                else if (opening.Status == EncodeStatus.StartupFailed)
                {
                    Assert.Null(observed.BeginSession);
                    Assert.Equal(VideoProcessingStatus.Pending, done.Status);
                    Assert.Equal(PendingReason.StartupFailed, done.Pending);
                    Assert.Equal(new[] { ProgressKind.Processing, ProgressKind.Pending }, progress.Select(p => p.Kind).ToArray());
                    Assert.Same(progress[0].Opening, progress[1].Opening);
                    Assert.DoesNotContain(progress, p => p.Kind == ProgressKind.Irrecoverable);
                    Assert.Null(done.Scratch);
                }
                else
                {
                    Assert.Equal(EncodeStatus.Started, opening.Status);
                    Assert.NotNull(observed.BeginSession);
                    Assert.Equal(VideoProcessingStatus.Completed, done.Status);
                    Assert.DoesNotContain(progress, p => p.Kind == ProgressKind.Irrecoverable);
                    Assert.Equal(ProgressKind.Completed, progress.Last().Kind);
                    Assert.NotNull(progress.Last().Candidate.Binding);
                }
                Assert.Equal(2, parts.Admission.Released().Length);

                EncodeJob healthy = scratch.Job("after-upper-opening", EncoderScratchSetup.Window("healthy", 0, 5000000));
                Assert.Equal(EncodeStatus.Finalized, scratch.EncodeWhole(healthy).Status);
                DecodeBackOutcome decoded = scratch.Encoder.DecodeBack(healthy.ScratchLocator, 1, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60)), None);
                Assert.Equal(DecodeBackStatus.Decoded, decoded.Status);
                Assert.Equal(1, decoded.DecodedFrames);
                Assert.NotNull(decoded.Binding);
                Assert.Equal(new FileInfo(healthy.ScratchLocator).Length, decoded.Binding.Length);
                using (var sha = SHA256.Create())
                    Assert.Equal(EncoderScratchSetup.Hex(sha.ComputeHash(File.ReadAllBytes(healthy.ScratchLocator))), decoded.Binding.Sha256);
            }
            catch (Exception failure) { primary = failure; }
            finally
            {
                try { scratch.Dispose(); }
                catch (Exception failure) { cleanup = failure; }
            }
            if (primary != null && cleanup != null) throw new AggregateException("upper-profile assertion and encoder retirement failed", primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) ExceptionDispatchInfo.Capture(cleanup).Throw();
        }

        //◇ The failed free-disk call must reach admission as Unavailable, never an Observed value it could read as low
        //◇  space.
        //◆ Admission's answer for an unread disk (ResourcesUnknown, per Admits_EncodingByHostCapacity's table) is
        //◆  scripted here.
        [Fact]
        public void AScratchRootThatCannotBeProvided_LeavesTheDiskUnreadable_NeverLowSpace_AndADeferralOpensNoProcessing()
        {
            using (var scratch = new EncoderScratchSetup())
            {
                _output.WriteLine("retained unreadable-root evidence: " + scratch.Root);
                string parent = Path.Combine(scratch.Root, "missing-data-root");
                string root = Path.Combine(parent, ".video-scratch");
                var encoder = EncoderMemorySetup.Encoder(root, scratch.Evidence, TimeProvider.System);
                var parts = new AttemptParts(TimeProvider.System, encoder, root);
                parts.Machine.DiskAt = EncoderScratchSetup.FreeDisk;
                parts.Admission.Decisions.Enqueue(ScriptedAdmission.Decision(AdmissionDecisionKind.Defer, PendingReason.ResourcesUnknown));
                JobRef job = new JobRef(EncoderScratchSetup.Execution, "orphan-job", "trigger-orphan", 7);
                parts.Accept(job);
                var grant = new WriterGrant(scratch.Binding, "holder", 1, "fence", GrantPurpose.Live);
                Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None).Pending);

                VideoProcessingAnswer deferred = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None);
                Assert.Equal(VideoProcessingStatus.Pending, deferred.Status);
                Assert.Equal(PendingReason.ResourcesUnknown, deferred.Pending);
                Assert.False(Directory.Exists(parent));
                Assert.Equal(2, parts.Machine.Samples().Length);
                Assert.All(parts.Machine.Samples(), s => Assert.Equal(Disposition.Unavailable, s.FreeDiskBytes.Disposition));
                Assert.Equal(Disposition.Unavailable, Assert.Single(parts.Admission.Inputs()).Sample.FreeDiskBytes.Disposition);
                Assert.DoesNotContain(parts.Jobs.Requests(), r => r.Kind == ProgressKind.Processing);
                Assert.Equal(EncoderRetirementStatus.Retired, encoder.Retire(EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60)), CancellationToken.None).Status);
            }
        }

        //◇ The sink leaves ShapedLag's last sample 1.27 units behind the exact total; the attempt must still verify
        //◇  it and complete.
        [Fact]
        public void RealEncoder_AProductShapedWindow_WhoseLastSampleTheSinkLeavesUncorrected_Completes()
        {
            using (var scratch = new EncoderScratchSetup())
            {
                var parts = new AttemptParts(TimeProvider.System, scratch.Encoder, Path.Combine(scratch.Root, "scratch"));
                JobRef job = new JobRef(EncoderScratchSetup.Execution, "shaped-job", "trigger-shaped", 7);
                EvidenceReference[] images = { scratch.Image("red", 320, 200, Color.Red), scratch.Image("blue", 320, 200, Color.Blue) };
                long[] durations = SinkObservationsTestData.ShapedLag;
                var frames = new JobFrame[durations.Length - 1];
                long at = 1000000 + durations[0];
                for (int i = 0; i < frames.Length; i++)
                {
                    frames[i] = EncoderScratchSetup.Frame(images[i % 2], at, false);
                    at += durations[i + 1];
                }
                var windows = ImmutableArray.Create(EncoderScratchSetup.Window("w1", 1000000, at, frames));
                Assert.Equal(durations.Length, EncodeTimeline.Represented(windows).Length);
                parts.Accept(job, windows: windows);
                var grant = new WriterGrant(scratch.Binding, "holder", 1, "fence", GrantPurpose.Live);
                Assert.Equal(PendingReason.NotStarted, parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None).Pending);

                VideoProcessingAnswer done = parts.Attempt.ProcessVideo(new ProcessVideoRequest(grant, job, EncoderScratchSetup.Cut(TimeSpan.FromSeconds(60))), None);
                ProgressRequest handed = parts.Jobs.Requests().Last();
                Assert.True(VideoProcessingStatus.Completed == done.Status, "answered " + done.Status + ": " + done.IrrecoverableReason);
                Assert.Equal(ProgressKind.Completed, handed.Kind);
                Assert.DoesNotContain(parts.Jobs.Requests(), r => r.Kind == ProgressKind.Irrecoverable);
                Assert.Equal(parts.Locator(job), handed.Candidate.ScratchLocator);
                Assert.True(handed.Candidate.Binding.Length > 0);
                Assert.Equal(CleanupOutcome.Removed, done.Scratch);
                Assert.False(File.Exists(parts.Locator(job)));
            }
        }
    }
}
