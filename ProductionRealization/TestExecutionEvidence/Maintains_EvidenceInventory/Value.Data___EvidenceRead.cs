// ◆ Snapshot, source and payload reads with O88 meanings.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public sealed class EvidenceExpectation
    {
        public EvidenceExpectation(long inventoryRevision, ImmutableArray<JobRef> jobs, ImmutableArray<EvidenceReference> items) { InventoryRevision = inventoryRevision; Jobs = jobs; Items = items; }
        public long InventoryRevision { get; }
        public ImmutableArray<JobRef> Jobs { get; }
        public ImmutableArray<EvidenceReference> Items { get; }
    }

    public sealed class ReadEvidenceRequest
    {
        public ReadEvidenceRequest(ExecutionBinding binding, EvidenceExpectation expected, MonotonicCut cut) { Binding = binding; Expected = expected; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public EvidenceExpectation Expected { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ProducerStanding { Registered, Retired }
    public enum JobDisposition { Pending, Processing, Completed, Irrecoverable }
    public enum EvidenceStage { Open, HandoffBound, Sealed }

    public sealed class ProducerSummary
    {
        public ProducerSummary(ProducerRef producer, ProducerStanding standing, GrantPurpose? retiredBy) { Producer = producer; Standing = standing; RetiredBy = retiredBy; }
        public ProducerRef Producer { get; }
        public ProducerStanding Standing { get; }
        // [Constraint] null while Registered; the purpose of the grant that FIRST committed retirement. Live is the
        //   producer's own finalization; Recovery cannot establish its missing final capture reports. Existing
        //   retirement preserves this fact, even if retried by a different purpose. Retired with no origin is
        //   unestablished, not healthy.
        public GrantPurpose? RetiredBy { get; }
    }

    // [Constraint] one accepted item as the record keeps it and restores it after a restart: the producer and
    //   occurrence it came from (identity, capture time, binding) and every immutable use accepted for it. Retention
    //   keeps the item exactly as the RetentionRules predicate says (an AdmittedStill, diagnostic, lifecycle or output
    //   use, or a non-terminal pin; a Required VideoInput use is a priority/completeness class, retired after its
    //   verified containing output and the other conditions hold); encoding orders and times frames by
    //   Occurrence.Captured; review filters by use (command, window, role).
    public sealed class ItemSummary
    {
        public ItemSummary(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence, ImmutableArray<ItemUse> uses, bool retirementMarked, bool deletionEstablished)
        { Item = item; Producer = producer; Occurrence = occurrence; Uses = uses; RetirementMarked = retirementMarked; DeletionEstablished = deletionEstablished; }
        public EvidenceReference Item { get; }
        public ProducerRef Producer { get; }
        public SourceOccurrence Occurrence { get; }
        public ImmutableArray<ItemUse> Uses { get; }
        public bool RetirementMarked { get; }
        public bool DeletionEstablished { get; }
    }

    // [Constraint] Deferred (appended; the earlier ordinals keep their meaning): the attempt's own holder ended it
    //   with a recorded Pending carrying that attempt's original AttemptOpening (matched by its recorded AttemptId,
    //   ProcessId, ProcessStart and Opened; see ProgressRequest.Opening), after its native work joined or positively
    //   never started. A planned stop, never FoundUnclosed; the reason is the job's Pending at that commit and no stop
    //   time is recorded (Opened and FoundAt never stand for one). Not an open attempt, so it cannot be Completed.
    public enum AttemptState { Open, Completed, Irrecoverable, FoundUnclosed, Deferred }

    public sealed class AttemptFact
    {
        public AttemptFact(int number, string attemptId, int processId, DateTimeOffset processStart, ObservationTime opened, AttemptState state, ObservationTime foundAt)
        { Number = number; AttemptId = attemptId; ProcessId = processId; ProcessStart = processStart; Opened = opened; State = state; FoundAt = foundAt; }
        public int Number { get; }
        public string AttemptId { get; }
        public int ProcessId { get; }
        public DateTimeOffset ProcessStart { get; }
        public ObservationTime Opened { get; }
        public AttemptState State { get; }
        // [Constraint] for FoundUnclosed, when a later opener found it still open; never its death or stop time.
        //   Unavailable otherwise.
        public ObservationTime FoundAt { get; }
    }

    public sealed class AttemptSummary
    {
        public AttemptSummary(int attemptsOpened, int foundUnclosedCount, int deferralsBeforeFirstAttempt, AttemptFact latest, AttemptFact lastFoundUnclosed)
        { AttemptsOpened = attemptsOpened; FoundUnclosedCount = foundUnclosedCount; DeferralsBeforeFirstAttempt = deferralsBeforeFirstAttempt; Latest = latest; LastFoundUnclosed = lastFoundUnclosed; }
        public int AttemptsOpened { get; }
        public int FoundUnclosedCount { get; }
        // [Constraint] Pending deferrals recorded before any attempt opened (unkeyed), counted apart from opened
        //   attempts.
        public int DeferralsBeforeFirstAttempt { get; }
        public AttemptFact Latest { get; }
        public AttemptFact LastFoundUnclosed { get; }
    }

    public sealed class JobSummary
    {
        public JobSummary(JobRef job, ProducerRef producer, TriggerClass triggerClass, JobDisposition disposition, PendingReason pending, EvidenceReference verifiedOutput, JobFailure failure, ImmutableArray<JobWindow> windows, VideoSpecification specification, AttemptSummary attempts)
        { Job = job; Producer = producer; TriggerClass = triggerClass; Disposition = disposition; Pending = pending; VerifiedOutput = verifiedOutput; Failure = failure; Windows = windows; Specification = specification; Attempts = attempts; }
        // [Constraint] bounded attempt facts (REQ-015 review): counts, the latest attempt and the last found-unclosed
        //   attempt kept separately so a later attempt never erases what review must show. No per-attempt history.
        public AttemptSummary Attempts { get; }
        public JobRef Job { get; }
        // [Constraint] original JobRequest producer and trigger class, unchanged through progress/recovery/seal. The
        //   producer links final coverage to its actual retirement; it is not guessed from the last worker or a
        //   retained payload.
        public ProducerRef Producer { get; }
        public TriggerClass TriggerClass { get; }
        public JobDisposition Disposition { get; }
        public PendingReason Pending { get; }
        public EvidenceReference VerifiedOutput { get; }
        // [Constraint] the first accepted Irrecoverable fact, unchanged; null unless Irrecoverable.
        public JobFailure Failure { get; }
        // [Constraint] the accepted windows with their frames (the job's pins) in capture order; with Job.TriggerId
        //   they are the job-to-trigger and frame-to-window links review needs.
        public ImmutableArray<JobWindow> Windows { get; }
        // [Constraint] The specification frozen when the job was accepted.
        public VideoSpecification Specification { get; }
    }

    // [Constraint] The recorded resource series: one authoritative copy in the inventory, pinned by count and digest.
    //   Count is bounded by the capture producer's schedule (ticks within the execution's original cut at the frozen
    //   cadence), not by a cap of its own. Sha256 is the owner's chain digest of the pinned prefix's last batch record,
    //   which commits to every batch's bytes, order, count, identity and the binding; it is not a file digest. Revision
    //   is the inventory revision that committed that record.
    public sealed class SampleSeriesReference
    {
        public SampleSeriesReference(long count, string sha256, long revision) { Count = count; Sha256 = sha256; Revision = revision; }
        public long Count { get; }
        public string Sha256 { get; }
        public long Revision { get; }
    }

    public sealed class ReadSeriesRequest
    {
        public ReadSeriesRequest(ExecutionBinding binding, SampleSeriesReference expected, long fromIndex, int maxItems, MonotonicCut cut) { Binding = binding; Expected = expected; FromIndex = fromIndex; MaxItems = maxItems; Cut = cut; }
        public ExecutionBinding Binding { get; }
        // [Constraint] Null for a live read; a sealed or published read names the series it expects, and a mismatch is
        //   Unavailable. A negative Count or Revision, or a Sha256 that is not 64 lowercase hex digits, is Refused.
        public SampleSeriesReference Expected { get; }
        public long FromIndex { get; }
        public int MaxItems { get; }
        public MonotonicCut Cut { get; }
    }

    public enum SeriesReadStatus { Read, Missing, Unavailable, Changing, Expired, Cancelled, Refused }

    public sealed class SeriesAnswer
    {
        public SeriesAnswer(SeriesReadStatus status, ImmutableArray<MachineSample> samples, long total, bool exhausted, RetainedDataUnavailableReason unavailable) { Status = status; Samples = samples; Total = total; Exhausted = exhausted; Unavailable = unavailable; }
        public SeriesReadStatus Status { get; }
        // [Constraint] only for Unavailable: transient Storage versus confirmed missing/mismatched pinned data; never
        //   empty.
        public RetainedDataUnavailableReason Unavailable { get; }
        public ImmutableArray<MachineSample> Samples { get; }
        public long Total { get; }
        public bool Exhausted { get; }
    }

    public sealed class EvidenceSnapshot
    {
        public EvidenceSnapshot(long revision, EvidenceStage stage, ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<EvidenceGap> gaps, SampleSeriesReference series, ImmutableArray<JobSummary> jobs, Handoff handoff, string sealedManifestDigest, Completeness completeness, ImmutableArray<string> expectedButUnavailable, ImmutableArray<CleanupDuty> openCleanup)
        { Revision = revision; Stage = stage; Producers = producers; Items = items; Gaps = gaps; Series = series; Jobs = jobs; Handoff = handoff; SealedManifestDigest = sealedManifestDigest; Completeness = completeness; ExpectedButUnavailable = expectedButUnavailable; OpenCleanup = openCleanup; }
        public long Revision { get; }
        public EvidenceStage Stage { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public SampleSeriesReference Series { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public Handoff Handoff { get; }
        public string SealedManifestDigest { get; }
        public Completeness Completeness { get; }
        public ImmutableArray<string> ExpectedButUnavailable { get; }
        // [Constraint] auxiliary cleanup duties not yet done; the census selects an execution for them also after seal
        //   and publication.
        public ImmutableArray<CleanupDuty> OpenCleanup { get; }
    }

    // [Constraint] Absent: no inventory record in a successfully read scope; historical acceptance unknown, never "no
    //   accepted work".
    public enum EvidenceReadStatus { Found, Absent, Changing, Unavailable, Refused, Expired, Cancelled }

    public sealed class EvidenceAnswer
    {
        public EvidenceAnswer(EvidenceReadStatus status, EvidenceSnapshot snapshot, EvidenceRefusal refusal) { Status = status; Snapshot = snapshot; Refusal = refusal; }
        public EvidenceReadStatus Status { get; }
        public EvidenceSnapshot Snapshot { get; }
        public EvidenceRefusal Refusal { get; }
    }

    public sealed class OpenSourceRequest
    {
        public OpenSourceRequest(ExecutionBinding binding, string manifestDigest, MonotonicCut cut) { Binding = binding; ManifestDigest = manifestDigest; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public string ManifestDigest { get; }
        public MonotonicCut Cut { get; }
    }

    public enum SourceStatus { Opened, NotSealed, Unavailable, Refused, Expired, Cancelled }

    public sealed class SourceAnswer
    {
        public SourceAnswer(SourceStatus status, SourceManifest manifest) { Status = status; Manifest = manifest; }
        public SourceStatus Status { get; }
        public SourceManifest Manifest { get; }
    }

    public sealed class PayloadRequest
    {
        public PayloadRequest(ExecutionBinding binding, EvidenceReference item, long offset, long maxBytes, MonotonicCut cut) { Binding = binding; Item = item; Offset = offset; MaxBytes = maxBytes; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public EvidenceReference Item { get; }
        public long Offset { get; }
        public long MaxBytes { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] Retired: deletion established. Unavailable(ExpectedDataMissing): accepted, not retired, bytes
    //   absent. Missing: no matching item in a successfully read scope.
    public enum PayloadStatus { Bytes, Retired, Unavailable, Missing, Refused, Expired, Cancelled }
    // [Constraint] why retained payload or pinned-series data could not be established. Storage is transient
    //   uncertainty; ExpectedDataMissing and DigestMismatch require a successful definitive observation of the expected
    //   data.
    public enum RetainedDataUnavailableReason { None, Storage, ExpectedDataMissing, DigestMismatch }

    public sealed class PayloadAnswer
    {
        public PayloadAnswer(PayloadStatus status, ImmutableArray<byte> bytes, long totalLength, string sha256, RetainedDataUnavailableReason unavailable) { Status = status; Bytes = bytes; TotalLength = totalLength; Sha256 = sha256; Unavailable = unavailable; }
        public PayloadStatus Status { get; }
        public ImmutableArray<byte> Bytes { get; }
        public long TotalLength { get; }
        public string Sha256 { get; }
        public RetainedDataUnavailableReason Unavailable { get; }
    }
}
