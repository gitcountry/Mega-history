//◆ Serializes attempts to end the provider connection and retains their faults.
//◆ Best-known arts: mutual exclusion; explicit completion state.
//◇ Minimal sufficiency: one active attempt; no retry scheduler.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ State: one private gate guards every field and nothing is called under it. One attempt at a time:
    //◆  TryBegin admits an attempt only when none acts and there is fresh work or the last attempt threw, so an
    //◆  attempt that threw is retried by the next request whether or not new work arrived. Faulted holds from an
    //◆  attempt that threw until a later attempt returned, so the provider never counts its connection ended before
    //◆  an attempt actually returned. Faults and LastFault keep every throw's fact; nothing clears them.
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

        //◆ the admitted attempt ended: it returned (fault null) or threw (fault is its fixed category).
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

        //◆ diagnostic only, and ONE reading of all three facts under this gate, because a reader correlates
        //◆  them: taken separately, an attempt ending between two reads (from its own thread, holding no gate of
        //◆  its caller's) would let a receipt compose a phantom attempt out of two instants.
        //◆ admitted is the bit TryBegin sets on admission, before its caller schedules any work, so it says
        //◆  nothing about whether that work has started, is running or is still queued, and nothing about any
        //◆  task's status, which stays a separate fact. faults and lastFault are CUMULATIVE over every attempt
        //◆  this ledger has ever recorded and are never the admitted attempt's own failure.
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
