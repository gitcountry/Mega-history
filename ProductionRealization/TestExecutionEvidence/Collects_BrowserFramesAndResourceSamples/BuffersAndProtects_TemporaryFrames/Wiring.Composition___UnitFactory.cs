//◆ Scope:        Construct the live frame pool or its selective later-writer cleanup capability.
//◆ Best-known arts: composition root; explicit ownership; least authority.
//◇ Minimal sufficiency: recovery composes cleanup directly without starting capture or sampling.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public static class UnitFactory
    {
        //◆ Invariant:    All four live offers share the same pool, state and native temporary-frame owner for this
        //◆               execution.
        public static void Create(StorageRoot root, TimeProvider time, IJpegFramingRules jpeg, out IFrameSink sink,
            out IFrameProtection protection, out IWindowFrames windows, out IFramePoolRetirement retirement)
        {
            var pool = new FrameBuffer(new TemporaryFrames(root, time), new FramePoolState(), jpeg, time);
            sink = pool;
            protection = pool;
            windows = pool;
            retirement = pool;
        }

        //◆ Scope:
        //◆   Owns:       Selective later-writer cleanup.
        //◆   Excludes:   No sink, protection, window read or retirement can be reached from this offer.
        public static ITemporaryFrameCleanup CreateCleanup(StorageRoot root, TimeProvider time)
        {
            return new TemporaryFrames(root, time);
        }
    }
}
