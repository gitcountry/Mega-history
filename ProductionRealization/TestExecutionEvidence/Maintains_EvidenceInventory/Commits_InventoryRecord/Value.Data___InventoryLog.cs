// ◆ One revision's delta of the inventory record, the published head of its log, and what a fold or decode found.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the sections one commit changes, applied in this order by InventoryRevision.Apply: producers
    //   replace the summary of the equal whole ProducerRef or are appended; items replace the item of the equal ItemId
    //   or are appended; qualifications and gaps are appended (a repeated ItemId or GapId is Corrupt); Samples adds to
    //   the stored count; jobs replace the equal JobId or are appended; Handoff and Seal are set once, the Seal only
    //   with or after the Handoff; cleanup duties replace the equal DutyId or are appended. Every array is present
    //   (Empty when unchanged); a missing one is Corrupt on fold. Series is present exactly when Samples is positive:
    //   one accepted batch, whose end lies past the record's accepted series end.
    internal sealed class InventoryDelta
    {
        internal InventoryDelta(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps, int samples, ImmutableArray<JobSummary> jobs, Handoff handoff, SourceManifest seal, ImmutableArray<CleanupDuty> cleanup)
            : this(producers, items, qualifications, gaps, samples, jobs, handoff, seal, cleanup, null) { }

        internal InventoryDelta(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps, int samples, ImmutableArray<JobSummary> jobs, Handoff handoff, SourceManifest seal, ImmutableArray<CleanupDuty> cleanup, SeriesStep series)
            : this(producers, items, qualifications, gaps, samples, jobs, handoff, seal, cleanup, series,
                ImmutableArray<InventoryUseAppend>.Empty, null) { }

        internal InventoryDelta(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items,
            ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps, int samples,
            ImmutableArray<JobSummary> jobs, Handoff handoff, SourceManifest seal, ImmutableArray<CleanupDuty> cleanup,
            SeriesStep series, ImmutableArray<InventoryUseAppend> useAppends, InventoryHandoffBasis handoffBasis)
        { Producers = producers; Items = items; Qualifications = qualifications; Gaps = gaps; Samples = samples;
            Jobs = jobs; Handoff = handoff; Seal = seal; Cleanup = cleanup; Series = series;
            UseAppends = useAppends; HandoffBasis = handoffBasis; }
        internal ImmutableArray<ProducerSummary> Producers { get; }
        internal ImmutableArray<ItemSummary> Items { get; }
        internal ImmutableArray<ItemQualification> Qualifications { get; }
        internal ImmutableArray<EvidenceGap> Gaps { get; }
        internal int Samples { get; }
        internal ImmutableArray<JobSummary> Jobs { get; }
        internal Handoff Handoff { get; }
        internal SourceManifest Seal { get; }
        internal ImmutableArray<CleanupDuty> Cleanup { get; }
        internal SeriesStep Series { get; }
        internal ImmutableArray<InventoryUseAppend> UseAppends { get; }
        internal InventoryHandoffBasis HandoffBasis { get; }
    }

    // [Constraint] one accepted batch of the private resource series: the series file's accepted end after its record
    //   and the record's chain digest.
    internal sealed class SeriesStep
    {
        internal SeriesStep(long end, string digest) { End = end; Digest = digest; }
        internal long End { get; }
        internal string Digest { get; }
    }

    // [Constraint] a decoded batch body: its producer, BatchSequence and, when asked for, its samples.
    internal sealed class BodyIdentity
    {
        internal BodyIdentity(ProducerRef producer, long sequence, ImmutableArray<Mega.TestExecution.Observes_HostMachine.MachineSample> samples) { Producer = producer; Sequence = sequence; Samples = samples; }
        internal ProducerRef Producer { get; }
        internal long Sequence { get; }
        internal ImmutableArray<Mega.TestExecution.Observes_HostMachine.MachineSample> Samples { get; }
    }

    // [Constraint] one intact series record as InventoryFormat.InspectSeriesRecord found it: its whole length, the
    //   revision that pinned it, its sample count, its chain digest, its batch identity
    //   (InventoryFormat.SeriesIdentity) and the SHA-256 of its body.
    internal sealed class SeriesRecord
    {
        internal SeriesRecord(int length, long revision, int count, string digest, string identity, string bodyDigest) { Length = length; Revision = revision; Count = count; Digest = digest; Identity = identity; BodyDigest = bodyDigest; }
        internal int Length { get; }
        internal long Revision { get; }
        internal int Count { get; }
        internal string Digest { get; }
        internal string Identity { get; }
        internal string BodyDigest { get; }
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

    // [Constraint] bounded header metadata only: length is admitted against the committed remainder. Version, binding,
    //   digest/chain and fold validity still require full frame qualification; this value is not a source fact.
    internal sealed class InventoryFrameMetadata
    {
        internal InventoryFrameMetadata(int version, long revision, string previousDigest, long bodyLength,
            long frameLength, int headerLength = 56)
        { Version = version; Revision = revision; PreviousDigest = previousDigest; BodyLength = bodyLength;
            FrameLength = frameLength; HeaderLength = headerLength; }
        internal int Version { get; }
        internal long Revision { get; }
        internal string PreviousDigest { get; }
        internal long BodyLength { get; }
        internal long FrameLength { get; }
        internal int HeaderLength { get; }
    }

    // [Constraint] Valid: intact supported bytes naming the expected binding. Corrupt: a supported layout's short,
    //   malformed, trailing, digest/chain mismatch or broken fold. Expected magic plus a readable unsupported raw
    //   version is Incompatible without guessing its length/body grammar or certifying integrity. Known supported
    //   layouts keep checksum/chain qualification before usable facts. Foreign: intact supported content of
    //   another binding.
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
