// ◆ Consumer-local encoding neighbour over the world's state: ProcessVideo completes the job (committing its scratch
//   duty with that first processing) and answers its scratch removed, by its public Contract; journaled.
using System.Threading;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldVideo : IVideoProcessing
    {
        private readonly ObligationsWorld _world;

        internal WorldVideo(ObligationsWorld world) { _world = world; }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("ProcessVideo " + execution.Binding.ExecutionId + " " + request.Job.JobId);
                if (_world.Lapsed(request.Cut)) return new VideoProcessingAnswer(VideoProcessingStatus.Expired, null, PendingReason.None, null, null);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new VideoProcessingAnswer(VideoProcessingStatus.StaleAuthority, null, PendingReason.None, null, null);
                if (!execution.JobDone)
                {
                    execution.JobDone = true;
                    execution.ScratchOpen = true;
                    execution.InventoryRevision++;
                }
                return new VideoProcessingAnswer(VideoProcessingStatus.Completed, ObligationsWorld.Frame(execution, "output-1"), PendingReason.None, null, CleanupOutcome.Removed);
            }
        }
    }
}
