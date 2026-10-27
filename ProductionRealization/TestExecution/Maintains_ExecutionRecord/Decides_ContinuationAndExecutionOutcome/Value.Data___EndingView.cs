// ◆ Frozen inputs for ending decisions; owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    public sealed class EndingView
    {
        public EndingView(string executionId, long revision, long commandHighWater, ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal, CommandRecordingClosure recordingClosure)
        { ExecutionId = executionId; Revision = revision; CommandHighWater = commandHighWater; Events = events; Terminal = terminal; RecordingClosure = recordingClosure; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public long CommandHighWater { get; }
        public ImmutableArray<LifecycleFact> Events { get; }
        public TerminalSnapshot Terminal { get; }
        public CommandRecordingClosure RecordingClosure { get; }
    }

    // [Constraint] the tenure inputs of a boundary-loss election, constructed only by HistoryCommitter: LiveEpoch from
    //   the committed frozen activation; GrantEpoch and GrantPurpose from the presented grant, speculative until the
    //   store's Replace admits that exact grant. The decision is pure and private; it becomes a fact only through that
    //   admitted commit.
    public sealed class LiveTenureView
    {
        public LiveTenureView(long liveEpoch, long grantEpoch, GrantPurpose grantPurpose, ObservationTime established) { LiveEpoch = liveEpoch; GrantEpoch = grantEpoch; GrantPurpose = grantPurpose; Established = established; }
        public long LiveEpoch { get; }
        public long GrantEpoch { get; }
        public GrantPurpose GrantPurpose { get; }
        public ObservationTime Established { get; }
    }

    // [Constraint] one committed command as the outcome rules see it, projected only from the committed CommandFact
    //   (HistoryRevision.Outcomes): its exact CommandReference (execution id, admission id and sequence as stored,
    //   never rebuilt from a naming convention; Sequence is derived from it), classification, stage, result kind,
    //   soft-failure count, stored UncertaintyKind, and EndedSession. Nothing is stored here and no identity is
    //   duplicated. The constructor takes every fact explicitly (EndedSession null and Uncertainty None for a line
    //   without them), so no caller can omit the typed facts that tell an expected stop or a prevented command from a
    //   necessary loss. No time order, closure flag or caller assertion supplies any of them.
    public sealed class CommandOutcome
    {
        public CommandOutcome(CommandReference reference, EffectiveClassification classification, CommandStage stage, ObjectiveResultKind? resultKind, int softFailureCount, ObservedSession endedSession, UncertaintyKind uncertainty)
        { Reference = reference; Classification = classification; Stage = stage; ResultKind = resultKind; SoftFailureCount = softFailureCount; EndedSession = endedSession; Uncertainty = uncertainty; }
        public CommandReference Reference { get; }
        public long Sequence { get { return Reference.Sequence; } }
        // [Constraint] the committed uncertainty of the command itself: ProviderLost is a positive fact that the
        //   command's own provider path was lost (recorded by its operation's own answer), None unless Stage is
        //   Uncertain. A generic unavailability, local configuration or an auxiliary exit is never ProviderLost.
        public UncertaintyKind Uncertainty { get; }
        // [Constraint] non-null exactly for an authored EndSession line that is Completed with a Succeeded result whose
        //   answer identified its session: that exact session id and occurrence (CommandObservations.Session), with the
        //   line's Sequence as its provenance. Null for every other line, including a failed, unobservable or still
        //   unfinished EndSession.
        public ObservedSession EndedSession { get; }
        public EffectiveClassification Classification { get; }
        public CommandStage Stage { get; }
        // [Constraint] the committed result's kind, exactly as stored; null when the command has no result (Admitted,
        //   Issued or Uncertain), never an invented success. Stage stays the authority: every rule reads a kind only
        //   for a Completed line.
        public ObjectiveResultKind? ResultKind { get; }
        public int SoftFailureCount { get; }
    }

    public sealed class CommandOutcomeView
    {
        public CommandOutcomeView(ImmutableArray<CommandOutcome> commands) { Commands = commands; }
        public ImmutableArray<CommandOutcome> Commands { get; }
    }
}
