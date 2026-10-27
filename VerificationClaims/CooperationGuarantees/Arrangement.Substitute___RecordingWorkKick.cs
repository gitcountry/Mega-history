// ◆ A consumer-owned kick for the live control in a cooperation without a worker process: it records the executions the
//   released host kicks the shared worker for and launches nothing.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not the shipping kick: it does not launch the shared worker (the independent launch, the worker
    //   vector and the worker's own startup stay the shipping product's separate proofs). It keeps the one fact the
    //   live control owes the worker, that it kicked for this exact binding after its release, and answers Enqueued as
    //   an admitted launch request, which the contract says is never a settlement.
    internal sealed class RecordingWorkKick : IWorkKick
    {
        private readonly object _gate = new object();
        private readonly List<ExecutionBinding> _kicked = new List<ExecutionBinding>();

        internal ExecutionBinding[] Kicked { get { lock (_gate) return _kicked.ToArray(); } }

        public KickAnswer Kick(KickRequest request)
        {
            lock (_gate) _kicked.Add(request.Binding);
            return KickAnswer.Enqueued;
        }
    }
}
