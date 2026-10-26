// ◆ Custody of the unit's lines: the line in progress, the last returned line's loss attribution, and the one owed
//   line whose facts the record or capture has not yet established, with its send claim.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] State: one private gate over three facts that must change together. At most one line is in
    //   progress and at most one owed line is held; a line is begun only while none is held, so an owed line is never
    //   replaced or dropped before its facts are established. Whoever holds the claim alone sends the owed line (Run
    //   for its own line, or one SettleOwed call); another caller finds it Busy and sends nothing. The attribution
    //   pair is the last returned line's reference and its answer's EndedByLoss, cleared when a line begins.
    internal sealed class LineCustody
    {
        private readonly object _gate = new object();
        private bool _inProgress;
        private CommandReference _attributed;
        private long _endedByLoss;
        private OwedLine _owed;
        private bool _claimed;

        // [Constraint] false, changing nothing, while a line is in progress or an owed line is held.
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

        // [Constraint] Precondition: the caller holds a begun line. Holds its owed line, claimed by that caller.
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

        internal OwedLineClaim TryClaim(out OwedLine owed)
        {
            lock (_gate)
            {
                owed = _owed;
                if (_owed == null) return OwedLineClaim.Nothing;
                if (_claimed) return OwedLineClaim.Busy;
                _claimed = true;
                return OwedLineClaim.Claimed;
            }
        }

        // [Constraint] Precondition: the caller holds the claim. Keeps the updated owed line unclaimed, or none once
        //   settled (every fact established).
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
