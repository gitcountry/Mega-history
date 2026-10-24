// ◆ Accepted video work, its progression and the retirement of its inputs.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public interface IVideoJobs
    {
        // [Constraint] AcceptVideoWork [REQ-028, REQ-027, REQ-045]: Durably accept the job with its exact accepted,
        //   unretired input pins within the frozen bound, before handoff; never infer acceptance from file names.
        // [Constraint] acceptance commits its frozen window missing-interval gaps atomically with the job. Original
        //   producer, class and gap content survive uncertain replies, exact retries, progress, recovery and seal
        //   unchanged.
        JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation);

        // [Constraint] RecordWorkProgress [REQ-028, REQ-011]: Record pending reasons, processing (whose first commit
        //   records the job's one scratch cleanup duty before any scratch exists) or irrecoverable failure; for
        //   completion, qualify the producer-bound MP4 once at this acceptance and issue the verified output reference.
        ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation);

        // [Constraint] RetireInputs [REQ-028, REQ-PERSIST-004, REQ-PERSIST-005]: Remove an encoding-owned input only
        //   after a matching owner-issued verified output, no non-terminal pin, no use other than VideoInput (an
        //   admitted still, diagnostic, lifecycle or output use always keeps it; a VideoInput use's Required class is
        //   priority while its job is pending, not retention) and a retired producer; answer Retired only once deletion
        //   is established.
        RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation);
    }
}
