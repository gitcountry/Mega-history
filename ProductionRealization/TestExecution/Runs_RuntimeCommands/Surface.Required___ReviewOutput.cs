//◆ Scope: Renders a bounded review result into an owned, verified stage before stdout.
//◆ Best-known arts: bounded streaming; verified staging; one semantic representation.
//◇ Minimal sufficiency: no Measure twins, secondary DTO graph or generic serializer framework.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionReview.Serves_ReviewReads;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IReviewOutput
    {
        OutputStageStatus Begin(string view, OutputFormat format, MonotonicCut cut, CancellationToken cancellation);
        void Locate(LocateRequest request, LocateAnswer answer, int exit);
        void Overview(OpenReviewRequest request, ReviewAnswer answer, int exit);
        void Rows(ReadReviewRequest request, ReviewSlice answer, int exit);
        void Series(ReadSeriesRequest request, SeriesAnswer answer, int exit);
        void Failures(ReadReviewFailureItemsRequest request, ReviewFailureItemsPage answer, int exit);
        void Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer,
            string outputPath, OutputWriteStatus? written, int exit);
        void FinalWait(FinalWaitRequest request, FinalWaitAnswer answer);
        OutputStageStatus Complete(out long length, out string digest);
        //◆ BoundInference:
        //◆   From:       A failed Publish after Complete verified the whole stage.
        //◆   Warrants:   Stdout may already contain a prefix.
        //◆ Duty:
        //◆   When:       Publication fails.
        //◆   Actor:      Review output owner.
        //◆   Do:         Suppress a second stdout document.
        OutputPublishStatus Publish();
        //◆ Duty:
        //◆   Actor:      Review output owner.
        //◆   Do:         Lend the verified stage once to the destination owner. Require its complete no-replace move
        //◆               for Written.
        OutputWriteStatus PublishFile(string directory, string fileName);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputStageStatus { Opened, Verified, Refused, Unavailable, Expired, Cancelled }
    internal enum OutputPublishStatus { Published, FailedOrPartial }
    internal enum OutputRetirement { Retired, Owed }
}
