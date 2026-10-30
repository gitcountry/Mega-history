// ◆ A scripted execution history for EncodingAttempt: one activation whose frozen policy carries the case's admission
//   and capture terms.
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] this scripted source offers Summary only, with the asked binding and the case's frozen policy.
    //   Cases can replace one reply to establish scan/failure boundaries; this is not the real ER decoder or store.
    internal sealed class ScriptedHistory : IExecutionRead
    {
        private int _reads;

        internal ScriptedHistory(PolicyTerms terms, ExecutionReadAdmissionLimits limits)
        {
            Terms = terms; Limits = limits;
        }

        internal ExecutionReadAdmissionLimits Limits { get; }
        internal PolicyTerms Terms { get; set; }
        internal FrozenPolicyKind Kind { get; set; } = FrozenPolicyKind.Resolved;
        internal ReadExecutionStatus Status { get; set; } = ReadExecutionStatus.Ready;
        internal ReadUnavailableReason Unavailable { get; set; } = ReadUnavailableReason.Storage;
        internal Func<ReadExecutionRequest, ReadExecutionResult> OnRead { get; set; }
        internal readonly List<ReadExecutionRequest> Requests = new List<ReadExecutionRequest>();
        internal readonly List<ExecutionReadCursor> Released = new List<ExecutionReadCursor>();
        internal int Reads { get { return Interlocked.CompareExchange(ref _reads, 0, 0); } }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            Requests.Add(request);
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("encoder terms require only Summary");
            return OnRead != null ? OnRead(request) : ReadModel(request);
        }

        internal static ExecutionHistoryPin Pin(ExecutionBinding binding)
        { return new ExecutionHistoryPin(binding, 1, 256, new string('a', 64)); }

        internal ReadExecutionResult ReadModel(ReadExecutionRequest request)
        {
            if (Status != ReadExecutionStatus.Ready) return new ReadExecutionResult(Status,
                Status == ReadExecutionStatus.Unavailable ? Unavailable : ReadUnavailableReason.None, default(RefusalExplanation));
            var policy = new FrozenPolicyResolution(Kind, "policy-digest", Kind == FrozenPolicyKind.Resolved ? Terms : null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(request.Binding, "invocation", null, null, policy, null, null, 1, "meaning", 1);
            return new ReadExecutionResult(new ExecutionReadPage(Pin(request.Binding), request.Selection,
                new ExecutionSummary(activation, null, null, 0, 0, 0, null, false)));
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { Released.Add(cursor); }
    }
}
