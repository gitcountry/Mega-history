//◆ Construct the live frame pool or its selective later-writer cleanup capability.
//◆ Best-known arts: composition root; explicit ownership; least authority.
//◇ Minimal sufficiency: recovery composes cleanup directly without starting capture or sampling.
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
    public static class UnitFactory
    {
        //◆ One live pool for one execution: one state owner, one native temporary-frame owner over the given
        //◆  root, and the supplied framing rules and clock. The four offers are that one pool in its four
        //◆  roles, so no second pool is ever composed over the same owned files.
        public static void Create(StorageRoot root, TimeProvider time, IJpegFramingRules jpeg, out IFrameSink sink,
            out IFrameProtection protection, out IWindowFrames windows, out IFramePoolRetirement retirement)
        {
            var pool = new FrameBuffer(new TemporaryFrames(root, time), new FramePoolState(), jpeg, time);
            sink = pool;
            protection = pool;
            windows = pool;
            retirement = pool;
        }

        //◆ A later writer receives the selective cleanup capability alone: no sink, no protection, no window
        //◆  read and no retirement, so nothing composed here can start, resume or observe capture.
        public static ITemporaryFrameCleanup CreateCleanup(StorageRoot root, TimeProvider time)
        {
            return new TemporaryFrames(root, time);
        }
    }
}
