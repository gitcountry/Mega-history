// ◆ Delegates every call to a real AuthorityStore and runs one scripted stimulus (a clock move or a cancellation)
//   just before a chosen operation reaches it, so a real-store schedule can lapse inside that step.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The stimulus runs once, for the first call of its operation; every answer is the real store's.
    internal sealed class SteppedAuthorityStore : IAuthorityStore
    {
        private readonly IAuthorityStore _real;
        private readonly string _operation;
        private Action _stimulus;

        internal SteppedAuthorityStore(IAuthorityStore real, string operation, Action stimulus)
        {
            _real = real;
            _operation = operation;
            _stimulus = stimulus;
        }

        public ExclusionOutcome TakeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Step(ControlledAuthorityStore.Take);
            return _real.TakeExclusion(binding, cut, cancellation);
        }

        public ExclusionOutcome ReleaseExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Step(ControlledAuthorityStore.Release);
            return _real.ReleaseExclusion(binding, cut, cancellation);
        }

        public ExclusionOutcome ProbeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Step(ControlledAuthorityStore.Probe);
            return _real.ProbeExclusion(binding, cut, cancellation);
        }

        public EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Step(ControlledAuthorityStore.Read);
            return _real.ReadEpoch(binding, cut, cancellation);
        }

        public EpochWrite WriteEpoch(ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation)
        {
            Step(ControlledAuthorityStore.Write);
            return _real.WriteEpoch(binding, epoch, fence, expectedEpoch, cut, cancellation);
        }

        private void Step(string operation)
        {
            if (operation != _operation) return;
            Action stimulus = Interlocked.Exchange(ref _stimulus, null);
            if (stimulus != null) stimulus();
        }
    }
}
