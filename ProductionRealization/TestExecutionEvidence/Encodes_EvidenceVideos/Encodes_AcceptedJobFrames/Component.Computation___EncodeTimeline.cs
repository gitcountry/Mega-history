// ◆ The encode timeline: represented intervals from the accepted windows, and its comparison with the decoded samples.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        // [Constraint] each window clipped to [From, To]; frames ordered by ReceiptTick; each shown until the next
        //   frame's ReceiptTick, the last until To; lead-in gaps, empty and duplicate windows preserved; no fabricated
        //   occurrence and no trailing footage.
        internal static ImmutableArray<TimelineInterval> Represented(ImmutableArray<JobWindow> windows) { throw new NotImplementedException(); }

        // [Constraint] the represented intervals quantized to the decoded container's TimescaleHz with the rounding the
        //   real sink is observed to apply (an owed provider observation, recorded beside the accepted footage), then
        //   compared sample by sample; equal count and total with different interior timing is TimingDiffers. No
        //   tolerance or grid is invented here.
        internal static TimelineVerdict Compare(ImmutableArray<TimelineInterval> represented, DecodeBackOutcome decoded) { throw new NotImplementedException(); }
    }
}
