//◆ Scope: Reports one provider frame loss when the Capture test retires the frame stream.
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class ProviderLossOnRetirement : IFrameStreamControl
    {
        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        {
            return new FrameControlAnswer(FrameControlStatus.Started, default(BrowserRefusal));
        }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        { first = null; return false; }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(0L, false); }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider,
                1L, true, 1, 0, 0L, false, null, null, null, null, 0);
            return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                ImmutableArray.Create(loss));
        }
    }
}
