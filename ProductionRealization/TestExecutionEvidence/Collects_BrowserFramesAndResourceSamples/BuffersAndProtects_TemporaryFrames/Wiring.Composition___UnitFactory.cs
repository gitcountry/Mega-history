// ◆ Construction surface of unit BuffersAndProtects_TemporaryFrames (box Collects_BrowserFramesAndResourceSamples):
//   inert wiring of its own components and Adapters.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] used only by Collects_BrowserFramesAndResourceSamples's box composition (boundary guard MEGA003);
    //   each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the protected frame buffer over its temporary store Adapter, offered as protection, the
        //   browser's frame sink and window reads.
        public static void Create(string temporaryRoot, IExecutionWriteTail writeTail, TimeProvider time, out IFrameProtection protection, out IFrameSink sink, out IWindowFrames windows)
        {
            var ledger = new FrameReservations();
            ProtectedFrameBuffer buffer = new ProtectedFrameBuffer(new TemporaryFrames(temporaryRoot, writeTail, time, ledger), ledger, time);
            protection = buffer;
            sink = buffer;
            windows = buffer;
        }

        // [Constraint] the later writer's removal of an ended execution's temporary frames, over its own view of the
        //   same store.
        public static ITemporaryFrameCleanup CreateCleanup(string temporaryRoot, IExecutionWriteTail writeTail, TimeProvider time)
        {
            return new RecoveryGrantFrameRemoval(new TemporaryFrames(temporaryRoot, writeTail, time, null));
        }
    }
}
