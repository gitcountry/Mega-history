// ◆ Consumer-local temporary-frame neighbour over the world's state: RemoveExecutionFrames under the current grant
//   removes the execution's frames once (AlreadyAbsent after), by its public Contract; journaled.
using System.Threading;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldFrames : ITemporaryFrameCleanup
    {
        private readonly ObligationsWorld _world;

        internal WorldFrames(ObligationsWorld world) { _world = world; }

        public FrameCleanupAnswer RemoveExecutionFrames(RemoveFramesRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Execution);
                _world.Note("RemoveExecutionFrames " + request.Execution.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new FrameCleanupAnswer(FrameCleanupStatus.Expired, 0, FrameCleanupRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new FrameCleanupAnswer(FrameCleanupStatus.Refused, 0, FrameCleanupRefusal.StaleGrant);
                if (!execution.FramesPresent) return new FrameCleanupAnswer(FrameCleanupStatus.AlreadyAbsent, 0, FrameCleanupRefusal.None);
                execution.FramesPresent = false;
                return new FrameCleanupAnswer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None);
            }
        }
    }
}
