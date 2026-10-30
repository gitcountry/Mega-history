// ◆ Internal text/V1 encoding and complete stage custody over this entry owner's typed review answers.
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Preserve ReviewText's text grammar or FORMAT-JSON-V1. One synchronous document at a time, with
    //   fixed encoding buffers. Begin(null,null)
    //   measures the exact encoding; repeating the same typed writes with that length/digest owns one fresh stage.
    //   Complete qualifies the full stage before Publish attempts stdout. Abandon reclaims only that owned stage.
    //   After OutputAttempted, failure permits no second document. No background activity or retrieval callbacks.
    //   Entry owns page acquisition/order/presence under the original source and cut; these operations only encode
    //   the actual typed values. Cuts/input digests keep their declared disclosure exclusions.
    internal interface IReviewOutput
    {
        bool IsJson { get; }
        bool OutputAttempted { get; }
        // [Constraint] Reserve the selected route's prospective caller-held return graphs before its first source
        //   read, including old/incoming pages and first-page references still held during nested traversal.
        void ReserveCaller(long maximumBytes);
        void ReportFailure(string reason);
        void Begin(long? measuredBytes, string measuredDigest);
        void Complete(out long bytes, out string digest);
        void Publish();
        void Abandon();
        void LocateStart(LocateRequest request, LocateAnswer answer, int exit);
        void LocatedStart(LocatedExecution value, bool failureItemsPresent);
        void LocatedEnd(LocatedExecution value, bool failureItemsPresent);
        void LocateEnd(LocateAnswer answer);
        void OverviewStart(OpenReviewRequest request, ReviewAnswer answer, int exit, bool failureItemsPresent);
        void OverviewSpine(ReviewAnswer answer, bool failureItemsPresent, bool coveragePresent);
        void OverviewEnd(ReviewAnswer answer, bool coveragePresent);
        void FailureItems(ReviewFailureItemsPage page);
        void Coverage(ReviewCoveragePage page);
        void RowsStart(ReadReviewRequest request, ReviewSlice answer, int exit);
        void IndexStart(IndexEntry value, bool usesPresent);
        void ItemUses(ReviewItemUsesPage page);
        void IndexEnd(IndexEntry value, bool usesPresent);
        void RowsEnd(ReviewSlice answer);
        void Series(ReadSeriesRequest request, SeriesAnswer answer, int exit);
        void Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer, string outputPath,
            bool? referenceMatched, bool? wholeItemDigestMatched, OperatorOutputWrite? written, int exit);
        void Error(string view, string stage, string reason, int exit);
    }
}
