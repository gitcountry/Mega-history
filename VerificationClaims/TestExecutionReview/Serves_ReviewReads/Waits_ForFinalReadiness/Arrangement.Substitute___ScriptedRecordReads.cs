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

    // [Constraint] the n-th readiness acquisition of a binding opens its n-th round (the last round repeats); its
    //   qualified observation is scripted from the same round, with its supplied original cut honored; source
    //   qualification/derivation are tested at the owning unit. The default catalog lists every scripted binding in a
    //   complete clean page. Ids differing only in letter case are one execution, as for the owners. Reads the final
    //   wait must never make throw, so a wrong body fails loudly.
    internal sealed class ScriptedRecordReads : IInvocationRead, IReadinessObservation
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
        }

        internal Func<EnumerateRequest, EnumerateResult> Catalog { get; set; }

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

        public ReadinessObservation Observe(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Record("readiness", binding.ExecutionId, cut);
            RoundAnswers round = Round(binding.ExecutionId, true);
            if (cut.End(_clock.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None)
                return new ReadinessObservation(null, null, null, default(ImmutableArray<PendingJob>),
                    new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
                        ImmutableArray<PendingJob>.Empty, null, ReadinessUnavailable.ReadFailed, "original acquisition cut ended"));
            if (round.History == null || round.Evidence == null || round.Publication == null) return null;
            return new ReadinessObservation(round.History, round.Evidence, round.Publication,
                round.Derived.PendingJobs, round.Derived);
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("not on the final-wait path"); }
    }
}