// ◆ Jobs with pinned windows, progress with a producer-bound candidate, and input retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] one accepted frame of a window with its occurrence, so the encoder has each frame's represented time
    //   (the occurrence's ReceiptTick), order and held flag (REQ-027 actual elapsed duration) from the record, not from
    //   file names.
    public sealed class JobFrame
    {
        public JobFrame(EvidenceReference item, SourceOccurrence occurrence) { Item = item; Occurrence = occurrence; }
        public EvidenceReference Item { get; }
        public SourceOccurrence Occurrence { get; }
    }

    public sealed class JobWindow
    {
        public JobWindow(string windowId, ObservationTime from, ObservationTime to, bool clamped, ImmutableArray<JobFrame> frames, ImmutableArray<EvidenceGap> missing) { WindowId = windowId; From = from; To = to; Clamped = clamped; Frames = frames; Missing = missing; }
        public string WindowId { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        // [Constraint] the decided window was shortened by the frozen bounds; kept through the job, the sealed job and
        //   review, so a clamped window is never shown as the full requested one. Part of the job's exact-retry
        //   identity.
        public bool Clamped { get; }
        public ImmutableArray<JobFrame> Frames { get; }
        // [Constraint] the first established window read's missing-footage extents, frozen for retries and committed
        //   with this job. Empty means no inline extent established or disclosed, not complete footage; default is
        //   invalid. Members are settled admitted sequences at/below the mark whose represented sample point lies in
        //   From..To. No Sequence/sample- time ordering is assumed; use ObservedOrder. With no retained member: exactly
        //   one extent, the decided From..To, preserving those bounds' uncertainty: no available footage, without
        //   claiming a cause, fabricated frame or MP4. Otherwise at most one extent per source of absence, in this
        //   order (omitting irrelevant sources): (1) not yet begun: From..the actual Begin observation, clipped to To,
        //   when From is observed Before it; an unestablished Begin relation is disclosed unestablished, never inferred
        //   from the first sample; (2) frames evicted before this protection began; (3) members never stored (temporary
        //   write failed or over bound). For (2) and (3), no contribution or a complete comparable extent wholly Before
        //   From or wholly After To is irrelevant. A KNOWN reported envelope, never an exact hole, keeps its original
        //   least/greatest sample points only when EVERY contribution is established as a member inside the window.
        //   Otherwise disclose UNESTABLISHED: both ends SourceKnown false with the actual observation/receipt bracket.
        //   This includes crossing/unordered extent and possible above-mark/outside contributions; fixed aggregation
        //   may leave coverage unestablished even when actual losses were outside. Never silently drop a possible
        //   member loss or infer a gap merely before/between sampled frames. Only these extents travel here;
        //   counts/causes stay in the final fixed frame-loss summaries. The n-th returned extent has ordinal 1 for the
        //   first, then 2 and 3, as invariant base-10 text without sign/padding; GapId = ValueDigest.Of([execution id,
        //   "window-missing", WindowId, ordinal]). Same identities/content occur once in the record's gap section;
        //   persist/equal/recover/seal them, never infer them from MP4, Stage or Diagnostics text.
        public ImmutableArray<EvidenceGap> Missing { get; }
    }

    public sealed class JobRequest
    {
        public JobRequest(WriterGrant grant, ProducerRef producer, string jobId, string triggerId, TriggerClass triggerClass, ImmutableArray<JobWindow> windows, VideoSpecification specification, MonotonicCut cut)
        { Grant = grant; Producer = producer; JobId = jobId; TriggerId = triggerId; TriggerClass = triggerClass; Windows = windows; Specification = specification; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        public string JobId { get; }
        // [Constraint] the trigger's id by the shared convention (TriggerFact); the seal relates the job to the ledger
        //   by it.
        public string TriggerId { get; }
        public TriggerClass TriggerClass { get; }
        // [Constraint] distinct decided windows closed by this job's TriggerId's boundary: a command closes its own
        //   protection; a terminal basis closes the remaining protections held together at its latch. That capture
        //   budget gives
        //   1 <= Windows.Length <= Capture.MaxWindows; windows may overlap and share accepted frames.
        public ImmutableArray<JobWindow> Windows { get; }
        public VideoSpecification Specification { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class JobAnswer
    {
        public JobAnswer(AcceptStatus status, JobRef job, EvidenceRefusal refusal) { Status = status; Job = job; Refusal = refusal; }
        public AcceptStatus Status { get; }
        public JobRef Job { get; }
        public EvidenceRefusal Refusal { get; }
    }

    public enum ProgressKind { Pending, Processing, Completed, Irrecoverable }
    public enum PendingReason { None, NotStarted, CpuBusy, DiskInsufficient, ResourcesUnknown, EncoderBusy, StartupFailed, Paused }

    // [Constraint] Encodes_EvidenceVideos's finished MP4 in its own scratch area, with the length and digest
    //   Encodes_EvidenceVideos bound by decoding its output back.
    public sealed class VideoCandidate
    {
        public VideoCandidate(string scratchLocator, ContentBinding binding) { ScratchLocator = scratchLocator; Binding = binding; }
        public string ScratchLocator { get; }
        public ContentBinding Binding { get; }
    }

    // [Constraint] why a job became Irrecoverable, as its observer bounded it (the record's diagnostic message bound,
    //   with the bytes omitted), and when that observer saw it: the clock read once at the real observation
    //   (SourceKnown false when only the receipt time exists). A retry of the same progress resends this value; no
    //   later reader re-stamps it.
    public sealed class JobFailure
    {
        public JobFailure(string reason, int omittedBytes, ObservationTime observed) { Reason = reason; OmittedBytes = omittedBytes; Observed = observed; }
        public string Reason { get; }
        public int OmittedBytes { get; }
        public ObservationTime Observed { get; }
    }

    // [Constraint] one encoding attempt's opening, frozen by EncodingAttempt before its first submit and resent
    //   verbatim on retry. It opens only while the opener holds the process-held encoder exclusion and after reading
    //   the job summary; the exclusion, not this annotation, keeps a still-held encoder from being replaced. AttemptId
    //   is fresh per attempt; PredecessorAttemptId names the open attempt the opener read (null if none). An open
    //   attempt that is not the stated predecessor refuses the opening (Changed, re-read); the stated predecessor
    //   becomes FoundUnclosed at Opened, a finding time: its cause and stop time stay unknown. ProcessId and
    //   ProcessStart name the shared worker process that opened this attempt (OwnedMembers.Self, observed, never a
    //   placeholder).
    public sealed class AttemptOpening
    {
        public AttemptOpening(string attemptId, string predecessorAttemptId, int processId, DateTimeOffset processStart, ObservationTime opened)
        { AttemptId = attemptId; PredecessorAttemptId = predecessorAttemptId; ProcessId = processId; ProcessStart = processStart; Opened = opened; }
        public string AttemptId { get; }
        public string PredecessorAttemptId { get; }
        public int ProcessId { get; }
        public DateTimeOffset ProcessStart { get; }
        public ObservationTime Opened { get; }
    }

    public sealed class ProgressRequest
    {
        public ProgressRequest(WriterGrant grant, JobRef job, ProgressKind kind, PendingReason pending, JobFailure failure, VideoCandidate candidate, string scratchLocator, AttemptOpening opening, MonotonicCut cut)
        { Grant = grant; Job = job; Kind = kind; Pending = pending; Failure = failure; Candidate = candidate; ScratchLocator = scratchLocator; Opening = opening; Cut = cut; }
        // [Constraint] required for Processing. For Pending: the original opening of the attempt this deferral ends,
        //   resent verbatim (never rebuilt with a later clock), only once that attempt's native work has joined or
        //   positively never started; null for a deferral that ends no attempt, which leaves an open attempt open. The
        //   inventory matches it by the facts the attempt records: AttemptId, ProcessId, ProcessStart and Opened;
        //   PredecessorAttemptId is not recorded, so it is not compared. Null for Completed and Irrecoverable (see
        //   AttemptOpening, AttemptState.Deferred).
        public AttemptOpening Opening { get; }
        public WriterGrant Grant { get; }
        public JobRef Job { get; }
        public ProgressKind Kind { get; }
        public PendingReason Pending { get; }
        // [Constraint] required for Irrecoverable, null otherwise.
        public JobFailure Failure { get; }
        public VideoCandidate Candidate { get; }
        // [Constraint] for Processing, the job's one scratch locator (derived from the execution and job ids under the
        //   encoder's scratch root, so any later attempt reconstructs the same one); the record commits the job's
        //   EncoderScratch duty with it before the encoder creates any scratch. A later Processing for the same job
        //   reuses that duty; a different locator is Refused(Conflict).
        public string ScratchLocator { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class ProgressAnswer
    {
        public ProgressAnswer(AcceptStatus status, EvidenceReference verifiedOutput, CandidateRejection rejection, EvidenceRefusal refusal, int attemptNumber) { Status = status; VerifiedOutput = verifiedOutput; Rejection = rejection; Refusal = refusal; AttemptNumber = attemptNumber; }
        public AcceptStatus Status { get; }
        // [Constraint] for an accepted Processing opening, the attempt's number; the same AttemptId always answers the
        //   same number.
        public int AttemptNumber { get; }
        // [Constraint] Owner-issued after this acceptance qualified the candidate; the only reference RetireInputs
        //   accepts.
        public EvidenceReference VerifiedOutput { get; }
        public CandidateRejection Rejection { get; }
        public EvidenceRefusal Refusal { get; }
    }

    public sealed class RetireInputsRequest
    {
        public RetireInputsRequest(WriterGrant grant, JobRef job, EvidenceReference verifiedOutput, ImmutableArray<EvidenceReference> inputs, MonotonicCut cut) { Grant = grant; Job = job; VerifiedOutput = verifiedOutput; Inputs = inputs; Cut = cut; }
        public WriterGrant Grant { get; }
        public JobRef Job { get; }
        public EvidenceReference VerifiedOutput { get; }
        public ImmutableArray<EvidenceReference> Inputs { get; }
        public MonotonicCut Cut { get; }
    }

    public enum KeepReason { PinnedByNonTerminalJob, Required, AdmittedStill, ProducerNotRetired, NotEncodingOwned, NoMatchingVerifiedOutput }

    public sealed class KeptInput
    {
        public KeptInput(EvidenceReference input, KeepReason reason) { Input = input; Reason = reason; }
        public EvidenceReference Input { get; }
        public KeepReason Reason { get; }
    }

    public enum RetireInputsStatus { Retired, Partial, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class RetireInputsAnswer
    {
        public RetireInputsAnswer(RetireInputsStatus status, ImmutableArray<EvidenceReference> retired, ImmutableArray<EvidenceReference> deletionOwed, ImmutableArray<KeptInput> kept, EvidenceRefusal refusal)
        { Status = status; Retired = retired; DeletionOwed = deletionOwed; Kept = kept; Refusal = refusal; }
        public RetireInputsStatus Status { get; }
        public ImmutableArray<EvidenceReference> Retired { get; }
        public ImmutableArray<EvidenceReference> DeletionOwed { get; }
        public ImmutableArray<KeptInput> Kept { get; }
        public EvidenceRefusal Refusal { get; }
    }
}
