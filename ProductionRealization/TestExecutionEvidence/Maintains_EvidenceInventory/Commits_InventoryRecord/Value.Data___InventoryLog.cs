// ◆ One revision's delta of the inventory record, the published head of its log, and what a fold or decode found.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the sections one commit changes, applied in this order by InventoryRevision.Apply: producers
    //   replace the summary of the equal whole ProducerRef or are appended; items replace the item of the equal ItemId
    //   or are appended; qualifications and gaps are appended (a repeated ItemId or GapId is Corrupt); Samples adds to
    //   the stored count; jobs replace the equal JobId or are appended; Handoff and Seal are set once, the Seal only
    //   with or after the Handoff; cleanup duties
    //   replace the equal DutyId or are appended. Every array is present (Empty when unchanged); a missing one is
    //   Corrupt on fold.
    internal sealed class InventoryDelta
    {
        internal InventoryDelta(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps, int samples, ImmutableArray<JobSummary> jobs, Handoff handoff, SourceManifest seal, ImmutableArray<CleanupDuty> cleanup)
        { Producers = producers; Items = items; Qualifications = qualifications; Gaps = gaps; Samples = samples; Jobs = jobs; Handoff = handoff; Seal = seal; Cleanup = cleanup; }
        internal ImmutableArray<ProducerSummary> Producers { get; }
        internal ImmutableArray<ItemSummary> Items { get; }
        internal ImmutableArray<ItemQualification> Qualifications { get; }
        internal ImmutableArray<EvidenceGap> Gaps { get; }
        internal int Samples { get; }
        internal ImmutableArray<JobSummary> Jobs { get; }
        internal Handoff Handoff { get; }
        internal SourceManifest Seal { get; }
        internal ImmutableArray<CleanupDuty> Cleanup { get; }
    }

    // [Constraint] the published end of the log: the last committed revision, the committed region's length and the
    //   digest of its last frame. Revision 0 is the empty genesis head (EndOffset 0, the genesis digest).
    internal sealed class InventoryHead
    {
        internal InventoryHead(long revision, long endOffset, string tailDigest) { Revision = revision; EndOffset = endOffset; TailDigest = tailDigest; }
        internal long Revision { get; }
        internal long EndOffset { get; }
        internal string TailDigest { get; }
    }

    // [Constraint] Valid: intact bytes of this version naming the expected binding. Corrupt: short, wrong magic,
    //   digest or chain mismatch, malformed or trailing content, or a fold rule broken. Incompatible: an intact frame
    //   of another version. Foreign: intact content of another binding.
    internal enum InventoryFrameStatus { Valid, Corrupt, Incompatible, Foreign }

    internal sealed class HeadDecoding
    {
        internal HeadDecoding(InventoryFrameStatus status, InventoryHead head) { Status = status; Head = head; }
        internal InventoryFrameStatus Status { get; }
        internal InventoryHead Head { get; }
    }

    internal sealed class InventoryFold
    {
        internal InventoryFold(InventoryFrameStatus status, InventoryRecord record, InventoryHead end) { Status = status; Record = record; End = end; }
        internal InventoryFrameStatus Status { get; }
        // [Constraint] null for the genesis head (no revision committed) and for every status other than Valid.
        internal InventoryRecord Record { get; }
        // [Constraint] for Valid, the head the folded frames end at (the start itself for no frames); null otherwise.
        internal InventoryHead End { get; }
    }
}
