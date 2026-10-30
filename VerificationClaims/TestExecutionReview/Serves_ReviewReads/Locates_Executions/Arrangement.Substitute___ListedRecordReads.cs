// ◆ Per-case catalog pages and qualified readiness observations, with each received cut and token recorded.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class OwnerCall
    {
        internal OwnerCall(string read, ExecutionBinding binding, MonotonicCut cut, CancellationToken token)
        { Read = read; Binding = binding; Cut = cut; Token = token; }
        internal string Read { get; }
        internal ExecutionBinding Binding { get; }
        internal MonotonicCut Cut { get; }
        internal CancellationToken Token { get; }
    }

    // [Constraint] The observation belongs to the exact requested binding. Source acquisition/qualification and
    //   pure derivation are covered by their own unit; this substitute does not recreate that workflow.
    internal sealed class ListedRecordReads : IInvocationRead, IReadinessObservation
    {
        private readonly Dictionary<string, OwnerAnswers> _answers = new Dictionary<string, OwnerAnswers>(StringComparer.OrdinalIgnoreCase);
        private readonly List<OwnerCall> _calls = new List<OwnerCall>();
        internal ListedRecordReads(EnumerateResult page) { Page = page; }
        internal EnumerateResult Page { get; set; }
        internal Action BeforeCatalogAnswer { get; set; }
        internal EnumerateRequest Requested { get; private set; }
        internal OwnerCall[] Calls { get { return _calls.ToArray(); } }
        internal void Answer(ExecutionBinding binding, OwnerAnswers answers) { _answers[binding.ExecutionId] = answers; }
        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            Requested = request;
            _calls.Add(new OwnerCall("catalog", null, request.Cut, cancellation));
            BeforeCatalogAnswer?.Invoke();
            return Page;
        }
        public ReadinessObservation Observe(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add(new OwnerCall("readiness", binding, cut, cancellation));
            OwnerAnswers answers = _answers[binding.ExecutionId];
            if (answers.History == null || answers.Evidence == null || answers.Publication == null) return null;
            return new ReadinessObservation(answers.History, answers.Evidence, answers.Publication,
                ImmutableArray<PendingJob>.Empty, answers.Derived);
        }
        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("not on the location path"); }
    }
}
