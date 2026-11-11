//◆ Scope: Owns serving admission, named binding and pending peer-exit observation.
//◆ Best-known arts: monotonic state transitions; exact identity.
//◇ Minimal sufficiency: one-shot admission and loss latch; no session registry.
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    StartServing or unused retirement claims admission once under one short lock. Unused retirement
    //◆               prevents all later starts without establishing a connection. Runner identity comes from
    //◆               ExpectedPeer. Keep the latest relayed invocation and named binding, latch the first Refused or
    //◆               Failed activation and report peer loss once.
    internal sealed class ServingStanding
    {
        private readonly object _gate = new object();
        private bool _admissionClaimed;
        private bool _lossClaimed;
        private bool _peerExitPending;
        private ProcessRef _runner;
        private string _invocationId;
        private ExecutionBinding _binding;
        private RunActivationAnswer _closingActivation;

        internal bool TryBegin(ProcessRef runner)
        {
            lock (_gate)
            {
                if (_admissionClaimed) return false;
                _admissionClaimed = true;
                _runner = runner;
                return true;
            }
        }

        internal bool TryCloseUnusedAdmission()
        {
            lock (_gate)
            {
                if (_admissionClaimed) return false;
                _admissionClaimed = true;
                return true;
            }
        }

        internal void Relayed(string invocationId)
        {
            lock (_gate) _invocationId = invocationId;
        }

        internal void Named(ExecutionBinding binding)
        {
            lock (_gate) _binding = binding;
        }

        internal RunActivationAnswer CloseActivation(RunActivationAnswer answer)
        {
            lock (_gate)
            {
                if (_closingActivation == null) _closingActivation = answer;
                return _closingActivation;
            }
        }

        internal RunActivationAnswer ClosingActivation { get { lock (_gate) return _closingActivation; } }

        internal bool TryClaimLoss(bool observePeerExit)
        {
            lock (_gate)
            {
                if (_lossClaimed) return false;
                _lossClaimed = true;
                _peerExitPending = observePeerExit;
                return true;
            }
        }

        internal bool PeerExitPending { get { lock (_gate) return _peerExitPending; } }

        internal void FinishPeerExitObservation()
        {
            lock (_gate) _peerExitPending = false;
        }

        internal ProcessRef Runner { get { lock (_gate) return _runner; } }

        internal string InvocationId { get { lock (_gate) return _invocationId; } }

        internal ExecutionBinding Binding { get { lock (_gate) return _binding; } }
    }
}
