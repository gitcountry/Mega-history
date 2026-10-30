// ◆ Rules over one line's owed facts: the committed command an exact read-back finds, what that read establishes
//   about the line's own attempt, and what the frozen facts still owe.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class OwedFactRules
    {
        // [Constraint] the committed command with the exact full reference (execution id, admission id and sequence as
        //   the admission answered them) in a Found revision; null for every other read status and when none matches.
        internal static CommandFact Committed(ReadExecutionResult read, CommandReference command)
        {
            if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Commands.IsDefault) return null;
            ImmutableArray<CommandFact> commands = read.Snapshot.Commands;
            for (int at = 0; at < commands.Length; at++)
            {
                CommandFact fact = commands[at];
                if (fact != null && fact.Admission != null && SameReference(fact.Admission.Reference, command)) return fact;
            }
            return null;
        }

        // [Constraint] a Found revision decides by Committed: an issuance under originalAttempt is Issued; a command
        //   still Admitted with no issuance NotIssued (the read is settled: Changing is not Found); an issuance under
        //   another attempt, another stage without issuance, or no such command Foreign. Every other read is Owed.
        internal static ReadBackVerdict ReadBack(ReadExecutionResult read, CommandReference command, string originalAttempt)
        {
            if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Commands.IsDefault) return ReadBackVerdict.Owed;
            CommandFact fact = Committed(read, command);
            if (fact == null) return ReadBackVerdict.Foreign;
            if (fact.Issuance == null) return fact.Stage == CommandStage.Admitted ? ReadBackVerdict.NotIssued : ReadBackVerdict.Foreign;
            return string.Equals(fact.Issuance.AttemptId, originalAttempt) ? ReadBackVerdict.Issued : ReadBackVerdict.Foreign;
        }

        // [Constraint] Owed while any frozen fact is not yet established; otherwise Refused when the record refused the
        //   result or uncertainty for good, else RefusedParticipantOnly when a Participant was refused for good (the
        //   result follows it, so settlement continues), else None: every promised fact is established.
        internal static OwedLineFacts Standing(OwedLine line)
        {
            if (line == null) return OwedLineFacts.None;
            bool participantRefused = false;
            for (int at = 0; at < line.ParticipantStandings.Length; at++)
            {
                if (line.ParticipantStandings[at] == FactStanding.Owed) return OwedLineFacts.Owed;
                if (line.ParticipantStandings[at] == FactStanding.Refused) participantRefused = true;
            }
            bool refused = false;
            if (Records(line.Conclusion.Recording))
            {
                if (line.ResultStanding == FactStanding.Owed) return OwedLineFacts.Owed;
                refused = line.ResultStanding == FactStanding.Refused;
            }
            if (line.BoundaryStanding == FactStanding.Owed) return OwedLineFacts.Owed;
            if (refused) return OwedLineFacts.Refused;
            return participantRefused ? OwedLineFacts.RefusedParticipantOnly : OwedLineFacts.None;
        }

        // [Constraint] whether the line still has a record step: a result, an uncertainty, or an Unanswered line
        //   whose read-back has not yet settled what is recorded.
        internal static bool Records(LineRecording recording)
        {
            return recording == LineRecording.Result || recording == LineRecording.Uncertainty || recording == LineRecording.Unanswered;
        }

        private static bool SameReference(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }
    }
}
