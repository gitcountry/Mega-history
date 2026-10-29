// ◆ Owner-issued references to producers, items and jobs.
namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public enum ItemRole { VideoInput, AdmittedStill, Diagnostic, Lifecycle, VideoOutput }

    public sealed class EvidenceReference
    {
        public EvidenceReference(string executionId, string itemId, long inventoryRevision, string generation, long length, string sha256)
        { ExecutionId = executionId; ItemId = itemId; InventoryRevision = inventoryRevision; Generation = generation; Length = length; Sha256 = sha256; }
        public string ExecutionId { get; }
        public string ItemId { get; }
        public long InventoryRevision { get; }
        public string Generation { get; }
        public long Length { get; }
        public string Sha256 { get; }
    }

    public sealed class ProducerRef
    {
        public ProducerRef(string executionId, string producerId, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceSourceKind source, long generation) { ExecutionId = executionId; ProducerId = producerId; Source = source; Generation = generation; }
        public string ExecutionId { get; }
        public string ProducerId { get; }
        public Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceSourceKind Source { get; }
        public long Generation { get; }
    }

    public sealed class JobRef
    {
        public JobRef(string executionId, string jobId, string triggerId, long acceptedRevision) { ExecutionId = executionId; JobId = jobId; TriggerId = triggerId; AcceptedRevision = acceptedRevision; }
        public string ExecutionId { get; }
        public string JobId { get; }
        public string TriggerId { get; }
        public long AcceptedRevision { get; }
    }

    // [Constraint] the canonical identity of one captured source occurrence: the producer's own occurrence id (for
    //   capture, the buffered frame id it assigned when the frame arrived), with the occurrence's immutable capture
    //   time and integrity binding. Its key is (producer, OccurrenceId); the content digest alone is never identity, so
    //   identical bytes captured at different times are different occurrences, and one occurrence is stored and charged
    //   once however many uses it has.
    public sealed class SourceOccurrence
    {
        public SourceOccurrence(string occurrenceId, Mega.TestExecution.Maintains_ExecutionRecord.ObservedSession session, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime captured, bool held, ContentBinding binding) { Held = held; OccurrenceId = occurrenceId; Session = session; Captured = captured; Binding = binding; }
        public string OccurrenceId { get; }
        // [Constraint] the browser session the occurrence came from (null when the source has none); part of the
        //   occurrence's immutable facts, compared on an exact retry like the binding and capture time.
        public Mega.TestExecution.Maintains_ExecutionRecord.ObservedSession Session { get; }
        // [Constraint] SourceTick is when the image itself was produced (for a held frame, the original image's time);
        //   ReceiptTick is when this occurrence was taken at the cadence. Represented order and elapsed duration (the
        //   index's represented time, the encoder's frame durations) use ReceiptTick, so a held image repeated at the
        //   cadence keeps its slots and no new capture time is invented. The tuple preserves the frame source's
        //   local-sample convention: membership, nearest-before still, cutoff and lost-slot extent use the SAME
        //   represented ReceiptTick point for both fresh and held samples. Original image SourceTick/knownness/UTC is
        //   provenance only, never a reason to exclude a valid held sample. A normalized sample point retains
        //   domain/precision and cannot reuse the image's source UTC. Its domain is the producing clock
        //   context it was stamped in, never retagged by intake, storage or a reading worker.
        public Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime Captured { get; }
        // [Constraint] the occurrence is a held frame (FrameOfferKind.HeldFrame: the browser gave no new image at this
        //   cadence slot), never a freshly observed screenshot; compared on an exact retry and kept through the record,
        //   manifest, index, job and encoder routes, so a held image cannot satisfy a required fresh observation. Equal
        //   bytes never make two occurrences one.
        public bool Held { get; }
        public ContentBinding Binding { get; }
    }

    // [Constraint] one immutable accepted use of an item: its role, the frozen requirement the owner assigned, the
    //   command and the failure window it serves (empty when none). An item may carry several uses (an admitted still
    //   that is also a window frame, or a frame in two overlapping windows); a later use is added, never rewrites an
    //   earlier one. Accepted uses retain their order; no additional total-count cap is imposed here.
    public sealed class ItemUse
    {
        public ItemUse(ItemRole role, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement requirement, Mega.TestExecution.Maintains_ExecutionRecord.CommandReference command, string windowId, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass? triggerClass)
        { Role = role; Requirement = requirement; Command = command; WindowId = windowId; TriggerClass = triggerClass; }
        public ItemRole Role { get; }
        public Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement Requirement { get; }
        public Mega.TestExecution.Maintains_ExecutionRecord.CommandReference Command { get; }
        // [Constraint] for a VideoInput use, the trigger class of the window it serves, so the owner reads that class's
        //   frozen FailureVideo requirement; for an AdmittedStill, the still obligation's class (null when per run);
        //   null otherwise.
        public Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass? TriggerClass { get; }
        public string WindowId { get; }
    }

    public enum CandidateKind { Jpeg, Mp4, Utf8Text }

    // [Constraint] The producer's own integrity binding: length and digest of the bytes it encoded or decoded back.
    //   Maintains_EvidenceInventory maps it to Qualifies_EvidenceBytes internally.
    public sealed class ContentBinding
    {
        public ContentBinding(long length, string sha256) { Length = length; Sha256 = sha256; }
        public long Length { get; }
        public string Sha256 { get; }
    }

    public enum CandidateRejection { None, BindingMismatch, OverBound, Malformed, Truncated, UnsupportedLayout, Changed }

    public enum EvidenceRefusal { None, Invalid, Foreign, Conflict, OverBound, QualificationRefused, ProducerRetired, InputRetired, BoundSpent, HandoffBound, NotRetired, OutputMismatch }
}
