// ◆ Scripted history committer protocol for the catalog's own tests: history reads answer as queued, and a freeze is
//   recorded and stops the case, since only the real committer can construct its answer.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] a case that reaches Freeze proves the catalog got that far with exactly the recorded request; how
    //   the catalog maps the committer's answers is a box claim with the real committer (M1).
    internal sealed class FreezeReached : Exception
    {
        internal FreezeReached(ActivationFreeze freeze) { Freeze = freeze; }
        internal ActivationFreeze Freeze { get; }
    }

    internal sealed class ScriptedHistory : IActivationCommit, IExecutionRead
    {
        private readonly List<string> _calls;
        internal ScriptedHistory(List<string> calls) { _calls = calls; }

        internal Queue<ReadExecutionResult> Reads { get; } = new Queue<ReadExecutionResult>();
        internal List<ReadExecutionRequest> Requests { get; } = new List<ReadExecutionRequest>();
        internal List<ExecutionReadCursor> Released { get; } = new List<ExecutionReadCursor>();
        // [Constraint] runs on every read before it answers; lets a case move the controlled clock.
        internal Action OnRead { get; set; }

        public ActivationCommitAnswer Freeze(ActivationFreeze freeze, CancellationToken cancellation)
        {
            _calls.Add("history.freeze");
            throw new FreezeReached(freeze);
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            _calls.Add("history.read");
            Requests.Add(request);
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("catalog only reads Summary");
            OnRead?.Invoke();
            return Reads.Count == 0 ? Status(ReadExecutionStatus.ExecutionAbsent, RefusalExplanation.None) : Reads.Dequeue();
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { Released.Add(cursor); }

        internal static ExecutionHistoryPin Pin(ActivationSnapshot activation)
        { return new ExecutionHistoryPin(activation.Binding, Math.Max(1, activation.Revision), 256, new string('a', 64)); }

        internal static ReadExecutionResult Found(ActivationSnapshot activation)
        {
            return new ReadExecutionResult(new ExecutionReadPage(Pin(activation), ExecutionReadSelection.ForSummary(),
                new ExecutionSummary(activation, null, null, 0, 0, 0, null, false)));
        }

        internal static ReadExecutionResult Status(ReadExecutionStatus status, RefusalExplanation refusal)
        {
            return new ReadExecutionResult(status, ReadUnavailableReason.None, refusal);
        }
    }
}
