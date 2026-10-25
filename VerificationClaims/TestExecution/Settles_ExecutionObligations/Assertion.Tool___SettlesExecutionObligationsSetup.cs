// ◆ Calibrates this box's setup cleanup: a dispatch worker that never returns is reported by Dispose after its bounded
//   join, never passed over in silence; a healthy setup disposes quietly.
using System;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    public sealed class SettlesExecutionObligationsSetupToolTest
    {
        // [Constraint] a dispatch that ignores cancellation until the case opens its gate (bounded): Dispose throws
        //   naming one worker still running; the gate is then opened so the worker ends.
        [Fact]
        public void Dispose_ReportsIncompleteCleanup_WhenAWorkerNeverReturns()
        {
            using (var stuck = new StuckDispatch())
            {
                var setup = new SettlesExecutionObligationsSetup();
                var box = new ExecutionObligationsOffer(null, null, null, null, stuck);
                setup.StartWorker(box, new RunDispatchRequest(ObligationsWorld.Root(), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), null));
                Assert.True(stuck.Entered.Wait(TimeSpan.FromSeconds(10)), "the stuck worker never started");
                InvalidOperationException reported = Assert.Throws<InvalidOperationException>(() => setup.Dispose());
                Assert.Contains("1 dispatch worker(s) still running", reported.Message);
            }
        }

        [Fact]
        public void Dispose_IsQuiet_WhenEveryWorkerReturned()
        {
            new SettlesExecutionObligationsSetup().Dispose();
        }

        private sealed class StuckDispatch : IWorkDispatch, IDisposable
        {
            internal ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);
            private readonly ManualResetEventSlim _gate = new ManualResetEventSlim(false);

            public DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation)
            {
                Entered.Set();
                _gate.Wait(TimeSpan.FromSeconds(60));
                return new DispatchSummary(DispatchExit.Cancelled, 0, 0);
            }

            public void Dispose() { _gate.Set(); }
        }
    }
}
