// ◆ One authored line's semantics within its budget.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public interface ILineExecution
    {
        // [Constraint] Precondition: ExecutionLifecycle calls this only while Admitting, holding the live grant, one
        //   line at a time, and never after the execution deadline. The line's start time is the context's arrival
        //   reading, taken before admission: its timestamp is the protection's start and its observation (Arrival) the
        //   admission's Started.
        // [Constraint] the line's budget and its source are read once from LineStanding at the start of Run and govern
        //   this whole line; its operation cut is MonotonicCut(context.ArrivalTimestamp, that budget), stamped once
        //   and passed unchanged to every seam up to and including the browser operation, never restarted or enlarged.
        //   Recording the operation's already-obtained answer (Participant facts, result or uncertainty, closing
        //   boundary) takes one separate settlement cut, a private ten seconds stamped when the operation returned: it
        //   authorizes no browser operation, replay or lookup and changes no frozen fact, and a value it cannot make
        //   durable stays owed for SettleOwed. A line that sets or resets the timeout runs under the budget in force
        //   when it arrived; the new value governs only later lines. The budget and source recorded in the command
        //   meaning are that snapshot.
        LineAnswer Run(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CancellationToken cancellation);

        // [Constraint] Records the line unit's owed facts: the exact frozen values a line's settlement could not make
        //   durable (its Participant facts, then its result or uncertainty, then its closing boundary at the frozen
        //   endpoint), in that order, each resent unchanged so an exact retry is NoChange, within this call's cut.
        //   None: every promised fact is established (after a line that ended without a frozen answer: its protection
        //   is closed and whatever the record can hold is recorded, while its command may stay unfinished). Owed: a
        //   value is still not established, or settlement is busy. Refused: the record refused the result or
        //   uncertainty for good, or an unanswered line's exact read-back found another attempt or no such command (a
        //   defect). RefusedParticipantOnly: only a Participant was refused for good, and the result or uncertainty
        //   and the closing boundary are established. Precedence: while any value is still owed the answer is Owed,
        //   even if another was refused for good; Refused, then RefusedParticipantOnly, is answered only once nothing
        //   is owed. A refused value is kept and reported, never dropped, and the
        //   values after it are still sent; the line stays held, so no further line is admitted (Run answers Refused)
        //   while anything is owed or refused. Called at Execute entry, at the normal end's terminal step and in the
        //   ending course, under the lifecycle attempt slot; it writes storage and is never part of the Stop order. At
        //   Execute entry it runs first: a loss is recorded and a line admitted only after it answers None; under any
        //   other answer Execute answers Refused and records no loss. A Participant-only refusal does not hold the
        //   terminal election, which may proceed from the durable outcome facts; it still holds new work and clean
        //   release (LineFactRefused), and is never read as None.
        OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] the full CommandReference (execution id, admission id and sequence, exactly as the record's
        //   admission answered them, never rebuilt from a sequence or a naming convention) of the last returned line
        //   whose own operation answer's EndedByLoss names lossSequence (its own provider call was ended by that loss);
        //   null for any other sequence, for 0, and while that line is still in progress. One pair only: at most one
        //   operation is outstanding and its losses are recorded before the next line runs. Never a line chosen by
        //   time, session or being active.
        CommandReference AttributedCommand(long lossSequence);
    }
}
