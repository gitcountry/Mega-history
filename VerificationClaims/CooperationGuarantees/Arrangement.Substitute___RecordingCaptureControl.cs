// ◆ A consumer-owned view of the real capture control for a cooperation host: it forwards every call unchanged and
//   keeps each RetireCapture request's terminal inputs and answer, so a case can name what capture was told.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not a product hook: arguments and answers pass through untouched, and nothing is recorded for the
    //   other calls. A RetireCapture that threw is kept with no answer before the exception propagates.
    internal sealed class RecordingCaptureControl : ICaptureControl
    {
        private readonly ICaptureControl _inner;
        private readonly object _gate = new object();
        private readonly List<string> _retirements = new List<string>();

        internal RecordingCaptureControl(ICaptureControl inner)
        {
            _inner = inner;
        }

        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation) { return _inner.StartCapture(request, cancellation); }

        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation) { return _inner.RecordCommandBoundary(request, cancellation); }

        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request) { return _inner.StopCaptureSources(request); }

        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            RetireCaptureAnswer answer = null;
            try
            {
                answer = _inner.RetireCapture(request, cancellation);
                return answer;
            }
            finally
            {
                lock (_gate) _retirements.Add(Describe(request, answer));
            }
        }

        // [Constraint] every RetireCapture call in order: the terminal identity, outcome, basis kind and fact id, the
        //   terminal class, and the answer's status, owed stage and window/gap counts; "none" for a null part.
        internal string Retirements()
        {
            lock (_gate) return _retirements.Count == 0 ? "no RetireCapture call" : string.Join(" | ", _retirements);
        }

        private static string Describe(RetireCaptureRequest request, RetireCaptureAnswer answer)
        {
            var text = new StringBuilder("RetireCapture(terminal ");
            TerminalSnapshot terminal = request == null ? null : request.Terminal;
            if (terminal == null) text.Append("none");
            else
            {
                text.Append(terminal.Identity).Append(' ').Append(terminal.Outcome).Append(", basis ");
                text.Append(terminal.Basis == null ? "none" : terminal.Basis.Kind + "/" + (terminal.Basis.FactId ?? "none"));
            }
            text.Append(", class ").Append(request == null || !request.TerminalClass.HasValue ? "none" : request.TerminalClass.Value.ToString());
            text.Append(") -> ");
            if (answer == null) return text.Append("no answer").ToString();
            return text.Append(answer.Status).Append(", owed ").Append(answer.Owed)
                .Append(", windows transferred/abandoned/unresolved ")
                .Append(answer.WindowsTransferred.ToString(CultureInfo.InvariantCulture)).Append('/')
                .Append(answer.WindowsAbandoned.ToString(CultureInfo.InvariantCulture)).Append('/')
                .Append(answer.WindowsUnresolved.ToString(CultureInfo.InvariantCulture))
                .Append(", final gaps ").Append(answer.FinalGaps.ToString(CultureInfo.InvariantCulture))
                .Append(", cutoff latched ").Append(answer.CutoffLatched).ToString();
        }
    }
}
