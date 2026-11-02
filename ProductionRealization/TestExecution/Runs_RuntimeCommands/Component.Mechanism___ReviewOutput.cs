//◆ Own direct plain/JSON rendering, bounded stage growth, readback verification and stdout.
//◆ Best-known arts: bounded streaming; verified publication; exact encoding.
//◇ Minimal sufficiency: direct view writes need no full strings, Measure twins or secondary DTO graph.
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
    internal sealed class ReviewOutput : IReviewOutput
    {
        public ReviewOutput(string stageRoot, int bufferBytes, long maximumOutputBytes, TimeProvider time)
        { throw new NotImplementedException(); }
        public bool OutputAttempted { get { throw new NotImplementedException(); } }
        public OutputStageStatus Begin(string view, OutputFormat format, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public void Locate(LocateRequest request, LocateAnswer answer, int exit)
        { throw new NotImplementedException(); }
        public void Overview(OpenReviewRequest request, ReviewAnswer answer, int exit)
        { throw new NotImplementedException(); }
        public void Rows(ReadReviewRequest request, ReviewSlice answer, int exit)
        { throw new NotImplementedException(); }
        public void Series(ReadSeriesRequest request, SeriesAnswer answer, int exit)
        { throw new NotImplementedException(); }
        public void Failures(ReadReviewFailureItemsRequest request, ReviewFailureItemsPage answer, int exit)
        { throw new NotImplementedException(); }
        public void Evidence(ReviewEvidenceRequest request, ReviewEvidenceAnswer answer,
            string outputPath, OutputWriteStatus? written, int exit)
        { throw new NotImplementedException(); }
        public void FinalWait(FinalWaitRequest request, FinalWaitAnswer answer)
        { throw new NotImplementedException(); }
        public OutputStageStatus Complete(out long length, out string digest)
        { throw new NotImplementedException(); }
        public OutputPublishStatus Publish()
        { throw new NotImplementedException(); }
        public OutputRetirement Abandon(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
