// ◆ A consumer-owned view of the real video-job port that capture receives in a cooperation host: it forwards every
//   call unchanged and keeps each AcceptVideoWork request's identity and shape with its answer.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not a product hook: arguments and answers pass through untouched; the other two calls are not
    //   recorded. An AcceptVideoWork that threw is kept with no answer before the exception propagates.
    internal sealed class RecordingCaptureJobs : IVideoJobs
    {
        private readonly IVideoJobs _inner;
        private readonly object _gate = new object();
        private readonly List<string> _accepts = new List<string>();

        internal RecordingCaptureJobs(IVideoJobs inner)
        {
            _inner = inner;
        }

        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            JobAnswer answer = null;
            try
            {
                answer = _inner.AcceptVideoWork(request, cancellation);
                return answer;
            }
            finally
            {
                lock (_gate) _accepts.Add(Describe(request, answer));
            }
        }

        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { return _inner.RecordWorkProgress(request, cancellation); }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation) { return _inner.RetireInputs(request, cancellation); }

        // [Constraint] every AcceptVideoWork call in order: job, trigger and class, each window's frame and missing
        //   counts, then the answer's status, refusal and accepted revision; "none" for a null part.
        internal string Accepts()
        {
            lock (_gate) return _accepts.Count == 0 ? "no AcceptVideoWork call" : string.Join(" | ", _accepts);
        }

        private static string Describe(JobRequest request, JobAnswer answer)
        {
            var text = new StringBuilder("AcceptVideoWork(");
            if (request == null) text.Append("no request");
            else
            {
                text.Append(request.JobId ?? "none").Append(", trigger ").Append(request.TriggerId ?? "none").Append(' ').Append(request.TriggerClass);
                text.Append(", windows [");
                text.Append(request.Windows.IsDefault ? "none" : string.Join(",", request.Windows.Select(window => window == null ? "null" :
                    (window.Frames.IsDefault ? "?" : window.Frames.Length.ToString(CultureInfo.InvariantCulture)) + " frames/" +
                    (window.Missing.IsDefault ? "?" : window.Missing.Length.ToString(CultureInfo.InvariantCulture)) + " missing")));
                text.Append(']');
            }
            text.Append(") -> ");
            if (answer == null) return text.Append("no answer").ToString();
            return text.Append(answer.Status).Append(", refusal ").Append(answer.Refusal)
                .Append(", accepted revision ").Append(answer.Job == null ? "none" : answer.Job.AcceptedRevision.ToString(CultureInfo.InvariantCulture)).ToString();
        }
    }
}
