//◆ Scope: Serialize connection-end attempts and retain their faults.
//◆ Best-known arts: mutual exclusion; explicit completion state.
//◇ Minimal sufficiency: one active attempt; no retry scheduler.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    One gate guards all state and spans no calls. Admit one attempt only with fresh work or a prior
    //◆               throw. Retain fault standing until an attempt returns. Fault count and last fault survive retries.
    internal sealed class CutAttempts
    {
        private readonly object _gate = new object();
        private bool _acting;
        private bool _faulted;
        private int _faults;
        private string _lastFault;

        internal bool TryBegin(bool fresh)
        {
            lock (_gate)
            {
                if (_acting) return false;
                if (!fresh && !_faulted) return false;
                _acting = true;
                return true;
            }
        }

        //◆ BoundInference:
        //◆   From:       Attempt ended
        //◆   Warrants:   Null fault means returned; a fixed fault category means threw.
        internal void Ended(string fault)
        {
            lock (_gate)
            {
                _acting = false;
                if (fault == null)
                {
                    _faulted = false;
                    return;
                }
                _faulted = true;
                _faults++;
                _lastFault = fault;
            }
        }

        internal bool Faulted
        {
            get { lock (_gate) return _faulted; }
        }

        //◆ BoundInference:
        //◆   From:       Attempt snapshot
        //◆   Warrants:   Admitted means TryBegin set the bit before scheduling. Fault count and last fault are
        //◆               cumulative.
        //◆   LeavesOpen: Task state or whether the current admitted attempt will fault.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read all fields under one gate.
        //◇   Because:    Separate reads across a concurrent attempt end can describe a state that never existed.
        internal void ReadAttempts(out bool admitted, out int faults, out string lastFault)
        {
            lock (_gate)
            {
                admitted = _acting;
                faults = _faults;
                lastFault = _lastFault;
            }
        }

        internal int Faults
        {
            get { lock (_gate) return _faults; }
        }

        internal string LastFault
        {
            get { lock (_gate) return _lastFault; }
        }
    }
}
