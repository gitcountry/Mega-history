// ◆ Internal fixed-schema encoding over this entry owner's existing typed review answers.
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] FORMAT-JSON-V1. Synchronous method-local encoding only: no I/O, retained activity or callbacks.
    //   Values are the actual request/answer; cuts and input digests have the declared disclosure exclusions.
    internal interface IReviewJson
    {
        string Locate(LocateRequest request, LocateAnswer answer, int exit);
        string Overview(OpenReviewRequest request, ReviewAnswer answer, int exit);
        string Rows(ReadReviewRequest request, ReviewSlice answer, int exit);
        string Series(Mega.TestExecutionEvidence.Maintains_EvidenceInventory.ReadSeriesRequest request,
            Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SeriesAnswer answer, int exit);
        string Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer, string outputPath,
            bool? referenceMatched, bool? wholeItemDigestMatched, OperatorOutputWrite? written, int exit);
        string Error(string view, string stage, string reason, int exit);
    }
}
