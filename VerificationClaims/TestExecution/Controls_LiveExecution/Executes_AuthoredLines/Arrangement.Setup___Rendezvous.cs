// ◆ A test-owned hold that keeps one scripted call waiting until the case releases it.
using System;
using System.Threading;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] a test-owned hold: the held call signals that it entered and waits for Release. Every wait is
    //   bounded by Bound, a watchdog independent of the product's controlled time, and Dispose releases, so a failed
    //   assertion never leaves a call held.
    internal sealed class Rendezvous : IDisposable
    {
        internal static readonly TimeSpan Bound = TimeSpan.FromSeconds(20);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);

        internal void Enter()
        {
            _entered.Set();
            if (!_released.Wait(Bound)) throw new TimeoutException("the held call was never released");
        }

        internal void AwaitEntered()
        {
            if (!_entered.Wait(Bound)) throw new TimeoutException("the held call was never entered");
        }

        internal void Release()
        {
            _released.Set();
        }

        public void Dispose()
        {
            _released.Set();
        }
    }
}
