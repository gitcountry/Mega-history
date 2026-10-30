// ◆ A scripted execution history for EncodingAttempt: one activation whose frozen policy carries the case's admission
//   and capture terms.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] ReadExecution answers Status (Found unless set) with an activation of the asked binding whose policy
    //   is Kind (Resolved unless set) with Terms; every other snapshot fact is absent. Reads are counted.
    internal sealed class ScriptedHistory : IExecutionRead
    {
        private int _reads;

        internal ScriptedHistory(PolicyTerms terms)
        {
            Terms = terms;
        }

        internal PolicyTerms Terms { get; set; }
        internal FrozenPolicyKind Kind { get; set; } = FrozenPolicyKind.Resolved;
        internal ReadExecutionStatus Status { get; set; } = ReadExecutionStatus.Found;
        internal int Reads { get { return Interlocked.CompareExchange(ref _reads, 0, 0); } }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            if (Status != ReadExecutionStatus.Found) return new ReadExecutionResult(Status, null, ReadUnavailableReason.Storage, default(RefusalExplanation));
            var policy = new FrozenPolicyResolution(Kind, "policy-digest", Kind == FrozenPolicyKind.Resolved ? Terms : null, InvalidSettingsReason.None);
            var activation = new ActivationSnapshot(request.Binding, "invocation", null, null, policy, null, null, 1, "meaning", 1);
            return new ReadExecutionResult(ReadExecutionStatus.Found, new ExecutionSnapshot(activation, 1, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, null, null), ReadUnavailableReason.None, default(RefusalExplanation));
        }
    }
}
