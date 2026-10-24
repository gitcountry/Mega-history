// ◆ The Run and Waiter process-held lock files in the configured scope.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IDispatchExclusion
    {
        DispatchHold TryTake(DispatchLock which, MonotonicCut cut, CancellationToken cancellation);
        void Close(DispatchHold hold);
    }

    internal enum DispatchLock { Run, Waiter }
    internal enum DispatchHoldStatus { Held, Busy, Unavailable, Expired }

    internal sealed class DispatchHold
    {
        internal DispatchHold(DispatchHoldStatus status, DispatchLock which) { Status = status; Which = which; }
        internal DispatchHoldStatus Status { get; }
        internal DispatchLock Which { get; }
    }
}
