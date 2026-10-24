// ◆ The exact-job encode slot: memory of the one job EncodingAttempt is encoding (its job id, the session the encoder
//   returned, its scratch locator, whether the encoder exclusion is held, and the last caller answer) across
//   ProcessVideo calls, until EncodingAttempt releases it.
using System;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Free: no job held; SameJob: the held job is the one asked for (resume its session, open no attempt);
    //   OtherJob: a different job is held (the caller answers Busy and that job stays Pending).
    internal enum SlotClaim { Free, SameJob, OtherJob }

    // [Constraint] It holds the session and never calls it: the effect steps belong to EncodingAttempt, and the native
    //   thread, Unfinished/Busy and physical retirement to the Media Foundation Mechanism.
    // [Constraint] every key is the exact (ExecutionId, JobId) from ProcessVideoRequest.Job; a late result for A/job1
    //   cannot satisfy B/job1. No global identity registry or comparison by local JobId alone.
    internal sealed class EncodeJobSlot
    {
        internal SlotClaim Claim(JobRef job) { throw new NotImplementedException(); }
        // [Constraint] Precondition: Claim answered Free for jobId; records the session the encoder returned with the
        //   job's scratch locator and whether the encoder exclusion is held.
        internal void Hold(JobRef job, IEncodeSession session, string scratchLocator, bool exclusionHeld) { throw new NotImplementedException(); }
        // [Constraint] the held session for jobId, or null when another job (or none) is held.
        internal IEncodeSession HeldSession(JobRef job) { throw new NotImplementedException(); }
        internal void Note(JobRef job, EncodeStatus answer) { throw new NotImplementedException(); }
        // [Constraint] Precondition: the session's finalization or abandonment answered (not Unfinished); clears the
        //   slot for jobId only.
        internal void Release(JobRef job) { throw new NotImplementedException(); }
    }
}
