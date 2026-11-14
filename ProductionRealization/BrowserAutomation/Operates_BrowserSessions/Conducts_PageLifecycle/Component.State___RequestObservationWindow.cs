//◆ Scope: Count one page's matching browser requests between an opened window and its seal.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Only offers made while a window is open count. Opening forgets the previous window. Only the
    //◆               first match's first response is kept; later matches only raise the count. Memory is constant.
    internal sealed class RequestObservationWindow
    {
        private readonly object _gate = new object();
        private long _window;
        private bool _open;
        private int _matches;
        private bool _responded;
        private int _status;

        internal void Open()
        {
            lock (_gate)
            {
                _window++;
                _open = true;
                _matches = 0;
                _responded = false;
                _status = 0;
            }
        }

        //◆ BoundInference:
        //◆   From:       A nonzero ticket.
        //◆   Warrants:   The offered request is the open window's first match, the only one whose response counts.
        internal long AdmitRequest(bool matches)
        {
            lock (_gate)
            {
                if (!_open || !matches) return 0;
                if (_matches < int.MaxValue) _matches++;
                return _matches == 1 ? _window : 0;
            }
        }

        //◆ Precondition: Ticket is the one AdmitRequest returned for the request this response answers.
        internal bool AdmitResponse(long ticket, int status)
        {
            lock (_gate)
            {
                if (!_open || ticket == 0 || ticket != _window || _responded) return false;
                _responded = true;
                _status = status;
                return true;
            }
        }

        //◆ Invariant:    Seal closes the open window and returns its facts. With no open window it returns no match
        //◆               and no close.
        internal RequestObservationFacts Seal(bool reachedClose)
        {
            lock (_gate)
            {
                if (!_open) return new RequestObservationFacts(0, false, 0, false);
                _open = false;
                return new RequestObservationFacts(_matches, _responded, _status, reachedClose);
            }
        }
    }
}
