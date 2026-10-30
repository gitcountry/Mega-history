// ◆ Qualified header and complete counts, separate from bounded row projections and original unknown use summaries.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryCensus
    {
        internal InventoryCensus(long revision, int samples, SeriesTail series, Handoff handoff,
            InventorySourceHeader source, long? producers, long? items, long? gaps, long? jobs,
            long? pendingJobs, long? cleanup, long? commands, long? acceptedBytes, int? acceptedFrames,
            long headerBytes = 0, InventoryHead head = null, InventoryHandoffBasis handoffBasis = null)
        { Revision = revision; Samples = samples; Series = series; Handoff = handoff; Source = source;
            Producers = producers; Items = items; Gaps = gaps; Jobs = jobs; PendingJobs = pendingJobs;
            OpenCleanup = cleanup; Commands = commands; AcceptedBytes = acceptedBytes;
            AcceptedFrames = acceptedFrames; HeaderBytes = headerBytes; Head = head; HandoffBasis = handoffBasis; }
        internal long Revision { get; }
        internal int Samples { get; }
        internal SeriesTail Series { get; }
        internal Handoff Handoff { get; }
        internal InventorySourceHeader Source { get; }
        internal long? Producers { get; }
        internal long? Items { get; }
        internal long? Gaps { get; }
        internal long? Jobs { get; }
        internal long? PendingJobs { get; }
        internal long? OpenCleanup { get; }
        internal long? Commands { get; }
        internal long? AcceptedBytes { get; }
        internal int? AcceptedFrames { get; }
        internal long HeaderBytes { get; }
        internal InventoryHead Head { get; }
        internal InventoryHandoffBasis HandoffBasis { get; }
    }
}
