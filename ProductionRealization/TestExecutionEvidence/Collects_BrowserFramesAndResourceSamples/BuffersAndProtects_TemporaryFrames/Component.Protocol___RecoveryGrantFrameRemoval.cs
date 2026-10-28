// ◆ Post-retirement removal of one execution's temporary frames by a later writer, for a process that has no live
//   buffer for it.
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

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
    // [Constraint] A Live grant is validated by HoldsTenure alone and never reaches RemoveExecution; an incomplete
    //   request is Unavailable and touches nothing.
    internal sealed class RecoveryGrantFrameRemoval : ITemporaryFrameCleanup
    {
        private readonly ITemporaryFrames _storage;

        internal RecoveryGrantFrameRemoval(ITemporaryFrames storage)
        {
            _storage = storage;
        }

        public FrameCleanupAnswer RemoveExecutionFrames(RemoveFramesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Execution == null || request.Grant == null || request.Grant.Binding == null) return Answer(FrameCleanupStatus.Unavailable, 0, FrameCleanupRefusal.None);
            if (!FrameIdentity.SameExecution(request.Execution, request.Grant.Binding)) return Answer(FrameCleanupStatus.Refused, 0, FrameCleanupRefusal.Foreign);
            if (request.Grant.Purpose == GrantPurpose.Live)
            {
                TemporaryOutcome held = _storage.HoldsTenure(request.Grant);
                return Answer(FrameCleanupStatus.Refused, 0, held.Status == TemporaryStatus.Done ? FrameCleanupRefusal.LiveGrant : FrameCleanupRefusal.StaleGrant);
            }
            DirectoryRemoval removal = _storage.RemoveExecution(request.Grant, request.Cut, cancellation);
            switch (removal.Status)
            {
                case DirectoryRemovalStatus.Removed: return Answer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None);
                case DirectoryRemovalStatus.AlreadyAbsent: return Answer(FrameCleanupStatus.AlreadyAbsent, 0, FrameCleanupRefusal.None);
                case DirectoryRemovalStatus.Incomplete: return Answer(FrameCleanupStatus.Incomplete, removal.RemainingFiles, FrameCleanupRefusal.None);
                case DirectoryRemovalStatus.Unfinished: return Answer(FrameCleanupStatus.Unfinished, removal.RemainingFiles, FrameCleanupRefusal.None);
                case DirectoryRemovalStatus.NotAdmitted: return Answer(FrameCleanupStatus.Refused, 0, FrameCleanupRefusal.StaleGrant);
                case DirectoryRemovalStatus.Expired: return Answer(FrameCleanupStatus.Expired, removal.RemainingFiles, FrameCleanupRefusal.None);
                case DirectoryRemovalStatus.Cancelled: return Answer(FrameCleanupStatus.Cancelled, removal.RemainingFiles, FrameCleanupRefusal.None);
                default: return Answer(FrameCleanupStatus.Unavailable, removal.RemainingFiles, FrameCleanupRefusal.None);
            }
        }

        private static FrameCleanupAnswer Answer(FrameCleanupStatus status, int remaining, FrameCleanupRefusal refusal)
        {
            return new FrameCleanupAnswer(status, remaining, refusal);
        }
    }
}
