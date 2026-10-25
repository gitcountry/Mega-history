// ◆ Submissions admitted but not yet established, with their reservations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    internal sealed class PendingSubmissions
    {
        internal void Add(string submissionId) { throw new NotImplementedException(); }
        internal void Establish(string submissionId) { throw new NotImplementedException(); }
        internal ImmutableArray<string> Owed() { throw new NotImplementedException(); }

        // [Constraint] forms one sample batch from the pending samples: the next BatchSequence of the scope's
        //   ResourceProducer (0 first, one per formed batch, never wrapped or reused; exhausting it is a defect, never
        //   batch 0 again), with the samples frozen as they are now. The batch is retained, identity and samples
        //   together, until it is established or ends as a gap; it is never derived from time, content, grant or cut.
        internal PendingBatch AdmitBatch(ImmutableArray<MachineSample> samples) { throw new NotImplementedException(); }

        // [Constraint] the formed batch still owed a delivery attempt, unchanged since AdmitBatch; null when none.
        internal PendingBatch OwedBatch() { throw new NotImplementedException(); }

        internal void EstablishBatch(long batchSequence) { throw new NotImplementedException(); }
    }
}
