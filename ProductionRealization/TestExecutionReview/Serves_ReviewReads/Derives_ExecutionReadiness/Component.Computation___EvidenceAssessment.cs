//◆ Scope: Assess completeness and readiness from passive accepted metadata.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class EvidenceAssessment : IEvidenceCompleteness, IReadinessRules
    {
        public CompletenessAssessment Assess(CompletenessFacts facts)
        {
            bool captureClosed = facts.CaptureClosed == true;
            //◆ Invariant:    NoConfiguredCoverage establishes absence without configured terms. Resolved terms
            //◆               determine the optional obligation set, which may be empty. Missing or failed resolution
            //◆               leaves policy coverage unknown.
            bool policyKnown = facts.Policy != null && (facts.Policy.Kind == FrozenPolicyKind.NoConfiguredCoverage
                || (facts.Policy.Kind == FrozenPolicyKind.Resolved && facts.Policy.Terms != null));
            ImmutableArray<EvidenceObligation> obligations = policyKnown && facts.Policy.Terms != null
                ? facts.Policy.Terms.Obligations : ImmutableArray<EvidenceObligation>.Empty;
            EvidenceObligation stillsObligation = FindPerRunObligation(obligations, EvidenceSourceKind.VerificationStills);
            EvidenceObligation diagnosticsObligation = FindPerRunObligation(obligations, EvidenceSourceKind.BrowserDiagnostics);
            EvidenceObligation lifecycleObligation = FindPerRunObligation(obligations, EvidenceSourceKind.LifecycleObservations);
            int? frozenMaximum = facts.FrozenSoftFailureMaximum;
            //◆ Invariant:    A continuation-permitted failure with unknown soft count or frozen maximum belongs to
            //◆               neither known class and is disclosed.
            long unclassifiedSoftFailures = 0;
            bool classificationAvailable = policyKnown && facts.CommandsReachedEnd;
            bool blockingFailure = false, continuedFailure = false;
            foreach (CommandCoverage command in facts.Commands)
            {
                if (IsUnclassifiedSoftFailure(command, frozenMaximum)) unclassifiedSoftFailures++;
                else if (classificationAvailable && !(blockingFailure && continuedFailure))
                {
                    TriggerClass? cause = CommandCause(command, frozenMaximum);
                    if (cause == TriggerClass.BlockingFailure) blockingFailure = true;
                    if (cause == TriggerClass.ContinuedFailure) continuedFailure = true;
                }
            }
            ImmutableArray<TriggerClass> classes = DistinctClasses(facts, frozenMaximum, unclassifiedSoftFailures > 0);

            ImmutableArray<TriggerClass> videoPolicyExclusions = default;
            if (classificationAvailable)
            {
                bool excludedBlocking = blockingFailure
                    && FindObligation(facts.Policy, EvidenceSourceKind.FailureVideo, TriggerClass.BlockingFailure) == null;
                bool excludedContinued = continuedFailure
                    && FindObligation(facts.Policy, EvidenceSourceKind.FailureVideo, TriggerClass.ContinuedFailure) == null;
                if (excludedBlocking && excludedContinued)
                    videoPolicyExclusions = ImmutableArray.Create(TriggerClass.ContinuedFailure, TriggerClass.BlockingFailure);
                else if (excludedContinued) videoPolicyExclusions = ImmutableArray.Create(TriggerClass.ContinuedFailure);
                else if (excludedBlocking) videoPolicyExclusions = ImmutableArray.Create(TriggerClass.BlockingFailure);
                else if (unclassifiedSoftFailures == 0) videoPolicyExclusions = ImmutableArray<TriggerClass>.Empty;
            }

            int videoCount = 0;
            for (int at = 0; at < classes.Length; at++)
                if (FindObligation(facts.Policy, EvidenceSourceKind.FailureVideo, classes[at]) != null)
                    videoCount++;

            //◆ Invariant:    Resource series is required for every run, independent of configured obligations.
            CoverageItem[] items = new CoverageItem[1 + (stillsObligation != null ? 1 : 0)
                + (diagnosticsObligation != null ? 1 : 0) + (lifecycleObligation != null ? 1 : 0) + videoCount];
            int next = 0;
            items[next++] = ResourceSeriesItem(facts.ResourceSamples, facts.Gaps, captureClosed);
            if (stillsObligation != null)
                items[next++] = VerificationStillsItem(facts, stillsObligation, captureClosed);
            if (diagnosticsObligation != null)
                items[next++] = DiagnosticsItem(facts, diagnosticsObligation, captureClosed);
            if (lifecycleObligation != null)
                items[next++] = LifecycleItem(facts, lifecycleObligation, captureClosed);
            for (int at = 0; at < classes.Length; at++)
            {
                EvidenceObligation videoObligation = FindObligation(facts.Policy, EvidenceSourceKind.FailureVideo, classes[at]);
                if (videoObligation != null)
                    items[next++] = FailureVideoItem(facts, videoObligation, classes[at], captureClosed,
                        frozenMaximum, unclassifiedSoftFailures);
            }

            ImmutableArray<CoverageItem> built = ImmutableArray.Create(items);
            return new CompletenessAssessment(Overall(built, facts.SourcesComplete, policyKnown), built,
                facts.SourcesComplete, videoPolicyExclusions);
        }

        public Readiness Derive(ReadinessFacts facts)
        {
            ReadinessUnavailable unavailable = ClassifyUnavailable(facts);
            if (unavailable != ReadinessUnavailable.None)
                return new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, unavailable, null, facts.Completeness);

            if (facts.CommandsStatus == RecordReadStatus.Absent)
                return new Readiness(ReadinessKind.NotLocated, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, facts.Completeness);

            if (facts.CommandsStatus == RecordReadStatus.NoActivation || facts.Activation == null)
                return new Readiness(ReadinessKind.ActivationAbsent, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, facts.Completeness);

            if (facts.Terminal == null)
                return new Readiness(ReadinessKind.Running, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, facts.Completeness);

            //◆ BoundInference:
            //◆   From:       Typed Failed local publication.
            //◆   Warrants:   Once source standing is usable, only this establishes finalization failure. Source damage
            //◆               and configured-copy failure have separate standings.
            if (facts.LocalPublication != null && facts.LocalPublication.Scope == PublicationScope.Local
                && facts.LocalPublication.Standing == PublicationStanding.Failed)
                return new Readiness(ReadinessKind.FinalizationFailed, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, facts.LocalPublication.Reason,
                    facts.Completeness);

            ImmutableArray<PendingJob> outstandingJobs = OutstandingJobs(facts.PendingJobs);
            bool handoffOwed = facts.Handoff == null;
            bool captureOwed = facts.CaptureClosed == null;
            bool jobsPending = outstandingJobs.Length > 0;
            bool cleanupOwed = facts.Cleanup == ObservedEffect.None || facts.Cleanup == ObservedEffect.Unknown;
            bool finalizeOwed = facts.Finalized == null;
            bool publishOwed = !finalizeOwed && (facts.LocalPublication == null
                || facts.LocalPublication.Standing != PublicationStanding.Verified);
            //◆ BoundInference:
            //◆   From:       A finalized source read away from its origin with no recorded local publication.
            //◆   Warrants:   The origin's acknowledgement is unestablished. A recorded report remains evidence at
            //◆               either location. An absent report at the origin remains owed.
            bool acceptanceUnestablished = publishOwed && facts.LocalPublication == null && ReadAwayFromOrigin(facts);
            if (acceptanceUnestablished) publishOwed = false;

            PendingWorkReason[] pending = new PendingWorkReason[(handoffOwed ? 1 : 0) + (captureOwed ? 1 : 0)
                + (jobsPending ? 1 : 0) + (cleanupOwed ? 1 : 0) + (finalizeOwed ? 1 : 0) + (publishOwed ? 1 : 0)];
            int pendingNext = 0;
            if (handoffOwed) pending[pendingNext++] = PendingWorkReason.HandoffOwed;
            if (captureOwed) pending[pendingNext++] = PendingWorkReason.CaptureOwed;
            if (jobsPending) pending[pendingNext++] = PendingWorkReason.JobsPending;
            if (cleanupOwed) pending[pendingNext++] = PendingWorkReason.CleanupOwed;
            if (finalizeOwed) pending[pendingNext++] = PendingWorkReason.FinalizeOwed;
            if (publishOwed) pending[pendingNext++] = PendingWorkReason.PublishOwed;

            if (pending.Length > 0)
                return new Readiness(ReadinessKind.TerminalPendingWork, ImmutableArray.Create(pending),
                    outstandingJobs, ReadinessUnavailable.None, null, facts.Completeness);

            //◆ BoundInference:
            //◆   From:       AcceptanceUnknown.
            //◆   Warrants:   Available facts remain readable after other duties settle.
            //◆   LeavesOpen: Whether the origin verified local publication.
            if (acceptanceUnestablished)
                return new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.AcceptanceUnknown, null,
                    facts.Completeness);

            return new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, facts.Completeness);
        }

        //◆ BoundInference:
        //◆   From:       Physical read root and authenticated binding root.
        //◆   Warrants:   Compare established canonical identities. An unsupplied root or unbound activation does not
        //◆               establish a copy read.
        private static bool ReadAwayFromOrigin(ReadinessFacts facts)
        {
            if (facts.ReadRoot == null || string.IsNullOrEmpty(facts.ReadRoot.Identity)) return false;
            if (facts.Activation == null || facts.Activation.Binding == null
                || facts.Activation.Binding.Root == null
                || string.IsNullOrEmpty(facts.Activation.Binding.Root.Identity)) return false;
            return !SameOrigin(facts.ReadRoot.Identity, facts.Activation.Binding.Root.Identity);
        }

        //◆ Invariant:    Origin comparison is ordinal case-insensitive and ignores trailing directory separators.
        private static bool SameOrigin(string a, string b)
        {
            int aEnd = EndIgnoringTrailingSeparators(a);
            int bEnd = EndIgnoringTrailingSeparators(b);
            return aEnd == bEnd && string.Compare(a, 0, b, 0, aEnd, StringComparison.OrdinalIgnoreCase) == 0;
        }
        private static int EndIgnoringTrailingSeparators(string path)
        {
            int end = path.Length;
            while (end > 0 && (path[end - 1] == '\\' || path[end - 1] == '/')) end = end - 1;
            return end;
        }

        private static ReadinessUnavailable ClassifyUnavailable(ReadinessFacts facts)
        {
            if (IsBrokenRead(facts.CommandsStatus) || IsBrokenRead(facts.EvidenceStatus))
                return ReadinessUnavailable.ReadFailed;
            if (facts.CommandsStatus == RecordReadStatus.Changed || facts.EvidenceStatus == RecordReadStatus.Changed)
                return ReadinessUnavailable.Changing;
            if (facts.CommandsStatus == RecordReadStatus.Incomplete || facts.EvidenceStatus == RecordReadStatus.Incomplete
                || facts.CommandsFault == RecordFault.IncompleteTail || facts.EvidenceFault == RecordFault.IncompleteTail)
                return ReadinessUnavailable.Incomplete;
            if (facts.CommandsFault == RecordFault.Corrupt || facts.EvidenceFault == RecordFault.Corrupt)
                return ReadinessUnavailable.Corrupt;
            //◆ Invariant:    A positively Absent Commands source keeps mirrored Evidence absence from masquerading as a
            //◆               missing required prefix of a located execution.
            if (facts.CommandsStatus != RecordReadStatus.Absent
                && (facts.EvidenceStatus == RecordReadStatus.Absent || facts.EvidenceFault == RecordFault.Missing))
                return ReadinessUnavailable.ExpectedRecordMissing;
            if (facts.CommandsFault == RecordFault.Unestablished || facts.EvidenceFault == RecordFault.Unestablished)
                return ReadinessUnavailable.AcceptanceUnknown;
            //◆ Invariant:    NoConfiguredCoverage is positively established absence of optional configured terms, the
            //◆               same known policy outcome Assess already treats as known. Only Invalid, Incompatible and
            //◆               Unavailable are actual resolution failures.
            if (facts.Activation != null && facts.Activation.Policy != null
                && facts.Activation.Policy.Kind != FrozenPolicyKind.Resolved
                && facts.Activation.Policy.Kind != FrozenPolicyKind.NoConfiguredCoverage)
                return ReadinessUnavailable.PolicyResolutionFailed;
            return ReadinessUnavailable.None;
        }

        private static bool IsBrokenRead(RecordReadStatus status)
        {
            return status == RecordReadStatus.Refused || status == RecordReadStatus.Unavailable
                || status == RecordReadStatus.Expired || status == RecordReadStatus.Cancelled;
        }

        private static ImmutableArray<PendingJob> OutstandingJobs(ImmutableArray<PendingJob> jobs)
        {
            if (jobs.IsDefault)
                return ImmutableArray<PendingJob>.Empty;
            int count = 0;
            foreach (PendingJob job in jobs)
                if (job.Standing == JobStanding.Pending || job.Standing == JobStanding.Processing)
                    count++;
            PendingJob[] kept = new PendingJob[count];
            int index = 0;
            foreach (PendingJob job in jobs)
                if (job.Standing == JobStanding.Pending || job.Standing == JobStanding.Processing)
                    kept[index++] = job;
            return ImmutableArray.Create(kept);
        }

        private static CoverageItem ResourceSeriesItem(long? samples, ImmutableArray<GapFact> gaps, bool captureClosed)
        {
            CoverageStanding standing = samples == null ? CoverageStanding.Unknown
                : samples.Value > 0 ? CoverageStanding.Complete
                : captureClosed ? CoverageStanding.Missing : CoverageStanding.Pending;
            GapFact gap = GapForStanding(gaps, EvidenceSourceKind.ResourceSeries, null,
                EvidenceRequirement.Required, standing);
            if (gap != null) standing = StandingOfGap(gap, EvidenceRequirement.Required);
            return new CoverageItem(EvidenceSourceKind.ResourceSeries, null, null, samples,
                samples == 0 ? 1 : (long?)null, null, samples == null ? 1 : (long?)null,
                EvidenceRequirement.Required, standing, gap?.Reason);
        }

        private static CoverageItem VerificationStillsItem(CompletenessFacts facts, EvidenceObligation obligation,
            bool captureClosed)
        {
            long expected = 0;
            foreach (CommandCoverage command in facts.Commands)
                if (IsSuccessfulVerification(command))
                    expected++;
            long present = 0;
            foreach (StillFact still in facts.Stills)
                if (MatchesAny(still.Command, facts.Commands))
                    present++;
            return CountedItem(EvidenceSourceKind.VerificationStills, null, expected, present, obligation.Requirement,
                facts.Gaps, captureClosed, StillsReach(facts.Gaps, facts.Stills, facts.Commands));
        }

        //◆ Invariant:    A per-run diagnostics obligation spans command rows and at most one execution-wide unassigned
        //◆               contribution. Empty Commands cannot erase that contribution.
        private static CoverageItem DiagnosticsItem(CompletenessFacts facts, EvidenceObligation obligation,
            bool captureClosed)
        {
            long expected = 0, present = 0;
            foreach (CommandCoverage command in facts.Commands)
            {
                if (command.Diagnostics == DiagnosticsCollection.NotApplicable)
                    continue;
                expected++;
                if (command.Diagnostics == DiagnosticsCollection.Observed)
                    present++;
            }
            bool? unassigned = UnassignedObserverContribution(facts.UnassignedDiagnostics);
            if (unassigned.HasValue)
            {
                expected++;
                if (unassigned.Value) present++;
            }
            return CountedItem(EvidenceSourceKind.BrowserDiagnostics, null, expected, present, obligation.Requirement,
                facts.Gaps, captureClosed);
        }

        //◆ BoundInference:
        //◆   From:       Execution-wide observer contribution.
        //◆   Warrants:   Null means no applicable row. False means applicable and not clean. True means applicable and
        //◆               clean.
        //◆ Invariant:    Take cumulative counters and the acting gauge from the latest applicable Evidence sequence.
        //◆               Historical Interrupted or NotCollected stays a deficit. Nonpositive sequence, negative
        //◆               counters and a tied latest sequence cannot establish clean.
        private static bool? UnassignedObserverContribution(ImmutableArray<UnassignedDiagnosticCoverage> rows)
        {
            bool applicable = false;
            bool everHistoricalLoss = false;
            bool unsupported = false;
            long latestSequence = long.MinValue;
            UnassignedDiagnosticCoverage latest = null;
            foreach (UnassignedDiagnosticCoverage row in rows)
            {
                if (row.Collection == DiagnosticsCollection.NotApplicable)
                    continue;
                applicable = true;
                if (row.Collection == DiagnosticsCollection.Interrupted || row.Collection == DiagnosticsCollection.NotCollected)
                    everHistoricalLoss = true;
                if (row.EvidenceSequence <= 0 || row.Dropped < 0 || row.DroppedBytes < 0 || row.CallbacksActing < 0)
                    unsupported = true;
                if (row.EvidenceSequence > latestSequence) { latestSequence = row.EvidenceSequence; latest = row; }
                else if (row.EvidenceSequence == latestSequence) unsupported = true;
            }
            if (!applicable)
                return null;
            if (everHistoricalLoss || unsupported || latest == null)
                return false;
            return latest.Collection == DiagnosticsCollection.Observed && latest.CountsExact
                && latest.Dropped == 0 && latest.DroppedBytes == 0 && latest.CallbacksActing == 0;
        }

        private static CoverageItem LifecycleItem(CompletenessFacts facts, EvidenceObligation obligation,
            bool captureClosed)
        {
            long present = facts.Lifecycle.IsDefault ? 0 : facts.Lifecycle.Length;
            CoverageStanding standing = present > 0 ? CoverageStanding.Complete
                : captureClosed ? (obligation.Requirement == EvidenceRequirement.Required
                    ? CoverageStanding.Missing : CoverageStanding.Degraded)
                : CoverageStanding.Pending;
            GapFact gap = GapForStanding(facts.Gaps, EvidenceSourceKind.LifecycleObservations, null,
                obligation.Requirement, standing);
            if (gap != null) standing = StandingOfGap(gap, obligation.Requirement);
            return new CoverageItem(EvidenceSourceKind.LifecycleObservations, null, null, present, null, null, null,
                obligation.Requirement, standing, null);
        }

        //◆ Invariant:    Derive expected video from qualifying commands, lifecycle facts and original gaps. Match a
        //◆               window only by a recorded reference in its own namespace. An unclaimed window counts on its
        //◆               own.
        private static CoverageItem FailureVideoItem(CompletenessFacts facts, EvidenceObligation obligation,
            TriggerClass triggerClass, bool captureClosed, int? frozenMaximum, long unclassifiedSoftFailures)
        {
            string[] commandCauses = VideoCommandCauseIdentities(facts, triggerClass, frozenMaximum);
            LifecycleFact[] lifecycleCauses = VideoLifecycleCauses(facts, triggerClass);
            WindowCoverage[] pool = VideoWindowPool(facts.Windows, triggerClass);
            bool[] claimed = new bool[pool.Length];
            long expected = 0, present = 0, missing = 0, pendingCount = 0, unknownCount = 0;

            CoverageStanding[] matched = new CoverageStanding[commandCauses.Length + lifecycleCauses.Length + pool.Length];
            int outcomes = 0;
            //◆ Invariant:    A command or Gap cause matches only a window's own CommandReference, never a lifecycle
            //◆               identity.
            for (int c = 0; c < commandCauses.Length; c++)
            {
                if (commandCauses[c] == null) continue;
                int at = UnclaimedByCommand(pool, claimed, commandCauses[c]);
                expected++;
                if (at < 0) { matched[outcomes++] = captureClosed ? CoverageStanding.Missing : CoverageStanding.Pending; continue; }
                claimed[at] = true;
                matched[outcomes++] = WindowTally(pool[at], facts.Gaps, facts.JobProgress, facts.Finalized);
            }
            //◆ Invariant:    A lifecycle cause matches its recorded identity first. A matching command can substitute
            //◆               only when the window records no cause of its own. A different recorded cause precludes a
            //◆               match.
            //◆ BoundInference:
            //◆   From:       A cause without a matching window.
            //◆   Warrants:   After closure it is Missing. If a still-unclaimed window lacks any cause reference, claim
            //◆               it once and report Unknown without borrowing its standing.
            for (int c = 0; c < lifecycleCauses.Length; c++)
            {
                string identity = Established(lifecycleCauses[c].Identity);
                string commandId = CommandIdentity(lifecycleCauses[c].Command);
                if (identity == null && commandId == null) continue;
                expected++;
                int at = identity == null ? -1 : UnclaimedByLifecycle(pool, claimed, identity);
                if (at < 0 && commandId != null) at = UnclaimedByCommandWithoutOwnCause(pool, claimed, commandId);
                if (at >= 0)
                {
                    claimed[at] = true;
                    matched[outcomes++] = WindowTally(pool[at], facts.Gaps, facts.JobProgress, facts.Finalized);
                    continue;
                }
                int unreferenced = UnclaimedWithoutLifecycleReference(pool, claimed);
                if (unreferenced < 0) { matched[outcomes++] = captureClosed ? CoverageStanding.Missing : CoverageStanding.Pending; continue; }
                claimed[unreferenced] = true;
                matched[outcomes++] = CoverageStanding.Unknown;
            }
            //◆ BoundInference:
            //◆   From:       A cause without any reference.
            //◆   Warrants:   A same-class unclaimed window may be counted once, but it establishes only Unknown for the
            //◆               relationship.
            long unattributed = UnattributedCauseCount(commandCauses, lifecycleCauses);
            for (long c = 0; c < unattributed; c++)
            {
                int at = UnclaimedAny(claimed);
                expected++;
                if (at < 0) { matched[outcomes++] = captureClosed ? CoverageStanding.Missing : CoverageStanding.Pending; continue; }
                claimed[at] = true;
                matched[outcomes++] = CoverageStanding.Unknown;
            }
            for (int w = 0; w < pool.Length; w++)
            {
                if (claimed[w]) continue;
                expected++;
                matched[outcomes++] = WindowTally(pool[w], facts.Gaps, facts.JobProgress, facts.Finalized);
            }
            for (int at = 0; at < outcomes; at++)
            {
                if (matched[at] == CoverageStanding.Complete) present++;
                else if (matched[at] == CoverageStanding.Missing) missing++;
                else if (matched[at] == CoverageStanding.Unknown) unknownCount++;
                else pendingCount++;
            }
            if ((triggerClass == TriggerClass.ContinuedFailure || triggerClass == TriggerClass.ContinuationThreshold)
                && unclassifiedSoftFailures > 0)
            {
                expected += unclassifiedSoftFailures;
                unknownCount += unclassifiedSoftFailures;
            }

            CoverageStanding standing = missing > 0
                ? (obligation.Requirement == EvidenceRequirement.Required ? CoverageStanding.Missing : CoverageStanding.Degraded)
                : unknownCount > 0 ? CoverageStanding.Unknown
                : pendingCount > 0 ? CoverageStanding.Pending : CoverageStanding.Complete;
            return new CoverageItem(EvidenceSourceKind.FailureVideo, triggerClass, expected, present, missing,
                pendingCount, unknownCount, obligation.Requirement, standing,
                DescribeRequestedFootage(pool, facts.JobProgress, facts.Finalized, facts.Gaps));
        }

        //◆ Invariant:    Count windows, since one completed video job can cover several windows. An omitted
        //◆               extent list leaves requested footage unestablished; an empty list records no shortage.
        private static string DescribeRequestedFootage(WindowCoverage[] windows, ImmutableArray<JobProgress> progress,
            bool finalized, ImmutableArray<GapFact> gaps)
        {
            int produced = 0, incomplete = 0, unknown = 0;
            string firstReason = null, endingReason = null;
            foreach (WindowCoverage window in windows)
            {
                if (window.SelectedFrames.GetValueOrDefault() <= 0
                    || WindowJobStanding(window, progress, finalized) != CoverageStanding.Complete) continue;
                produced++;
                if (window.Missing.IsDefault) unknown++;
                else
                {
                    if (window.Missing.Length != 0) incomplete++;
                    foreach (MissingExtent extent in window.Missing)
                    {
                        if (extent == null || string.IsNullOrEmpty(extent.Reason)) continue;
                        if (firstReason == null) firstReason = extent.Reason;
                        if (endingReason == null && extent.To != null && window.To != null
                            && !string.IsNullOrEmpty(window.To.ClockDomain)
                            && extent.To.ClockDomain == window.To.ClockDomain
                            && extent.To.ReceiptTick == window.To.ReceiptTick)
                            endingReason = extent.Reason;
                    }
                }
            }
            string total = produced.ToString(CultureInfo.InvariantCulture);
            string incompleteText = incomplete == 0 ? null : "Requested footage incomplete ("
                + incomplete.ToString(CultureInfo.InvariantCulture) + " of " + total
                + " produced windows with recorded uncovered intervals).";
            string unknownText = unknown == 0 ? null : "Requested footage unknown ("
                + unknown.ToString(CultureInfo.InvariantCulture) + " of " + total
                + " produced windows with no established extent list).";
            string description = incompleteText == null ? unknownText
                : unknownText == null ? incompleteText : incompleteText + " " + unknownText;
            string received = endingReason ?? firstReason;
            if (received != null)
                description = (description == null ? "" : description + " ") + "Requested interval example: " + received;
            foreach (GapFact gap in gaps)
            {
                if (gap.Origin != EvidenceSourceKind.BrowserFrames || string.IsNullOrEmpty(gap.Reason)) continue;
                foreach (WindowCoverage window in windows)
                    if (FrameLossReach(gap, window.From, window.To) != CoverageStanding.Complete)
                        return (description == null ? "" : description + " ") + "Recorded browser-frame gap: " + gap.Reason;
            }
            return description;
        }

        //◆ Invariant:    An established window needs a selected count and both bounds. SourceKnown says how a bound was
        //◆               obtained. Comparison validity is decided separately.
        //◆ Invariant:    A reached loss only lowers the job standing, scaled by the item's requirement.
        private static CoverageStanding WindowTally(WindowCoverage window, ImmutableArray<GapFact> gaps,
            ImmutableArray<JobProgress> progress, bool finalized)
        {
            if (window.SelectedFrames == null || window.From == null || window.To == null)
                return CoverageStanding.Unknown;
            CoverageStanding own = WindowJobStanding(window, progress, finalized);
            CoverageStanding reached = FrameLossReach(gaps, window.From, window.To);
            return Severity(reached) > Severity(own) ? reached : own;
        }

        //◆ BoundInference:
        //◆   From:       A browser-frame loss.
        //◆   Warrants:   Its recorded extent determines reach for each consumer. The named obligation is only an
        //◆               association and is excluded from the direct obligation fold.
        private static CoverageStanding FrameLossReach(ImmutableArray<GapFact> gaps, ObservationTime from,
            ObservationTime to)
        {
            CoverageStanding standing = CoverageStanding.Complete;
            foreach (GapFact gap in gaps)
            {
                CoverageStanding fromGap = FrameLossReach(gap, from, to);
                if (Severity(fromGap) > Severity(standing)) standing = fromGap;
            }
            return standing;
        }

        private static CoverageStanding FrameLossReach(GapFact gap, ObservationTime from, ObservationTime to)
        {
            if (gap.Kind == GapKind.Withdrawn) return CoverageStanding.Complete;
            if (UnestablishedFrameLoss(gap)) return CoverageStanding.Unknown;
            if (gap.Origin != EvidenceSourceKind.BrowserFrames) return CoverageStanding.Complete;
            //◆ BoundInference:
            //◆   From:       An Unknown-kind loss extent.
            //◆   Warrants:   Its receipt bracket cannot place the source loss and remains relevant to every consumer.
            if (gap.Kind == GapKind.Unknown) return CoverageStanding.Unknown;
            return PlacedAgainst(gap.Extent, from, to, false);
        }

        //◆ Invariant:    Known loss uses observed envelope endpoints. An endpoint inside the member span establishes
        //◆               Missing. Surrounding endpoints or incomparable coordinates leave Unknown. A wholly outside
        //◆               envelope leaves coverage unchanged.
        //◆ Invariant:    Compare receipt ticks in one domain and require ordered spans. Stills exclude their selected
        //◆               point. All upper bounds and window lower bounds are inclusive.
        //◆ Invariant:    A loss wholly below the lower bound is outside the span even if the upper bound is unknown.
        //◆ BoundInference:
        //◆   From:       A recorded envelope.
        //◆   Warrants:   It brackets the recorded lost frames.
        //◆   LeavesOpen: Which other samples, if any, were lost between the endpoints.
        private static CoverageStanding PlacedAgainst(MissingExtent extent, ObservationTime from, ObservationTime to,
            bool fromExcluded)
        {
            if (extent == null || extent.From == null || extent.To == null || from == null
                || string.IsNullOrEmpty(from.ClockDomain) || extent.From.ClockDomain != from.ClockDomain
                || extent.To.ClockDomain != from.ClockDomain
                || extent.To.ReceiptTick < extent.From.ReceiptTick)
                return CoverageStanding.Unknown;
            if (fromExcluded ? extent.To.ReceiptTick <= from.ReceiptTick : extent.To.ReceiptTick < from.ReceiptTick)
                return CoverageStanding.Complete;
            if (to == null || to.ClockDomain != from.ClockDomain || to.ReceiptTick < from.ReceiptTick)
                return CoverageStanding.Unknown;
            if (extent.From.ReceiptTick > to.ReceiptTick)
                return CoverageStanding.Complete;
            return Inside(extent.From, from, to, fromExcluded) || Inside(extent.To, from, to, fromExcluded)
                ? CoverageStanding.Missing : CoverageStanding.Unknown;
        }

        private static bool Inside(ObservationTime point, ObservationTime from, ObservationTime to, bool fromExcluded)
        {
            return (fromExcluded ? point.ReceiptTick > from.ReceiptTick : point.ReceiptTick >= from.ReceiptTick)
                && point.ReceiptTick <= to.ReceiptTick;
        }

        //◆ Invariant:    A still's span starts after its selected frame and includes its command's recorded ending.
        private static CoverageStanding StillsReach(ImmutableArray<GapFact> gaps, ImmutableArray<StillFact> stills,
            ImmutableArray<CommandCoverage> commands)
        {
            CoverageStanding standing = CoverageStanding.Complete;
            foreach (GapFact gap in gaps)
            {
                if (gap.Kind == GapKind.Withdrawn) continue;
                CoverageStanding fromGap;
                if (UnestablishedFrameLoss(gap)) fromGap = CoverageStanding.Unknown;
                else if (gap.Origin != EvidenceSourceKind.BrowserFrames) continue;
                else if (gap.Kind == GapKind.Unknown) fromGap = CoverageStanding.Unknown;
                else fromGap = WorstOverStills(gap.Extent, stills, commands);
                if (Severity(fromGap) > Severity(standing)) standing = fromGap;
            }
            return standing;
        }

        //◆ BoundInference:
        //◆   From:       No verification stills.
        //◆   Warrants:   There is no retained member for the known envelope to affect.
        private static CoverageStanding WorstOverStills(MissingExtent extent, ImmutableArray<StillFact> stills,
            ImmutableArray<CommandCoverage> commands)
        {
            CoverageStanding standing = CoverageStanding.Complete;
            foreach (StillFact still in stills)
            {
                ObservationTime ending = StillEnding(still, commands);
                ObservationTime represented = still.Frame?.Represented;
                if (still.Frame != null && still.Frame.IsVerificationImageOf(still.Command)
                    && still.Frame.Session != null && ending != null && represented != null
                    && represented.ClockDomain == ending.ClockDomain && represented.ReceiptTick >= ending.ReceiptTick)
                    continue;
                CoverageStanding placed = PlacedAgainst(extent, represented, ending, true);
                if (Severity(placed) > Severity(standing)) standing = placed;
            }
            return standing;
        }

        //◆ BoundInference:
        //◆   From:       A still's ending.
        //◆   Warrants:   It comes from that exact command's observed Completed or Uncertain stage. Earlier stages,
        //◆               unmatched commands and absent observations leave it unknown.
        private static ObservationTime StillEnding(StillFact still, ImmutableArray<CommandCoverage> commands)
        {
            string identity = Established(CommandIdentity(still.Command));
            if (identity == null) return null;
            foreach (CommandCoverage command in commands)
                if (Established(CommandIdentity(command.Command)) == identity
                    && (command.Stage == CommandStage.Completed || command.Stage == CommandStage.Uncertain))
                    return command.Observed;
            return null;
        }

        //◆ BoundInference:
        //◆   From:       An observed loss with no established origin or member.
        //◆   Warrants:   Every frame consumer remains unestablished. A declared unrelated source excludes that loss.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep an unscoped unassigned loss conservative.
        //◇   Because:    Some retained unassigned rows may yield Unknown. Opaque Source text cannot safely supply their
        //◇               origin.
        private static bool UnestablishedFrameLoss(GapFact gap)
        {
            return gap.Origin == null && gap.Command == null && Established(gap.WindowId) == null
                && (gap.Obligation == null || gap.Obligation.Source == EvidenceSourceKind.FailureVideo
                    || gap.Obligation.Source == EvidenceSourceKind.VerificationStills);
        }

        private static int UnclaimedByCommand(WindowCoverage[] pool, bool[] claimed, string identity)
        {
            for (int w = 0; w < pool.Length; w++)
                if (!claimed[w] && CommandIdentity(pool[w].Command) == identity)
                    return w;
            return -1;
        }

        private static int UnclaimedByLifecycle(WindowCoverage[] pool, bool[] claimed, string identity)
        {
            for (int w = 0; w < pool.Length; w++)
                if (!claimed[w] && Established(pool[w].LifecycleFactIdentity) == identity)
                    return w;
            return -1;
        }

        //◆ Invariant:    Command fallback applies only to a window without its own cause. An exact identity match is
        //◆               tried first.
        private static int UnclaimedByCommandWithoutOwnCause(WindowCoverage[] pool, bool[] claimed, string identity)
        {
            for (int w = 0; w < pool.Length; w++)
                if (!claimed[w] && CommandIdentity(pool[w].Command) == identity
                    && Established(pool[w].LifecycleFactIdentity) == null)
                    return w;
            return -1;
        }

        //◆ Invariant:    A window naming another lifecycle reference cannot satisfy an unestablished relationship.
        private static int UnclaimedWithoutLifecycleReference(WindowCoverage[] pool, bool[] claimed)
        {
            for (int w = 0; w < pool.Length; w++)
                if (!claimed[w] && Established(pool[w].LifecycleFactIdentity) == null)
                    return w;
            return -1;
        }

        private static int UnclaimedAny(bool[] claimed)
        {
            for (int w = 0; w < claimed.Length; w++)
                if (!claimed[w])
                    return w;
            return -1;
        }

        //◆ BoundInference:
        //◆   From:       An empty reference.
        //◆   Warrants:   It establishes no identity.
        private static string Established(string reference)
        {
            return string.IsNullOrEmpty(reference) ? null : reference;
        }

        private static long UnattributedCauseCount(string[] commandCauses, LifecycleFact[] lifecycleCauses)
        {
            long count = 0;
            for (int c = 0; c < commandCauses.Length; c++)
                if (commandCauses[c] == null) count++;
            for (int c = 0; c < lifecycleCauses.Length; c++)
                if (Established(lifecycleCauses[c].Identity) == null
                    && CommandIdentity(lifecycleCauses[c].Command) == null) count++;
            return count;
        }

        //◆ Invariant:    The command-side cause list carries one CommandReference per actual qualifying command result
        //◆               or original Missing, Unavailable or Truncated gap. Null preserves unestablished attribution.
        private static string[] VideoCommandCauseIdentities(CompletenessFacts facts, TriggerClass triggerClass,
            int? frozenMaximum)
        {
            int count = 0;
            foreach (CommandCoverage command in facts.Commands)
                if (CommandCause(command, frozenMaximum) == triggerClass) count++;
            if (triggerClass == TriggerClass.EvidenceDegradation)
                foreach (GapFact gap in facts.Gaps)
                    if (GapCause(gap) == triggerClass) count++;

            string[] identities = new string[count];
            int index = 0;
            foreach (CommandCoverage command in facts.Commands)
                if (CommandCause(command, frozenMaximum) == triggerClass)
                    identities[index++] = CommandIdentity(command.Command);
            if (triggerClass == TriggerClass.EvidenceDegradation)
                foreach (GapFact gap in facts.Gaps)
                    if (GapCause(gap) == triggerClass)
                        identities[index++] = CommandIdentity(gap.Command);
            return identities;
        }

        //◆ Invariant:    Lifecycle candidates keep their own typed fact and references without sharing a command key
        //◆               space.
        private static LifecycleFact[] VideoLifecycleCauses(CompletenessFacts facts, TriggerClass triggerClass)
        {
            if (facts.Lifecycle.IsDefault) return new LifecycleFact[0];
            int count = 0;
            foreach (LifecycleFact lifecycle in facts.Lifecycle)
                if (LifecycleCause(lifecycle) == triggerClass) count++;
            LifecycleFact[] causes = new LifecycleFact[count];
            int index = 0;
            foreach (LifecycleFact lifecycle in facts.Lifecycle)
                if (LifecycleCause(lifecycle) == triggerClass)
                    causes[index++] = lifecycle;
            return causes;
        }

        private static WindowCoverage[] VideoWindowPool(ImmutableArray<WindowCoverage> windows, TriggerClass triggerClass)
        {
            int count = 0;
            foreach (WindowCoverage window in windows)
                if (window.Obligation != null && window.Obligation.TriggerClass == triggerClass) count++;
            WindowCoverage[] pool = new WindowCoverage[count];
            int index = 0;
            foreach (WindowCoverage window in windows)
                if (window.Obligation != null && window.Obligation.TriggerClass == triggerClass)
                    pool[index++] = window;
            return pool;
        }

        private static string CommandIdentity(CommandReference reference)
        {
            return reference?.AdmissionId;
        }

        //◆ Invariant:    Qualify only actual Failed or WaitExpired results with established effective classification.
        //◆               Blocking qualifies directly. ContinuationPermitted uses the actual soft count and frozen
        //◆               maximum. Missing inputs remain unclassified and are disclosed separately.
        private static TriggerClass? CommandCause(CommandCoverage command, int? frozenMaximum)
        {
            if (command.Result == null) return null;
            if (command.Result.Value != ObjectiveResultKind.Failed && command.Result.Value != ObjectiveResultKind.WaitExpired)
                return null;
            if (command.Classification == EffectiveClassification.Blocking) return TriggerClass.BlockingFailure;
            if (command.Classification != EffectiveClassification.ContinuationPermitted) return null;
            if (frozenMaximum == null || command.SoftFailureCount == null) return null;
            return command.SoftFailureCount.Value >= frozenMaximum.Value
                ? TriggerClass.ContinuationThreshold : TriggerClass.ContinuedFailure;
        }

        private static bool IsUnclassifiedSoftFailure(CommandCoverage command, int? frozenMaximum)
        {
            if (command.Result == null) return false;
            if (command.Result.Value != ObjectiveResultKind.Failed && command.Result.Value != ObjectiveResultKind.WaitExpired)
                return false;
            if (command.Classification != EffectiveClassification.ContinuationPermitted) return false;
            return frozenMaximum == null || command.SoftFailureCount == null;
        }

        //◆ Invariant:    A recorded deadline establishes execution timeout. Original boundary loss requires a confirmed
        //◆               disconnect or exit at a qualifying boundary without own closure. Ambiguous observations and
        //◆               encoder or shared-worker exit alone do not qualify.
        private static TriggerClass? LifecycleCause(LifecycleFact lifecycle)
        {
            if (lifecycle == null) return null;
            if (lifecycle.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (lifecycle.Kind != LifecycleFactKind.BoundaryObservation) return null;
            if (lifecycle.ClosureScope != OwnClosureScope.None || lifecycle.OwnClosureBegan != null) return null;
            if (lifecycle.Boundary != BoundaryKind.Runner && lifecycle.Boundary != BoundaryKind.RuntimeHost
                && lifecycle.Boundary != BoundaryKind.PageLifecycle && lifecycle.Boundary != BoundaryKind.Chrome) return null;
            if (lifecycle.Observation != BoundaryObservationKind.Disconnected
                && lifecycle.Observation != BoundaryObservationKind.StopObserved
                && lifecycle.Observation != BoundaryObservationKind.ProcessExitObserved
                && lifecycle.Observation != BoundaryObservationKind.ProcessNotPresent) return null;
            return TriggerClass.InterruptionOrBoundaryLoss;
        }

        //◆ Invariant:    Only an original Missing, Unavailable or Truncated Gap qualifies EvidenceDegradation. Window
        //◆               shortage, Unknown and Withdrawn establish no original degradation.
        private static TriggerClass? GapCause(GapFact gap)
        {
            if (gap.Kind != GapKind.Missing && gap.Kind != GapKind.Unavailable && gap.Kind != GapKind.Truncated)
                return null;
            return TriggerClass.EvidenceDegradation;
        }

        private static CoverageStanding WindowJobStanding(WindowCoverage window, ImmutableArray<JobProgress> progress,
            bool finalized)
        {
            if (window.JobIds.IsDefaultOrEmpty)
                return finalized ? CoverageStanding.Missing : CoverageStanding.Pending;
            bool anyCompleted = false, anyIrrecoverable = false;
            foreach (string jobId in window.JobIds)
            {
                JobProgress match = FindProgress(progress, jobId);
                if (match == null)
                    continue;
                if (match.Standing == JobStanding.Completed && match.Output != null)
                    anyCompleted = true;
                else if (match.Standing == JobStanding.Irrecoverable)
                    anyIrrecoverable = true;
            }
            if (anyCompleted)
                return window.SelectedFrames == 0 ? CoverageStanding.Missing : CoverageStanding.Complete;
            //◆ BoundInference:
            //◆   From:       An irrecoverable job.
            //◆   Warrants:   It is a definitive loss when recorded, even before capture closes.
            if (anyIrrecoverable)
                return CoverageStanding.Missing;
            return finalized ? CoverageStanding.Missing : CoverageStanding.Pending;
        }

        private static JobProgress FindProgress(ImmutableArray<JobProgress> progress, string jobId)
        {
            foreach (JobProgress candidate in progress)
                if (candidate.JobId == jobId)
                    return candidate;
            return null;
        }

        //◆ Invariant:    A reached loss only demotes the item's counted standing. The requirement scales the shortfall
        //◆               as missing or degraded.
        private static CoverageItem CountedItem(EvidenceSourceKind source, TriggerClass? triggerClass, long expected,
            long present, EvidenceRequirement requirement, ImmutableArray<GapFact> gaps, bool captureClosed,
            CoverageStanding reached = CoverageStanding.Complete)
        {
            long missing = expected - present;
            CoverageStanding standing = missing <= 0 ? CoverageStanding.Complete
                : !captureClosed ? CoverageStanding.Pending
                : requirement == EvidenceRequirement.Required ? CoverageStanding.Missing : CoverageStanding.Degraded;
            GapFact gap = GapForStanding(gaps, source, triggerClass, requirement, standing);
            if (gap != null) standing = StandingOfGap(gap, requirement);
            CoverageStanding scaled = reached == CoverageStanding.Missing
                && requirement != EvidenceRequirement.Required ? CoverageStanding.Degraded : reached;
            if (Severity(scaled) > Severity(standing)) standing = scaled;
            return new CoverageItem(source, triggerClass, expected, present, missing > 0 ? missing : (long?)null,
                null, null, requirement, standing, null);
        }

        //◆ Invariant:    Exclude browser-frame and unplaceable unassigned losses from obligation folding. Their reach
        //◆               is assessed separately across consumers.
        //◆ Invariant:    Match typed obligations, skip Withdrawn and keep the first gap at the selected standing.
        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Apply StandingOfGap to a selected gap. Keep the original standing when none is selected.
        private static GapFact GapForStanding(ImmutableArray<GapFact> gaps, EvidenceSourceKind source,
            TriggerClass? triggerClass, EvidenceRequirement requirement, CoverageStanding standing)
        {
            GapFact selected = null;
            foreach (GapFact gap in gaps)
            {
                EvidenceObligation obligation = gap.Obligation;
                if (gap.Origin == EvidenceSourceKind.BrowserFrames || UnestablishedFrameLoss(gap))
                    continue;
                if (obligation == null || obligation.Source != source || obligation.TriggerClass != triggerClass
                    || gap.Kind == GapKind.Withdrawn)
                    continue;
                CoverageStanding fromGap = StandingOfGap(gap, requirement);
                if (Severity(fromGap) > Severity(standing)
                    || (fromGap == standing && selected == null))
                {
                    standing = fromGap;
                    selected = gap;
                }
            }
            return selected;
        }

        //◆ Invariant:    Unknown stays Unknown. Known loss demotes by requirement.
        private static CoverageStanding StandingOfGap(GapFact gap, EvidenceRequirement requirement)
        {
            if (gap.Kind == GapKind.Unknown) return CoverageStanding.Unknown;
            return requirement == EvidenceRequirement.Required ? CoverageStanding.Missing : CoverageStanding.Degraded;
        }

        private static int Severity(CoverageStanding standing)
        {
            switch (standing)
            {
                case CoverageStanding.Missing:
                case CoverageStanding.Degraded:
                    return 2;
                case CoverageStanding.Pending:
                case CoverageStanding.Unknown:
                    return 1;
                default:
                    return 0;
            }
        }

        private static bool IsSuccessfulVerification(CommandCoverage command)
        {
            return (command.Intent == CommandIntent.VerifyProperty || command.Intent == CommandIntent.VerifyCollection)
                && command.Stage == CommandStage.Completed && command.Result == ObjectiveResultKind.Succeeded;
        }

        private static bool MatchesAny(CommandReference reference, ImmutableArray<CommandCoverage> commands)
        {
            if (reference == null)
                return false;
            foreach (CommandCoverage command in commands)
                if (IsSuccessfulVerification(command) && command.Command != null
                    && command.Command.AdmissionId == reference.AdmissionId)
                    return true;
            return false;
        }

        //◆ Invariant:    Discover classes from actual qualifying causes as well as recorded windows. An unclassified
        //◆               soft failure discovers both possible classes without assigning either.
        private static ImmutableArray<TriggerClass> DistinctClasses(CompletenessFacts facts, int? frozenMaximum,
            bool forceSoftFailureClasses)
        {
            bool[] seen = new bool[6];
            foreach (WindowCoverage window in facts.Windows)
            {
                if (window.Obligation == null || window.Obligation.TriggerClass == null)
                    continue;
                seen[(int)window.Obligation.TriggerClass.Value] = true;
            }
            foreach (CommandCoverage command in facts.Commands)
            {
                TriggerClass? cause = CommandCause(command, frozenMaximum);
                if (cause.HasValue) seen[(int)cause.Value] = true;
            }
            if (!facts.Lifecycle.IsDefault)
                foreach (LifecycleFact lifecycle in facts.Lifecycle)
                {
                    TriggerClass? cause = LifecycleCause(lifecycle);
                    if (cause.HasValue) seen[(int)cause.Value] = true;
                }
            foreach (GapFact gap in facts.Gaps)
                if (GapCause(gap) == TriggerClass.EvidenceDegradation)
                    seen[(int)TriggerClass.EvidenceDegradation] = true;
            if (forceSoftFailureClasses)
            {
                seen[(int)TriggerClass.ContinuedFailure] = true;
                seen[(int)TriggerClass.ContinuationThreshold] = true;
            }
            int count = 0;
            for (int at = 0; at < seen.Length; at++)
                if (seen[at])
                    count++;
            TriggerClass[] found = new TriggerClass[count];
            int index = 0;
            for (int at = 0; at < seen.Length; at++)
                if (seen[at])
                    found[index++] = (TriggerClass)at;
            return ImmutableArray.Create(found);
        }

        private static EvidenceObligation FindPerRunObligation(ImmutableArray<EvidenceObligation> obligations,
            EvidenceSourceKind source)
        {
            foreach (EvidenceObligation obligation in obligations)
                if (obligation.Source == source && obligation.TriggerClass == null)
                    return obligation;
            return null;
        }

        private static EvidenceObligation FindObligation(FrozenPolicyResolution policy, EvidenceSourceKind source,
            TriggerClass triggerClass)
        {
            if (policy?.Terms == null)
                return null;
            foreach (EvidenceObligation obligation in policy.Terms.Obligations)
                if (obligation.Source == source && obligation.TriggerClass == triggerClass)
                    return obligation;
            return null;
        }

        private static EvidenceCompleteness Overall(ImmutableArray<CoverageItem> items, bool? sourcesComplete,
            bool policyKnown)
        {
            bool anyDegraded = false, anyPending = false;
            foreach (CoverageItem item in items)
            {
                if (item.Standing == CoverageStanding.Missing || item.Standing == CoverageStanding.Degraded)
                    anyDegraded = true;
                else if (item.Standing == CoverageStanding.Pending || item.Standing == CoverageStanding.Unknown)
                    anyPending = true;
            }
            if (anyDegraded)
                return EvidenceCompleteness.Degraded;
            //◆ Invariant:    Unresolved policy keeps the overall assessment Owed regardless of individually established
            //◆               items.
            if (anyPending || sourcesComplete != true || !policyKnown)
                return EvidenceCompleteness.Owed;
            return EvidenceCompleteness.Complete;
        }
    }
}
