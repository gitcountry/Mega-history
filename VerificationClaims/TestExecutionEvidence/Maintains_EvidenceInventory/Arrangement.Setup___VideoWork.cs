// ◆ Drives one box execution through its public surface to accepted video work: window frames, jobs, progress
//   requests and a scratch MP4 the encoder would leave, for the VideoJobs and RetireInputs box cases.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] arranges through the public offer only and validates its own preconditions (a frame or job that
    //   is not accepted throws); the assertions keep every decisive oracle. Scratch files live under the box's owned
    //   root (scratch\<job id>\out.mp4), which the box setup removes.
    internal sealed class VideoWorkSetup
    {
        internal const string TriggerId = "trigger-1";
        private readonly MaintainsEvidenceInventorySetup _box;

        internal VideoWorkSetup(MaintainsEvidenceInventorySetup box)
        {
            _box = box;
            Offer = box.Compose();
            ProducerAnswer registered = Offer.Intake.RegisterProducer(new RegisterProducerRequest(box.Grant, box.Producer(), box.Cut()), CancellationToken.None);
            if (registered.Status != ProducerStatus.Registered) throw new InvalidOperationException("producer not registered: " + registered.Status);
        }

        internal EvidenceInventoryOffer Offer { get; }

        // [Constraint] one accepted frame with a VideoInput use for each named window, as capture submits it.
        internal JobFrame Frame(byte[] bytes, string occurrenceId, params string[] windowIds)
        {
            JobFrame frame = null;
            foreach (string windowId in windowIds)
            {
                CandidateRequest candidate = _box.Candidate(bytes, occurrenceId, windowId);
                AcceptAnswer answer = Offer.Intake.AcceptCandidate(candidate, CancellationToken.None);
                if (answer.Status != AcceptStatus.Accepted && answer.Status != AcceptStatus.Existing) throw new InvalidOperationException("frame not accepted: " + answer.Status);
                frame = new JobFrame(answer.Item, candidate.Occurrence);
            }
            return frame;
        }

        internal static ImmutableArray<EvidenceGap> NoMissing() { return ImmutableArray<EvidenceGap>.Empty; }

        // [Constraint] the n-th Missing extent of a window by JobWindow.Missing's convention, for the box's Required
        //   BlockingFailure footage.
        internal static EvidenceGap Missing(string windowId, int ordinal, long from, long to)
        {
            string id = ValueDigest.Of(ImmutableArray.Create(MaintainsEvidenceInventorySetup.ExecutionId, "window-missing", windowId, ordinal.ToString(CultureInfo.InvariantCulture)));
            return new EvidenceGap(id, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure), EvidenceRequirement.Required,
                GapKind.CaptureMissing, "Ingress", MaintainsEvidenceInventorySetup.Time(from), MaintainsEvidenceInventorySetup.Time(to), null);
        }

        internal static JobWindow Window(string windowId, ImmutableArray<EvidenceGap> missing, params JobFrame[] frames)
        {
            return new JobWindow(windowId, MaintainsEvidenceInventorySetup.Time(0), MaintainsEvidenceInventorySetup.Time(1000), false, ImmutableArray.Create(frames), missing);
        }

        internal JobRequest Job(string jobId, params JobWindow[] windows)
        {
            return new JobRequest(_box.Grant, _box.Producer(), jobId, TriggerId, TriggerClass.BlockingFailure, ImmutableArray.Create(windows), MaintainsEvidenceInventorySetup.Terms().Video, _box.Cut());
        }

        internal JobRef Accepted(JobRequest request)
        {
            JobAnswer answer = Offer.Jobs.AcceptVideoWork(request, CancellationToken.None);
            if (answer.Status != AcceptStatus.Accepted) throw new InvalidOperationException("job not accepted: " + answer.Status + " " + answer.Refusal);
            return answer.Job;
        }

        // [Constraint] the job's one scratch locator, which is also its candidate's (CleanupKind.EncoderScratch).
        internal string Locator(string jobId) { return Path.Combine(_box.RootPath, "scratch", jobId, "out.mp4"); }

        internal ProgressRequest Processing(JobRef job, string attemptId = "a-1", string predecessor = null)
        {
            var opening = new AttemptOpening(attemptId, predecessor, 4242, new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero), MaintainsEvidenceInventorySetup.Time(500));
            return new ProgressRequest(_box.Grant, job, ProgressKind.Processing, PendingReason.None, null, null, Locator(job.JobId), opening, _box.Cut());
        }

        // [Constraint] a Pending that ends the attempt `opened` (its exact Processing opening, resent).
        internal ProgressRequest Deferral(ProgressRequest opened, PendingReason reason = PendingReason.Paused)
        {
            return new ProgressRequest(_box.Grant, opened.Job, ProgressKind.Pending, reason, null, null, null, opened.Opening, _box.Cut());
        }

        // [Constraint] the encoder's finished MP4 left in the job's scratch; its binding is computed here from the
        //   bytes, as the encoder's decode-back would.
        internal string WriteScratch(JobRef job, byte[] bytes)
        {
            string path = Locator(job.JobId);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
            return path;
        }

        internal ProgressRequest Completed(JobRef job, string scratch, byte[] bytes)
        {
            return new ProgressRequest(_box.Grant, job, ProgressKind.Completed, PendingReason.None, null,
                new VideoCandidate(scratch, new ContentBinding(bytes.Length, MaintainsEvidenceInventorySetup.Sha(bytes))), null, null, _box.Cut());
        }

        internal ProgressRequest Failed(JobRef job, string reason)
        {
            return new ProgressRequest(_box.Grant, job, ProgressKind.Irrecoverable, PendingReason.None, new JobFailure(reason, 0, MaintainsEvidenceInventorySetup.Time(900)), null, null, null, _box.Cut());
        }

        // [Constraint] the job opened, its MP4 adopted and the verified output issued.
        internal EvidenceReference Complete(JobRef job, byte[] video)
        {
            ProgressAnswer opened = Offer.Jobs.RecordWorkProgress(Processing(job), CancellationToken.None);
            if (opened.Status != AcceptStatus.Accepted && opened.Status != AcceptStatus.Existing) throw new InvalidOperationException("job not opened: " + opened.Status);
            ProgressAnswer completed = Offer.Jobs.RecordWorkProgress(Completed(job, WriteScratch(job, video), video), CancellationToken.None);
            if (completed.Status != AcceptStatus.Accepted) throw new InvalidOperationException("job not completed: " + completed.Status + " " + completed.Refusal);
            return completed.VerifiedOutput;
        }

        internal void RetireProducer()
        {
            ProducerAnswer retired = Offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, _box.Producer(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None);
            if (retired.Status != ProducerStatus.Retired && retired.Status != ProducerStatus.Existing) throw new InvalidOperationException("producer not retired: " + retired.Status);
        }

        internal EvidenceReadPage Point()
        { return EvidenceSelections.Point(Offer.Read, _box.Binding, _box.Cut()); }

        internal ImmutableArray<ItemSummary> Items(InventoryReadPin pin = null)
        { return EvidenceSelections.Items(Offer.Read, _box.Binding, _box.Cut(), pin); }

        internal ImmutableArray<JobSummary> Jobs(InventoryReadPin pin = null)
        { return EvidenceSelections.Jobs(Offer.Read, _box.Binding, _box.Cut(), pin); }

        internal ImmutableArray<EvidenceGap> Gaps(InventoryReadPin pin = null)
        { return EvidenceSelections.Gaps(Offer.Read, _box.Binding, _box.Cut(), pin); }

        internal ImmutableArray<CleanupDuty> Cleanup(InventoryReadPin pin = null)
        { return EvidenceSelections.Cleanup(Offer.Read, _box.Binding, _box.Cut(), pin); }

        internal ImmutableArray<ItemUse> Uses(EvidenceReference item, InventoryReadPin pin = null)
        { return EvidenceSelections.Uses(Offer.Read, _box.Binding, item, _box.Cut(), pin); }

        internal PayloadAnswer Payload(EvidenceReference item)
        {
            return Offer.Read.ReadPayload(new PayloadRequest(_box.Binding, item, 0, 1 << 20, _box.Cut()), CancellationToken.None);
        }
    }
}
