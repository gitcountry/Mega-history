// ◆ Consumer-local host observation: reports each asked process in the world's HostState, after running the world's
//   Observing step (a write the host makes before it is observed); journaled.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldHostObservation : IHostObservation
    {
        private readonly ObligationsWorld _world;

        internal WorldHostObservation(ObligationsWorld world) { _world = world; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            _world.Note("ObserveProcesses");
            Action observing = _world.Observing;
            if (observing != null) observing();
            var standings = ImmutableArray.CreateBuilder<ProcessStanding>();
            foreach (ProcessRef process in request.Processes) standings.Add(new ProcessStanding(process, _world.HostState, new Measured<int>(Disposition.Unavailable, 0), null, null));
            return new ObserveProcessesResult(ReadingStatus.Found, standings.ToImmutable());
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw Unreached("SampleMachine"); }
        public ClockReading ReadClock() { throw Unreached("ReadClock"); }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the host observation"); }
    }
}
