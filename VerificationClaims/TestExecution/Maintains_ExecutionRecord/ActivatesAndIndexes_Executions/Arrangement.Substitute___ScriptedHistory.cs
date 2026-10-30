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
            OnRead?.Invoke();
            return Reads.Count == 0 ? Status(ReadExecutionStatus.Absent, RefusalExplanation.None) : Reads.Dequeue();
        }

        internal static ReadExecutionResult Found(ActivationSnapshot activation)
        {
            return new ReadExecutionResult(ReadExecutionStatus.Found, new ExecutionSnapshot(activation, 1, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, null, null), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        internal static ReadExecutionResult Status(ReadExecutionStatus status, RefusalExplanation refusal)
        {
            return new ReadExecutionResult(status, null, ReadUnavailableReason.None, refusal);
        }
    }
}
