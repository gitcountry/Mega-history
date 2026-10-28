// ◆ Refuses effect issuance: binding or retiring a frame stream performs no authored browser effect.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class UncalledFrameAuthorization : IEffectAuthorization
    {
        private int _calls;
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        public IssueResult AuthorizeEffect(IssueRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected effect issuance");
        }
    }
}
