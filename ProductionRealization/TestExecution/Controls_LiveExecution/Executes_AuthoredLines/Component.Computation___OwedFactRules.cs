// ◆ Rules over one line's owed facts: what an exact read-back establishes for a Refused(Foreign) result, and what
//   the frozen facts still owe.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class OwedFactRules
    {
        // [Constraint] a Found revision decides by the command with the exact full reference (execution id, admission
        //   id and sequence as the admission answered them): its issuance under originalAttempt is Issued, under
        //   another attempt or with no such command Foreign, and a command still Admitted with no issuance Owed (a
        //   still-unsettled write). Every other read status is Owed.
        internal static ReadBackVerdict ReadBack(ReadExecutionResult read, CommandReference command, string originalAttempt)
        {
            if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Commands.IsDefault) return ReadBackVerdict.Owed;
            ImmutableArray<CommandFact> commands = read.Snapshot.Commands;
            for (int at = 0; at < commands.Length; at++)
            {
                CommandFact fact = commands[at];
                if (fact == null || fact.Admission == null || !SameReference(fact.Admission.Reference, command)) continue;
                if (fact.Issuance == null) return fact.Stage == CommandStage.Admitted ? ReadBackVerdict.Owed : ReadBackVerdict.Foreign;
                return string.Equals(fact.Issuance.AttemptId, originalAttempt) ? ReadBackVerdict.Issued : ReadBackVerdict.Foreign;
            }
            return ReadBackVerdict.Foreign;
        }

        // [Constraint] None once every frozen fact is established; Owed while one is not; Refused when none is owed and
        //   the record refused one for good.
        internal static OwedLineFacts Standing(OwedLine line)
        {
            if (line == null) return OwedLineFacts.None;
            bool refused = false;
            for (int at = 0; at < line.ParticipantStandings.Length; at++)
            {
                if (line.ParticipantStandings[at] == FactStanding.Owed) return OwedLineFacts.Owed;
                if (line.ParticipantStandings[at] == FactStanding.Refused) refused = true;
            }
            if (line.Conclusion.Recording != LineRecording.Nothing)
            {
                if (line.ResultStanding == FactStanding.Owed) return OwedLineFacts.Owed;
                if (line.ResultStanding == FactStanding.Refused) refused = true;
            }
            if (line.BoundaryStanding == FactStanding.Owed) return OwedLineFacts.Owed;
            return refused ? OwedLineFacts.Refused : OwedLineFacts.None;
        }

        private static bool SameReference(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }
    }
}
