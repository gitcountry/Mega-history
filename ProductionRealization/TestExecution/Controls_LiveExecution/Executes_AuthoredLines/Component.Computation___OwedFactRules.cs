// ◆ Rules over one line's owed facts: the committed command an exact read-back finds, what that read establishes
//   about the line's own attempt, and what the frozen facts still owe.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class OwedFactRules
    {
        // [Constraint] the committed command with the exact full reference (execution id, admission id and sequence as
        //   the admission answered them) in a Ready exact-reference selection; null for every other read status.
        internal static CommandFact Committed(ReadExecutionResult read, CommandReference command)
        {
            if (read == null || read.Status != ReadExecutionStatus.Ready || read.Page == null || read.Page.Selection == null
                || read.Page.Selection.Kind != ExecutionReadKind.CommandReference || !SameReference(read.Page.Selection.Reference, command)
                || read.Page.Commands == null || read.Page.Commands.Items.IsDefault || read.Page.Commands.Items.Length != 1) return null;
            CommandFact fact = read.Page.Commands.Items[0];
            return fact != null && fact.Admission != null && SameReference(fact.Admission.Reference, command) ? fact : null;
        }

        // [Constraint] a Ready selection decides by Committed: an issuance under originalAttempt is Issued; a command
        //   still Admitted with no issuance NotIssued; an issuance under
        //   another attempt, another stage without issuance, or no such command Foreign. Every other read is Owed.
        internal static ReadBackVerdict ReadBack(ReadExecutionResult read, CommandReference command, string originalAttempt)
        {
            if (read != null && read.Status == ReadExecutionStatus.SelectionAbsent && read.Conclusion != null
                && read.Conclusion.Issue == ReadSelectionIssue.None && read.Conclusion.Selection != null
                && read.Conclusion.Selection.Kind == ExecutionReadKind.CommandReference
                && SameReference(read.Conclusion.Selection.Reference, command)) return ReadBackVerdict.Foreign;
            if (read == null || read.Status != ReadExecutionStatus.Ready) return ReadBackVerdict.Owed;
            CommandFact fact = Committed(read, command);
            if (fact == null) return ReadBackVerdict.Owed;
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
            return SameExecutionId(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }

        internal static bool SameExecutionId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }
    }
}
