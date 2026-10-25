// ◆ Controlled history read for the live-handoff unit: answers one scripted ReadExecution result and records each
//   request it received with its token.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedExecutionRead : IExecutionRead
    {
        private readonly List<ReadExecutionRequest> _requests = new List<ReadExecutionRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();

        internal ScriptedExecutionRead(ReadExecutionResult answer) { Answer = answer; }

        internal ReadExecutionResult Answer { get; set; }
        internal IReadOnlyList<ReadExecutionRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            return Answer;
        }
    }
}
