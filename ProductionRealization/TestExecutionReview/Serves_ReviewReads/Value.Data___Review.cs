//◆ Scope:        Bounded source-bound review selection and the five semantic row groups.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum ReviewStatus { Found, Absent, Partial, Unavailable, Expired, Cancelled, Refused }
    public enum ReviewFault { None, Invalid, Changed, Missing, Corrupt, Incomplete, Capacity, IoFailure, Unknown }
    public enum ArtifactRole { VideoInput, AdmittedStill, VideoOutput }
    public enum ArtifactAvailability { Retained, Removed, Missing, Unavailable, Unqualified, Unknown }

    public sealed class ReviewSource
    {
        //◆ Meaning:
        //◆   From:       Commands and Evidence.
        //◆   Warrants:   The immutable selection bounds returned content, continuations and source checks.
        //◆ Meaning:
        //◆   From:       OperationalCommands.
        //◆   Warrants:   For a final selection, this is the current Commands prefix, which may extend past the stable
        //◆               boundary for operational facts. For a nonfinal selection, Commands already binds the current
        //◆               prefix and there is no separate bound.
        public ReviewSource(
            RecordPrefix commands,
            RecordPrefix evidence,
            bool final,
            RecordPrefix operationalCommands = null)
        {
            Commands = commands;
            Evidence = evidence;
            Final = final;
            OperationalCommands = operationalCommands;
        }
        public RecordPrefix Commands { get; }
        public RecordPrefix Evidence { get; }
        public bool Final { get; }
        public RecordPrefix OperationalCommands { get; }
    }
    public sealed class ReviewFilter
    {
        public ReviewFilter(
            long fromSequence,
            long toSequence,
            ImmutableArray<ArtifactRole> roles,
            bool gapsOnly,
            ObservationTime representedFrom,
            ObservationTime representedTo,
            ImmutableArray<ArtifactAvailability> availability,
            ImmutableArray<string> windowIds,
            ImmutableArray<string> triggerIds,
            ImmutableArray<string> sessionIds)
        {
            FromSequence = fromSequence;
            ToSequence = toSequence;
            Roles = roles;
            GapsOnly = gapsOnly;
            RepresentedFrom = representedFrom;
            RepresentedTo = representedTo;
            Availability = availability;
            WindowIds = windowIds;
            TriggerIds = triggerIds;
            SessionIds = sessionIds;
        }
        public long FromSequence { get; }
        public long ToSequence { get; }
        public ImmutableArray<ArtifactRole> Roles { get; }
        public bool GapsOnly { get; }
        public ObservationTime RepresentedFrom { get; }
        public ObservationTime RepresentedTo { get; }
        public ImmutableArray<ArtifactAvailability> Availability { get; }
        public ImmutableArray<string> WindowIds { get; }
        public ImmutableArray<string> TriggerIds { get; }
        public ImmutableArray<string> SessionIds { get; }
    }
    public sealed class OpenReviewRequest
    {
        public OpenReviewRequest(
            ExecutionBinding binding,
            MonotonicCut cut)
        {
            Binding = binding;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }
    public sealed class ReviewCounts
    {
        public ReviewCounts(
            long? timeline,
            long? index,
            long? jobs,
            long? triggers,
            long? gaps,
            long? failureItems)
        {
            Timeline = timeline;
            Index = index;
            Jobs = jobs;
            Triggers = triggers;
            Gaps = gaps;
            FailureItems = failureItems;
        }
        public long? Timeline { get; }
        public long? Index { get; }
        public long? Jobs { get; }
        public long? Triggers { get; }
        public long? Gaps { get; }
        public long? FailureItems { get; }
    }
    public sealed class ReviewOverview
    {
        public ReviewOverview(
            ActivationSnapshot activation,
            TerminalSnapshot terminal,
            CompletenessAssessment completeness,
            ReviewCounts counts,
            ReviewSource source,
            PublicationFact localPublication,
            PublicationFact configuredPublication)
        {
            Activation = activation;
            Terminal = terminal;
            Completeness = completeness;
            Counts = counts;
            Source = source;
            LocalPublication = localPublication;
            ConfiguredPublication = configuredPublication;
        }
        public ActivationSnapshot Activation { get; }
        public TerminalSnapshot Terminal { get; }
        public CompletenessAssessment Completeness { get; }
        public ReviewCounts Counts { get; }
        public ReviewSource Source { get; }
        public PublicationFact LocalPublication { get; }
        public PublicationFact ConfiguredPublication { get; }
    }
    public sealed class ReviewAnswer
    {
        public ReviewAnswer(
            ReviewStatus status,
            ReviewFault fault,
            string reason,
            Readiness readiness,
            ReviewOverview overview,
            ReviewFailureItemsPage failureItems,
            bool final)
        {
            Status = status;
            Fault = fault;
            Reason = reason;
            Readiness = readiness;
            Overview = overview;
            FailureItems = failureItems;
            Final = final;
        }
        public ReviewStatus Status { get; }
        public ReviewFault Fault { get; }
        public string Reason { get; }
        public Readiness Readiness { get; }
        public ReviewOverview Overview { get; }
        public ReviewFailureItemsPage FailureItems { get; }
        public bool Final { get; }
    }
    public sealed class ReadReviewRequest
    {
        public ReadReviewRequest(
            ExecutionBinding binding,
            ReviewFilter filter,
            int maximumItems,
            long maximumBytes,
            string after,
            MonotonicCut cut)
        {
            Binding = binding;
            Filter = filter;
            MaximumItems = maximumItems;
            MaximumBytes = maximumBytes;
            After = after;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        public ReviewFilter Filter { get; }
        public int MaximumItems { get; }
        public long MaximumBytes { get; }
        public string After { get; }
        public MonotonicCut Cut { get; }
    }
    //◆ Meaning:
    //◆   From:       TimelineEntry.Stream and Position.
    //◆   Warrants:   Together they address one original row. Commands holds admission, issuance, result, uncertainty
    //◆               and lifecycle rows. Evidence holds session diagnostics. The streams can share the same numeric
    //◆               position.
    //◆   Excludes:   A cross-stream address from Position alone.
    public sealed class TimelineEntry
    {
        public TimelineEntry(
            long position,
            RecordStream stream,
            CommandFact command,
            LifecycleFact lifecycle,
            TerminalSnapshot terminal,
            UnassignedDiagnostics diagnostics)
        {
            Position = position;
            Stream = stream;
            Command = command;
            Lifecycle = lifecycle;
            Terminal = terminal;
            Diagnostics = diagnostics;
        }
        public long Position { get; }
        public RecordStream Stream { get; }
        public CommandFact Command { get; }
        public LifecycleFact Lifecycle { get; }
        public TerminalSnapshot Terminal { get; }
        public UnassignedDiagnostics Diagnostics { get; }
    }
    public sealed class IndexEntry
    {
        public IndexEntry(
            ArtifactRole role,
            string identity,
            QualifiedArtifact artifact,
            FrameReference rawFrame,
            ArtifactAvailability availability,
            ImmutableArray<CommandReference> commands,
            ImmutableArray<string> windowIds,
            ImmutableArray<string> jobIds,
            ImmutableArray<string> triggerIds)
        {
            Role = role;
            Identity = identity;
            Artifact = artifact;
            RawFrame = rawFrame;
            Availability = availability;
            Commands = commands;
            WindowIds = windowIds;
            JobIds = jobIds;
            TriggerIds = triggerIds;
        }
        public ArtifactRole Role { get; }
        public string Identity { get; }
        public QualifiedArtifact Artifact { get; }
        public FrameReference RawFrame { get; }
        public ArtifactAvailability Availability { get; }
        public ImmutableArray<CommandReference> Commands { get; }
        public ImmutableArray<string> WindowIds { get; }
        public ImmutableArray<string> JobIds { get; }
        public ImmutableArray<string> TriggerIds { get; }
    }
    public sealed class TriggerFact
    {
        public TriggerFact(
            string identity,
            TriggerClass triggerClass,
            CommandReference command,
            string lifecycleIdentity,
            ObservationTime observed,
            ImmutableArray<string> windowIds,
            ImmutableArray<string> jobIds,
            ImmutableArray<string> gapIds)
        {
            Identity = identity;
            Class = triggerClass;
            Command = command;
            LifecycleIdentity = lifecycleIdentity;
            Observed = observed;
            WindowIds = windowIds;
            JobIds = jobIds;
            GapIds = gapIds;
        }
        public string Identity { get; }
        public TriggerClass Class { get; }
        public CommandReference Command { get; }
        public string LifecycleIdentity { get; }
        public ObservationTime Observed { get; }
        public ImmutableArray<string> WindowIds { get; }
        public ImmutableArray<string> JobIds { get; }
        public ImmutableArray<string> GapIds { get; }
    }
    public sealed class JobEntry
    {
        public JobEntry(
            VideoJob job,
            JobProgress progress)
        {
            Job = job;
            Progress = progress;
        }
        public VideoJob Job { get; }
        public JobProgress Progress { get; }
    }
    public sealed class ReviewSlice
    {
        public ReviewSlice(
            ReviewStatus status,
            ReviewFault fault,
            string reason,
            ReviewSource source,
            ReviewFilter applied,
            ImmutableArray<TimelineEntry> timeline,
            ImmutableArray<IndexEntry> index,
            ImmutableArray<JobEntry> jobs,
            ImmutableArray<TriggerFact> triggers,
            ImmutableArray<GapFact> gaps,
            long unknownExcluded,
            string after)
        {
            Status = status;
            Fault = fault;
            Reason = reason;
            Source = source;
            Applied = applied;
            Timeline = timeline;
            Index = index;
            Jobs = jobs;
            Triggers = triggers;
            Gaps = gaps;
            UnknownExcluded = unknownExcluded;
            After = after;
        }
        public ReviewStatus Status { get; }
        public ReviewFault Fault { get; }
        public string Reason { get; }
        public ReviewSource Source { get; }
        public ReviewFilter Applied { get; }
        public ImmutableArray<TimelineEntry> Timeline { get; }
        public ImmutableArray<IndexEntry> Index { get; }
        public ImmutableArray<JobEntry> Jobs { get; }
        public ImmutableArray<TriggerFact> Triggers { get; }
        public ImmutableArray<GapFact> Gaps { get; }
        public long UnknownExcluded { get; }
        public string After { get; }
    }
}
