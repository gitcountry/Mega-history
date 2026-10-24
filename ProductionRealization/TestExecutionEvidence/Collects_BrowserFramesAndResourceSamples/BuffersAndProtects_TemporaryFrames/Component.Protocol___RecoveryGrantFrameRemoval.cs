// ◆ Post-retirement removal of one execution's temporary frames by a later writer, for a process that has no live
//   buffer for it.
using System;
using System.Threading;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Owns: removing the exact temporary directory of one execution under a later writer's grant; the same
    //   store ProtectedFrameBuffer wrote. Maintains_EvidenceInventory keeps its own copies of accepted frames, so
    //   nothing accepted is touched.
    // [Constraint] Excludes: any other directory, any scan for executions, and any removal under the live grant (the
    //   live path is Finish).
    // [Constraint] Protocol: refuse Foreign when the request's execution differs from the grant's; then RemoveExecution
    //   under the grant. BeginTail validates the whole grant against this process's current authority, purpose
    //   included, so NotAdmitted (Stale or Closed) is refused as StaleGrant: this covers a stale copy and a Live grant
    //   relabelled Recovery. A validated grant whose purpose is Live is refused as LiveGrant (the live path is Finish).
    //   A validated Recovery grant exists only after the live exclusion was released (Release waited for every
    //   temporary-I/O tail) or its process exited.
    internal sealed class RecoveryGrantFrameRemoval : ITemporaryFrameCleanup
    {
        internal RecoveryGrantFrameRemoval(ITemporaryFrames storage) { throw new NotImplementedException(); }
        public FrameCleanupAnswer RemoveExecutionFrames(RemoveFramesRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
