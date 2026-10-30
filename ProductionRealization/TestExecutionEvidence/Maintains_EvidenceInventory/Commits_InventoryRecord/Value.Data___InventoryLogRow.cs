// ◆ Transient typed observations of the original log grammar, never a ledger copy or an early qualified fact.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal enum InventoryLogRowKind
    {
        Producer, Item, ItemUse, Qualification, Gap, Job, Handoff, Work, WorkPin, Entry, EntryUse,
        SealedJob, Trigger, SourceGap, Command, Lifecycle, Source, Cleanup, FrameEnd, ItemStart, EntryStart
    }

    // [Constraint] one original row, with only its named typed arm populated. Index is its original section ordinal,
    //   not a distinct-key census/append ordinal. Complete structural traversal and committer fold qualification
    //   still precede any usable output, absence or effect. The envelope's closed fields fit the local 512-byte
    //   charge; payload graphs remain separately charged, including every referenced parent and nested row member.
    internal sealed class InventoryLogRow
    {
        internal const long EnvelopeBytes = 512;
        internal InventoryLogRowKind Kind { get; }
        internal long Revision { get; }
        internal long Index { get; }
        internal long RetainedBytes { get; }
        internal ProducerSummary Producer { get; }
        internal ItemSummary Item { get; }
        internal long? EnumeratedUseCount { get; }
        internal long? PhysicalUseSlots { get; }
        internal bool EveryUseKnown { get; }
        internal bool? HasFrameUse { get; }
        internal bool LegacyUses { get; }
        internal InventoryParentPrefix ParentPrefix { get; }
        internal InventoryUseCensus UseFacts { get; }
        internal long ParentIndex { get; }
        internal EvidenceReference Parent { get; }
        internal ItemUse Use { get; }
        internal ItemQualification Qualification { get; }
        internal EvidenceGap Gap { get; }
        internal JobSummary Job { get; }
        internal Handoff Handoff { get; }
        internal InventoryHandoffBasis HandoffBasis { get; }
        internal int LegacyWorkCount { get; }
        internal InventoryWorkPrefix Work { get; }
        internal long WorkIndex { get; }
        internal EvidenceReference Pin { get; }
        internal ManifestEntry Entry { get; }
        internal SealedJob SealedJob { get; }
        internal TriggerFact Trigger { get; }
        internal CommandFact Command { get; }
        internal LifecycleFact Lifecycle { get; }
        internal string OriginalExecutionId { get; }
        internal InventorySourceHeader Source { get; }
        internal CleanupDuty Cleanup { get; }
        internal InventoryHead Head { get; }
        internal InventoryDeltaLayout Layout { get; }
        internal int Samples { get; }
        internal SeriesStep Series { get; }
        internal InventoryLogRow(long revision, long index, ProducerSummary value, long bytes)
        {
            Kind = InventoryLogRowKind.Producer; Revision = revision; Index = index; RetainedBytes = bytes;
            Producer = value;
        }
        internal InventoryLogRow(long revision, long index, ItemSummary value, long? enumeratedUseCount,
            bool everyUseKnown, long bytes, bool? hasFrameUse = null, long? physicalUseSlots = null,
            bool legacyUses = true, InventoryUseCensus useFacts = null)
        {
            Kind = InventoryLogRowKind.Item; Revision = revision; Index = index; RetainedBytes = bytes;
            Item = value; EnumeratedUseCount = enumeratedUseCount; EveryUseKnown = everyUseKnown;
            HasFrameUse = hasFrameUse;
            PhysicalUseSlots = physicalUseSlots;
            LegacyUses = legacyUses;
            UseFacts = useFacts;
        }
        internal InventoryLogRow(bool source, long revision, long parentIndex, long index,
            EvidenceReference parent, ItemUse value, long bytes, bool legacyUses = true)
        {
            Kind = source ? InventoryLogRowKind.EntryUse : InventoryLogRowKind.ItemUse; Revision = revision; Index = index; RetainedBytes = bytes;
            ParentIndex = parentIndex; Parent = parent; Use = value;
            LegacyUses = legacyUses;
        }
        internal InventoryLogRow(bool source, long revision, long index, InventoryParentPrefix prefix, long bytes)
        {
            Kind = source ? InventoryLogRowKind.EntryStart : InventoryLogRowKind.ItemStart;
            Revision = revision; Index = index; ParentPrefix = prefix; RetainedBytes = bytes;
        }
        internal InventoryLogRow(long revision, long index, ItemQualification value, long bytes)
        {
            Kind = InventoryLogRowKind.Qualification; Revision = revision; Index = index; RetainedBytes = bytes;
            Qualification = value;
        }
        internal InventoryLogRow(bool source, long revision, long index, EvidenceGap value, long bytes)
        {
            Kind = source ? InventoryLogRowKind.SourceGap : InventoryLogRowKind.Gap; Revision = revision; Index = index; RetainedBytes = bytes;
            Gap = value;
        }
        internal InventoryLogRow(long revision, long index, JobSummary value, long bytes)
        {
            Kind = InventoryLogRowKind.Job; Revision = revision; Index = index; RetainedBytes = bytes;
            Job = value;
        }
        internal InventoryLogRow(long revision, Handoff value, int legacyWorkCount, long bytes)
        {
            Kind = InventoryLogRowKind.Handoff; Revision = revision; Index = 0; RetainedBytes = bytes;
            Handoff = value; LegacyWorkCount = legacyWorkCount;
        }
        internal InventoryLogRow(long revision, InventoryHandoffBasis value, long bytes)
        {
            Kind = InventoryLogRowKind.Handoff; Revision = revision; RetainedBytes = bytes;
            Handoff = value.Handoff; HandoffBasis = value; LegacyWorkCount = -1;
        }
        internal InventoryLogRow(long revision, long index, InventoryWorkPrefix value, long bytes)
        {
            Kind = InventoryLogRowKind.Work; Revision = revision; Index = index; RetainedBytes = bytes;
            Work = value;
        }
        internal InventoryLogRow(long revision, long workIndex, long index, EvidenceReference value, long bytes)
        {
            Kind = InventoryLogRowKind.WorkPin; Revision = revision; Index = index; RetainedBytes = bytes;
            WorkIndex = workIndex; Pin = value;
        }
        internal InventoryLogRow(long revision, long index, ManifestEntry value, long? enumeratedUseCount, bool everyUseKnown, long bytes)
        {
            Kind = InventoryLogRowKind.Entry; Revision = revision; Index = index; RetainedBytes = bytes;
            Entry = value; EnumeratedUseCount = enumeratedUseCount; EveryUseKnown = everyUseKnown;
        }
        internal InventoryLogRow(long revision, long index, SealedJob value, long bytes)
        {
            Kind = InventoryLogRowKind.SealedJob; Revision = revision; Index = index; RetainedBytes = bytes;
            SealedJob = value;
        }
        internal InventoryLogRow(long revision, long index, TriggerFact value, long bytes)
        {
            Kind = InventoryLogRowKind.Trigger; Revision = revision; Index = index; RetainedBytes = bytes;
            Trigger = value;
        }
        internal InventoryLogRow(long revision, long index, CommandFact value, long bytes)
        {
            Kind = InventoryLogRowKind.Command; Revision = revision; Index = index; RetainedBytes = bytes;
            Command = value;
        }
        internal InventoryLogRow(long revision, long index, LifecycleFact value, long bytes)
        {
            Kind = InventoryLogRowKind.Lifecycle; Revision = revision; Index = index; RetainedBytes = bytes;
            Lifecycle = value;
        }
        internal InventoryLogRow(long revision, string originalExecutionId, InventorySourceHeader value, long bytes)
        {
            Kind = InventoryLogRowKind.Source; Revision = revision; Index = 0; RetainedBytes = bytes;
            OriginalExecutionId = originalExecutionId; Source = value;
        }
        internal InventoryLogRow(long revision, long index, CleanupDuty value, long bytes)
        {
            Kind = InventoryLogRowKind.Cleanup; Revision = revision; Index = index; RetainedBytes = bytes;
            Cleanup = value;
        }
        internal InventoryLogRow(long revision, InventoryHead head, InventoryDeltaLayout layout, int samples, SeriesStep series)
        {
            Kind = InventoryLogRowKind.FrameEnd; Revision = revision; Index = 0; RetainedBytes = 1280;
            Head = head; Layout = layout; Samples = samples; Series = series;
        }
    }

    // [Constraint] original top-level counts; -1 is missing. The committer's fold decides whether a missing delta
    //   section is corrupt. A missing sealed-source ledger is independent and remains Missing/unknown.
    internal sealed class InventoryDeltaLayout
    {
        internal InventoryDeltaLayout(long producers, long items, long qualifications, long gaps, long jobs,
            long cleanup, long? useAppends = null)
        { Producers = producers; Items = items; Qualifications = qualifications; Gaps = gaps; Jobs = jobs;
            Cleanup = cleanup; UseAppends = useAppends; }
        internal long Producers { get; }
        internal long Items { get; }
        internal long Qualifications { get; }
        internal long Gaps { get; }
        internal long Jobs { get; }
        internal long Cleanup { get; }
        internal long? UseAppends { get; }
    }
}
