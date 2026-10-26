// ◆ Scripted history, inventory and publication owners for one execution, and readiness rules with one fixed answer;
//   every call is recorded by name with the cut and cancellation token it received.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class SeenCall
    {
        internal SeenCall(string read, MonotonicCut cut, CancellationToken token) { Read = read; Cut = cut; Token = token; }
        internal string Read { get; }
        internal MonotonicCut Cut { get; }
        internal CancellationToken Token { get; }
    }

    // [Constraint] an answer left null is a read the case says must not happen: calling it throws, so a wrong body
    //   fails loudly instead of reading an invented value. A read the case silences answers null instead (an owner
    //   that answered nothing).
    internal sealed class ScriptedReviewOwners : IExecutionRead, IEvidenceRead, IPublicationRead, IReadinessRules
    {
        private readonly List<string> _calls = new List<string>();
        private readonly List<SeenCall> _seen = new List<SeenCall>();
        private readonly HashSet<string> _silent = new HashSet<string>();

        internal ReadExecutionResult History { get; set; }
        internal EvidenceAnswer Evidence { get; set; }
        internal PublicationAnswer Publication { get; set; }
        internal FoundationAnswer Foundation { get; set; }
        internal SeriesAnswer InventorySeries { get; set; }
        internal SeriesAnswer PublishedSeries { get; set; }
        internal PayloadAnswer InventoryPayload { get; set; }
        internal PayloadAnswer PublishedPayload { get; set; }
        internal Readiness Derived { get; set; }

        internal ReadSeriesRequest InventorySeriesRequest { get; private set; }
        internal ReadSeriesRequest PublishedSeriesRequest { get; private set; }
        internal PayloadRequest PublishedPayloadRequest { get; private set; }

        internal string[] Calls { get { return _calls.ToArray(); } }
        internal SeenCall[] Seen { get { return _seen.ToArray(); } }

        internal void Silence(string read) { _silent.Add(read); }

        private T Answer<T>(string name, T answer, MonotonicCut cut, CancellationToken cancellation) where T : class
        {
            _calls.Add(name);
            _seen.Add(new SeenCall(name, cut, cancellation));
            if (_silent.Contains(name)) return null;
            if (answer == null) throw new InvalidOperationException(name + " was not scripted for this case");
            return answer;
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation) { return Answer("history", History, request.Cut, cancellation); }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return Answer("evidence", Evidence, request.Cut, cancellation); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { return Answer("payload", InventoryPayload, request.Cut, cancellation); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("review never opens the sealed source"); }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("publication", Publication, request.Cut, cancellation); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { return Answer("foundation", Foundation, request.Cut, cancellation); }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            InventorySeriesRequest = request;
            return Answer("series", InventorySeries, request.Cut, cancellation);
        }

        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            PublishedSeriesRequest = request;
            return Answer("published-series", PublishedSeries, request.Cut, cancellation);
        }

        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation)
        {
            PublishedPayloadRequest = request;
            return Answer("published-payload", PublishedPayload, request.Cut, cancellation);
        }

        public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication)
        {
            if (!ReferenceEquals(history, History) || !ReferenceEquals(evidence, Evidence) || !ReferenceEquals(publication, Publication)) throw new InvalidOperationException("readiness derived from answers the owners did not give");
            return Answer("derive", Derived, default(MonotonicCut), CancellationToken.None);
        }
    }
}
