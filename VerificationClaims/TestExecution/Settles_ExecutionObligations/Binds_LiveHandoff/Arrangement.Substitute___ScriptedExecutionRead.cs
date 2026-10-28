// ◆ Controlled history read for the live-handoff unit: answers its scripted ReadExecution results in order (the last
//   one repeating) and records each request it received with its token.
using System.Collections.Generic;
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedExecutionRead : IExecutionRead
    {
        private readonly List<ReadExecutionRequest> _requests = new List<ReadExecutionRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();
        private readonly Queue<ReadExecutionResult> _later = new Queue<ReadExecutionResult>();

        internal ScriptedExecutionRead(ReadExecutionResult answer) { Answer = answer; }

        internal ReadExecutionResult Answer { get; set; }
        internal Action OnRead { get; set; }
        internal readonly List<ExecutionReadCursor> Released = new List<ExecutionReadCursor>();
        internal IReadOnlyList<ReadExecutionRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        // [Constraint] the answers of the following reads, one each in order; after them Answer repeats.
        internal void Then(params ReadExecutionResult[] answers) { foreach (ReadExecutionResult answer in answers) _later.Enqueue(answer); }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("handoff needs only Summary");
            OnRead?.Invoke();
            ReadExecutionResult answer = Answer;
            if (_later.Count > 0) Answer = _later.Dequeue();
            return answer;
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { Released.Add(cursor); }
    }
}
