// ◆ Exact retained references and read pins; only execution keys fold ASCII case.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal static class ReviewBindings
    {
        internal static bool Execution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int at = 0; at < a.Length; at++)
            {
                char left = a[at], right = b[at];
                if (left >= 'A' && left <= 'Z') left = (char)(left + ('a' - 'A'));
                if (right >= 'A' && right <= 'Z') right = (char)(right + ('a' - 'A'));
                if (left != right) return false;
            }
            return true;
        }
        internal static bool Binding(ExecutionBinding a, ExecutionBinding b)
        {
            return a != null && b != null && a.Root != null && b.Root != null &&
                Text(a.Root.Identity, b.Root.Identity) && Execution(a.ExecutionId, b.ExecutionId) &&
                Text(a.ActivationId, b.ActivationId);
        }
        internal static bool Item(EvidenceReference a, EvidenceReference b)
        {
            return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.ItemId, b.ItemId) &&
                a.InventoryRevision == b.InventoryRevision && Text(a.Generation, b.Generation) &&
                a.Length == b.Length && Text(a.Sha256, b.Sha256);
        }
        internal static bool Job(JobRef a, JobRef b)
        {
            return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.JobId, b.JobId) &&
                Text(a.TriggerId, b.TriggerId) && a.AcceptedRevision == b.AcceptedRevision;
        }
        internal static bool Command(CommandReference a, CommandReference b)
        {
            return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) &&
                Text(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }
        internal static bool Inventory(InventoryReadPin a, InventoryReadPin b)
        {
            return a != null && b != null && Binding(a.Binding, b.Binding) && a.Revision == b.Revision &&
                a.CommittedEndOffset == b.CommittedEndOffset && Text(a.TailDigest, b.TailDigest);
        }
        internal static bool History(ExecutionHistoryPin a, ExecutionHistoryPin b)
        {
            return a != null && b != null && Binding(a.Binding, b.Binding) && a.Revision == b.Revision &&
                a.CommittedEndOffset == b.CommittedEndOffset && Text(a.TailDigest, b.TailDigest);
        }
        internal static bool File(PublishedFile a, PublishedFile b)
        {
            return a != null && b != null && Text(a.RelativePath, b.RelativePath) && a.Length == b.Length && Text(a.Sha256, b.Sha256);
        }
        internal static bool Publication(PublicationRef a, PublicationRef b)
        {
            return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) &&
                Text(a.NamespaceName, b.NamespaceName) && Text(a.ManifestDigest, b.ManifestDigest) &&
                File(a.FoundationFile, b.FoundationFile) && a.FileCount == b.FileCount && a.BundleEncoding == b.BundleEncoding;
        }
        internal static bool Failure(PublicationFailure a, PublicationFailure b)
        {
            // [Constraint] count is qualified knowledge, not identity: a caller's unknown or invented zero cannot
            //   replace it.
            return a != null && b != null && a.Reason == b.Reason && Text(a.ManifestDigest, b.ManifestDigest) &&
                File(a.Record, b.Record) && a.FormatVersion == b.FormatVersion;
        }
        internal static bool Text(string a, string b) { return string.Equals(a, b, StringComparison.Ordinal); }
    }
}
