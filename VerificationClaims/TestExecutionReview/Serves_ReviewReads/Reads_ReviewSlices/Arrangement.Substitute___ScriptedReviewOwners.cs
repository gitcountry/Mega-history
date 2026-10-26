// ◆ Scripted history, inventory and publication owners for one execution, and readiness rules with one fixed answer;
//   every call is recorded by name with the request it received.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] an answer left null is a read the case says must not happen: calling it throws, so a wrong body
    //   fails loudly instead of reading an invented value.
    internal sealed class ScriptedReviewOwners : IExecutionRead, IEvidenceRead, IPublicationRead, IReadinessRules
    {
        private readonly List<string> _calls = new List<string>();

        internal ReadExecutionResult History { get; set; }
        internal EvidenceAnswer Evidence { get; set; }
        internal PublicationAnswer Publication { get; set; }
        internal FoundationAnswer Foundation { get; set; }
        internal SeriesAnswer InventorySeries { get; set; }
        internal SeriesAnswer PublishedSeries { get; set; }
        internal PayloadAnswer InventoryPayload { get; set; }
        internal PayloadAnswer PublishedPayload { get; set; }
        internal Readiness Derived { get; set; }

        internal ReadSeriesRequest PublishedSeriesRequest { get; private set; }
        internal PayloadRequest PublishedPayloadRequest { get; private set; }

        internal string[] Calls { get { return _calls.ToArray(); } }

        private T Answer<T>(string name, T answer) where T : class
        {
            _calls.Add(name);
            if (answer == null) throw new InvalidOperationException(name + " was not scripted for this case");
            return answer;
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation) { return Answer("history", History); }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return Answer("evidence", Evidence); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { return Answer("series", InventorySeries); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { return Answer("payload", InventoryPayload); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("review never opens the sealed source"); }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("publication", Publication); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("foundation", Foundation); }

        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            PublishedSeriesRequest = request;
            return Answer("published-series", PublishedSeries);
        }

        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        {
            PublishedPayloadRequest = request;
            return Answer("published-payload", PublishedPayload);
        }

        public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication)
        {
            if (!ReferenceEquals(history, History) || !ReferenceEquals(evidence, Evidence) || !ReferenceEquals(publication, Publication)) throw new InvalidOperationException("readiness derived from answers the owners did not give");
            return Answer("derive", Derived);
        }
    }
}
