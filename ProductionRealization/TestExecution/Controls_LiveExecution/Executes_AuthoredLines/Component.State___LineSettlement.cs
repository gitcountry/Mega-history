// ◆ The line in progress, the one returned line's loss attribution, and the frozen line facts the record still owes.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] State: one private gate. At most one line is in progress and at most one line's frozen facts are
    //   held; a line is begun only while none are held, so frozen facts are never replaced or dropped before the
    //   record holds them. Whoever holds the claim alone sends them (Run for its own line, or one SettleOwed call);
    //   another caller finds them Busy and sends nothing. The attribution pair is the last returned line's
    //   reference and its answer's EndedByLoss, cleared while a line is in progress.
    internal sealed class LineSettlement
    {
        private readonly object _gate = new object();
        private bool _inProgress;
        private CommandReference _attributed;
        private long _endedByLoss;
        private OwedLine _owed;
        private bool _claimed;

        // [Constraint] false, changing nothing, while a line is in progress or frozen facts are held.
        internal bool TryBegin()
        {
            lock (_gate)
            {
                if (_inProgress || _owed != null) return false;
                _inProgress = true;
                _attributed = null;
                _endedByLoss = 0;
                return true;
            }
        }

        // [Constraint] Precondition: the caller holds a begun line. Holds its frozen facts, claimed by that caller.
        internal void Freeze(OwedLine owed)
        {
            lock (_gate)
            {
                _owed = owed;
                _claimed = owed != null;
            }
        }

        // [Constraint] ends the line in progress and keeps its attribution pair (null and 0 when it reached no
        //   operation answer).
        internal void Returned(CommandReference command, long endedByLoss)
        {
            lock (_gate)
            {
                _inProgress = false;
                _attributed = command;
                _endedByLoss = command == null ? 0 : endedByLoss;
            }
        }

        // [Constraint] null while a line is in progress, for 0, and for any other sequence than the returned answer's.
        internal CommandReference Attributed(long lossSequence)
        {
            lock (_gate)
            {
                if (_inProgress || lossSequence == 0 || _attributed == null || _endedByLoss != lossSequence) return null;
                return _attributed;
            }
        }

        internal SettlementClaim TryClaim(out OwedLine owed)
        {
            lock (_gate)
            {
                owed = _owed;
                if (_owed == null) return SettlementClaim.Nothing;
                if (_claimed) return SettlementClaim.Busy;
                _claimed = true;
                return SettlementClaim.Claimed;
            }
        }

        // [Constraint] Precondition: the caller holds the claim. Keeps the updated facts unclaimed, or none once
        //   settled (every fact durable).
        internal void Release(OwedLine updated, bool settled)
        {
            lock (_gate)
            {
                _owed = settled ? null : updated;
                _claimed = false;
            }
        }
    }
}
