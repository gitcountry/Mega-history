//◆ Bounded source-bound review selection and the five semantic row groups.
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
    public enum ReviewStatus { Found, Absent, Partial, Unavailable, Expired, Cancelled, Refused }
    public enum ReviewFault { None, Invalid, Changed, Missing, Corrupt, Incomplete, Capacity, IoFailure, Unknown }
    public enum ArtifactRole { VideoInput, AdmittedStill, VideoOutput }
    public enum ArtifactAvailability { Retained, Removed, Missing, Unavailable, Unqualified, Unknown }

    public sealed class ReviewSource
    {
        //◆ Commands and Evidence are the stable selection every returned claim, every continuation and every
        //◆  source check binds; they never move once chosen. OperationalCommands is the same record's own CURRENT
        //◆  Commands prefix as read in that same answer, carried beside the stable pair rather than replacing it.
        //◆  It is wider than Commands exactly when a finalized record already carries an operational tail, since
        //◆  Handoff, Finalized and Publication are the only rows a closed recording still admits. Null means this
        //◆  selection has no separate operational bound -- a nonfinal view already binds the current prefix -- and
        //◆  is read as Commands by its one consumer. Null is rendered, never suppressed by comparing the two.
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
    //◆ One timeline row's own recorded position, in the exact stream that position is counted in: Commands for
    //◆  an admission/issuance/result/uncertainty/lifecycle row, Evidence for a session diagnostics row. Position
    //◆  alone is never a cross-stream address — each stream keeps its own independent sequence space starting
    //◆  from the same zero, so an Evidence diagnostics row and a Commands row can share one Position value while
    //◆  naming two different frames. Stream is the one field that keeps that pair honest.
    //◇ FORMAT-JSON-V2 and this row's own human-label/source-field rendering belong to the separate RuntimeOutput
    //◇ owner (05); this field only carries the typed (stream, position) coordinate, never its rendering.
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
