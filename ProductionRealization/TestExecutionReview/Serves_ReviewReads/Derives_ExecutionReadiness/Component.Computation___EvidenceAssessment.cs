//◆ Assess completeness and readiness from passive accepted metadata.
//◆ Best-known arts: functional core; single policy owner.
//◇ Minimal sufficiency: no source reader, finalization prerequisite or duplicate lifecycle policy.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class EvidenceAssessment : IEvidenceCompleteness, IReadinessRules
    {
        public CompletenessAssessment Assess(CompletenessFacts facts)
        {
            bool captureClosed = facts.CaptureClosed == true;
            //◆ Resolved with no terms and Invalid/Incompatible/Unavailable are both unknown coverage, never an
            //◆ invented empty obligation set; only NoConfiguredCoverage legitimately carries none.
            bool policyKnown = facts.Policy != null && (facts.Policy.Kind == FrozenPolicyKind.NoConfiguredCoverage
                || (facts.Policy.Kind == FrozenPolicyKind.Resolved && facts.Policy.Terms != null));
            ImmutableArray<EvidenceObligation> obligations = policyKnown && facts.Policy.Terms != null
                ? facts.Policy.Terms.Obligations : ImmutableArray<EvidenceObligation>.Empty;
            EvidenceObligation stillsObligation = FindPerRunObligation(obligations, EvidenceSourceKind.VerificationStills);
            EvidenceObligation diagnosticsObligation = FindPerRunObligation(obligations, EvidenceSourceKind.BrowserDiagnostics);
            EvidenceObligation lifecycleObligation = FindPerRunObligation(obligations, EvidenceSourceKind.LifecycleObservations);
            //◆ The frozen per-run soft-failure allowance this run actually carries; null stays unknown rather
            //◆ than an invented default threshold.
            int? frozenMaximum = facts.FrozenSoftFailureMaximum;
            //◆ A ContinuationPermitted failure whose soft count or whose frozen maximum is unestablished names
            //◆ neither ContinuedFailure nor ContinuationThreshold: it is disclosed, never defaulted into one.
            long unclassifiedSoftFailures = CountUnclassifiedSoftFailures(facts.Commands, frozenMaximum);
            //◆ Expectation comes from actual qualifying commands, lifecycle facts and original evidence-loss
            //◆ Gaps -- never solely from what already has a recorded WindowCoverage row -- so a required class
            //◆ with no appended window is still discovered rather than silently vanishing.
            ImmutableArray<TriggerClass> classes = DistinctClasses(facts, frozenMaximum, unclassifiedSoftFailures > 0);

            int videoCount = 0;
            for (int at = 0; at < classes.Length; at++)
                if (FindObligation(facts.Policy, EvidenceSourceKind.FailureVideo, classes[at]) != null)
                    videoCount++;

            //◆ O75: resource series is Required every run whatever the policy obligations say.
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
            return new CompletenessAssessment(Overall(built, facts.SourcesComplete, policyKnown), built, facts.SourcesComplete);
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

            //◆ Only a typed local Failed publication is finalization failure; a missing/damaged source is
            //◆ read-level unavailability (handled above), and a configured-copy fault is never inspected
            //◆ here, so it cannot erase a verified local result.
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
            //◆ A finalized pair read at a physical root that is not the one its own binding was persisted for is
            //◆  a portable copy being read without its origin. The origin appends its publication reports after
            //◆  the finalized boundary, so a copy taken at that boundary simply cannot carry them: their ABSENCE
            //◆  here states nothing about whether the origin has acknowledged publication. That is unestablished
            //◆  acceptance, not this copy's own outstanding work, and it is answered below only when no other
            //◆  duty is owed. A publication fact that IS recorded stays evidence at either location, so only a
            //◆  genuine absence qualifies; at the origin's own root an absence remains truthfully owed.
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

            //◆ Every other duty is satisfied and the only thing missing is the origin's own publication
            //◆  acknowledgement, which this copy cannot hold. Unknown, not Published: nothing here witnessed a
            //◆  verified publication, so none is claimed. The data this copy does carry stays fully readable --
            //◆  this answers only what is known about that acknowledgement.
            if (acceptanceUnestablished)
                return new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                    ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.AcceptanceUnknown, null,
                    facts.Completeness);

            return new Readiness(ReadinessKind.Published, ImmutableArray<PendingWorkReason>.Empty,
                ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, facts.Completeness);
        }

        //◆ Whether this read was served from a physical root other than the one its own binding was persisted
        //◆  for. Both sides are canonical: the read root reaches this unit as the startup path port's own
        //◆  CanonicalPath, and a copied prefix keeps the original Binding because each stream's head frame still
        //◆  states the origin it was written for -- which the record authenticates on exactly that root before
        //◆  any of these facts exist. So this compares two established identities, never a folder name, a
        //◆  request field or a caller's claim. Case is folded as the filesystem folds it, matching the same
        //◆  root-distinctness comparison startup already applies to these configured roots.
        //◇ Unknown either way is not away from the origin: an unsupplied read root or an unbound activation
        //◇ leaves every existing answer exactly as it was.
        private static bool ReadAwayFromOrigin(ReadinessFacts facts)
        {
            if (facts.ReadRoot == null || string.IsNullOrEmpty(facts.ReadRoot.Identity)) return false;
            if (facts.Activation == null || facts.Activation.Binding == null
                || facts.Activation.Binding.Root == null
                || string.IsNullOrEmpty(facts.Activation.Binding.Root.Identity)) return false;
            return !SameOrigin(facts.ReadRoot.Identity, facts.Activation.Binding.Root.Identity);
        }

        //◆ Canonical roots compare ordinally without case, ignoring trailing directory separators.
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
            //◆ Evidence missing beside a positively Absent Commands is not a located execution's own missing
            //◆  prefix: it is the SAME one producer fact (ReviewRetrieval.Standing mirrors sources.Status/Fault
            //◆  into both streams when no fold ran) restating that the whole execution was never found. That
            //◆  case is Derive's own CommandsStatus == Absent -> NotLocated, reached only when this branch does
            //◆  not intercept it first. A genuinely located Commands prefix (any other CommandsStatus) with its
            //◆  own missing or absent Evidence prefix is unaffected and still answers ExpectedRecordMissing.
            if (facts.CommandsStatus != RecordReadStatus.Absent
                && (facts.EvidenceStatus == RecordReadStatus.Absent || facts.EvidenceFault == RecordFault.Missing))
                return ReadinessUnavailable.ExpectedRecordMissing;
            if (facts.CommandsFault == RecordFault.Unestablished || facts.EvidenceFault == RecordFault.Unestablished)
                return ReadinessUnavailable.AcceptanceUnknown;
            if (facts.Activation != null && facts.Activation.Policy != null
                && facts.Activation.Policy.Kind != FrozenPolicyKind.Resolved)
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
            standing = FoldGaps(gaps, EvidenceSourceKind.ResourceSeries, null, EvidenceRequirement.Required, standing);
            return new CoverageItem(EvidenceSourceKind.ResourceSeries, null, null, samples,
                samples == 0 ? 1 : (long?)null, null, samples == null ? 1 : (long?)null,
                EvidenceRequirement.Required, standing, null);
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

        //◆ A per-run obligation's expected collection spans every command row and, as at most one further
        //◆ execution-wide observer contribution, the unassigned diagnostic series; empty Commands can never
        //◆ erase a required global collection loss.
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

        //◆ One execution-wide observer contribution, not one per persisted batch: null is no applicable row at
        //◆ all (no contribution); false is applicable but not clean; true is applicable and clean. A
        //◆ NotApplicable row never participates and never erases an applicable row's own loss. Historical
        //◆ Interrupted/NotCollected is a permanent deficit despite later reattachment; the cumulative counters
        //◆ and the current acting gauge both come only from the actually latest applicable row by its own
        //◆ EvidenceSequence, never summed. A non-positive sequence, a negative counter or a tied latest
        //◆ sequence is an unsupported, contradictory input, disclosed conservatively as not clean.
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
            standing = FoldGaps(facts.Gaps, EvidenceSourceKind.LifecycleObservations, null, obligation.Requirement, standing);
            return new CoverageItem(EvidenceSourceKind.LifecycleObservations, null, null, present, null, null, null,
                obligation.Requirement, standing, null);
        }

        //◆ Expected comes from this class's actual qualifying commands, lifecycle facts and original
        //◆ evidence-loss Gaps, each matched to a recorded window only through a reference that window actually
        //◆ records -- a CommandReference or a LifecycleFact.Identity, compared only against its own kind. A
        //◆ window with no qualifying cause (an undiscovered input shape) still counts on its own, exactly as
        //◆ before. One event's own recorded window never satisfies a distinct event's own absent one, and no
        //◆ cause is ever invented or guessed into a window it was not actually matched to.
        private static CoverageItem FailureVideoItem(CompletenessFacts facts, EvidenceObligation obligation,
            TriggerClass triggerClass, bool captureClosed, int? frozenMaximum, long unclassifiedSoftFailures)
        {
            string[] commandCauses = VideoCommandCauseIdentities(facts, triggerClass, frozenMaximum);
            LifecycleFact[] lifecycleCauses = VideoLifecycleCauses(facts, triggerClass);
            WindowCoverage[] pool = VideoWindowPool(facts.Windows, triggerClass);
            bool[] claimed = new bool[pool.Length];
            long expected = 0, present = 0, missing = 0, pendingCount = 0, unknownCount = 0;

            //◆ Each matched window's own standing is folded into exactly one of the four counters below; the
            //◆ match sites share this same four-way split rather than a mutable accumulator helper.
            CoverageStanding[] matched = new CoverageStanding[commandCauses.Length + lifecycleCauses.Length + pool.Length];
            int outcomes = 0;
            //◆ A command or Gap cause names its own actual CommandReference, matched only against a window's own
            //◆ Command. This namespace is never compared against a lifecycle identity, so two different events
            //◆ that happen to share a literal id string can never satisfy each other.
            for (int c = 0; c < commandCauses.Length; c++)
            {
                if (commandCauses[c] == null) continue;
                int at = UnclaimedByCommand(pool, claimed, commandCauses[c]);
                expected++;
                if (at < 0) { matched[outcomes++] = captureClosed ? CoverageStanding.Missing : CoverageStanding.Pending; continue; }
                claimed[at] = true;
                matched[outcomes++] = WindowTally(pool[at], facts.Gaps, facts.JobProgress, facts.Finalized);
            }
            //◆ A lifecycle cause is matched first by its own already-owned LifecycleFact.Identity against a
            //◆ window's recorded LifecycleFactIdentity -- the one established link for footage belonging to no
            //◆ command. Each comparison stays inside its own namespace.
            //◆ When that cause also carries a command association, a window recording that same actual
            //◆ CommandReference still matches, but only while recording no cause of its own: a window that
            //◆ positively names another event has already said whose footage it is, and a shared command is not
            //◆ grounds to take it. So the command route serves the window shape that predates the reference and
            //◆ cannot contradict, never a referenced window of a different event.
            //◆ A cause whose own reference no window carries is this run's own absent footage: after closure it
            //◆ is Missing rather than borrowed by class, time or coarse command association.
            //◆ A still-unclaimed window that records no reference at all is the one genuinely unestablished
            //◆ relation left: it is claimed so the leftover pass cannot double-count it, and reported Unknown
            //◆ rather than lending its own standing, which is the existing unattributed safety unchanged.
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
            //◆ A cause that established no reference of either kind claims any still-unclaimed window of this
            //◆ class so it is not double-counted below, but same class is not a causal link: whether that window
            //◆ is this cause's own footage is unestablished, so Unknown is the one honest answer and it never
            //◆ lends that window's own Complete/Missing/Pending standing.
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
                pendingCount, unknownCount, obligation.Requirement, standing, null);
        }

        //◆ A window's own unresolved selected-frame count or unestablished bounds never count as satisfied
        //◆ coverage, whatever a later merged job claims. Both bounds present is what establishment means here:
        //◆ SourceKnown on a derived bound says how it was obtained, not whether it was established, so a normal
        //◆ derived extent is not demoted. Whether a present extent is usable for a comparison is a separate
        //◆ judgment, made by the reach rule for its own comparison only.
        //◆ An observed source loss that reaches this window can only ever lower the answer its own job gives,
        //◆ and only to a standing this item's counters understand: the requirement scaling of a lost member
        //◆ stays with the item, as it already is for a counted shortfall.
        private static CoverageStanding WindowTally(WindowCoverage window, ImmutableArray<GapFact> gaps,
            ImmutableArray<JobProgress> progress, bool finalized)
        {
            if (window.SelectedFrames == null || window.From == null || window.To == null)
                return CoverageStanding.Unknown;
            CoverageStanding own = WindowJobStanding(window, progress, finalized);
            CoverageStanding reached = FrameLossReach(gaps, window.From, window.To);
            return Severity(reached) > Severity(own) ? reached : own;
        }

        //◆ What the actually observed evidence losses establish about one frame consumer whose own extent is
        //◆ [from, to]; Complete means none of them bears on it, so it never lowers that member's own answer.
        //◆ Reach IS the whole scope of a browser-frame loss: it names no member, and the obligation its
        //◆ producer happened to name first is an association, never a scope -- which is why such a loss is
        //◆ excluded from the obligation fold and answered only here, from its extent.
        private static CoverageStanding FrameLossReach(ImmutableArray<GapFact> gaps, ObservationTime from,
            ObservationTime to)
        {
            CoverageStanding standing = CoverageStanding.Complete;
            foreach (GapFact gap in gaps)
            {
                if (gap.Kind == GapKind.Withdrawn) continue;
                CoverageStanding fromGap;
                if (UnestablishedFrameLoss(gap)) fromGap = CoverageStanding.Unknown;
                else if (gap.Origin != EvidenceSourceKind.BrowserFrames) continue;
                //◆ An Unknown-kind loss's extent is its reports' receipt bracket, not an observed source
                //◆ envelope, so it places the loss nowhere and bears on every frame consumer.
                else if (gap.Kind == GapKind.Unknown) fromGap = CoverageStanding.Unknown;
                else fromGap = PlacedAgainst(gap.Extent, from, to, false);
                if (Severity(fromGap) > Severity(standing)) standing = fromGap;
            }
            return standing;
        }

        //◆ Where one known loss's observed envelope falls against a member's own span, bounded below by from
        //◆ (excluded when fromExcluded, which is a still's own selected frame) and above by to (always
        //◆ included). An endpoint inside that span is a sample this member really lost: Missing. An envelope
        //◆ that only surrounds it overlaps without placing any lost sample inside, and one whose coordinates
        //◆ cannot be compared is no better: both leave the relation unestablished, which is Unknown and never a
        //◆ known Missing. An envelope wholly outside the span does not bear on this member at all: Complete.
        //◆ Receipt ticks are compared, in the one producing clock domain all the readings share, and neither
        //◆ the span nor the envelope may end before it begins -- the same validity and domain rules the frame
        //◆ pool's own selection applies to these coordinates. A source tick is meaningful only where
        //◆ SourceKnown holds, so the two are never mixed, and no source time is invented for either side.
        //◆ An envelope wholly below the lower bound is outside the span whatever the upper bound turns out to
        //◆ be, so that one answer is established before any upper bound is required -- which is why an
        //◆ unestablished ending still cannot make an early loss look like a possible one.
        //◇ The envelope is the bracket of a cause's lost frames, never an exact missing interval, so no lost
        //◇ sample is ever derived from the span between its endpoints.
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

        //◆ What those same losses establish about the verification stills. A still's span is its own selected
        //◆ frame point, EXCLUDED, to its own command's recorded ending, included: the still was chosen from the
        //◆ frames of that span, so a sample lost inside it is a sample this still's own evidence came from,
        //◆ while the selected frame itself is the one it kept.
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

        //◆ The worst this one known envelope establishes over the stills it could have been selected from. No
        //◆ still at all leaves it Complete: there is no member for it to bear on.
        private static CoverageStanding WorstOverStills(MissingExtent extent, ImmutableArray<StillFact> stills,
            ImmutableArray<CommandCoverage> commands)
        {
            CoverageStanding standing = CoverageStanding.Complete;
            foreach (StillFact still in stills)
            {
                CoverageStanding placed = PlacedAgainst(extent,
                    still.Frame == null ? null : still.Frame.Represented, StillEnding(still, commands), true);
                if (Severity(placed) > Severity(standing)) standing = placed;
            }
            return standing;
        }

        //◆ The ending that closes this still's own span: the observation its OWN command actually recorded once
        //◆ it reached a Completed or Uncertain stage. An earlier stage, an unmatched command and an absent
        //◆ observation each establish no ending at all, which stays unestablished rather than becoming a
        //◆ guessed boundary -- an admission or a start is not an ending.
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

        //◆ A loss whose origin was never established and which is bound to no member of its own: a row read
        //◆ from a stream that recorded no origin, or the normalized disclosure of a refused one. Nothing can
        //◆ place it -- not its extent, because which source it was observed at is unknown, and not a member,
        //◆ because it names none -- so it leaves every frame consumer unestablished rather than any of them
        //◆ known Missing or certainly intact. A declared source that no frame consumer reads excludes it.
        //◇ The accepted cost is a false Unknown for some old unassigned rows, including a diagnostics row whose
        //◇ policy declared no obligation to carry. That is preferred to a false Complete, and the only
        //◇ alternative is classifying on the opaque Source text.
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

        //◆ A window naming this actual command that records no cause of its own, so it cannot be contradicting
        //◆ the caller: the shape produced before a window could carry its cause. One that does name an event is
        //◆ never offered, and no window already naming the caller's own cause can reach here, because the exact
        //◆ identity match runs first and would have taken it.
        private static int UnclaimedByCommandWithoutOwnCause(WindowCoverage[] pool, bool[] claimed, string identity)
        {
            for (int w = 0; w < pool.Length; w++)
                if (!claimed[w] && CommandIdentity(pool[w].Command) == identity
                    && Established(pool[w].LifecycleFactIdentity) == null)
                    return w;
            return -1;
        }

        //◆ A window that records no cause reference at all, so whether it is any particular cause's own footage
        //◆ is unestablished. One that does record another event's reference is never offered here.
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

        //◆ An empty reference string establishes nothing, exactly as an absent one does.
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

        //◆ One CommandReference-namespace entry per actual qualifying cause of this class that is owned by a
        //◆ command: a command's own classification result, or an original Missing/Unavailable/Truncated
        //◆ evidence-loss Gap naming the command it was observed against -- each mirroring ReviewRetrieval's own
        //◆ established classification over the same shared fact types, never a second guessed rule. Null means
        //◆ this row established no command association at all.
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

        //◆ The actual qualifying lifecycle facts of this class, kept as the facts they already are so the match
        //◆ reads their own Identity and their own Command directly: no key is minted, serialized or shared
        //◆ between the two namespaces.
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

        //◆ Mirrors ReviewRetrieval's ResultTriggerClass over the same qualifying fields: only an actual Failed
        //◆ or WaitExpired result with an established effective classification qualifies; Blocking blocks
        //◆ outright, ContinuationPermitted compares the actual soft count against the actual frozen maximum,
        //◆ and Neutral or an unrecorded classification is never guessed into a failure. A missing frozen
        //◆ maximum or soft count yields no default threshold: null here, disclosed separately by
        //◆ IsUnclassifiedSoftFailure, never silently assigned to either class.
        private static TriggerClass? CommandCause(CommandCoverage command, int? frozenMaximum)
        {
            if (command.Result == null) return null;
            if (command.Result.Value != ObjectiveResultKind.Failed && command.Result.Value != ObjectiveResultKind.WaitExpired)
                return null;
            if (command.Classification == EffectiveClassification.Blocking) return TriggerClass.BlockingFailure;
            if (command.Classification != EffectiveClassification.ContinuationPermitted) return null;
            if (frozenMaximum == null || command.SoftFailureCount == null) return null;
            return command.SoftFailureCount.Value > frozenMaximum.Value
                ? TriggerClass.ContinuationThreshold : TriggerClass.ContinuedFailure;
        }

        //◆ True exactly where CommandCause would otherwise name ContinuedFailure or ContinuationThreshold but
        //◆ the actual frozen maximum or actual soft count is unestablished, so neither class can be named.
        private static bool IsUnclassifiedSoftFailure(CommandCoverage command, int? frozenMaximum)
        {
            if (command.Result == null) return false;
            if (command.Result.Value != ObjectiveResultKind.Failed && command.Result.Value != ObjectiveResultKind.WaitExpired)
                return false;
            if (command.Classification != EffectiveClassification.ContinuationPermitted) return false;
            return frozenMaximum == null || command.SoftFailureCount == null;
        }

        private static long CountUnclassifiedSoftFailures(ImmutableArray<CommandCoverage> commands, int? frozenMaximum)
        {
            long count = 0;
            foreach (CommandCoverage command in commands)
                if (IsUnclassifiedSoftFailure(command, frozenMaximum)) count++;
            return count;
        }

        //◆ Mirrors ReviewRetrieval's LifecycleTriggerClass over the same shared LifecycleFact: a recorded
        //◆ deadline is the execution timeout; an original Runner/RuntimeHost/PageLifecycle/Chrome loss
        //◆ qualifies only when its own closure scope is None and its boundary/observation both confirm a real
        //◆ disconnection or process exit. Own closure, unknown/ambiguous/identity-only observations and an
        //◆ encoder or shared-worker exit never qualify, and nothing is inferred from timestamp order.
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

        //◆ Mirrors ReviewRetrieval's GapTriggerClass over the same shared GapFact: an original observed
        //◆ Missing, Unavailable or Truncated evidence loss qualifies EvidenceDegradation; Unknown and
        //◆ Withdrawn establish no original degradation. Only facts.Gaps -- actual appended observations -- is
        //◆ ever read here; a window's own derived Missing extent is never recursively treated as a second
        //◆ source gap.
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
            //◆ Irrecoverable is a definitive loss the instant it is recorded, not a shortfall waiting on
            //◆ capture to close.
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

        //◆ reached is what the source-loss reach rule separately established about this item's own members,
        //◆ which only ever lowers the counted answer; Complete is the ordinary "no loss bears on this item"
        //◆ input. A reached loss is a lost member, so it is scaled by this item's own Requirement exactly as
        //◆ its counted shortfall is: an optional promise degrades where a required one blocks.
        private static CoverageItem CountedItem(EvidenceSourceKind source, TriggerClass? triggerClass, long expected,
            long present, EvidenceRequirement requirement, ImmutableArray<GapFact> gaps, bool captureClosed,
            CoverageStanding reached = CoverageStanding.Complete)
        {
            long missing = expected - present;
            CoverageStanding standing = missing <= 0 ? CoverageStanding.Complete
                : !captureClosed ? CoverageStanding.Pending
                : requirement == EvidenceRequirement.Required ? CoverageStanding.Missing : CoverageStanding.Degraded;
            standing = FoldGaps(gaps, source, triggerClass, requirement, standing);
            CoverageStanding scaled = reached == CoverageStanding.Missing
                && requirement != EvidenceRequirement.Required ? CoverageStanding.Degraded : reached;
            if (Severity(scaled) > Severity(standing)) standing = scaled;
            return new CoverageItem(source, triggerClass, expected, present, missing > 0 ? missing : (long?)null,
                null, null, requirement, standing, null);
        }

        //◆ One shared rule folds a typed Obligation-matched Gap into any already-computed standing for every
        //◆ counted/resource/lifecycle item alike; the raw opaque GapFact.Source string is never parsed or
        //◆ classified here. A known loss (Missing/Truncated/Unavailable) only ever demotes, scaled by this item's
        //◆ own Requirement; an Unknown-kind loss carries unknown metadata, never a known Missing/Degraded; a
        //◆ Withdrawn gap is no longer a loss and leaves standing untouched.
        //◆ A loss the reach rule owns is excluded here before anything else: a browser-frame loss and an
        //◆ unplaceable unassigned one are scoped by extent and member across every frame consumer, so folding
        //◆ either into the one obligation it happens to name would both overstate that item and silently
        //◆ exempt the others.
        private static CoverageStanding FoldGaps(ImmutableArray<GapFact> gaps, EvidenceSourceKind source,
            TriggerClass? triggerClass, EvidenceRequirement requirement, CoverageStanding standing)
        {
            foreach (GapFact gap in gaps)
            {
                EvidenceObligation obligation = gap.Obligation;
                if (gap.Origin == EvidenceSourceKind.BrowserFrames || UnestablishedFrameLoss(gap))
                    continue;
                if (obligation == null || obligation.Source != source || obligation.TriggerClass != triggerClass
                    || gap.Kind == GapKind.Withdrawn)
                    continue;
                CoverageStanding fromGap = gap.Kind == GapKind.Unknown ? CoverageStanding.Unknown
                    : requirement == EvidenceRequirement.Required ? CoverageStanding.Missing : CoverageStanding.Degraded;
                if (Severity(fromGap) > Severity(standing))
                    standing = fromGap;
            }
            return standing;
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

        //◆ A fixed slot per known TriggerClass value avoids a mutable set/list for this Computation marker.
        //◆ Discovery includes every actual qualifying cause, not only an existing recorded window: a required
        //◆ class with a qualifying failure and no appended window must still be discovered, or it is silently
        //◆ never assessed at all. An unestablished soft-failure classification force-discovers BOTH candidate
        //◆ classes, because which one it belongs to is exactly what is unknown.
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
            //◆ An unresolved policy means true coverage is unknown, not that nothing was owed: it reports Owed,
            //◆ never an invented Complete, whatever the individually-computed items happen to show.
            if (anyPending || sourcesComplete != true || !policyKnown)
                return EvidenceCompleteness.Owed;
            return EvidenceCompleteness.Complete;
        }
    }
}
