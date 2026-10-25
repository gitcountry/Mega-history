// ◆ A scripted execution read for the box cases: answers one activation with its frozen policy, counts reads, and can
//   move the controlled clock as the read returns.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] not Maintains_ExecutionRecord: only the activation's frozen policy is meaningful in its snapshot.
    //   Status other than Found answers that status with no snapshot.
    internal sealed class ScriptedExecutionRead : IExecutionRead
    {
        private readonly ExecutionBinding _binding;
        private int _reads;

        internal ScriptedExecutionRead(ExecutionBinding binding, FrozenPolicyResolution policy) { _binding = binding; Policy = policy; }

        internal FrozenPolicyResolution Policy { get; set; }
        internal ReadExecutionStatus Status { get; set; } = ReadExecutionStatus.Found;
        internal int Reads { get { return Volatile.Read(ref _reads); } }
        // [Constraint] runs after the answer is formed and before it returns: logical time moved here lapses a cut
        //   exactly after the read.
        internal Action AfterRead { get; set; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            ReadExecutionResult answer = Status != ReadExecutionStatus.Found
                ? new ReadExecutionResult(Status, null, ReadUnavailableReason.Storage, RefusalExplanation.None)
                : new ReadExecutionResult(ReadExecutionStatus.Found, Snapshot(), ReadUnavailableReason.None, RefusalExplanation.None);
            Action after = AfterRead;
            if (after != null) after();
            return answer;
        }

        private ExecutionSnapshot Snapshot()
        {
            var activation = new ActivationSnapshot(_binding, "invocation-1", null, new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), Policy, null,
                MaintainsEvidenceInventorySetup.Time(1), 1, "meaning-1", 3);
            return new ExecutionSnapshot(activation, 1, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, null, null);
        }
    }
}
