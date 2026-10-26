// ◆ Custody of the unit's lines: the line in progress with its admitted facts, the last returned line's loss
//   attribution, and the one owed line with its send claim.
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] State: one private gate over facts that must change together. At most one line is in progress
    //   and at most one owed line is held; a line is begun only while none is held, so an owed line is never replaced
    //   or dropped before its facts are established. Once admitted, the line in progress is held as its provisional
    //   owed line (exact CommandReference, original attempt and frozen line terms; Unasked, then Unanswered once its
    //   provider call is asked) before any capture or provider call; its frozen answer replaces it. A line that ends
    //   without a frozen answer leaves that provisional line owed, unclaimed, for SettleOwed, names no loss, and closes
    //   this unit to further lines for good.
    //   Whoever holds the claim alone sends the owed line (Run for its own line, or one SettleOwed call); another
    //   caller finds it Busy and sends nothing. The attribution pair is the last answered line's reference and its
    //   answer's EndedByLoss, cleared when a line begins. An owed line stays held, refused facts included, until
    //   every promised fact is established (OwedFactRules.Standing None); nothing is dropped or accumulated.
    internal sealed class LineCustody
    {
        private readonly object _gate = new object();
        private bool _inProgress;
        private OwedLine _acting;
        private bool _answered;
        private CommandReference _attributed;
        private long _endedByLoss;
        private OwedLine _owed;
        private bool _claimed;
        private bool _faulted;

        // [Constraint] false, changing nothing, while a line is in progress or an owed line is held, and for good once
        //   an admitted line ended without a frozen answer.
        internal bool TryBegin()
        {
            lock (_gate)
            {
                if (_inProgress || _owed != null || _faulted) return false;
                _inProgress = true;
                _acting = null;
                _answered = false;
                _attributed = null;
                _endedByLoss = 0;
                return true;
            }
        }

        // [Constraint] Precondition: the caller holds a begun, admitted line. Holds (or replaces) its provisional owed
        //   line until its answer is frozen.
        internal void Acting(OwedLine provisional)
        {
            lock (_gate)
            {
                _acting = provisional;
            }
        }

        // [Constraint] Precondition: the caller holds a begun line. Holds its owed line, claimed by that caller; the
        //   line's answer is now frozen and replaces its provisional line.
        internal void Freeze(OwedLine owed)
        {
            lock (_gate)
            {
                _owed = owed;
                _claimed = owed != null;
                _answered = owed != null;
                _acting = null;
            }
        }

        // [Constraint] ends the line in progress. An answered line keeps its attribution pair; an admitted line whose
        //   answer was never frozen leaves its provisional line owed and unclaimed, naming no loss; a line never
        //   admitted leaves nothing.
        internal void Returned(CommandReference command, long endedByLoss)
        {
            lock (_gate)
            {
                _inProgress = false;
                if (_acting != null && !_answered)
                {
                    _owed = _acting;
                    _faulted = true;
                    _claimed = false;
                    _acting = null;
                    _attributed = null;
                    _endedByLoss = 0;
                    return;
                }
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
        //   settled (every promised fact established).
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
