// ◆ The current execution's line settings: the operation timeout (10 s default, set within 100 ms to 90 s, reset to
//   default) and the session its establish line opened.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] State: one private gate guards the standing of one execution, the one this private host serves. A
    //   different execution starts again from the defaults, so an execution never inherits another's setting or
    //   session. The standing is keyed by the execution id with only its ASCII letters folded to lower case at entry,
    //   compared ordinally, so ids differing only in ASCII letter case are one execution and no other character is
    //   folded. The winning sources it reports are recorded vocabulary: "default", "set" and "reset".
    internal sealed class LineStanding
    {
        internal const string DefaultSource = "default";
        internal const string SetSource = "set";
        internal const string ResetSource = "reset";
        private readonly object _gate = new object();
        private string _executionKey;
        private TimeSpan _timeout = CommandSemantics.DefaultTimeout;
        private string _source = DefaultSource;
        private SessionRef _session;

        // [Constraint] the timeout for the next line to arrive, with its source (default, set or reset); read once per
        //   line by AuthoredLineProtocol, which owns the only read. A Set or Reset changes it for later lines only.
        internal TimeSpan Timeout(string executionId, out string source)
        {
            lock (_gate)
            {
                Select(executionId);
                source = _source;
                return _timeout;
            }
        }

        // [Constraint] Precondition: CommandSemantics.InSettableRange(timeout); a setting outside it is never applied
        //   (the line fails instead), so a call outside it is refused with ArgumentException and changes nothing.
        internal void SetTimeout(string executionId, TimeSpan timeout)
        {
            if (!CommandSemantics.InSettableRange(timeout)) throw new ArgumentException("an operation timeout outside 100 ms to 90 s is never applied", nameof(timeout));
            lock (_gate)
            {
                Select(executionId);
                _timeout = timeout;
                _source = SetSource;
            }
        }

        internal void ResetTimeout(string executionId)
        {
            lock (_gate)
            {
                Select(executionId);
                _timeout = CommandSemantics.DefaultTimeout;
                _source = ResetSource;
            }
        }

        // [Constraint] Set only from an Established answer to this execution's establish line; cleared by its end
        //   line's Ended answer.
        internal bool TryCurrentSession(string executionId, out SessionRef session)
        {
            lock (_gate)
            {
                Select(executionId);
                session = _session;
                return session != null;
            }
        }

        internal void SessionEstablished(string executionId, SessionRef session)
        {
            lock (_gate)
            {
                Select(executionId);
                _session = session;
            }
        }

        // [Constraint] clears the current session only when it is exactly this one (same session id and occurrence);
        //   another session's end changes nothing.
        internal void SessionEnded(string executionId, SessionRef session)
        {
            lock (_gate)
            {
                Select(executionId);
                if (_session != null && session != null && string.Equals(_session.SessionId, session.SessionId, StringComparison.Ordinal) && _session.Occurrence == session.Occurrence) _session = null;
            }
        }

        // [Constraint] Under the gate: a different execution starts from the defaults.
        private void Select(string executionId)
        {
            string key = AsciiLower(executionId);
            if (string.Equals(_executionKey, key, StringComparison.Ordinal)) return;
            _executionKey = key;
            _timeout = CommandSemantics.DefaultTimeout;
            _source = DefaultSource;
            _session = null;
        }

        // [Constraint] The execution id with only 'A' to 'Z' folded to lower case; null stays null.
        private static string AsciiLower(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int at = 0; at < executionId.Length; at++)
            {
                char c = executionId[at];
                folded[at] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }
    }
}
