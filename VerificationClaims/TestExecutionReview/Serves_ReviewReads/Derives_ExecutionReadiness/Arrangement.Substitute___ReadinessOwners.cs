// ◆ Per-case summary/page replies and recorded cursor exits at the readiness acquisition boundary.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class ReadinessOwners : IExecutionRead, IEvidenceRead, IPublicationRead
    {
        private readonly object _gate = new object();
        internal Func<ReadExecutionRequest, CancellationToken, ReadExecutionResult> History { get; set; }
        internal Func<ReadEvidenceRequest, CancellationToken, EvidenceAnswer> Evidence { get; set; }
        internal Func<ReadPublicationRequest, CancellationToken, PublicationAnswer> Publication { get; set; }
        internal readonly List<ReadExecutionRequest> Histories = new List<ReadExecutionRequest>();
        internal readonly List<ReadEvidenceRequest> Inventories = new List<ReadEvidenceRequest>();
        internal readonly List<ReadPublicationRequest> Publications = new List<ReadPublicationRequest>();
        internal readonly List<string> ReleasedHistory = new List<string>();
        internal readonly List<string> ReleasedEvidence = new List<string>();
        internal readonly List<string> ReleasedPublication = new List<string>();

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        { lock (_gate) Histories.Add(request); return History(request, cancellation); }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        { lock (_gate) Inventories.Add(request); return Evidence(request, cancellation); }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        { lock (_gate) Publications.Add(request); return Publication(request, cancellation); }
        public void ReleaseRead(ExecutionReadCursor cursor) { lock (_gate) ReleasedHistory.Add(cursor.Token); }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { lock (_gate) ReleasedEvidence.Add(cursor.Token); }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { lock (_gate) ReleasedPublication.Add(cursor.Token); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read foundation rows"); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read publication rows"); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read samples"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read payload bytes"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read samples"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read payload bytes"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not open a sealed source"); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("readiness does not read a sealed source"); }
        public void ReleaseSourceRead(SourceReadCursor cursor)
        { throw new InvalidOperationException("readiness holds no source cursor"); }
    }
}
