// ◆ Exclusively opened lock files; released by handle close or process exit.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchExclusion : IDispatchExclusion
    {
        private readonly string _directory;
        private readonly TimeProvider _time;

        internal DispatchExclusion(string directory, TimeProvider time)
        {
            _directory = directory;
            _time = time;
        }

        public DispatchHold TryTake(DispatchLock which, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Close(DispatchHold hold) { throw new NotImplementedException(); }
    }
}
