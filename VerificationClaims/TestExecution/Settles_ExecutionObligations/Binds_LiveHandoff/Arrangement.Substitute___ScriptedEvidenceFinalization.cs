// ◆ Controlled inventory finalization for the live-handoff unit: answers one scripted BindHandoff result, records each
//   request, and counts any seal or cleanup call, which the handoff must never make.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedEvidenceFinalization : IEvidenceFinalization
    {
        private readonly List<HandoffRequest> _requests = new List<HandoffRequest>();

        internal ScriptedEvidenceFinalization(HandoffAnswer answer) { Answer = answer; }

        internal HandoffAnswer Answer { get; set; }
        internal IReadOnlyList<HandoffRequest> Requests { get { return _requests; } }
        internal int SealOrCleanupCalls { get; private set; }

        public HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            return Answer;
        }

        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation)
        {
            SealOrCleanupCalls++;
            throw new InvalidOperationException("the live handoff never seals");
        }

        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation)
        {
            SealOrCleanupCalls++;
            throw new InvalidOperationException("the live handoff never records cleanup");
        }
    }
}
