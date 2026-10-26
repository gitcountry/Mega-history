// ◆ Whether the line unit still owes frozen line facts to the record.

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] None: every promised fact of the held line is established (nothing owed or refused). Owed: a frozen
    //   value is not yet established, or another caller is settling it. Refused: the record refused the line's result
    //   or uncertainty for good (a defect, reported as ReleaseBlocker.LineFactRefused); it stays held and visible.
    //   RefusedParticipantOnly: at least one retained Participant fact is refused for good, every other promised fact
    //   (the result or uncertainty where it applies, and the closing boundary) is established and nothing is still
    //   owed; the refused Participant stays held and visible. Values are never renumbered; new ones are appended.
    public enum OwedLineFacts { None, Owed, Refused, RefusedParticipantOnly }
}
