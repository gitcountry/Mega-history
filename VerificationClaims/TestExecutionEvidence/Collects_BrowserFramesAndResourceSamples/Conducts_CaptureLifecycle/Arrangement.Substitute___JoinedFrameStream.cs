// ◆ A controlled frame stream: startup attempts are counted and fail, retirement answers joined with no loss.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class JoinedFrameStream : IFrameStreamControl
    {
        private readonly bool _allowEmptyMediaRead;
        internal JoinedFrameStream(bool allowEmptyMediaRead = false) { _allowEmptyMediaRead = allowEmptyMediaRead; }
        internal int StartAttempts { get; private set; }
        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            StartAttempts++;
            throw new InvalidOperationException("this controlled frame stream never starts");
        }

        public long ReadAdmitted(ExecutionBinding binding)
        {
            if (!_allowEmptyMediaRead) throw new InvalidOperationException("no frame is admitted without media");
            return 0;
        }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0, 0, FrameOwedStage.None, ImmutableArray<FrameLoss>.Empty);
        }
    }
}
