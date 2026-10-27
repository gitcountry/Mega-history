// ◆ A consumer-owned script stop for the live control in a cooperation without a runner channel: it records the timeout
//   notices the deadline course answers the runner with.
using System.Collections.Generic;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not the runner channel: no request is outstanding, so a notice is answered NoOutstanding and kept.
    //   The channel's own delivery stays the fixture's separate proof.
    internal sealed class RecordingScriptStop : IScriptStop
    {
        private readonly object _gate = new object();
        private readonly List<ScriptStopRequest> _notices = new List<ScriptStopRequest>();

        internal ScriptStopRequest[] Notices { get { lock (_gate) return _notices.ToArray(); } }

        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request)
        {
            lock (_gate) _notices.Add(request);
            return ScriptStopAnswer.NoOutstanding;
        }
    }
}
