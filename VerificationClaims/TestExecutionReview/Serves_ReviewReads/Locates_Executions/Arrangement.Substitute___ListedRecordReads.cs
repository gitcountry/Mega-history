// ◆ Scripted record-owner reads for location: one catalog answer per request and one set of owner answers per listed
//   binding, with every call, its cut and its token recorded.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class OwnerCall
    {
        internal OwnerCall(string read, ExecutionBinding binding, MonotonicCut cut, CancellationToken token) { Read = read; Binding = binding; Cut = cut; Token = token; }
        internal string Read { get; }
        internal ExecutionBinding Binding { get; }
        internal MonotonicCut Cut { get; }
        internal CancellationToken Token { get; }
    }

    // [Constraint] Rules derives a binding's scripted readiness only from that binding's own three answers, so answers
    //   read for one binding and attached to another fail loudly; so does any read location must never make.
    internal sealed class ListedRecordReads : IInvocationRead, IExecutionRead, IEvidenceRead, IPublicationRead
    {
        private readonly Dictionary<string, OwnerAnswers> _answers = new Dictionary<string, OwnerAnswers>(StringComparer.OrdinalIgnoreCase);
        private readonly List<OwnerCall> _calls = new List<OwnerCall>();

        internal ListedRecordReads(EnumerateResult page)
        {
            Page = page;
            Rules = new OwnRules(this);
        }

        internal EnumerateResult Page { get; set; }

        internal EnumerateRequest Requested { get; private set; }

        internal IReadinessRules Rules { get; }

        internal OwnerCall[] Calls { get { return _calls.ToArray(); } }

        internal void Answer(ExecutionBinding binding, OwnerAnswers answers)
        {
            _answers[binding.ExecutionId] = answers;
        }

        private OwnerAnswers Record(string read, ExecutionBinding binding, MonotonicCut cut, CancellationToken token)
        {
            _calls.Add(new OwnerCall(read, binding, cut, token));
            return _answers[binding.ExecutionId];
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            Requested = request;
            _calls.Add(new OwnerCall("catalog", null, request.Cut, cancellation));
            return Page;
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation) { return Record("history", request.Binding, request.Cut, cancellation).History; }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return Record("evidence", request.Binding, request.Cut, cancellation).Evidence; }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation) { return Record("publication", request.Binding, request.Cut, cancellation).Publication; }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the location path"); }

        private sealed class OwnRules : IReadinessRules
        {
            private readonly ListedRecordReads _reads;

            internal OwnRules(ListedRecordReads reads) { _reads = reads; }

            public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication)
            {
                foreach (OwnerAnswers answers in _reads._answers.Values)
                    if (ReferenceEquals(answers.History, history) && ReferenceEquals(answers.Evidence, evidence) && ReferenceEquals(answers.Publication, publication)) return answers.Derived;
                throw new InvalidOperationException("the three answers are not one binding's scripted answers");
            }
        }
    }
}
