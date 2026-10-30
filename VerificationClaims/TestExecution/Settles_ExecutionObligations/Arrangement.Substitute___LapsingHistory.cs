// ◆ Controlled history read for the Settles_ExecutionObligations -> Enforces_SingleExecutionWriter Pair: each read
//   passes the request's cut on the shared logical clock and answers Expired, as a history owner whose cut lapsed
//   while its read acted does.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class LapsingHistory : IExecutionRead
    {
        private readonly FakeTimeProvider _clock;

        internal LapsingHistory(FakeTimeProvider clock) { _clock = clock; }

        internal int Reads { get; private set; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Reads++;
            _clock.Advance(request.Cut.Bound + TimeSpan.FromSeconds(1));
            return new ReadExecutionResult(ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        // [Constraint] this substitute admits no cursor or retained read state.
        public void ReleaseRead(ExecutionReadCursor cursor) { }
    }
}
