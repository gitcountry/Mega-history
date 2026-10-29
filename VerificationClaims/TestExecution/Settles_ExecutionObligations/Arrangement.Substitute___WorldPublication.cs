// ◆ Consumer-local review-publication neighbour over the world's state: PublishReview of the sealed digest (an equal
//   retry Existing; optionally one committed publication whose reply is lost) and ReadPublication, journaled.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldPublication : IReviewPublication, IPublicationRead
    {
        private readonly ObligationsWorld _world;

        internal WorldPublication(ObligationsWorld world) { _world = world; }

        public PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("PublishReview " + execution.Binding.ExecutionId + " " + request.ManifestDigest);
                if (_world.Lapsed(request.Cut)) return new PublicationResult(PublicationStatus.Expired, null, null);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new PublicationResult(PublicationStatus.StaleAuthority, null, null);
                if (execution.SealedDigest == null || execution.SealedDigest != request.ManifestDigest) return new PublicationResult(PublicationStatus.Unavailable, null, null);
                if (execution.Published != null) return new PublicationResult(PublicationStatus.Existing, execution.Published, null);
                execution.Published = new PublicationRef(execution.Binding.ExecutionId, "namespace-" + execution.Lower, request.ManifestDigest,
                    new PublishedFile("foundation-" + execution.Lower, 0, new string('c', 64)), 0, 4);
                execution.Publications++;
                if (_world.LoseNextPublishReply)
                {
                    _world.LoseNextPublishReply = false;
                    return new PublicationResult(PublicationStatus.Uncertain, null, null);
                }
                return new PublicationResult(PublicationStatus.Completed, execution.Published, null);
            }
        }

        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Binding);
                _world.Note("ReadPublication " + request.Binding.ExecutionId);
                if (cancellation.IsCancellationRequested) return new PublicationAnswer(PublicationReadStatus.Cancelled, null, null, null, PublicationReadIssue.None);
                if (_world.Lapsed(request.Cut)) return new PublicationAnswer(PublicationReadStatus.Expired, null, null, null, PublicationReadIssue.None);
                if (request.Continuation != null || request.WorkBudget.MaxInputBytes < 1024 * 1024)
                    throw new InvalidOperationException("this finite publication header corpus uses the explicit TEST read profile");
                return execution != null && execution.Published != null
                    ? new PublicationAnswer(PublicationReadStatus.Found, execution.Published, null, null, PublicationReadIssue.None)
                    : new PublicationAnswer(PublicationReadStatus.Absent, null, null, null, PublicationReadIssue.None);
            }
        }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw Unreached("ReadFoundation"); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation) { throw Unreached("ReadPublicationPage"); }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw Unreached("ReadPublishedSeries"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached("ReadPublishedPayload"); }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the publication"); }
    }
}
