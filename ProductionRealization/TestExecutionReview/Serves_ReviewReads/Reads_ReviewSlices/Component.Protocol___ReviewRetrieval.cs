// ◆ Published foundation or labelled live summary; bounded slices; digest-checked payloads.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] Protocol: ReadReview: published (IPublicationRead.ReadFoundation): filter the foundation's Index and
    //   Timeline by the request's ReviewFilter (SessionIds over Occurrence.Session) and return the foundation's sealed
    //   Jobs that pin a returned entry or match a trigger constraint, and the ledger Triggers matching the trigger
    //   constraint or relating to a returned command or job (a trigger without footage keeps its FootageGapId), Final
    //   true. Before publication: build the same shapes from the live EvidenceSnapshot (items with producer, occurrence
    //   and uses; jobs as SealedJob values from JobSummary) and the live ExecutionSnapshot, Final false; Triggers
    //   empty, because the ledger is derived once, at the seal, from frozen terms (the commands that may qualify are in
    //   the live Timeline). An entry whose constrained field is unknown (no capture time, another clock domain) is
    //   excluded and counted in UnknownExcluded. A slice holds at most MaxItems rows in total, taken from the lists in
    //   the fixed order Timeline, Index, Triggers, Jobs, Gaps, each in its own stable order (the timeline by its merge
    //   key); Continuation resumes at the next row, so every retained row is reachable; Applied echoes the filter.
    //   OpenReview answers the ReviewOverview (or the LiveSummary with counts), never the rows.
    // [Constraint] Protocol: ReadSeries and ReadEvidence read the inventory first (ReadSeries with the pinned
    //   reference, ReadPayload against the binding) and, when it answers Missing or Unavailable for a published
    //   execution, the bundle's verified copy (IPublicationRead.ReadPublishedSeries, ReadPublishedPayload for a
    //   ReviewCopy entry); both are checked against the same sealed digest, so either is the sealed truth.
    // [Constraint] Protocol: ReadEvidence: ReadPayload digest-checked against the entry's binding; a sealed Unavailable
    //   entry stays Unavailable, never served as present; current read-time unavailability is answered as such without
    //   changing the sealed source.
    internal sealed class ReviewRetrieval : IReviewRead
    {
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _readiness;

        internal ReviewRetrieval(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication, IReadinessRules readiness)
        {
            _history = history;
            _evidence = evidence;
            _publication = publication;
            _readiness = readiness;
        }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
