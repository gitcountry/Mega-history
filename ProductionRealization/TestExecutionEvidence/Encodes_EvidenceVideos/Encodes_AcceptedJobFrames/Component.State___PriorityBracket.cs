//◆ Scope: Decide the encoder's priority bracket step after each native result, and what stays owed.

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal enum PriorityStep { None, RaiseThread, LowerClass, RestoreClass, ReturnThread }

    //◆ Invariant:    The submitting thread is raised before the class is lowered and returned only once the class
    //◆               stands restored, so that thread is never left unraised while this bracket holds the class
    //◆               lowered. A failed restore or return stays owed and is asked again, never assumed done.
    internal sealed class PriorityBracket
    {
        private bool _threadRaised;
        private bool _classLowered;

        internal bool Owed { get { return _threadRaised || _classLowered; } }

        //◆ Duty:
        //◆   Actor:      The bracket's owner, before each body, after each body and at retirement.
        //◆   Do:         Ask for what is owed: the class's restore first, then the thread's return.
        internal PriorityStep Settle()
        {
            if (_classLowered) return PriorityStep.RestoreClass;
            return _threadRaised ? PriorityStep.ReturnThread : PriorityStep.None;
        }

        //◆ BoundInference:
        //◆   From:       RaiseThread.
        //◆   Warrants:   Nothing was owed, the class read exactly Normal and the submitting thread read Normal.
        internal PriorityStep Enter(bool classNormal, bool threadNormal)
        {
            return Owed || !classNormal || !threadNormal ? PriorityStep.None : PriorityStep.RaiseThread;
        }

        internal PriorityStep Raised(bool worked)
        {
            if (!worked) return PriorityStep.None;
            _threadRaised = true;
            return PriorityStep.LowerClass;
        }

        //◆ BoundInference:
        //◆   From:       A failed lowering.
        //◆   Warrants:   The body runs at the class it found, and the thread's return is asked at once; a failed return
        //◆               stays owed and is asked again.
        internal PriorityStep Lowered(bool worked)
        {
            if (!worked) return Settle();
            _classLowered = true;
            return PriorityStep.None;
        }

        //◆ BoundInference:
        //◆   From:       A failed class restore.
        //◆   Warrants:   The thread stays raised while the class stays lowered.
        internal PriorityStep Restored(bool worked)
        {
            if (!worked) return PriorityStep.None;
            _classLowered = false;
            return Settle();
        }

        internal PriorityStep Returned(bool worked)
        {
            if (worked) _threadRaised = false;
            return PriorityStep.None;
        }
    }
}
