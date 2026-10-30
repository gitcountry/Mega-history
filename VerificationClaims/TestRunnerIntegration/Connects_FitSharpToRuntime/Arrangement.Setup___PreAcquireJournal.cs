//◆ Per-peer observations of real IRunControl calls and local bind/release order; never changes requests, cuts or
//◆  replies.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireOrder
    {
        private long _sequence;
        internal long Next() { return Interlocked.Increment(ref _sequence); }
    }

    internal sealed class PreAcquireJournal : IRunControl
    {
        private readonly IRunControl _real;
        private readonly object _gate = new object();
        private readonly List<RunActivationRequest> _activations = new List<RunActivationRequest>();
        private readonly List<RunActivationAnswer> _answers = new List<RunActivationAnswer>();
        private readonly List<EndRequest> _ends = new List<EndRequest>();
        private readonly List<AwaitReleaseRequest> _releases = new List<AwaitReleaseRequest>();
        private readonly List<string> _transcript = new List<string>();
        internal RunActivationRequest[] Activations { get { lock (_gate) return _activations.ToArray(); } }
        internal RunActivationAnswer[] ActivationAnswers { get { lock (_gate) return _answers.ToArray(); } }
        internal EndRequest[] Ends { get { lock (_gate) return _ends.ToArray(); } }
        internal AwaitReleaseRequest[] Releases { get { lock (_gate) return _releases.ToArray(); } }
        internal PreAcquireJournal(IRunControl real) { _real = real; }
        internal static string BindingText(ExecutionBinding binding) { return binding == null ? "none" : binding.Root.Identity + "|" + binding.ExecutionId + "|" + binding.ActivationId; }
        internal string[] Transcript() { lock (_gate) return _transcript.ToArray(); }
        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _activations.Add(request);
                var p = request.Predecessor;
                _transcript.Add("activate " + request.InvocationId + " durationOverridden " + request.DurationOverridden + " durationTicks " + request.Duration.Ticks + " cut " + request.Cut.EntryTimestamp + " " + request.Cut.Bound.Ticks + " token " + cancellation.IsCancellationRequested + " predecessor " + p.Standing + " " + p.InvocationId + " " + BindingText(p.Execution) + " terminal " + p.ReportedTerminalIdentity + " ack " + p.ActivationAcknowledged + " host " + (p.Host == null ? "none" : p.Host.Pid + "/" + p.Host.StartTime.UtcTicks));
            }
            RunActivationAnswer answer = _real.Activate(request, stop, cancellation);
            lock (_gate) { _answers.Add(answer); _transcript.Add("activation-answer " + answer.Status + " " + answer.Refusal + " " + BindingText(answer.Binding) + " policy " + answer.Policy); }
            return answer;
        }
        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation) { return _real.Execute(request, cancellation); }
        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        { ObservationAnswer answer = _real.ObserveBoundary(request, cancellation); lock (_gate) _transcript.Add("boundary " + request.InvocationId + " " + request.Observation + " " + answer); return answer; }
        public EndAnswer End(EndRequest request, CancellationToken cancellation)
        { lock (_gate) _ends.Add(request); EndAnswer answer = _real.End(request, cancellation); lock (_gate) _transcript.Add("end " + BindingText(request.Binding) + " " + answer.Status + " terminal " + (answer.Terminal == null ? "none" : answer.Terminal.Identity)); return answer; }
        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        { lock (_gate) _releases.Add(request); ReleaseAnswer answer = _real.AwaitRelease(request, cancellation); lock (_gate) _transcript.Add("release " + BindingText(request.Binding) + " " + request.TerminalIdentity + " " + answer.Status); return answer; }
        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        { RunRetireAnswer answer = _real.Retire(request, cancellation); lock (_gate) _transcript.Add("C1-retire " + answer.Status); return answer; }
    }
}
