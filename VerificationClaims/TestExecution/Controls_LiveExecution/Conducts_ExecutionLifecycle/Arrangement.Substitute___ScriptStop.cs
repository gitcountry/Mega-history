// ◆ A recording stop contract (IScriptStop): every timeout notice the lifecycle sends, answered Enqueued.
using System.Collections.Generic;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class RecordingStop : IScriptStop
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly List<ScriptStopRequest> _requests = new List<ScriptStopRequest>();

        internal RecordingStop(CallJournal journal) { _journal = journal; }

        internal ScriptStopRequest[] Requests { get { lock (_gate) return _requests.ToArray(); } }

        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request)
        {
            _journal.Add("AnswerTimeout");
            lock (_gate) _requests.Add(request);
            return ScriptStopAnswer.Enqueued;
        }
    }
}
