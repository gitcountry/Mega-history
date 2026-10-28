// ◆ The bound handoff with its derived work, and the sealed manifest.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Job, Seal and Publish are product work: a census keeps selecting them, and a shared worker does not
    //   idle out while one is pending. Cleanup is auxiliary: a census still selects it, also after seal and
    //   publication, but an attempt that leaves it owed does not keep the worker from its idle exit; the next trigger
    //   retries it.
    public enum OwedWorkKind { Job, Seal, Publish, Cleanup }

    // [Constraint] TemporaryFrames: this execution's temporary frame directory (reconstructable from the binding and
    //   the capture store's configured root). EncoderScratch: one job's scratch output (Locator is the VideoCandidate's
    //   ScratchLocator).
    public enum CleanupKind { TemporaryFrames, EncoderScratch }

    // [Constraint] a durable, finite auxiliary-cleanup obligation, recorded with the fact that created it (BindHandoff
    //   for temporary frames not established removed; the job's first RecordWorkProgress(Processing), before any
    //   scratch exists) and closed only by RecordCleanup on an established removal. It never names an accepted payload:
    //   the inventory keeps its own copies, so the paths it names hold nothing accepted.
    public sealed class CleanupDuty
    {
        public CleanupDuty(string dutyId, CleanupKind kind, JobRef job, string locator, bool done) { DutyId = dutyId; Kind = kind; Job = job; Locator = locator; Done = done; }
        public string DutyId { get; }
        public CleanupKind Kind { get; }
        // [Constraint] the job whose scratch this is (EncoderScratch); null for TemporaryFrames, whose scope is the
        //   execution.
        public JobRef Job { get; }
        public string Locator { get; }
        public bool Done { get; }
    }

    public enum CleanupOutcome { Removed, AlreadyAbsent, Remaining }

    public sealed class CleanupRequest
    {
        public CleanupRequest(WriterGrant grant, string dutyId, CleanupOutcome outcome, MonotonicCut cut) { Grant = grant; DutyId = dutyId; Outcome = outcome; Cut = cut; }
        public WriterGrant Grant { get; }
        public string DutyId { get; }
        // [Constraint] the remover's established observation; Removed and AlreadyAbsent close the duty, Remaining keeps
        //   it owed.
        public CleanupOutcome Outcome { get; }
        public MonotonicCut Cut { get; }
    }

    public enum CleanupStatus { Done, Existing, Owed, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class CleanupAnswer
    {
        public CleanupAnswer(CleanupStatus status, EvidenceRefusal refusal) { Status = status; Refusal = refusal; }
        public CleanupStatus Status { get; }
        public EvidenceRefusal Refusal { get; }
    }

    public sealed class OwedWork
    {
        public OwedWork(OwedWorkKind kind, JobRef job, ImmutableArray<EvidenceReference> pins) { Kind = kind; Job = job; Pins = pins; }
        public OwedWorkKind Kind { get; }
        public JobRef Job { get; }
        public ImmutableArray<EvidenceReference> Pins { get; }
    }

    public sealed class Handoff
    {
        // [Constraint] BoundEpoch: the authority epoch of the grant under which BindHandoff committed (live host, or
        //   exact recovery after a host death).
        public Handoff(string terminalIdentity, int frozenJobCount, ImmutableArray<OwedWork> work, long revision, long boundEpoch) { TerminalIdentity = terminalIdentity; FrozenJobCount = frozenJobCount; Work = work; Revision = revision; BoundEpoch = boundEpoch; }
        public string TerminalIdentity { get; }
        public int FrozenJobCount { get; }
        public ImmutableArray<OwedWork> Work { get; }
        public long Revision { get; }
        public long BoundEpoch { get; }
    }

    public sealed class HandoffRequest
    {
        public HandoffRequest(WriterGrant grant, string terminalIdentity, bool temporaryFramesRemoved, MonotonicCut cut) { Grant = grant; TerminalIdentity = terminalIdentity; TemporaryFramesRemoved = temporaryFramesRemoved; Cut = cut; }
        public WriterGrant Grant { get; }
        public string TerminalIdentity { get; }
        // [Constraint] true only when the caller established removal of this execution's temporary frames (the live
        //   Finish answered Removed, or RemoveExecutionFrames answered Removed or AlreadyAbsent); otherwise the binding
        //   records a TemporaryFrames cleanup duty.
        public bool TemporaryFramesRemoved { get; }
        public MonotonicCut Cut { get; }
    }

    public enum HandoffStatus { Bound, Existing, Owed, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }
    public enum HandoffOwedReason { None, ProducersNotRetired, TerminalNotDurable }

    public sealed class HandoffAnswer
    {
        public HandoffAnswer(HandoffStatus status, Handoff handoff, HandoffOwedReason owed, EvidenceRefusal refusal) { Status = status; Handoff = handoff; Owed = owed; Refusal = refusal; }
        public HandoffStatus Status { get; }
        public Handoff Handoff { get; }
        public HandoffOwedReason Owed { get; }
        public EvidenceRefusal Refusal { get; }
    }

    // [Constraint] Complete: every Required obligation (the O75 baseline among them) is present. Incomplete: a Required
    //   one is missing, with its named gap. Unknown: not yet assessable (a live read before the seal).
    public enum Completeness { Complete, Incomplete, Unknown }

    // [Constraint] what the seal established about one accepted payload: Present (re-read with its recorded length and
    //   digest), Retired (its deletion was already established, a legitimately retired video input), Unavailable (a
    //   definitive read found it absent or with another length or digest; recorded as a named gap). A transient
    //   inability to read never becomes Unavailable: the seal waits instead.
    public enum SealedPayload { Present, Retired, Unavailable }

    public sealed class ManifestEntry
    {
        public ManifestEntry(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence, ImmutableArray<ItemUse> uses, SealedPayload payload, bool reviewCopy)
        { Item = item; Producer = producer; Occurrence = occurrence; Uses = uses; Payload = payload; ReviewCopy = reviewCopy; }
        public EvidenceReference Item { get; }
        public ProducerRef Producer { get; }
        public SourceOccurrence Occurrence { get; }
        public ImmutableArray<ItemUse> Uses { get; }
        public SealedPayload Payload { get; }
        // [Constraint] false exactly when the item is eligible for input retirement by the one IRetentionRules
        //   predicate, computed over all its uses and pins at the seal: every use is a VideoInput use (of either
        //   requirement), no pin is non-terminal, and a pinning job is Completed with a verified output that contains
        //   it. True otherwise: any AdmittedStill, Diagnostic, Lifecycle or VideoOutput use keeps it a review payload
        //   even when another use of the same occurrence fed a verified video, and a frame pinned only by jobs without
        //   a verified output stays one. So retention eligibility, this sealed flag and the portable publication agree.
        public bool ReviewCopy { get; }
    }

    public enum TriggerSourceKind { Command, Lifecycle, EvidenceGap, VideoJob }

    // [Constraint] the original fact a trigger stands on, by that fact's own existing id: a command (its AdmissionId),
    //   a lifecycle or boundary fact (its LifecycleFact Identity, the deadline included), an original degradation gap
    //   recorded through intake (its GapId) or an Irrecoverable video job (its JobId). No identity is allocated for a
    //   trigger.
    public sealed class TriggerSource
    {
        public TriggerSource(TriggerSourceKind kind, string sourceId) { Kind = kind; SourceId = sourceId; }
        public TriggerSourceKind Kind { get; }
        public string SourceId { get; }
    }

    // [Constraint] one qualifying trigger event (REQ-040), derived purely from the frozen policy resolution and the
    //   original facts (commands, lifecycle facts, intake gaps, job dispositions), never from evidence acceptance: a
    //   trigger exists whether or not any footage was accepted for it. TriggerId is the one shared convention,
    //   ValueDigest.Of(execution id, "trigger", the source kind's name, source id); each source fact has at most one
    //   class, so the class is not part of the id. Capture computes the same id for the boundary that closed a window
    //   (the command, or the terminal basis), so JobRef.TriggerId matches it. Continuation and Terminal state the
    //   observed effect on the run (a fact, not a diagnosis).
    public sealed class TriggerFact
    {
        public TriggerFact(string triggerId, TriggerClass triggerClass, TriggerSource source, Mega.TestExecution.Maintains_ExecutionRecord.CommandReference command, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime observed, Mega.TestExecution.Maintains_ExecutionRecord.ContinuationKind? continuation, bool terminal, EvidenceRequirement? requirement, ImmutableArray<JobRef> jobs, string footageGapId, string coverageGapId)
        { TriggerId = triggerId; TriggerClass = triggerClass; Source = source; Command = command; Observed = observed; Continuation = continuation; Terminal = terminal; Requirement = requirement; Jobs = jobs; FootageGapId = footageGapId; CoverageGapId = coverageGapId; }
        public string TriggerId { get; }
        public TriggerClass TriggerClass { get; }
        public TriggerSource Source { get; }
        // [Constraint] the command context: the triggering command, or the command a lifecycle fact names as active
        //   when it was observed; null when none was established.
        public Mega.TestExecution.Maintains_ExecutionRecord.CommandReference Command { get; }
        // [Constraint] the source fact's own observation time (a gap's From, an Irrecoverable job's Failure.Observed);
        //   null only when the fact genuinely carries none, never invented.
        public Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime Observed { get; }
        // [Constraint] the command's continuation for a Command source; null otherwise (an EvidenceDegradation trigger
        //   never changes automation flow, REQ-047).
        public Mega.TestExecution.Maintains_ExecutionRecord.ContinuationKind? Continuation { get; }
        // [Constraint] the source has the kind and id of the terminal's Basis; always false for EvidenceDegradation.
        public bool Terminal { get; }
        // [Constraint] the requirement of the frozen FailureVideo obligation for this class; null when the terms
        //   request no footage for it (a diagnostics-only class), and then no footage gap exists.
        public EvidenceRequirement? Requirement { get; }
        // [Constraint] the accepted jobs whose TriggerId is this trigger's; for a lifecycle trigger with a command
        //   context, also that command's trigger jobs; for a command trigger, also the jobs of every lifecycle trigger
        //   whose command context is this command (a deadline or boundary loss that windowed it at the terminal
        //   boundary). So footage of one moment links both ways and a retired-then-failed command gets no false footage
        //   gap.
        public ImmutableArray<JobRef> Jobs { get; }
        // [Constraint] ValueDigest.Of(TriggerId, "footage"), only when Requirement is set and no job in Jobs completed
        //   with a verified output; it names the derived CaptureMissing gap. Null otherwise.
        public string FootageGapId { get; }
        // [Constraint] ValueDigest.Of(TriggerId,"coverage") only for a footage-requesting trigger with verified jobs
        //   but no adequate eligible verified job. It names this trigger's own requirement, not the Optional origin of
        //   a shared clip. A genuinely adequate alternative suppresses this derived gap only, never an independent
        //   Required gap. FootageGapId and CoverageGapId are mutually exclusive. No summary on a lost producer
        //   establishes no loss.
        public string CoverageGapId { get; }
    }

    // [Constraint] one job as sealed: its trigger, disposition, verified output and windows with frames in capture
    //   order.
    public sealed class SealedJob
    {
        public SealedJob(JobRef job, ProducerRef producer, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass triggerClass, JobDisposition disposition, EvidenceReference verifiedOutput, JobFailure failure, ImmutableArray<JobWindow> windows, AttemptSummary attempts)
        { Job = job; Producer = producer; TriggerClass = triggerClass; Disposition = disposition; VerifiedOutput = verifiedOutput; Failure = failure; Windows = windows; Attempts = attempts; }
        public JobRef Job { get; }
        public ProducerRef Producer { get; }
        public Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass TriggerClass { get; }
        public JobDisposition Disposition { get; }
        public EvidenceReference VerifiedOutput { get; }
        // [Constraint] the job's Irrecoverable fact (reason and time) as accepted; null unless Irrecoverable.
        public JobFailure Failure { get; }
        public ImmutableArray<JobWindow> Windows { get; }
        // [Constraint] the job's bounded attempt facts (REQ-015 review) exactly as its JobSummary carried them when the
        //   seal was taken: counts, the latest attempt and the last found-unclosed one, copied once and never reread
        //   from live history afterwards. Null means the summary was not available, never zero attempts; a seal written
        //   before this field was encoded reads null for the same reason. A found-open attempt's FoundAt stays the
        //   finding, never a death or stop time.
        public AttemptSummary Attempts { get; }
    }

    // [Constraint] the execution facts frozen into the seal, read once through IExecutionRead at the history revision
    //   the seal names, so the review never reads a later mutable state.
    public sealed class SealedExecution
    {
        public SealedExecution(long historyRevision, Mega.TestExecution.Maintains_ExecutionRecord.ExternalReferences externalReferences, Mega.TestExecution.Maintains_ExecutionRecord.TerminalSnapshot terminal, ImmutableArray<Mega.TestExecution.Maintains_ExecutionRecord.CommandFact> commands, ImmutableArray<Mega.TestExecution.Maintains_ExecutionRecord.LifecycleFact> events)
        { HistoryRevision = historyRevision; ExternalReferences = externalReferences; Terminal = terminal; Commands = commands; Events = events; }
        public long HistoryRevision { get; }
        public Mega.TestExecution.Maintains_ExecutionRecord.ExternalReferences ExternalReferences { get; }
        public Mega.TestExecution.Maintains_ExecutionRecord.TerminalSnapshot Terminal { get; }
        public ImmutableArray<Mega.TestExecution.Maintains_ExecutionRecord.CommandFact> Commands { get; }
        public ImmutableArray<Mega.TestExecution.Maintains_ExecutionRecord.LifecycleFact> Events { get; }
    }

    // [Constraint] the immutable sealed source: every fact the review derivation needs (entries with occurrences, uses
    //   and payload state, jobs with triggers and windows, gaps, completeness, the series and the frozen execution
    //   facts), persisted inside the inventory record at the seal and never changed afterwards. ManifestDigest covers
    //   all of it, so a derivation from this value is repeatable and an uncertain publication retry converges on the
    //   same digest.
    public sealed class SourceManifest
    {
        public SourceManifest(string executionId, string manifestDigest, long inventoryRevision, ImmutableArray<ManifestEntry> entries, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers, Mega.TestExecution.Maintains_ExecutionRecord.FrozenPolicyResolution policy, SampleSeriesReference series, Completeness completeness, ImmutableArray<EvidenceGap> gaps, SealedExecution execution)
        { ExecutionId = executionId; ManifestDigest = manifestDigest; InventoryRevision = inventoryRevision; Entries = entries; Jobs = jobs; Triggers = triggers; Policy = policy; Series = series; Completeness = completeness; Gaps = gaps; Execution = execution; }
        // [Constraint] the trigger ledger frozen at the seal, from the sealed execution facts and the activation's
        //   frozen policy.
        public ImmutableArray<TriggerFact> Triggers { get; }
        // [Constraint] the activation's frozen policy resolution unchanged (kind, digest, terms, reason): the basis of
        //   the completeness, the ledger and the review's coverage limits.
        public Mega.TestExecution.Maintains_ExecutionRecord.FrozenPolicyResolution Policy { get; }
        public string ExecutionId { get; }
        public string ManifestDigest { get; }
        public long InventoryRevision { get; }
        public ImmutableArray<ManifestEntry> Entries { get; }
        public ImmutableArray<SealedJob> Jobs { get; }
        public SampleSeriesReference Series { get; }
        public Completeness Completeness { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public SealedExecution Execution { get; }
    }

    public sealed class SealRequest
    {
        public SealRequest(WriterGrant grant, MonotonicCut cut) { Grant = grant; Cut = cut; }
        public WriterGrant Grant { get; }
        public MonotonicCut Cut { get; }
    }

    public enum SealStatus { Sealed, Existing, NotReady, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }
    public enum SealNotReadyReason { None, HandoffNotBound, JobsNotTerminal, ProducersNotRetired, PayloadUnverified, SourceUnread }

    public sealed class SealAnswer
    {
        public SealAnswer(SealStatus status, SourceManifest manifest, ImmutableArray<SealNotReadyReason> notReady, EvidenceRefusal refusal) { Status = status; Manifest = manifest; NotReady = notReady; Refusal = refusal; }
        public SealStatus Status { get; }
        public SourceManifest Manifest { get; }
        public ImmutableArray<SealNotReadyReason> NotReady { get; }
        public EvidenceRefusal Refusal { get; }
    }
}
