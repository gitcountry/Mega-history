//◆ Compact recorded coverage facts and pure completeness answers; no frame catalogue or finalized-state dependency.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum CoverageStanding { Complete, Pending, Missing, Unknown, Degraded }

    public sealed class CommandCoverage
    {
        public CommandCoverage(
            CommandReference command,
            CommandIntent intent,
            WaitIntent waitIntent,
            EffectiveClassification classification,
            CommandStage stage,
            UncertaintyKind uncertainty,
            ObjectiveResultKind? result,
            ContinuationKind? continuation,
            int? softFailureCount,
            DiagnosticsCollection diagnostics,
            ObservationTime observed)
        {
            Command = command;
            Intent = intent;
            WaitIntent = waitIntent;
            Classification = classification;
            Stage = stage;
            Uncertainty = uncertainty;
            Result = result;
            Continuation = continuation;
            SoftFailureCount = softFailureCount;
            Diagnostics = diagnostics;
            Observed = observed;
        }
        public CommandReference Command { get; }
        public CommandIntent Intent { get; }
        public WaitIntent WaitIntent { get; }
        public EffectiveClassification Classification { get; }
        public CommandStage Stage { get; }
        public UncertaintyKind Uncertainty { get; }
        public ObjectiveResultKind? Result { get; }
        public ContinuationKind? Continuation { get; }
        public int? SoftFailureCount { get; }
        public DiagnosticsCollection Diagnostics { get; }
        public ObservationTime Observed { get; }
    }
    public sealed class WindowCoverage
    {
        public WindowCoverage(
            string windowId,
            CommandReference command,
            EvidenceObligation obligation,
            long? selectedFrames,
            ObservationTime from,
            ObservationTime to,
            ImmutableArray<string> jobIds,
            string lifecycleFactIdentity = null)
        {
            WindowId = windowId;
            Command = command;
            Obligation = obligation;
            SelectedFrames = selectedFrames;
            From = from;
            To = to;
            JobIds = jobIds;
            LifecycleFactIdentity = lifecycleFactIdentity;
        }
        public string WindowId { get; }
        public CommandReference Command { get; }
        public EvidenceObligation Obligation { get; }
        public long? SelectedFrames { get; }
        //◆ This window's recorded derived bounds, carried from WindowFact exactly as its producer recorded them,
        //◆  so a consumer can compare an interval against them. Either being null is honestly unestablished.
        //◆ These are derived bounds: SourceKnown on them is a property of how the bound was obtained and is not
        //◆  establishment, so neither producer nor consumer may read a false SourceKnown as missing timing.
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public ImmutableArray<string> JobIds { get; }
        //◆ The already-owned LifecycleFact.Identity this window's recorded cause was observed as, carried from
        //◆ WindowFact unchanged, for a boundary window that belongs to no command. Null is honestly
        //◆ unestablished and never means a match; a command window keeps its own Command instead.
        public string LifecycleFactIdentity { get; }
    }
    public sealed class UnassignedDiagnosticCoverage
    {
        //◆ Dropped/DroppedBytes/CountsExact/CallbacksActing are this row's own observer-wide scalars at the
        //◆  reading it was recorded with, per ROOT-DIAGNOSTIC-COVERAGE-RULING30; EvidenceSequence is that same
        //◆  row's own persisted Evidence sequence, never a newly authored ordinal, so a caller can find the
        //◆  actually latest row without trusting array position.
        public UnassignedDiagnosticCoverage(ObservedSession session, ObservationTime observed,
            DiagnosticsCollection collection, long? recordedDiagnostics, long dropped, long droppedBytes,
            bool countsExact, int callbacksActing, long evidenceSequence)
        {
            Session = session;
            Observed = observed;
            Collection = collection;
            RecordedDiagnostics = recordedDiagnostics;
            Dropped = dropped;
            DroppedBytes = droppedBytes;
            CountsExact = countsExact;
            CallbacksActing = callbacksActing;
            EvidenceSequence = evidenceSequence;
        }
        public ObservedSession Session { get; }
        public ObservationTime Observed { get; }
        public DiagnosticsCollection Collection { get; }
        public long? RecordedDiagnostics { get; }
        public long Dropped { get; }
        public long DroppedBytes { get; }
        public bool CountsExact { get; }
        public int CallbacksActing { get; }
        public long EvidenceSequence { get; }
    }
    public sealed class CompletenessFacts
    {
        public CompletenessFacts(
            FrozenPolicyResolution policy,
            ImmutableArray<CommandCoverage> commands,
            ImmutableArray<LifecycleFact> lifecycle,
            ImmutableArray<UnassignedDiagnosticCoverage> unassignedDiagnostics,
            ImmutableArray<WindowCoverage> windows,
            ImmutableArray<StillFact> stills,
            ImmutableArray<VideoJob> jobs,
            ImmutableArray<JobProgress> jobProgress,
            ImmutableArray<QualifiedArtifact> artifacts,
            ImmutableArray<GapFact> gaps,
            long? resourceSamples,
            bool? captureClosed,
            bool? sourcesComplete,
            ObservedEffect cleanup,
            int? frozenSoftFailureMaximum, bool finalized)
        {
            Policy = policy;
            Commands = commands;
            Lifecycle = lifecycle;
            UnassignedDiagnostics = unassignedDiagnostics;
            Windows = windows;
            Stills = stills;
            Jobs = jobs;
            JobProgress = jobProgress;
            Artifacts = artifacts;
            Gaps = gaps;
            ResourceSamples = resourceSamples;
            CaptureClosed = captureClosed;
            SourcesComplete = sourcesComplete;
            Cleanup = cleanup;
            FrozenSoftFailureMaximum = frozenSoftFailureMaximum;
            Finalized = finalized;
        }
        public FrozenPolicyResolution Policy { get; }
        public ImmutableArray<CommandCoverage> Commands { get; }
        public ImmutableArray<LifecycleFact> Lifecycle { get; }
        public ImmutableArray<UnassignedDiagnosticCoverage> UnassignedDiagnostics { get; }
        public ImmutableArray<WindowCoverage> Windows { get; }
        public ImmutableArray<StillFact> Stills { get; }
        public ImmutableArray<VideoJob> Jobs { get; }
        public ImmutableArray<JobProgress> JobProgress { get; }
        public ImmutableArray<QualifiedArtifact> Artifacts { get; }
        public ImmutableArray<GapFact> Gaps { get; }
        public long? ResourceSamples { get; }
        public bool? CaptureClosed { get; }
        public bool? SourcesComplete { get; }
        public bool Finalized { get; }
        public ObservedEffect Cleanup { get; }
        //◆ The actual frozen per-run soft-failure allowance, carried from the activation that already holds
        //◆ it; null is unknown and never an invented default threshold. Needed to tell a ContinuationPermitted
        //◆ failure's ContinuedFailure from its ContinuationThreshold class, exactly as the reader already does.
        public int? FrozenSoftFailureMaximum { get; }
    }
    //◆ One aggregate per frozen source/class/requirement, plus mandatory resources; no per-command overview carrier.
    public sealed class CoverageItem
    {
        public CoverageItem(
            EvidenceSourceKind source,
            TriggerClass? triggerClass,
            long? expected,
            long? present,
            long? missing,
            long? pending,
            long? unknown,
            Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement requirement,
            CoverageStanding standing,
            string reason)
        {
            Source = source;
            TriggerClass = triggerClass;
            Expected = expected;
            Present = present;
            Missing = missing;
            Pending = pending;
            Unknown = unknown;
            Requirement = requirement;
            Standing = standing;
            Reason = reason;
        }
        public EvidenceSourceKind Source { get; }
        public TriggerClass? TriggerClass { get; }
        public long? Expected { get; }
        public long? Present { get; }
        public long? Missing { get; }
        public long? Pending { get; }
        public long? Unknown { get; }
        public Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceRequirement Requirement { get; }
        public CoverageStanding Standing { get; }
        public string Reason { get; }
    }
    public sealed class CompletenessAssessment
    {
        public CompletenessAssessment(
            EvidenceCompleteness completeness,
            ImmutableArray<CoverageItem> items,
            bool? established)
        {
            Completeness = completeness;
            Items = items;
            Established = established;
        }
        public EvidenceCompleteness Completeness { get; }
        public ImmutableArray<CoverageItem> Items { get; }
        public bool? Established { get; }
    }
}
