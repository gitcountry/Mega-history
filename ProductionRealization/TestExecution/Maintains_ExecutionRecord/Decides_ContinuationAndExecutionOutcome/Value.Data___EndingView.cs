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

    // [Constraint] one committed command as the outcome rules see it, derived only from the committed CommandFact
    //   (HistoryRevision.Outcomes). The first form is a line that is not an authored EndSession (EndSessionId and
    //   EndedSession null). The second form adds the two typed facts that tell an expected session stop from a
    //   necessary loss: no time order, closure flag or caller assertion supplies them.
    public sealed class CommandOutcome
    {
        public CommandOutcome(long sequence, EffectiveClassification classification, CommandStage stage, ObjectiveResultKind resultKind, int softFailureCount)
        { Sequence = sequence; Classification = classification; Stage = stage; ResultKind = resultKind; SoftFailureCount = softFailureCount; EndSessionId = null; EndedSession = null; }
        public CommandOutcome(long sequence, EffectiveClassification classification, CommandStage stage, ObjectiveResultKind resultKind, int softFailureCount, string endSessionId, ObservedSession endedSession)
        { Sequence = sequence; Classification = classification; Stage = stage; ResultKind = resultKind; SoftFailureCount = softFailureCount; EndSessionId = endSessionId; EndedSession = endedSession; }
        public long Sequence { get; }
        // [Constraint] non-null exactly for a line whose admitted meaning is an authored EndSession, at any stage: the
        //   authored session id that line ends (ProtectedCommandMeaning.SessionId). Before its result only the id is
        //   known, never an occurrence.
        public string EndSessionId { get; }
        // [Constraint] non-null exactly for an authored EndSession line that is Completed with a Succeeded result whose
        //   answer identified its session: that exact session id and occurrence (ObjectiveResult.Session), with the
        //   line's Sequence as its provenance. Null for every other line, including a failed, unobservable or still
        //   unfinished EndSession.
        public ObservedSession EndedSession { get; }
        public EffectiveClassification Classification { get; }
        public CommandStage Stage { get; }
        public ObjectiveResultKind ResultKind { get; }
        public int SoftFailureCount { get; }
    }

    public sealed class CommandOutcomeView
    {
        public CommandOutcomeView(ImmutableArray<CommandOutcome> commands) { Commands = commands; }
        public ImmutableArray<CommandOutcome> Commands { get; }
    }
}
