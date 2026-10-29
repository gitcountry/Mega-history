// ◆ Counts buffer startup attempts that return no established Begin; no protection or native storage is issued.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class UnstartedProtection : IFrameProtection
    {
        internal int BeginAttempts { get; private set; }
        public BufferBegin Begin(CaptureScope scope) { BeginAttempts++; return null; }
        public ProtectionAnswer Protect(FrameProtectionRequest request) { throw new InvalidOperationException("no protection was issued"); }
        public ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough) { throw new InvalidOperationException("no protection was issued"); }
        public ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end) { throw new InvalidOperationException("no protection was issued"); }
        public BufferOccupancy Occupancy() { throw new InvalidOperationException("no buffer was established"); }
        public ImmutableArray<FrameProtection> TakeDisplaced() { return ImmutableArray<FrameProtection>.Empty; }
        public ImmutableArray<FrameLoss> Losses() { return ImmutableArray<FrameLoss>.Empty; }
        public BufferFinish Finish(MonotonicCut cut, CancellationToken cancellation) { throw new InvalidOperationException("the controlled producer fence remains owed before buffer Finish"); }
    }
}
