//◆ Scope: Offers unavailable clock association for frame binding and refuses process or machine probes.
using System;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class FrameBindingObservation : IHostObservation
    {
        private int _calls;
        internal int UnexpectedCalls { get { return Volatile.Read(ref _calls); } }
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
            return null;
        }
    }
}
