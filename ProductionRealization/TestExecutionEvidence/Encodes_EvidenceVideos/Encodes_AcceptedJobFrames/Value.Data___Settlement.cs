// ◆ One job's owed settlement: what remains after its native encode joined, so a later call retries only that
//   unfinished phase.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Decode: the session finalized but its output is not yet decoded back; Unverified: decoded, but the
    //   comparison is Unestablished or differs from an empirical timing model, so no content failure is established.
    //   A later bounded call may reinspect only that candidate. Complete: its verified Completed commit is owed;
    //   Fail: an Irrecoverable commit is owed for a failed transformation.
    internal enum SettlementPhase { Decode, Unverified, Complete, Fail }

    // [Constraint] Encode is the job's encode job (its exact JobRef and scratch locator). Binding is the decoded
    //   candidate's binding once observed, kept through Unverified/Decode and Complete. Reason is the failure (Fail
    //   only); Failure is frozen once a clock reading exists (null until then), resent unchanged by every later commit.
    internal sealed class OwedSettlement
    {
        internal OwedSettlement(EncodeJob encode, SettlementPhase phase, ContentBinding binding, string reason, JobFailure failure) { Encode = encode; Phase = phase; Binding = binding; Reason = reason; Failure = failure; }
        internal EncodeJob Encode { get; }
        internal SettlementPhase Phase { get; }
        internal ContentBinding Binding { get; }
        internal string Reason { get; }
        internal JobFailure Failure { get; }
    }
}
