// ◆ Intent only: owed unit cases for Submits_CapturedEvidence; no Fact exists yet.

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] Owed: sample batch identity through the declared path. QueueSamples forms each batch once
    //   (AdmitBatch), and every RecordSamples attempt for it carries that batch's BatchSequence and frozen samples:
    //   - a lost reply then a retry sends the same sequence and samples; the retry's Existing establishes the batch;
    //   - the next batch takes the next sequence, so batch A, batch B, then A's retry never re-sends A as new;
    //   - samples queued while A is in flight join B, never A;
    //   - a new producer generation starts its own sequence at 0;
    //   - a refused batch is Degraded; one still unknown after Flush's last attempt is DeliveryUnconfirmed.
    //   No fixture assigns a BatchSequence of its own.
    internal sealed class Submits_CapturedEvidenceUnitTest
    {
    }
}
