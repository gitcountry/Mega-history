//◆ Scope:        Refuses issuance because binding and retiring a frame stream author no browser effect.
//◆ Best-known arts: strict test double; forbidden-interaction checks.
//◇ Minimal sufficiency: A refusal exposes accidental effect work without an authorization engine.
using System;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class UncalledFrameAuthorization : IEffectAuthorization
    {
        private int _calls;
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected effect issuance");
        }
    }
}
