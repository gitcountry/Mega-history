// ◆ Exclusively opened lock files; released by handle close or process exit.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchExclusion : IDispatchExclusion
    {
        internal DispatchExclusion(string directory, TimeProvider time) { throw new NotImplementedException(); }
        public DispatchHold TryTake(DispatchLock which, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Close(DispatchHold hold) { throw new NotImplementedException(); }
    }
}
