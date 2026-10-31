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
            long? missingFrames,
            bool? timingEstablished,
            ImmutableArray<string> jobIds)
        {
            WindowId = windowId;
            Command = command;
            Obligation = obligation;
            SelectedFrames = selectedFrames;
            MissingFrames = missingFrames;
            TimingEstablished = timingEstablished;
            JobIds = jobIds;
        }
        public string WindowId { get; }
        public CommandReference Command { get; }
        public EvidenceObligation Obligation { get; }
        public long? SelectedFrames { get; }
        public long? MissingFrames { get; }
        public bool? TimingEstablished { get; }
        public ImmutableArray<string> JobIds { get; }
    }
    public sealed class UnassignedDiagnosticCoverage
    {
        public UnassignedDiagnosticCoverage(ObservedSession session, ObservationTime observed,
            DiagnosticsCollection collection, long? recordedDiagnostics)
        { Session = session; Observed = observed; Collection = collection; RecordedDiagnostics = recordedDiagnostics; }
        public ObservedSession Session { get; }
        public ObservationTime Observed { get; }
        public DiagnosticsCollection Collection { get; }
        public long? RecordedDiagnostics { get; }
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
            ObservedEffect cleanup)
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
        public ObservedEffect Cleanup { get; }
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
