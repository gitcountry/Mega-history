// ◆ Reads the durable release facts, binds the handoff and answers an earlier execution's settlement; owns no durable
//   truth.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    // [Constraint] Owns: the live release conditions, read from durable facts: binding the live handoff, and reading an
    //   earlier execution's settlement for the runner gate. An advanced epoch is one piece of evidence that the binding
    //   tenure ended; every other settlement fact is still required. Does not: hold durable truth or release authority.
    internal sealed class LiveHandoff : ILiveHandoff
    {
        internal LiveHandoff(IExecutionRead history, IAuthorityRead authority, IEvidenceFinalization finalization, IEvidenceRead evidence, IHostObservation observation) { throw new NotImplementedException(); }
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
