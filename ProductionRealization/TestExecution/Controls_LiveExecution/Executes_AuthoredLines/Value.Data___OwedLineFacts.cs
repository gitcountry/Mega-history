// ◆ Whether the line unit still owes frozen line facts to the record.

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] None: nothing owed. Owed: a frozen value is not yet durable. Refused: the record refused a frozen
    //   value for good (a defect, reported as ReleaseBlocker.LineFactRefused); it stays owed and visible.
    public enum OwedLineFacts { None, Owed, Refused }
}
