// ◆ Controlled host observation for the live-handoff unit: answers one scripted ObserveProcesses result and records
//   each request with its token, running an optional probe as it observes; machine samples and clock reads are
//   never reached.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedHostObservation : IHostObservation
    {
        private readonly List<ObserveProcessesRequest> _requests = new List<ObserveProcessesRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();

        internal ScriptedHostObservation(ObserveProcessesResult answer) { Answer = answer; }

        internal ObserveProcessesResult Answer { get; set; }
        internal System.Action Observing { get; set; }
        internal IReadOnlyList<ObserveProcessesRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            if (Observing != null) Observing();
            return Answer;
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw Unreached(); }
        public ClockReading ReadClock() { throw Unreached(); }

        private static Exception Unreached() { return new InvalidOperationException("not part of the live-handoff unit's protocol"); }
    }
}
