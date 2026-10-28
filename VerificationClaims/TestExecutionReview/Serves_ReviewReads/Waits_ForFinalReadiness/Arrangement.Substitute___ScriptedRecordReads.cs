// ◆ Scripted record-owner reads for the final wait: a catalog answer per request and per-round answers per binding,
//   with every call and the clock reading at it recorded.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class ReadCall
    {
        internal ReadCall(string read, string executionId, MonotonicCut cut, TimeSpan at) { Read = read; ExecutionId = executionId; Cut = cut; At = at; }
        internal string Read { get; }
        internal string ExecutionId { get; }
        internal MonotonicCut Cut { get; }
        internal TimeSpan At { get; }
    }

    // [Constraint] the n-th history read of a binding opens its n-th round (the last round repeats); that round's
    //   inventory and publication reads answer from the same round, and Rules derives a round's scripted readiness
    //   only from that round's own three answers. The default catalog lists every scripted binding in one complete
    //   clean page. Ids differing only in letter case are one execution, as for the owners. Reads the final wait must
    //   never make throw, so a wrong body fails loudly.
    internal sealed class ScriptedRecordReads : IInvocationRead, IExecutionRead, IEvidenceRead, IPublicationRead
    {
        private readonly SteppingClock _clock;
        private readonly List<ExecutionBinding> _bindings = new List<ExecutionBinding>();
        private readonly Dictionary<string, RoundAnswers[]> _rounds = new Dictionary<string, RoundAnswers[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _opened = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ReadCall> _calls = new List<ReadCall>();

        internal ScriptedRecordReads(SteppingClock clock)
        {
            _clock = clock;
            Catalog = ListEveryScriptedBinding;
            Rules = new RoundRules(this);
        }

        internal Func<EnumerateRequest, EnumerateResult> Catalog { get; set; }

        internal IReadinessRules Rules { get; }

        // [Constraint] runs after each call is recorded and before it answers (a slow read, a withdrawal mid-round).
        internal Action<ReadCall> OnRead { get; set; }

        internal ReadCall[] Calls { get { return _calls.ToArray(); } }

        internal void Script(ExecutionBinding binding, params RoundAnswers[] rounds)
        {
            _bindings.Add(binding);
            _rounds[binding.ExecutionId] = rounds;
            _opened[binding.ExecutionId] = 0;
        }

        internal int Count(string read, string executionId)
        {
            int count = 0;
            foreach (ReadCall call in _calls)
                if (call.Read == read && string.Equals(call.ExecutionId, executionId, StringComparison.OrdinalIgnoreCase)) count++;
            return count;
        }

        private ReadCall Record(string read, string executionId, MonotonicCut cut)
        {
            var call = new ReadCall(read, executionId, cut, _clock.Elapsed);
            _calls.Add(call);
            if (OnRead != null) OnRead(call);
            return call;
        }

        private RoundAnswers Round(string executionId, bool opens)
        {
            RoundAnswers[] rounds = _rounds[executionId];
            if (opens) _opened[executionId]++;
            int round = Math.Max(_opened[executionId], 1);
            return rounds[Math.Min(round, rounds.Length) - 1];
        }

        private EnumerateResult ListEveryScriptedBinding(EnumerateRequest request)
        {
            var items = new List<CatalogItem>();
            foreach (ExecutionBinding binding in _bindings)
                if (string.Equals(binding.ExecutionId, request.Selector.ExecutionId, StringComparison.OrdinalIgnoreCase))
                    items.Add(new CatalogItem(binding, null));
            return new EnumerateResult(EnumerateStatus.Page, items.ToImmutableArray(), true, null, ImmutableArray<string>.Empty);
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            Record("catalog", request.Selector.ExecutionId, request.Cut);
            return Catalog(request);
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Record("history", request.Binding.ExecutionId, request.Cut);
            return Round(request.Binding.ExecutionId, true).History;
        }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            Record("evidence", request.Binding.ExecutionId, request.Cut);
            return Round(request.Binding.ExecutionId, false).Evidence;
        }

        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        {
            Record("publication", request.Binding.ExecutionId, request.Cut);
            return Round(request.Binding.ExecutionId, false).Publication;
        }

        private sealed class RoundRules : IReadinessRules
        {
            private readonly ScriptedRecordReads _reads;

            internal RoundRules(ScriptedRecordReads reads) { _reads = reads; }

            public Readiness Derive(ReadExecutionResult history, EvidenceAnswer evidence, PublicationAnswer publication)
            {
                foreach (RoundAnswers[] rounds in _reads._rounds.Values)
                    foreach (RoundAnswers round in rounds)
                        if (ReferenceEquals(round.History, history) && ReferenceEquals(round.Evidence, evidence) && ReferenceEquals(round.Publication, publication)) return round.Derived;
                throw new InvalidOperationException("the three answers are not one scripted round of one binding");
            }
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not on the final-wait path"); }
    }
}
