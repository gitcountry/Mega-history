// ◆ The frame stream as capture's lifecycle cases need it without media: it never starts, and its retirement answers
//   joined with no loss.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class JoinedFrameStream : IFrameStreamControl
    {
        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            throw new InvalidOperationException("no frame stream starts without media");
        }

        public long ReadAdmitted(ExecutionBinding binding)
        {
            throw new InvalidOperationException("no frame is admitted without media");
        }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0, 0, FrameOwedStage.None, ImmutableArray<FrameLoss>.Empty);
        }
    }
}
