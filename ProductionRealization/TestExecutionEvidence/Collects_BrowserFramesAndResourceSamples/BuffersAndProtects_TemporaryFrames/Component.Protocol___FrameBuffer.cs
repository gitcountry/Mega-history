//◆ Keep callback delivery, protection and selective cleanup inside the temporary-frame owner.
//◆ Best-known arts: single resource owner; atomic promise/charge; explicit uncertainty.
//◇ Minimal sufficiency: one charged frame per observation; no per-window payload copies.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FrameBuffer : IFrameSink, IFrameProtection, IWindowFrames,
        IFramePoolRetirement, ITemporaryFrameCleanup
    {
        internal FrameBuffer(ITemporaryFrames files, FramePoolState state, IJpegFramingRules jpeg)
        { throw new System.NotImplementedException(); }
        public SinkAnswer Offer(FrameOffer offer)
        { throw new System.NotImplementedException(); }
        public ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        { throw new System.NotImplementedException(); }
        public ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection)
        { throw new System.NotImplementedException(); }
        public ProtectionAnswer MarkPromised(string windowId, ImmutableArray<FrameReference> selected)
        { throw new System.NotImplementedException(); }
        public ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing)
        { throw new System.NotImplementedException(); }
        public WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation,
            ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
