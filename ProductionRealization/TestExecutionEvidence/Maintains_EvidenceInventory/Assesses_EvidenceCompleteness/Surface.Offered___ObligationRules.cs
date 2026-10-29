// ◆ Bounded pure evidence obligations, trigger relations, coverage, handoff and seal decisions.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] Inventory/History pins describe caller-qualified immutable prefixes, never permission to read,
    //   write or repair. Binding root/activation and qualified key fields are exact; only ExecutionId has ASCII
    //   case equivalence. A failed/incomplete traversal is unestablished, not absent/empty/false. Positive same-pin
    //   witnesses can establish presence, never completeness of an unfinished whole seal. Raw UTF16/null/default
    //   fields and semantic uncertainty in qualified records remain original. No input/output contains a whole
    //   history, inventory, manifest or cause ledger. The caller admits returned row graphs before materialization.
    public interface IObligationRules
    {
        // [Constraint] Baseline ResourceSeries Required/run first for every frozen policy kind; then the FIRST
        //   configured obligation per exact(Source,TriggerClass), in term order, only for Resolved terms. The baseline
        //   cannot be downgraded. No current resolution, cadence, media or allowance is invented.
        ImmutableArray<EvidenceObligation> Expected(FrozenPolicyResolution policy);

        // [Constraint] One original source, at most one policy-named class. Commands: supported Failed or non-Neutral
        //   WaitExpired; ContinuationPermitted uses committed SoftFailureCount > frozen SoftFailureMaximum for
        //   ContinuationThreshold, otherwise ContinuedFailure, regardless of an earlier terminal's actual Stop.
        //   Blocking/Neutral failures are BlockingFailure. Lifecycle: Deadline=>ExecutionTimeout; established
        //   Disconnected/StopObserved/LiveAuthorityEnded of Runner/RuntimeHost/PageLifecycle/Chrome=>boundary loss,
        //   Encoder=>EvidenceDegradation. Unknown/Ambiguous/Cleanup and neutral process observations add no trigger.
        //   Original intake SourceNeverStarted/Degraded/ProducerLost/DeliveryUnconfirmed/CandidateRefused gaps and
        //   Irrecoverable jobs=>EvidenceDegradation. CaptureMissing/Omitted/ExpectedRecordMissing/derived gaps never
        //   feed this pass. The caller emits Commands, Lifecycle, intake Gaps, Jobs, each in original order.
        //   Preserve raw source identity/time/continuation and exact terminal Basis association; degradation is never
        //   terminal. No acceptance changes an automation fact. Trigger.Jobs is the entire original-order relation.
        //   FootageGap exists only for a footage-requesting class without an eligible verified job. CoverageGap only
        //   with a verified job but no adequate alternative; both use THIS trigger's own frozen requirement/class,
        //   never the optional origin of shared footage. Diagnostics-only classes derive neither gap.
        TriggerDecision Trigger(TriggerSourceView source, TriggerRelations relations, FrozenPolicyResolution policy);

        // [Constraint] One verified job's causes, reduced without a Causes array. Every requested window needs an
        //   established empty Missing, its exact producer Retired first by Live, and no relevant canonical final
        //   report. Recovery/unknown/absent producer knowledge is Unestablished. Exact full-producer four keys only;
        //   arbitrary diagnostic text/stage/another generation is never a report. After Live retirement, absent
        //   canonical reports mean observed none. Null/default windows/Missing stay Unestablished, not empty.
        //   A complete comparable extent wholly outside a window is irrelevant, strictly inside is ReportedLoss
        //   envelope, crossing/unordered is Unestablished. Incomplete extent is irrelevant only when the window is
        //   strictly after its final receipt. Known Missing is RecordedMissing when both sources are known, otherwise
        //   Unestablished. Clamped and valid held stills are not invented loss; no cadence-derived holes.
        CoverageJobAssessment AssessJobCoverage(JobCoverageView view);

        // [Constraint] Owns all checked tally combination and representative ordering: Unestablished, ReportedLoss,
        //   RecordedMissing; then ordinal JobId, WindowId, stable cause identity; first equal representative stays.
        //   A qualified adequate alternative suppresses this trigger's derived coverage only, never an independent
        //   Required gap. Unknown/overflow never becomes exact0 or adequate. null current begins a finite fold.
        CoverageFold CombineCoverage(CoverageFold current, CoverageJobAssessment next);

        // [Constraint] A single relation candidate: own trigger; Lifecycle with command also that command's trigger;
        //   Command also EVERY lifecycle fact's trigger with the exact command context, qualifying-or-not. null
        //   context tests the direct relation. The caller emits each original job once/in job order after mechanical
        //   OR of candidates; only complete candidate traversal establishes absence, never a default prefix.
        bool? RelatesJob(TriggerSourceView source, JobSummary candidate, LifecycleFact candidateContext);

        // [Constraint] Per-run diagnostics apply to admitted commands except retained NotApplicable; stills only
        //   VerifyProperty/VerifyCollection/WaitCondition+Verification. Classed applies to exact command contexts of
        //   that class's triggers. Use frozen settings from candidateTrigger; no second settings/default source.
        //   The caller preserves per-run command order; classed order is FIRST qualifying trigger-context order,
        //   dedup by full command/class, never command-record order. Unassociated-trigger disclosures precede those
        //   associated-command instances. Bounded rescans are permitted; no whole command registry is required.
        bool? AppliesToInstance(EvidenceObligation obligation, CommandFact candidate,
            TriggerSourceView candidateTrigger, FrozenPolicyResolution policy);

        // [Constraint] One applicable instance, zero/one original named gap. Diagnostics select observations from
        //   Completed.Result or Uncertain.Observations only: Observed empty is present; retained none=>NoResult,
        //   Interrupted/NotCollected disclose their own requirement; NotApplicable is not a duty. Stills require an
        //   accepted AdmittedStill use with exact command/class (null per run). A classed trigger without established
        //   command gets its OWN command-unestablished gap; never a fabricated command. Lifecycle/run needs an actual
        //   sealed fact (Unknown is itself a fact); classed is per trigger, its own lifecycle source covers it, others
        //   require a same-command lifecycle witness. Resource baseline needs actual registered ResourceSeries plus
        //   accepted sample, even under non-Resolved policy; known absence names SourceNeverStarted, no cadence is
        //   invented. Footage/coverage uses the corresponding owner TriggerDecision. Derived gaps never trigger.
        //   Established+null means no missing duty; !Established never means known empty. Requirement and original
        //   identity/time/stage/null meanings remain. Any recorded/derived Required gap keeps overall Incomplete.
        ObligationInstanceDecision Assess(ObligationInstanceView view, FrozenPolicyResolution policy);

        // [Constraint] Known all-producers-retired census and ALL accepted JobCount at this PRE-handoff pin, fitting
        //   FrozenJobCount without saturation. Original nonterminal job/window/frame subset stays at that exact
        //   internal basis, never reconstructed from later progress. Seal/Publish always owed, and TemporaryFrames
        //   duty unless removal was established. Known open producer=>ProducersNotRetired; unqualified census yields
        //   !Established, no proposal (outer existing Unavailable). Commit owner alone stamps revision/epoch.
        HandoffDecision HandoffWork(HandoffCensus view, string terminalIdentity, bool temporaryFramesRemoved);

        // [Constraint] One accepted item/full-reference payload check. Unreadable/missing check=>PayloadUnverified;
        //   Present=>Present, established deletion=>Retired, retirement-marked+confirmed absent=>Retired, otherwise
        //   confirmed absent/mismatch=>Unavailable plus exact ExpectedRecordMissing gap from actual uses' requirement.
        //   ReviewCopy false only for known nonempty all-VideoInput uses, no nonterminal pin and completed containing
        //   verified output; Required is NOT a keep predicate. Other/unknown use or pin facts preserve custody or
        //   remain unestablished. Original ItemUseSummary is forwarded unchanged, never null-count=>0.
        SealEntryDecision SealEntry(SealEntryView view);

        // [Constraint] Pure readiness and completeness only, never a SourceManifest/digest/revision placeholder.
        //   Qualified frozen source/settings first; then ordered HandoffNotBound, JobsNotTerminal,
        //   ProducersNotRetired; pinned-series Unreadable=>SourceUnread; payload unreadness=>PayloadUnverified.
        //   Unknown/incomplete census/instances is NotReady, not known clean. Confirmed pinned-series absence or
        //   mismatch emits exactly one Required series-unavailable ExpectedRecordMissing gap and keeps that series
        //   pin; no pin means only the ordinary baseline assessment. Positive retained series is not erased by a
        //   non-Resolved policy, whose original resolution remains unchanged. Ready completeness is Incomplete for
        //   any actual retained/entry/instance/series Required gap. Stored summary unknown counts remain unchanged;
        //   separate complete row census may establish its own count. Native owner builds the authenticated final
        //   descriptor only at actual commit. Final row order/first-id winner: retained gaps, series, entries,
        //   assessed instances. No generic effect, storage authority or whole ledger is returned.
        SealDecision SealReadiness(SealCensus view, SealedExecution execution, FrozenPolicyResolution policy);
    }
}
