// ◆ The exact, machine-readable text of one recorded lifecycle fact: boundary, observation, effect, command, session.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] The review rows timeline appends this after a lifecycle line's unchanged display prefix, in
    //   FactValueText's token grammar and this fixed key order: identity, boundary, observation, effect, delivery,
    //   participant-id, participant, command, source, own-closure-began, closure-scope, closure-target, session,
    //   authority-end. The keys source and own-closure-began hold a time (the prefix keeps observed), and no other key
    //   does. boundary and observation are the recorded BoundaryKind and BoundaryObservationKind enum names for every
    //   kind, so None is a recorded value, never an absent one; a missing object, string or time is none.
    //   A reader anchors on " identity ", never on the raw identity in the prefix.
    //   Groups: participant ( pid N start-ticks N start-offset-ticks N role STRING ), command ( execution STRING
    //   admission STRING sequence N ), authority-end ( original-epoch N superseding-epoch N ). start-ticks are the
    //   ticks of the start's clock time, not of UTC: UTC ticks are start-ticks minus start-offset-ticks.
    internal static class LifecycleFactText
    {
        internal static string Format(LifecycleFact fact)
        {
            if (fact == null) return "";
            return " identity " + FactValueText.Quote(fact.Identity) + " boundary " + fact.Boundary + " observation " + fact.Observation +
                " effect " + fact.Effect + " delivery " + fact.Delivery + " participant-id " + FactValueText.Quote(fact.ParticipantId) +
                " participant " + Participant(fact.Participant) + " command " + Command(fact.Command) + " source " + FactValueText.Time(fact.Source) +
                " own-closure-began " + FactValueText.Time(fact.OwnClosureBegan) + " closure-scope " + fact.ClosureScope +
                " closure-target " + FactValueText.Session(fact.ClosureTarget) + " session " + FactValueText.Session(fact.Session) +
                " authority-end " + AuthorityEnd(fact.AuthorityEnd);
        }

        private static string Participant(ParticipantIdentity participant)
        {
            if (participant == null) return "none";
            return "( pid " + FactValueText.Number(participant.Pid) + " start-ticks " + FactValueText.Number(participant.StartTime.Ticks) +
                " start-offset-ticks " + FactValueText.Number(participant.StartTime.Offset.Ticks) + " role " + FactValueText.Quote(participant.Role) + " )";
        }

        private static string Command(CommandReference command)
        {
            if (command == null) return "none";
            return "( execution " + FactValueText.Quote(command.ExecutionId) + " admission " + FactValueText.Quote(command.AdmissionId) +
                " sequence " + FactValueText.Number(command.Sequence) + " )";
        }

        private static string AuthorityEnd(LiveAuthorityEnd end)
        {
            if (end == null) return "none";
            return "( original-epoch " + FactValueText.Number(end.OriginalEpoch) + " superseding-epoch " + FactValueText.Number(end.SupersedingEpoch) + " )";
        }
    }
}
