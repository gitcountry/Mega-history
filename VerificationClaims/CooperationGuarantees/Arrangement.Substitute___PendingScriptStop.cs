// ◆ C23 has no executing line or runner transport; the deadline's actual stop request is recorded, not a child exit.
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingScriptStop : IScriptStop
    {
        internal ScriptStopRequest Last { get; private set; }
        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request) { Last = request; return ScriptStopAnswer.NoOutstanding; }
    }
}
