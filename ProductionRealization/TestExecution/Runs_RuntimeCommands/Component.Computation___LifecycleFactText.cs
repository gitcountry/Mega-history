// ◆ The exact, machine-readable text of one recorded lifecycle fact: boundary, observation, effect, command, session.
using System.Collections.Generic;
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
        internal static string Format(LifecycleFact fact) { return string.Concat(Parts(fact)); }

        internal static IEnumerable<string> Parts(LifecycleFact fact)
        {
            if (fact == null) yield break;
            yield return " identity "; foreach (string part in FactValueText.QuoteParts(fact.Identity)) yield return part;
            yield return " boundary " + fact.Boundary + " observation " + fact.Observation + " effect " + fact.Effect + " delivery " + fact.Delivery + " participant-id ";
            foreach (string part in FactValueText.QuoteParts(fact.ParticipantId)) yield return part;
            yield return " participant "; foreach (string part in Participant(fact.Participant)) yield return part;
            yield return " command "; foreach (string part in Command(fact.Command)) yield return part;
            yield return " source "; foreach (string part in FactValueText.TimeParts(fact.Source)) yield return part;
            yield return " own-closure-began "; foreach (string part in FactValueText.TimeParts(fact.OwnClosureBegan)) yield return part;
            yield return " closure-scope " + fact.ClosureScope + " closure-target ";
            foreach (string part in FactValueText.SessionParts(fact.ClosureTarget)) yield return part;
            yield return " session "; foreach (string part in FactValueText.SessionParts(fact.Session)) yield return part;
            yield return " authority-end " + AuthorityEnd(fact.AuthorityEnd);
        }

        private static IEnumerable<string> Participant(ParticipantIdentity participant)
        {
            if (participant == null) { yield return "none"; yield break; }
            yield return "( pid " + FactValueText.Number(participant.Pid) + " start-ticks " + FactValueText.Number(participant.StartTime.Ticks)
                + " start-offset-ticks " + FactValueText.Number(participant.StartTime.Offset.Ticks) + " role ";
            foreach (string part in FactValueText.QuoteParts(participant.Role)) yield return part;
            yield return " )";
        }

        private static IEnumerable<string> Command(CommandReference command)
        {
            if (command == null) { yield return "none"; yield break; }
            yield return "( execution "; foreach (string part in FactValueText.QuoteParts(command.ExecutionId)) yield return part;
            yield return " admission "; foreach (string part in FactValueText.QuoteParts(command.AdmissionId)) yield return part;
            yield return " sequence " + FactValueText.Number(command.Sequence) + " )";
        }

        private static string AuthorityEnd(LiveAuthorityEnd end)
        {
            return end == null ? "none" : "( original-epoch " + FactValueText.Number(end.OriginalEpoch)
                + " superseding-epoch " + FactValueText.Number(end.SupersedingEpoch) + " )";
        }
    }
}
