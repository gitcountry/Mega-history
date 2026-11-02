//◆ Write flushed contained JPEG files and remove only proven unpromised temporary files.
//◆ Best-known arts: flush before promise; exact content binding; explicit native custody.
//◇ Minimal sufficiency: ordinary per-execution files replace persistent candidate or deletion ledgers.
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
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class TemporaryFrames : ITemporaryFrames
    {
        internal TemporaryFrames(StorageRoot root, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
