// ◆ A LifecycleFact with every field set, so a case can change exactly one field and rebuild it.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class FactSpec
    {
        public string Identity = "fact-1";
        public LifecycleFactKind Kind = LifecycleFactKind.Intervention;
        public BoundaryKind Boundary = BoundaryKind.Chrome;
        public BoundaryObservationKind Observation = BoundaryObservationKind.Unknown;
        public ObservedEffect Effect = ObservedEffect.Observed;
        public TerminalDeliveryStanding Delivery = TerminalDeliveryStanding.None;
        public string ParticipantId = "participant-1";
        public bool HasParticipant = true;
        public int Pid = 100;
        public DateTimeOffset Started = new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero);
        public string Role = "Chrome";
        public bool HasCommand = true;
        public string CommandExecution = "exec-1";
        public string CommandAdmission = "adm-1";
        public long CommandSequence = 1;
        public long ObservedTick = 7;
        public bool SourceKnown = false;
        public long SourceTick = 0;
        public long ClosureBeganTick = 0;
        public bool ClosureBeganKnown = false;
        public OwnClosureScope Scope = OwnClosureScope.Session;
        public bool HasTarget = true;
        public string TargetId = "session-1";
        public int TargetOccurrence = 1;
        public bool HasSession = true;
        public string SessionId = "session-3";
        public int SessionOccurrence = 2;
        public bool HasEnd = true;
        public long OriginalEpoch = 3;
        public long SupersedingEpoch = 5;
        public long Revision = 0;

        internal LifecycleFact Build()
        {
            ParticipantIdentity participant = HasParticipant ? new ParticipantIdentity(Pid, Started, Role) : null;
            CommandReference command = HasCommand ? new CommandReference(CommandExecution, CommandAdmission, CommandSequence) : null;
            ObservationTime source = SourceKnown ? OutcomeValues.Time(SourceTick) : OutcomeValues.UnavailableTime();
            ObservationTime began = ClosureBeganKnown ? OutcomeValues.Time(ClosureBeganTick) : OutcomeValues.UnavailableTime();
            ObservedSession target = HasTarget ? new ObservedSession(TargetId, TargetOccurrence) : null;
            ObservedSession session = HasSession ? new ObservedSession(SessionId, SessionOccurrence) : null;
            LiveAuthorityEnd end = HasEnd ? new LiveAuthorityEnd(OriginalEpoch, SupersedingEpoch) : null;
            return new LifecycleFact(Identity, Kind, Boundary, Observation, Effect, Delivery, ParticipantId, participant, command,
                OutcomeValues.Time(ObservedTick), source, began, Scope, target, session, end, Revision);
        }
    }
}
