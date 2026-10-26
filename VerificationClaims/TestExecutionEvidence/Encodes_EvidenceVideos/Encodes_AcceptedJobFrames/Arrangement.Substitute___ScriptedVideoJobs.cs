// ◆ A scripted inventory job port for EncodingAttempt: every RecordWorkProgress request kept in order, answered from
//   the case's queue or accepted.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] A queued answer is used first; otherwise Accepted, with attempt number 1 for Processing and, for
    //   Completed, the owner-issued reference VerifiedOutput (never the candidate's own locator). AcceptVideoWork and
    //   RetireInputs are never EncodingAttempt's and fail the case if reached.
    internal sealed class ScriptedVideoJobs : IVideoJobs
    {
        private readonly object _gate = new object();
        private readonly List<ProgressRequest> _requests = new List<ProgressRequest>();

        internal ScriptedVideoJobs(string executionId)
        {
            VerifiedOutput = new EvidenceReference(executionId, "verified-output", 9, "g1", 4096, new string('b', 64));
        }

        internal EvidenceReference VerifiedOutput { get; }
        internal Queue<ProgressAnswer> Answers { get; } = new Queue<ProgressAnswer>();

        // [Constraint] Runs inside RecordWorkProgress after the request is kept and before its answer.
        internal Action<ProgressRequest> OnRecord { get; set; }

        internal ProgressRequest[] Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        internal static ProgressAnswer Answer(AcceptStatus status, CandidateRejection rejection)
        {
            return new ProgressAnswer(status, null, rejection, EvidenceRefusal.None, 0);
        }

        internal static ProgressAnswer Refusal(EvidenceRefusal refusal)
        {
            return new ProgressAnswer(AcceptStatus.Refused, null, CandidateRejection.None, refusal, 0);
        }

        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation)
        {
            lock (_gate) _requests.Add(request);
            if (OnRecord != null) OnRecord(request);
            if (Answers.Count > 0) return Answers.Dequeue();
            return new ProgressAnswer(AcceptStatus.Accepted, request.Kind == ProgressKind.Completed ? VerifiedOutput : null, CandidateRejection.None, EvidenceRefusal.None, request.Kind == ProgressKind.Processing ? 1 : 0);
        }

        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt never accepts video work");
        }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("EncodingAttempt never retires inputs");
        }
    }
}
