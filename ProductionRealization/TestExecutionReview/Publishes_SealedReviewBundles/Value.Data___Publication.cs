// ◆ Publication work, immutable failure identity and the existing review row values.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class PublishRequest
    {
        public PublishRequest(WriterGrant grant, string manifestDigest, MonotonicCut cut) { Grant = grant; ManifestDigest = manifestDigest; Cut = cut; }
        public WriterGrant Grant { get; }
        public string ManifestDigest { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] The one publication-root budget: the longest publication root, in characters of the normalized,
    //   fully qualified string the box receives, at which a producing runtime (Live, SharedWorker, Recovery) stages
    //   every review bundle and failure record of any legal execution id. It is the current declared conservative
    //   path profile, which assumes no long-path policy (a file path of at most 259 characters, a directory path of at
    //   most 247), not a universal Windows limit; the publication store's private layout honours it. A producing
    //   mode's startup must refuse a longer root as a configuration fault; read-only modes do not apply it. Above
    //   this budget, individual writes may still fit: the store refuses a write only when its calculated staged paths
    //   exceed the private file or directory profile, and that refusal makes publication Unavailable.
    public sealed class PublicationRootBudget
    {
        private PublicationRootBudget() { }
        public const int MaxLength = 46;
    }

    public sealed class PublishedFile
    {
        public PublishedFile(string relativePath, long length, string sha256) { RelativePath = relativePath; Length = length; Sha256 = sha256; }
        public string RelativePath { get; }
        public long Length { get; }
        public string Sha256 { get; }
    }

    public enum PublicationStatus { Completed, Existing, Failed, Incomplete, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    // [Constraint] SeriesUnreadable: the pinned series positively missing or lost; SeriesMismatch: its sealed bytes
    //   positively changed (a digest mismatch).
    public enum PublicationFailureReason { SourcePayloadLost, SourcePayloadMismatch, SeriesUnreadable, SeriesMismatch }

    // [Constraint] immutable failure header, not its item ledger. ItemCount is null when complete enumeration was not
    //   retained, never invented zero. Record is qualified only after durable readback; legacy record identity/order
    //   and format remain original. This finalization failure changes neither automation outcome nor completeness.
    public sealed class PublicationFailure
    {
        public PublicationFailure(PublicationFailureReason reason, string manifestDigest, long? itemCount,
            PublishedFile record, int formatVersion)
        { Reason = reason; ManifestDigest = manifestDigest; ItemCount = itemCount; Record = record;
            FormatVersion = formatVersion; }
        public PublicationFailureReason Reason { get; }
        public string ManifestDigest { get; }
        public long? ItemCount { get; }
        public PublishedFile Record { get; }
        public int FormatVersion { get; }
    }

    public sealed class PublicationResult
    {
        public PublicationResult(PublicationStatus status, PublicationRef publication, PublicationFailure failure) { Status = status; Publication = publication; Failure = failure; }
        public PublicationStatus Status { get; }
        public PublicationRef Publication { get; }
        // [Constraint] set for Failed only, which is answered once the failure record is confirmed durable; an
        //   unconfirmed failure write is Uncertain, never Failed.
        public PublicationFailure Failure { get; }
    }

    public enum ContentKind { Success, FailureOrInterruption }

    // [Constraint] the external test verdict is unavailable here: the pinned FitSharp fixture never reports the page's
    //   verdict to Mega (FitNesse produces it after EndExecution returns), so the spine holds none, and its Terminal is
    //   Mega's own outcome, never inferred as that verdict (REQ-019, REQ-042).
    public sealed class ExecutionSpine
    {
        public ExecutionSpine(string executionId, ExternalReferences externalReferences, TerminalSnapshot terminal,
            SampleSeriesReference series, FrozenPolicyResolution policy, Completeness completeness)
        { ExecutionId = executionId; ExternalReferences = externalReferences; Terminal = terminal; Series = series;
            Policy = policy; Completeness = completeness; }
        public string ExecutionId { get; }
        public ExternalReferences ExternalReferences { get; }
        // [Constraint] the record's own terminal; its Basis is a typed reference to the command or lifecycle entry of
        //   the Timeline it was elected from (TimelineEntry Kind and the command's AdmissionId or the fact's Identity),
        //   not a prose cause and not a second copy.
        public TerminalSnapshot Terminal { get; }
        // [Constraint] the sealed source's resource series reference; its samples are published as one verified file of
        //   the bundle (not inside the foundation) and read through Serves_ReviewReads in bounded pages.
        public SampleSeriesReference Series { get; }
        // [Constraint] the sealed frozen policy resolution unchanged: deliberate NoConfiguredCoverage stays distinct
        //   from a failed Invalid (with its reason), Incompatible or Unavailable resolution.
        public FrozenPolicyResolution Policy { get; }
        public Completeness Completeness { get; }
    }

    public enum TimelineEntryKind { Command, Lifecycle }

    // [Constraint] Commands and the record's typed lifecycle facts (boundary observations with participant, time and
    //   uncertainty, cleanup, intervention, delivery), merged by the writer-stamped commit revision: a command at its
    //   Admission.Revision, a lifecycle fact at its own Revision (never a caller value or the latest result revision);
    //   each keeps its original observation time separately. Exactly one of Command or Lifecycle is set. A boundary
    //   observation is shown with its own ordering context only: ClosureScope chooses this exact ClosureTarget session
    //   or the execution; None adds no closure wording. SharedPrimitives ObservedOrder must order Source after
    //   OwnClosureBegan
    //   to say "observed after Mega began closing"; Unordered says "order relative to Mega's closing unknown". Session
    //   joins only preceding admitted EndSession commands of that exact neutral session id/occurrence, by commit
    //   revision (name all if several); Execution may name its terminal. The source/seal retain this context unchanged.
    //   Never infer a target from proximity, or say "caused by".
    public sealed class TimelineEntry
    {
        public TimelineEntry(TimelineEntryKind kind, CommandFact command, LifecycleFact lifecycle) { Kind = kind; Command = command; Lifecycle = lifecycle; }
        public TimelineEntryKind Kind { get; }
        public CommandFact Command { get; }
        public LifecycleFact Lifecycle { get; }
    }

    // [Constraint] one sealed entry as review indexes it (REQ-038): type (each use's role), represented time
    //   (Occurrence.Captured), provenance (Producer), integrity (Item length and digest), availability (Payload),
    //   correlations (each use's command and window; the jobs and triggers that pin it are in published Jobs rows,
    //   keyed by Item).
    public sealed class IndexEntry
    {
        public IndexEntry(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence, ItemUseSummary useSummary, SealedPayload payload, bool reviewCopy) { Item = item; Producer = producer; Occurrence = occurrence; UseSummary = useSummary; Payload = payload; ReviewCopy = reviewCopy; }
        public EvidenceReference Item { get; }
        public ProducerRef Producer { get; }
        public SourceOccurrence Occurrence { get; }
        // [Constraint] complete-parent meaning under this qualified publication; uses remain original-ordinal pages,
        //   not a reconstructed array or independent retention permission.
        public ItemUseSummary UseSummary { get; }
        public SealedPayload Payload { get; }
        // [Constraint] ManifestEntry.ReviewCopy: true when the bundle holds a verified copy; false for a transient
        //   video input whose later retirement the reviewer should expect (it is covered by the verified video).
        public bool ReviewCopy { get; }
    }

}
