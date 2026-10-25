// ◆ Expected evidence from frozen policy and history, completeness, handoff work and seal readiness.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    public interface IObligationRules
    {
        // [Constraint] always the O75 baseline, ResourceSeries Required per run, whatever `policy`'s kind; for a
        //   Resolved freeze, also its terms' obligations, one per exact (Source, TriggerClass) key (a configured
        //   per-run ResourceSeries entry is the baseline itself, which stays Required). A classed obligation applies to
        //   the triggers of its class, assessed in Assess, so a class with no trigger contributes no instance. No media
        //   obligation is invented for any other kind.
        ImmutableArray<EvidenceObligation> Expected(FrozenPolicyResolution policy, ObligationHistoryView history);
        // [Constraint] the trigger ledger, a pure derivation; empty unless `policy` is Resolved (classes are
        //   policy-bounded). A source qualifies for a class the terms name in any obligation: - Command, a failed
        //   supported result: a ContinuationPermitted one is ContinuationThreshold when its committed soft-failure
        //   count exceeds history.Settings.SoftFailureMaximum and ContinuedFailure otherwise (even when its returned
        //   continuation is Stop because an earlier terminal won), a Blocking or Neutral one is BlockingFailure, and
        //   the recorded continuation and terminal association are unchanged; - Lifecycle: Deadline is
        //   ExecutionTimeout; a BoundaryObservation of Runner, RuntimeHost, PageLifecycle or Chrome observed
        //   Disconnected, StopObserved or LiveAuthorityEnded, are InterruptionOrBoundaryLoss; an Encoder
        //   BoundaryObservation is EvidenceDegradation; Unknown or Ambiguous observations and Cleanup never qualify; -
        //   EvidenceGap: a gap in `view` recorded through intake (by a producer or a later writer) of kind
        //   SourceNeverStarted, Degraded, ProducerLost, DeliveryUnconfirmed or CandidateRefused is EvidenceDegradation;
        //   CaptureMissing and Omitted are limits of their own trigger, and gaps these rules derive (Assess,
        //   ExpectedRecordMissing, footage) are never sources, so no derived gap yields another trigger; - VideoJob: an
        //   Irrecoverable job in `view` is EvidenceDegradation. Each trigger carries the TriggerFact fields and
        //   footage/coverage witnesses from those facts and `view`'s jobs, using the same adequacy rule as Assess.
        //   Evidence acceptance never adds, removes or changes a trigger, and no trigger changes the automation
        //   outcome.
        ImmutableArray<TriggerFact> Triggers(FrozenPolicyResolution policy, ObligationHistoryView history, ObligationView view);
        // [Constraint] Complete when every Required obligation in `expected` is present; Incomplete when one is
        //   missing, with its named gap. The series obligation is present once its producer registered and stored a
        //   sample; each missed, refused or unconfirmed interval is a named Optional gap that discloses the hole but
        //   alone never lowers completeness (O75). Presence is read from retained facts in `history` and `view`, never
        //   from a producer registration alone: BrowserDiagnostics from each command's retained CommandObservations
        //   (its result's when Completed, its own when Uncertain) whose DiagnosticsCollection is Observed (an empty
        //   list is then observed empty), with a named gap of the obligation's requirement for a command that retained
        //   none (stage NoResult: unknown, an older format's absence included, never a healthy default) or whose
        //   collection is Interrupted (from the loss) or NotCollected (NotApplicable local settings do not count);
        //   never automation outcome or election; LifecycleObservations from the sealed execution's lifecycle facts (an
        //   Unknown observation is itself disclosed in its fact); VerificationStills and FailureVideo from accepted
        //   items and verified outputs.
        //   Applicability follows typed intent and exact association: per run, BrowserDiagnostics applies to every
        //   admitted command except one whose committed collection is NotApplicable, VerificationStills only to
        //   verification lines (VerifyProperty, VerifyCollection, WaitCondition with WaitIntent.Verification), and
        //   LifecycleObservations once to the run (present when a lifecycle fact is sealed); classed, each applies to
        //   the commands that are the command context of its class's triggers, and LifecycleObservations to each such
        //   trigger (a lifecycle-source trigger is covered by its own fact, another by a fact whose command context is
        //   the trigger's command). A still is present when an accepted item carries an AdmittedStill use naming that
        //   exact command and the obligation's class (null per run). A classed trigger without an established command
        //   association discloses that: one CaptureMissing gap of the obligation's own requirement per such trigger
        //   ("command-unestablished", class name and TriggerId in its identity), never an invented command. Gap
        //   identities are the derived conventions declared on ObligationRules. Completeness is Incomplete when any
        //   recorded or derived gap is Required.
        //   Without terms (NoConfiguredCoverage, Invalid, Incompatible, Unavailable) the series cannot start (no
        //   cadence or bound is invented), so the baseline's producer never registered: its Required SourceNeverStarted
        //   gap is named and completeness is Incomplete, never Complete; no media gap is invented. The resolution
        //   itself stays in the source.
        // [Constraint] owed: the coverage adequacy of a footage-requesting trigger with a verified job (the paragraph
        //   below) and the BrowserFrames per-run obligation, which no presence rule here assesses. Reaching the
        //   adequacy branch throws (owed), never answers a coverage; no job can be accepted until AcceptVideoWork
        //   exists.
        // [Constraint] independent Required gaps remain Incomplete even with a verified MP4 or an adequate alternative.
        //   For each footage-requesting trigger T, use its actual TriggerFact.Jobs relation, never merely every video
        //   in the execution. No verified eligible job => FootageGapId. A verified job is adequate only when all
        //   requested windows have established empty Missing, its original producer is Retired by Live with final
        //   reports, and no final BrowserFrames summary is relevant. Recovery/unknown retirement leaves coverage
        //   unestablished, even with no report. Triggers and Assess locate the four final groups ONLY by recomputing
        //   EvidenceGap's canonical frame-loss ids from JobSummary.Producer. Another producer/id/source/generation's
        //   report neither hides nor adds this job's loss. After that exact producer's Live finalization, an absent
        //   group means observed none; never match on Stage, obligation or diagnostic text, and never treat an
        //   unfinished array as Empty. Complete comparable loss extent wholly outside a window is irrelevant; wholly
        //   inside is a reported envelope, never an exact hole; crossing/incomplete/unordered extent is unestablished
        //   unless the window is established strictly after the report's final receipt. Known window Missing also
        //   defeats adequacy. No cadence-derived loss; a valid held still remains valid, and Clamped is the disclosed
        //   policy shortening, not invented missing footage. Some adequate eligible verified job => no derived coverage
        //   gap for T. Otherwise CoverageGapId names one gap of T's OWN frozen FailureVideo requirement and class, even
        //   if its shared footage originated from Optional policy. A diagnostics-only T derives neither gap. Never
        //   maximize one clip's class over all related uses or erase an independent Required gap because another job is
        //   adequate. No re-opening capture or duplication of footage. Representative content is deterministic from
        //   this final immutable view: favour unestablished over reported-loss over recorded-missing, ties by ordinal
        //   JobId then WindowId and stable cause identity. Requested bounds label only unestablished coverage, never
        //   exact missing time; reported envelopes remain labelled envelopes. Diagnostics retain fixed per-state
        //   counts. Required coverage gap => Incomplete; Optional => disclosure. Derived gaps never trigger. Fixed
        //   aggregation can conservatively leave coverage unestablished even when actual losses were outside; disclose
        //   that precision limit. No requested footage => no coverage gap; other accepted/head/write gaps remain
        //   unchanged.
        CompletenessAssessment Assess(ImmutableArray<EvidenceObligation> expected, ObligationView view, ObligationHistoryView history, FrozenPolicyResolution policy);
        // [Constraint] the handoff with its owed work: one Job entry per nonterminal accepted job with its pins, then
        //   Seal and Publish always, then a TemporaryFrames CleanupDuty (and OwedWork Cleanup) unless
        //   `temporaryFramesRemoved`, so an unremoved temporary directory stays a durable, selectable obligation. An
        //   unretired producer is Owed(ProducersNotRetired). The proposal's Revision and BoundEpoch are 0: the
        //   committer stamps its commit revision and grant epoch. The bound handoff is a description, never edited as
        //   work progresses.
        HandoffDecision HandoffWork(ObligationView view, string terminalIdentity, bool temporaryFramesRemoved);
        // [Constraint] Precondition: `payloads` are the store's observations of every accepted payload, made for this
        //   decision; `execution` is the execution facts read once at one history revision for this seal, and
        //   `settings` the frozen activation's lifecycle settings from that same snapshot; without them the answer is
        //   NotReady(SourceUnread), never a guessed allowance.
        // [Constraint] absent bound handoff: NotReady(HandoffNotBound); a nonterminal accepted job:
        //   NotReady(JobsNotTerminal); an unretired producer: NotReady(ProducersNotRetired). These are this decision's
        //   own prerequisites, not just the committer's promise. Then any Unreadable: NotReady(PayloadUnverified),
        //   nothing sealed. SourceUnread belongs to the committer's failure to read this view, not an invented readable
        //   view. Otherwise the proposal is the whole immutable SourceManifest: Present entries sealed Present, Retired
        //   entries Retired, ConfirmedAbsent or ConfirmedMismatch entries sealed Unavailable with one named
        //   ExpectedRecordMissing gap each (its requirement from the item's uses), completeness Incomplete when any
        //   such use is Required; ReviewCopy per entry; jobs with windows and triggers; the trigger ledger (Triggers
        //   over `policy`, the sealed execution facts and `view`, with a named CaptureMissing gap of the served
        //   obligation's requirement for each FootageGapId or CoverageGapId, preserving unestablished versus recorded
        //   absence; a Required one making completeness Incomplete); completeness from Assess under `policy` with the
        //   history view built from `execution`; `policy` itself; the execution facts. A non-Resolved `policy` is
        //   final, so the seal proceeds with it and never waits for terms.
        // [Constraint] an accepted payload with no check in `payloads` counts as Unreadable. An item marked for
        //   retirement whose payload is ConfirmedAbsent is sealed Retired (its deletion is confirmed by the same seal
        //   commit). The ExpectedRecordMissing gap names the item's producer source and requirement, per run. The
        //   proposal's ManifestDigest is null and its InventoryRevision 0: placeholders the committer replaces with its
        //   commit revision and the digest over the final fields; a proposal is never a sealed manifest.
        // [Constraint] `series` is used only when view.Series is pinned: Unreadable is NotReady(SourceUnread);
        //   ConfirmedAbsent or ConfirmedMismatch adds one Required ExpectedRecordMissing gap of the ResourceSeries
        //   baseline, id (execution id, "series-unavailable", "ResourceSeries"), its stage the assessment's name,
        //   making completeness Incomplete; the manifest still pins view.Series. With no pinned series the existing
        //   source-never-started gap applies and no other.
        SealDecision SealReadiness(ObligationView view, ImmutableArray<PayloadCheck> payloads, SeriesAssessment series, SealedExecution execution, LifecycleSettings settings, FrozenPolicyResolution policy);
    }
}
