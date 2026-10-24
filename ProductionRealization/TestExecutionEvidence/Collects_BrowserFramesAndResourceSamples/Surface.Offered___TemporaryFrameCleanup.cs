// ◆ Removal of an ended execution's temporary frames by the later writer; the live path removes them at retirement when
//   it can.
using System.Threading;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public interface ITemporaryFrameCleanup
    {
        // [Constraint] RemoveExecutionFrames [REQ-007, REQ-034]: Under the caller's current Recovery grant for this
        //   execution, remove exactly its temporary frame directory, holding a write tail around the native work;
        //   refuse a live, stale or foreign grant; answer Removed, AlreadyAbsent, Incomplete with what remains, or
        //   Unfinished while a native call still acts; touch nothing else.
        FrameCleanupAnswer RemoveExecutionFrames(RemoveFramesRequest request, CancellationToken cancellation);
    }
}
