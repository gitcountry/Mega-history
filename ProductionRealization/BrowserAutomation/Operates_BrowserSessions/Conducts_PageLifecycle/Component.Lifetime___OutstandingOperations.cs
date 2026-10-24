// ◆ Owns one operation's cancellation activity through its actual callback/resource join.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] Owns: this host execution's start/stop latch, one current/pending registration and its exact issued
    //   capability, cancellation sources, caller-registration handles, admitted delivery/callback counts and cleanup
    //   until quiescent. The small memory ledger is private representation here; no State forwards cancellation or owns
    //   a raw source.
    // [Constraint] Excludes: provider effects, issuance, session identity allocation and interpreting cancellation as
    //   observed stop.
    // [Constraint] Lifetime: construction is inert. Register reserves setup before external callback registration can
    //   run inline. Caller callbacks capture their exact registration identity and only request owned delivery; they do
    //   not call the binding-level stop or run Cancel inline. One delivery at most per registration runs Cancel outside
    //   memory locks; a blocked/throwing callback and queue/registration/disposal failure remain owed until actual
    //   completion/retry. CancellationTokenRegistration.Dispose may wait: its admitted cleanup remains owned too. A
    //   linked source must not transfer provider Cancel execution onto the caller. A protocol return, Chrome exit,
    //   disabled token or requested Dispose does not prove this join. No new same-slot registration while the earlier
    //   tail can still affect it.
    // [Constraint] Bound: the existing private host serves one invocation/derived execution binding; no unbounded
    //   cross-run registry. PageLifecycle validates the current host/session binding before use. First stop of that
    //   binding latches closure before registration; a different known binding is refused without changing the owned
    //   one.
    internal sealed class OutstandingOperations : IOutstandingOperations
    {
        internal OutstandingOperations(TimeProvider time) { throw new NotImplementedException(); }
        public OperationRegistrationStatus Register(ExecutionBinding binding, MonotonicCut operationCut, CancellationToken caller, out IOutstandingOperation operation) { throw new NotImplementedException(); }
        public OperationStopRequest RequestStop(ExecutionBinding binding) { throw new NotImplementedException(); }
        public BrowserRetireStatus Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken caller, out int outstandingOperations) { throw new NotImplementedException(); }

        private sealed class Operation : IOutstandingOperation
        {
            internal Operation(OutstandingOperations owner) { throw new NotImplementedException(); }
            public CancellationToken Token { get { throw new NotImplementedException(); } }
            public ProviderUseAdmission TryAdmitProviderUse() { throw new NotImplementedException(); }
            public OperationFinishStatus Finish(MonotonicCut cut, CancellationToken caller) { throw new NotImplementedException(); }
        }
    }
}
