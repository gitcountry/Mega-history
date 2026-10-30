// ◆ Original source header and physical ledger markers, before logical row/census qualification by the committer.
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] these are original encoded array counts (-1 missing), not a logical command replacement census.
    //   They never manufacture known empty from missing. The authenticated public descriptor is created only after
    //   complete source/fold qualification and known-key first/latest command handling.
    internal sealed class InventorySourceLedgerCounts
    {
        internal InventorySourceLedgerCounts(long commands, long lifecycle, long entries, long jobs, long triggers, long gaps)
        { Commands = commands; Lifecycle = lifecycle; Entries = entries; Jobs = jobs; Triggers = triggers; Gaps = gaps; }
        internal long Commands { get; }
        internal long Lifecycle { get; }
        internal long Entries { get; }
        internal long Jobs { get; }
        internal long Triggers { get; }
        internal long Gaps { get; }
    }
    internal sealed class InventorySourceHeader
    {
        internal InventorySourceHeader(ExecutionBinding binding, string originalExecutionId, string digest,
            long revision, int encoding, InventorySourceLedgerCounts counts, FrozenPolicyResolution policy,
            SampleSeriesReference series, Completeness completeness, SealedExecution execution)
        { Binding = binding; OriginalExecutionId = originalExecutionId; ManifestDigest = digest;
            InventoryRevision = revision; Encoding = encoding; OriginalCounts = counts; Policy = policy;
            Series = series; Completeness = completeness; Execution = execution; }
        internal ExecutionBinding Binding { get; }
        internal string OriginalExecutionId { get; }
        internal string ManifestDigest { get; }
        internal long InventoryRevision { get; }
        internal int Encoding { get; }
        internal InventorySourceLedgerCounts OriginalCounts { get; }
        internal FrozenPolicyResolution Policy { get; }
        internal SampleSeriesReference Series { get; }
        internal Completeness Completeness { get; }
        internal SealedExecution Execution { get; }
    }
}
