// ◆ The closed history selections and filters used by existing execution, settlement and evidence readers.
namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public enum ExecutionReadKind
    {
        Summary, CommandSequence, CommandReference, CommandAuthoredId, LifecycleIdentity,
        CommandsPage, LifecyclePage, ParticipantsPage
    }

    // [Constraint] null filters mean all values; a present enum is exact, including None. Combined filters are AND.
    //   BoundaryObservation pages expose neutral associations without granting Participant ownership.
    public sealed class LifecycleReadFilter
    {
        public LifecycleReadFilter(LifecycleFactKind? kind, BoundaryKind? boundary, BoundaryObservationKind? observation)
        { Kind = kind; Boundary = boundary; Observation = observation; }
        public LifecycleFactKind? Kind { get; }
        public BoundaryKind? Boundary { get; }
        public BoundaryObservationKind? Observation { get; }
    }

    // [Constraint] exact ordinal stored Role spellings of ParticipantIdentity; this filter does not rewrite its text.
    //   An unfiltered page preserves unknown/missing roles; a missing key cannot certify filtered absence.
    public enum ParticipantReadRole { Chrome, BrowserMember, RuntimeHost, Runner, SharedVideoWorker }

    // [Constraint] only the named arm's fields are populated. Sequence, whole reference and AuthoredId are different
    //   keys: a wrong AdmissionId or execution never borrows a local command at the same sequence. ExecutionId follows
    //   ExecutionBinding's ASCII-case rule; other identities use exact ordinal text. A known exact command returns
    //   its latest FULL CommandFact, including original meaning, issuance, result, uncertainty and observations.
    //   Null/empty required identities and unknown enum values are invalid selections, not wildcard queries.
    public sealed class ExecutionReadSelection
    {
        private ExecutionReadSelection(ExecutionReadKind kind, long sequence, CommandReference reference,
            string identity, LifecycleReadFilter lifecycleFilter, ParticipantReadRole? participantRole)
        {
            Kind = kind; Sequence = sequence; Reference = reference; Identity = identity;
            LifecycleFilter = lifecycleFilter; ParticipantRole = participantRole;
        }
        public ExecutionReadKind Kind { get; }
        public long Sequence { get; }
        public CommandReference Reference { get; }
        // [Constraint] AuthoredId for CommandAuthoredId; LifecycleFact.Identity for LifecycleIdentity; null otherwise.
        public string Identity { get; }
        public LifecycleReadFilter LifecycleFilter { get; }
        // [Constraint] null means all owned Participant facts, never neutral BoundaryObservation associations.
        public ParticipantReadRole? ParticipantRole { get; }

        public static ExecutionReadSelection ForSummary()
        { return new ExecutionReadSelection(ExecutionReadKind.Summary, 0, null, null, null, null); }
        public static ExecutionReadSelection ForCommandSequence(long sequence)
        { return new ExecutionReadSelection(ExecutionReadKind.CommandSequence, sequence, null, null, null, null); }
        public static ExecutionReadSelection ForCommandReference(CommandReference reference)
        { return new ExecutionReadSelection(ExecutionReadKind.CommandReference, 0, reference, null, null, null); }
        public static ExecutionReadSelection ForAuthoredCommand(string authoredId)
        { return new ExecutionReadSelection(ExecutionReadKind.CommandAuthoredId, 0, null, authoredId, null, null); }
        public static ExecutionReadSelection ForLifecycleIdentity(string identity)
        { return new ExecutionReadSelection(ExecutionReadKind.LifecycleIdentity, 0, null, identity, null, null); }
        public static ExecutionReadSelection ForCommands()
        { return new ExecutionReadSelection(ExecutionReadKind.CommandsPage, 0, null, null, null, null); }
        public static ExecutionReadSelection ForLifecycle(LifecycleReadFilter filter)
        { return new ExecutionReadSelection(ExecutionReadKind.LifecyclePage, 0, null, null, filter, null); }
        public static ExecutionReadSelection ForParticipants(ParticipantReadRole? role)
        { return new ExecutionReadSelection(ExecutionReadKind.ParticipantsPage, 0, null, null, null, role); }
    }
}
