//◆ Scope:        Refuses host reads in frame-binding-only Box cases; no page or native observation.
//◆ Best-known arts: strict test double; forbidden-interaction checks.
//◇ Minimal sufficiency: A refusal avoids an unrelated host observation fixture.
using System;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class UncalledFrameObservation : IHostObservation
    {
        private int _calls;
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process observation");
        }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected machine observation");
        }
        public ClockReading ReadClock()
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected host clock observation");
        }
    }
}
