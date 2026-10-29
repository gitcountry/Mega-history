// ◆ Composes the Serves_ReviewReads box through its public factory over the given record reads and clock.
using System;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] each call composes a new box; the readiness rules inside are the box's own, never a substitute.
    internal static class ServesReviewReadsSetup
    {
        internal static ReviewReadsOffer ComposeBox(RecordOwners owners, TimeProvider time)
        {
            var limits = new ReviewReadsBoxOptions(RecordOwners.TransferBytes, RecordOwners.TransferBytes,
                RecordOwners.TransferBytes, RecordOwners.TransferBytes,
                128, 1048576, 8388608, 16, 2, 4194304, 67108864, 33554432, 16777216);
            return ReviewReadsBox.Create(owners, owners, owners, owners, time, limits);
        }

        internal static ReviewReadsOffer ComposePair(PairCatalog catalog, PairHistory history, IEvidenceRead evidence,
            AbsentPublication publication, TimeProvider time, SourceReadAdmissionLimits inventoryLimits)
        {
            var limits = new ReviewReadsBoxOptions(PairHistory.TransferBytes, inventoryLimits.MaxStateBytesPerRead,
                AbsentPublication.TransferBytes, PairCatalog.TransferBytes,
                128, 1048576, 8388608, 16, 2, 4194304, 16777216, 33554432, 16777216);
            return ReviewReadsBox.Create(catalog, history, evidence, publication, time, limits);
        }
    }
}
