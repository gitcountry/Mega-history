// ◆ The current execution's line settings: the operation timeout (10 s default, set within 100 ms to 90 s, reset to
//   default) and the session its establish line opened.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal sealed class LineStanding
    {
        // [Constraint] the timeout for the next line to arrive, with its source (default, set or reset); read once per
        //   line by AuthoredLineProtocol, which owns the only read. A Set or Reset changes it for later lines only.
        internal TimeSpan Timeout(string executionId, out string source) { throw new NotImplementedException(); }
        internal void SetTimeout(string executionId, TimeSpan timeout) { throw new NotImplementedException(); }
        internal void ResetTimeout(string executionId) { throw new NotImplementedException(); }

        // [Constraint] Set only from an Established answer to this execution's establish line; cleared by its end
        //   line's Ended answer.
        internal bool TryCurrentSession(string executionId, out SessionRef session) { throw new NotImplementedException(); }
        internal void SessionEstablished(string executionId, SessionRef session) { throw new NotImplementedException(); }
        internal void SessionEnded(string executionId, SessionRef session) { throw new NotImplementedException(); }
    }
}
