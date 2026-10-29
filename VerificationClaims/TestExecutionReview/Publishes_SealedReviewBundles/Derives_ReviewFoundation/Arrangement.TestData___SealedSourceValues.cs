// ◆ Closed sealed-source values for the projection cases: sealed execution facts, inventory entries, jobs, triggers, gaps
//   and the manifest that holds them. Each builder takes the facts a case distinguishes and fixes the rest.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    // [Constraint] values are shaped the way the seal hands them over: commands numbered by sequence with AdmissionId
    //   "adm-<n>", every item and fact keyed by its own id, and a manifest digest that is deliberately not the digest of
    //   any content (a projection must carry it, never recompute it).
    internal static class SealedSourceValues
    {
        internal const string ExecutionId = "exec-7";
        internal const string ManifestDigest = "digest-as-sealed-0007";
        internal const string Domain = "boot-3";

        internal static ObservationTime At(long sourceTick, long receiptTick, string domain = Domain)
        {
            return new ObservationTime(domain, true, sourceTick, receiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(10));
        }

        internal static ObservationTime ReceivedOnly(long receiptTick, DateTimeOffset utcBefore, DateTimeOffset utcAfter)
        {
            return new ObservationTime(Domain, false, 0, receiptTick, Disposition.Observed, utcBefore, utcAfter, TimeShape.Interval, TimeSpan.FromTicks(10));
        }

        internal static CommandReference Reference(int sequence) { return new CommandReference(ExecutionId, "adm-" + sequence, sequence); }

        internal static ObservedSession Session(string id, int occurrence) { return new ObservedSession(id, occurrence); }

        internal static CommandFact Command(int sequence, long admissionRevision, long resultRevision, ObjectiveResultKind result = ObjectiveResultKind.Succeeded,
            CommandStage stage = CommandStage.Completed, UncertaintyKind uncertainty = UncertaintyKind.None)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + sequence, sequence, CommandIntent.Navigate, "open", "page-" + sequence, null, "session-a", "input-digest", WaitIntent.NotAWait, null, ImmutableArray<string>.Empty, null, TimeSpan.FromSeconds(30), "default", BrowserReadSelection.None);
            var admission = new CommandAdmission(Reference(sequence), meaning, EffectiveClassification.ContinuationPermitted, At(sequence * 100, sequence * 100 + 3), admissionRevision);
            ObjectiveResult objective = stage == CommandStage.Completed || stage == CommandStage.Uncertain
                ? new ObjectiveResult(result, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, At(sequence * 100 + 1, sequence * 100 + 4), true, stage == CommandStage.Completed, TimeSpan.FromSeconds(1), At(sequence * 100 + 50, sequence * 100 + 53)))
                : null;
            return new CommandFact(admission, stage, null, objective, uncertainty, null, ContinuationKind.Continue, 0, resultRevision);
        }

        internal static LifecycleFact Lifecycle(string identity, LifecycleFactKind kind, long revision, ObservationTime observed, BoundaryKind boundary = BoundaryKind.None,
            BoundaryObservationKind observation = BoundaryObservationKind.None, CommandReference command = null, ObservedSession session = null,
            OwnClosureScope closureScope = OwnClosureScope.None, ObservedSession closureTarget = null, ObservationTime ownClosureBegan = null, ObservationTime source = null)
        {
            return new LifecycleFact(identity, kind, boundary, observation, ObservedEffect.None, TerminalDeliveryStanding.None, null, null, command, observed, source, ownClosureBegan, closureScope, closureTarget, session, null, revision);
        }

        internal static TerminalSnapshot Terminal(TerminalOutcome outcome, BasisKind basisKind, string basisFactId, long revision)
        {
            return new TerminalSnapshot("terminal-" + outcome, outcome, 0, revision, At(9000, 9003), new TerminalBasis(basisKind, basisFactId));
        }

        internal static SealedExecution Execution(TerminalSnapshot terminal, ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events, ExternalReferences references = null)
        {
            return new SealedExecution(new LegacySealedExecutionHeader(40, references ?? new ExternalReferences("run-12", "test-page-3", "attempt-2"), terminal));
        }

        internal static FrozenPolicyResolution ResolvedPolicy()
        {
            var terms = new PolicyTerms("1", ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)), null, null, null);
            return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-digest", terms, InvalidSettingsReason.None);
        }

        internal static FrozenPolicyResolution FailedPolicy(FrozenPolicyKind kind, InvalidSettingsReason reason = InvalidSettingsReason.None)
        {
            return new FrozenPolicyResolution(kind, kind == FrozenPolicyKind.Unavailable ? null : "settings-digest", null, reason);
        }

        internal static EvidenceReference Item(string itemId, long length = 10)
        {
            return new EvidenceReference(ExecutionId, itemId, 7, "generation-1", length, "sha-" + itemId);
        }

        internal static ProducerRef Producer(EvidenceSourceKind source, long generation = 1)
        {
            return new ProducerRef(ExecutionId, "producer-" + source, source, generation);
        }

        internal static SourceOccurrence Occurrence(string occurrenceId, ObservationTime captured, bool held = false, ObservedSession session = null)
        {
            return new SourceOccurrence(occurrenceId, session, captured, held, new ContentBinding(10, "sha-" + occurrenceId));
        }

        internal static ItemUse Use(ItemRole role, int commandSequence, string windowId = null, EvidenceRequirement requirement = EvidenceRequirement.Required, TriggerClass? triggerClass = null)
        {
            return new ItemUse(role, requirement, Reference(commandSequence), windowId, triggerClass);
        }

        internal static ManifestEntry Entry(string itemId, EvidenceSourceKind source, SealedPayload payload, bool reviewCopy, ObservationTime captured, params ItemUse[] uses)
        {
            var item = Item(itemId);
            return new ManifestEntry(item, Producer(source), Occurrence("occ-" + itemId, captured),
                new ItemUseSummary(item, ItemUseSetStanding.Present, uses.Length, null, null), payload, reviewCopy);
        }

        internal static EvidenceGap Gap(string gapId, GapKind kind, EvidenceSourceKind source, EvidenceRequirement requirement, ObservationTime from, ObservationTime to, EvidenceRequirement? obligationRequirement = null)
        {
            return new EvidenceGap(gapId, new EvidenceObligation(source, obligationRequirement ?? requirement, null), requirement, kind, "stage", from, to, "diagnostics");
        }

        internal static JobRef JobReference(string jobId, string triggerId) { return new JobRef(ExecutionId, jobId, triggerId, 12); }

        internal static SealedJob Job(string jobId, string triggerId, JobDisposition disposition, EvidenceReference verifiedOutput, JobFailure failure, params JobWindow[] windows)
        {
            return new SealedJob(JobReference(jobId, triggerId), Producer(EvidenceSourceKind.FailureVideo), TriggerClass.BlockingFailure, disposition, verifiedOutput, failure, ImmutableArray.Create(windows), Attempts());
        }

        // [Constraint] a nontrivial bounded summary whose every field differs: distinct counts, a latest Open attempt
        //   with no finding, and a different last found-unclosed one whose FoundAt is present.
        internal static AttemptSummary Attempts()
        {
            return new AttemptSummary(3, 2, 1,
                new AttemptFact(3, "attempt-3", 4242, new DateTimeOffset(2026, 10, 27, 22, 12, 35, 396, TimeSpan.Zero), At(71, 710), AttemptState.Open, null),
                new AttemptFact(2, "attempt-2", 1717, new DateTimeOffset(2026, 10, 27, 21, 1, 2, 3, TimeSpan.FromHours(2)), At(72, 720), AttemptState.FoundUnclosed, At(73, 730)));
        }

        internal static JobWindow Window(string windowId, ObservationTime from, ObservationTime to, bool clamped, ImmutableArray<JobFrame> frames, ImmutableArray<EvidenceGap> missing)
        {
            return new JobWindow(windowId, from, to, clamped, frames, missing);
        }

        internal static TriggerFact Trigger(string triggerId, TriggerSourceKind sourceKind, string sourceId, int commandSequence, bool terminal, ImmutableArray<JobRef> jobs, string footageGapId)
        {
            return new TriggerFact(triggerId, TriggerClass.BlockingFailure, new TriggerSource(sourceKind, sourceId), Reference(commandSequence), At(500, 503), ContinuationKind.Stop, terminal, EvidenceRequirement.Required, jobs, footageGapId, null);
        }

        internal static SourceManifest Source(SealedExecution execution, ImmutableArray<ManifestEntry> entries, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers,
            FrozenPolicyResolution policy, Completeness completeness, ImmutableArray<EvidenceGap> gaps, string digest = ManifestDigest)
        {
            var binding = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("source"), ExecutionId, "activation");
            return new SourceManifest(new SealedSourceReference(binding, digest, 41, 6),
                new SealedSourceCounts(null, null, entries.IsDefault ? (long?)null : entries.Length,
                    jobs.IsDefault ? (long?)null : jobs.Length, triggers.IsDefault ? (long?)null : triggers.Length,
                    gaps.IsDefault ? (long?)null : gaps.Length), policy, new SampleSeriesReference(120, "series-chain-digest", 33), completeness, execution);
        }

        internal static SourceManifest Sealed(TerminalOutcome outcome, ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events)
        {
            return Source(Execution(Terminal(outcome, BasisKind.Lifecycle, "normal-end", 40), commands, events), ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty,
                ImmutableArray<TriggerFact>.Empty, ResolvedPolicy(), Completeness.Complete, ImmutableArray<EvidenceGap>.Empty);
        }
    }
}
