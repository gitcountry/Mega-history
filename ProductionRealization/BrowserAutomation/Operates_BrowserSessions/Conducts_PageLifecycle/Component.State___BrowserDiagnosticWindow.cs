//◆ Scope: Track bounded HTTP and console diagnostics for their respective owners.
//◆ Best-known arts: bounded buffers; independent resource budgets.
//◇ Minimal sufficiency: polling never replenishes quotas; no unbounded event history.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    HTTP retains only 500–599 responses. Counts distinguish retained, dropped, malformed, non-HTTP and
    //◆               excluded status. Reserve marker space before admission. Console memory charges twice the Kind plus
    //◆               Message character count, independent of UTF-8 omissions.
    //◆ BoundInference:
    //◆   From:       Diagnostic accounting
    //◆   Warrants:   Process memory charges and observed drop counts.
    //◆   LeavesOpen: Whether the endpoint is reachable.
    internal sealed class BrowserDiagnosticWindow
    {
        internal const int MaximumResponses = 128;
        internal const int MaximumBytes = 128 * 1024;
        internal const int MarkerReservationBytes = 8 * 1024;
        private readonly object _gate = new object();
        private readonly int _maximumResponses;
        private readonly int _responseBytes;
        private long _received, _retained, _dropped, _malformed, _nonHttp, _excluded;
        private int _bytes;
        private bool _exact = true;
        internal const int MaximumConsoleEntries = 4096;
        internal const int MaximumConsoleBytes = 2 * 1024 * 1024;
        internal const int ConsoleMarkerBytes = 4096;
        private readonly int _consoleEntries, _consoleBudget;
        private long _consoleReceived, _consoleRetained, _consoleDropped, _consoleDroppedBytes;
        private int _consoleBytes;


        internal BrowserDiagnosticWindow(int maximumResponses = MaximumResponses, int maximumBytes = MaximumBytes, int markerReservationBytes = MarkerReservationBytes, int maximumConsoleEntries = MaximumConsoleEntries, int maximumConsoleBytes = MaximumConsoleBytes)
        {
            if (maximumResponses < 1 || markerReservationBytes < 1 || maximumBytes <= markerReservationBytes) throw new ArgumentException(nameof(maximumBytes));
            if (maximumConsoleEntries < 1 || maximumConsoleBytes <= ConsoleMarkerBytes) throw new ArgumentException(nameof(maximumConsoleBytes));
            _consoleEntries = maximumConsoleEntries;
            _consoleBudget = maximumConsoleBytes - ConsoleMarkerBytes;
            _maximumResponses = maximumResponses;
            _responseBytes = maximumBytes - markerReservationBytes;
        }

        //◆ BoundInference:
        //◆   From:       Reset
        //◆   Warrants:   Start fresh accounting after the owning window is renewed. Reading counts alone never
        //◆               replenishes quotas.
        internal void Reset()
        {
            lock (_gate)
            {
                _received = _retained = _dropped = _malformed = _nonHttp = _excluded = 0;
                _consoleReceived = _consoleRetained = _consoleDropped = _consoleDroppedBytes = 0;
                _bytes = _consoleBytes = 0;
                _exact = true;
            }
        }

        internal bool Admit(bool http, int status, bool malformed, int encodedBytes)
        {
            lock (_gate)
            {
                _received = Increment(_received);
                if (malformed || http && (status < 100 || status > 599)) { _malformed = Increment(_malformed); return false; }
                if (!http) { _nonHttp = Increment(_nonHttp); return false; }
                if (status < 500) { _excluded = Increment(_excluded); return false; }
                if (encodedBytes < 0) { _malformed = Increment(_malformed); return false; }
                if (_retained >= _maximumResponses || encodedBytes > _responseBytes - _bytes) { _dropped = Increment(_dropped); return false; }
                _retained = Increment(_retained);
                _bytes += encodedBytes;
                return true;
            }
        }

        internal void MarkUncertain() { lock (_gate) _exact = false; }

        internal HttpWindowCounts Read()
        {
            lock (_gate) return new HttpWindowCounts(_received, _retained, _dropped, _malformed, _nonHttp, _excluded, _bytes, _exact);
        }

        //◆ Invariant:    The reserved omission slot is outside the entry quota and inside the byte cap.
        internal bool AdmitConsole(int encodedBytes)
        {
            if (encodedBytes < 0) throw new ArgumentException(nameof(encodedBytes));
            lock (_gate)
            {
                _consoleReceived = Increment(_consoleReceived);
                if (_consoleRetained >= _consoleEntries || encodedBytes > _consoleBudget - _consoleBytes)
                {
                    _consoleDropped = Increment(_consoleDropped);
                    if (_consoleDroppedBytes > long.MaxValue - encodedBytes) { _consoleDroppedBytes = long.MaxValue; _exact = false; }
                    else _consoleDroppedBytes += encodedBytes;
                    return false;
                }
                _consoleRetained = Increment(_consoleRetained);
                _consoleBytes += encodedBytes;
                return true;
            }
        }

        internal void ConsoleUnprocessed()
        {
            lock (_gate) { _consoleReceived = Increment(_consoleReceived); _consoleDropped = Increment(_consoleDropped); _exact = false; }
        }

        internal ConsoleWindowCounts ReadConsole()
        {
            lock (_gate) return new ConsoleWindowCounts(_consoleReceived, _consoleRetained, _consoleDropped, _consoleDroppedBytes, _consoleBytes, _exact);
        }

        private long Increment(long value)
        {
            if (value == long.MaxValue) { _exact = false; return value; }
            return value + 1;
        }
    }
}
