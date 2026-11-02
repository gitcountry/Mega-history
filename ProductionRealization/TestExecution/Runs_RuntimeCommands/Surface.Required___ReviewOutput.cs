//◆ Render one bounded review result directly to an owned, verified stage before stdout.
//◆ Best-known arts: bounded streaming; verified staging; one semantic representation.
//◇ Minimal sufficiency: no Measure twins, secondary DTO graph or generic serializer framework.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IReviewOutput
    {
        bool OutputAttempted { get; }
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
        //◆ Streams the same held verified stage to one create-new destination file (e.g. --report-file);
        //◆ never stdout, never a reopened source. Written requires the destination's own flush and close
        //◆ to actually complete; a second call never writes a second destination.
        OutputWriteStatus PublishFile(string directory, string fileName);
        OutputRetirement Abandon(MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal enum OutputStageStatus { Opened, Verified, Refused, Unavailable, Expired, Cancelled }
    internal enum OutputPublishStatus { Published, FailedOrPartial }
    internal enum OutputRetirement { Retired, Owed }
}
