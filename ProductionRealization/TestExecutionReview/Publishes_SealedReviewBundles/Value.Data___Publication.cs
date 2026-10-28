// ◆ Publication requests, references and the review foundation.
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

    public sealed class PublicationRef
    {
        public PublicationRef(string executionId, string namespaceName, string manifestDigest, string foundationDigest, ImmutableArray<PublishedFile> files)
        { ExecutionId = executionId; NamespaceName = namespaceName; ManifestDigest = manifestDigest; FoundationDigest = foundationDigest; Files = files; }
        public string ExecutionId { get; }
        public string NamespaceName { get; }
        public string ManifestDigest { get; }
        public string FoundationDigest { get; }
        public ImmutableArray<PublishedFile> Files { get; }
    }

    public enum PublicationStatus { Completed, Existing, Failed, Incomplete, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    // [Constraint] SeriesUnreadable: the pinned series positively missing or lost; SeriesMismatch: its sealed bytes
    //   positively changed (a digest mismatch).
    public enum PublicationFailureReason { SourcePayloadLost, SourcePayloadMismatch, SeriesUnreadable, SeriesMismatch }

    // [Constraint] why this sealed source can never be published, as durably recorded in its namespace: the reason and
    //   the sealed items that a definitive read found absent or changed. Finalization only: the automation outcome and
    //   the sealed evidence completeness are unchanged by it.
    public sealed class PublicationFailure
    {
        public PublicationFailure(PublicationFailureReason reason, ImmutableArray<EvidenceReference> items, string manifestDigest) { Reason = reason; Items = items; ManifestDigest = manifestDigest; }
        public PublicationFailureReason Reason { get; }
        public ImmutableArray<EvidenceReference> Items { get; }
        public string ManifestDigest { get; }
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

    public sealed class ReadPublicationRequest
    {
        public ReadPublicationRequest(ExecutionBinding binding, MonotonicCut cut) { Binding = binding; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }

    public enum PublicationReadStatus { Found, Failed, Absent, Incomplete, Unavailable, Expired, Cancelled }

    public sealed class PublicationAnswer
    {
        public PublicationAnswer(PublicationReadStatus status, PublicationRef publication, PublicationFailure failure) { Status = status; Publication = publication; Failure = failure; }
        public PublicationReadStatus Status { get; }
        public PublicationRef Publication { get; }
        // [Constraint] the recorded failure when Status is Failed; null otherwise.
        public PublicationFailure Failure { get; }
    }

    public enum ContentKind { Success, FailureOrInterruption }

    // [Constraint] the external test verdict is unavailable here: the pinned FitSharp fixture never reports the page's
    //   verdict to Mega (FitNesse produces it after EndExecution returns), so the spine holds none, and its Terminal is
    //   Mega's own outcome, never inferred as that verdict (REQ-019, REQ-042).
    public sealed class ExecutionSpine
    {
        public ExecutionSpine(string executionId, ExternalReferences externalReferences, TerminalSnapshot terminal, SampleSeriesReference series, FrozenPolicyResolution policy, Completeness completeness, ImmutableArray<string> coverageLimits)
        { ExecutionId = executionId; ExternalReferences = externalReferences; Terminal = terminal; Series = series; Policy = policy; Completeness = completeness; CoverageLimits = coverageLimits; }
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
        // [Constraint] derived from the sealed source alone: the resolution's kind (and Invalid reason) when not
        //   Resolved, then each sealed gap's kind, source, requirement and interval, in source order; nothing is added
        //   that the source does not hold.
        public ImmutableArray<string> CoverageLimits { get; }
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
    //   correlations (each use's command and window; the jobs and triggers that pin it are in ReviewFoundation.Jobs,
    //   keyed by Item).
    public sealed class IndexEntry
    {
        public IndexEntry(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence, ImmutableArray<ItemUse> uses, SealedPayload payload, bool reviewCopy) { Item = item; Producer = producer; Occurrence = occurrence; Uses = uses; Payload = payload; ReviewCopy = reviewCopy; }
        public EvidenceReference Item { get; }
        public ProducerRef Producer { get; }
        public SourceOccurrence Occurrence { get; }
        public ImmutableArray<ItemUse> Uses { get; }
        public SealedPayload Payload { get; }
        // [Constraint] ManifestEntry.ReviewCopy: true when the bundle holds a verified copy; false for a transient
        //   video input whose later retirement the reviewer should expect (it is covered by the verified video).
        public bool ReviewCopy { get; }
    }

    public sealed class ReviewFoundation
    {
        public ReviewFoundation(ContentKind content, ExecutionSpine spine, ImmutableArray<TimelineEntry> timeline, ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers, ImmutableArray<EvidenceGap> gaps, string sourceManifestDigest)
        { Content = content; Spine = spine; Timeline = timeline; Index = index; Jobs = jobs; Triggers = triggers; Gaps = gaps; SourceManifestDigest = sourceManifestDigest; }
        public ContentKind Content { get; }
        public ExecutionSpine Spine { get; }
        public ImmutableArray<TimelineEntry> Timeline { get; }
        public ImmutableArray<IndexEntry> Index { get; }
        // [Constraint] the sealed jobs unchanged (trigger, disposition, verified output, windows with their frames in
        //   capture order, original producer/class, Missing facts and the bounded attempt summary the seal copied):
        //   the job-to-trigger-to-window-to-frame links, by
        //   the same EvidenceReference the index uses. Not a second copy of any payload, and no reread of live
        //   history: a seal with no summary projects none.
        public ImmutableArray<SealedJob> Jobs { get; }
        // [Constraint] the sealed trigger ledger unchanged: every qualifying trigger with its identity, type, time,
        //   command, effect and the jobs (or the footage gap) for it, including triggers no footage was ever accepted
        //   for.
        public ImmutableArray<TriggerFact> Triggers { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public string SourceManifestDigest { get; }
    }

    public sealed class FoundationAnswer
    {
        public FoundationAnswer(PublicationReadStatus status, ReviewFoundation foundation) { Status = status; Foundation = foundation; }
        public PublicationReadStatus Status { get; }
        public ReviewFoundation Foundation { get; }
    }
}
