// ◆ Matching verified output, no non-terminal pin, not required or an admitted still, producer retired.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    internal sealed class RetentionRules : IRetentionRules
    {
        public RetentionDecision Decide(RetentionView view, JobRef job, EvidenceReference verifiedOutput, ImmutableArray<EvidenceReference> inputs) { throw new NotImplementedException(); }
        public RetentionDecision ConfirmDeletion(RetentionView view, RemovalObservation observed) { throw new NotImplementedException(); }
    }
}
