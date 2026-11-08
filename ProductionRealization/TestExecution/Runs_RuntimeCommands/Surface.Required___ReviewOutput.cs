//◆ Render one bounded review result directly to an owned, verified stage before stdout.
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
        //◆ Complete verifies the entire stage; a failed Publish may have emitted a prefix and forbids a second stdout
        //◆ document.
        OutputPublishStatus Publish();
        //◆ Lends the verified stage once to the destination owner. Written requires its complete no-replace move.
        OutputWriteStatus PublishFile(string directory, string fileName);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputStageStatus { Opened, Verified, Refused, Unavailable, Expired, Cancelled }
    internal enum OutputPublishStatus { Published, FailedOrPartial }
    internal enum OutputRetirement { Retired, Owed }
}
