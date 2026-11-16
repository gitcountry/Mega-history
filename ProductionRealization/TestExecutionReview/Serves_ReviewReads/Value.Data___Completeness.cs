//◆ Scope: Carry compact coverage facts and pure answers without a frame catalogue or finalized-state dependency.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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
            : this(windowId, command, obligation, selectedFrames, from, to, jobIds, lifecycleFactIdentity,
                default(ImmutableArray<MissingExtent>))
        {
        }

        public WindowCoverage(
            string windowId,
            CommandReference command,
            EvidenceObligation obligation,
            long? selectedFrames,
            ObservationTime from,
            ObservationTime to,
            ImmutableArray<string> jobIds,
            string lifecycleFactIdentity,
            ImmutableArray<MissingExtent> missing)
        {
            WindowId = windowId;
            Command = command;
            Obligation = obligation;
            SelectedFrames = selectedFrames;
            From = from;
            To = to;
            JobIds = jobIds;
            LifecycleFactIdentity = lifecycleFactIdentity;
            Missing = missing;
        }
        public string WindowId { get; }
        public CommandReference Command { get; }
        public EvidenceObligation Obligation { get; }
        public long? SelectedFrames { get; }
        //◆ BoundInference:
        //◆   From:       From and To.
        //◆   Warrants:   These are the producer's recorded derived bounds. Null leaves a bound unestablished.
        //◆               SourceKnown says how the bound was obtained.
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public ImmutableArray<string> JobIds { get; }
        //◆ BoundInference:
        //◆   From:       LifecycleFactIdentity.
        //◆   Warrants:   It preserves the recorded lifecycle cause of a boundary window that belongs to no command.
        //◆               Null establishes no match. A command window keeps its own Command.
        public string LifecycleFactIdentity { get; }
        public ImmutableArray<MissingExtent> Missing { get; }
    }
    public sealed class UnassignedDiagnosticCoverage
    {
        //◆ BoundInference:
        //◆   From:       The observer-wide counts, exactness and acting gauge.
        //◆   Warrants:   Each belongs to this row's reading. EvidenceSequence is its persisted sequence and establishes
        //◆               order independently of array position.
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
            int? frozenSoftFailureMaximum, bool finalized, bool commandsReachedEnd = false)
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
            CommandsReachedEnd = commandsReachedEnd;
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
        //◆ BoundInference:
        //◆   From:       FrozenSoftFailureMaximum.
        //◆   Warrants:   This is the activation's frozen allowance for distinguishing continued failure from
        //◆               continuation threshold. Null leaves the allowance unknown.
        public int? FrozenSoftFailureMaximum { get; }
        public bool CommandsReachedEnd { get; }
    }
    //◆ Invariant:    The overview carries one aggregate per frozen source, class and requirement, with mandatory
    //◆               resources and no per-command carrier.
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
            bool? established,
            ImmutableArray<TriggerClass> failureVideoPolicyExclusions = default)
        {
            Completeness = completeness;
            Items = items;
            Established = established;
            FailureVideoPolicyExclusions = failureVideoPolicyExclusions;
        }
        public EvidenceCompleteness Completeness { get; }
        public ImmutableArray<CoverageItem> Items { get; }
        public bool? Established { get; }
        public ImmutableArray<TriggerClass> FailureVideoPolicyExclusions { get; }
    }
}
