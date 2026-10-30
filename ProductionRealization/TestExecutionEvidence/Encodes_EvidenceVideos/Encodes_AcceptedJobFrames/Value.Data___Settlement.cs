// ◆ One job's owed settlement after native encode joined; terminal bookkeeping retains compact facts only.
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Decode/Unverified re-inspect the same output against original immutable encode inputs.
    //   Complete retries its verified Completed commit; Fail retries its observed Irrecoverable finding.
    internal enum SettlementPhase { Decode, Unverified, Complete, Fail }

    // [Constraint] OriginalBinding, Job and ScratchLocator keep the exact original target. Binding is the first
    //   observed candidate when present. Only Decode/Unverified need Encode (the full accepted windows/spec/capture).
    //   Complete/Fail retain no Encode graph. A Complete->Fail transition preserves the compact target/candidate;
    //   Reason is bounded at its observer and Failure is frozen once a clock reading exists, then resent unchanged.
    internal sealed class OwedSettlement
    {
        internal OwedSettlement(EncodeJob encode, SettlementPhase phase, ContentBinding binding, string reason, JobFailure failure)
        {
            OriginalBinding = encode == null ? null : encode.Binding;
            Job = encode == null ? null : encode.Job;
            ScratchLocator = encode == null ? null : encode.ScratchLocator;
            Encode = phase == SettlementPhase.Complete || phase == SettlementPhase.Fail ? null : encode;
            Phase = phase; Binding = binding; Reason = reason; Failure = failure;
        }

        // [Constraint] A terminal finding or first finding-time projection of an already compact settlement.
        internal OwedSettlement(OwedSettlement basis, ContentBinding binding, string reason, JobFailure failure)
        {
            OriginalBinding = basis == null ? null : basis.OriginalBinding;
            Job = basis == null ? null : basis.Job;
            ScratchLocator = basis == null ? null : basis.ScratchLocator;
            Encode = null; Phase = SettlementPhase.Fail; Binding = binding; Reason = reason; Failure = failure;
        }

        internal ExecutionBinding OriginalBinding { get; }
        internal JobRef Job { get; }
        internal string ScratchLocator { get; }
        internal EncodeJob Encode { get; }
        internal SettlementPhase Phase { get; }
        internal ContentBinding Binding { get; }
        internal string Reason { get; }
        internal JobFailure Failure { get; }
    }
}
