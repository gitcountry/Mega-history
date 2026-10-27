// ◆ The server's one-shot serving admission, expected runner, relayed invocation, named binding,
//   the latched closing activation answer and the one loss report.
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] under this State's own short lock: StartServing or unused retirement claims admission once;
    //   retirement that claims it excludes every later start without establishing a connection. The runner identity is
    //   the ServeRequest's ExpectedPeer; the invocation id is the last one an Activate frame relayed to run control (known
    //   before any reply), the binding the last one an activation answer named; the first closing activation answer
    //   (Refused or Failed) is latched; the peer's loss is reported once.
    internal sealed class ServingStanding
    {
        private readonly object _gate = new object();
        private bool _admissionClaimed;
        private bool _lossClaimed;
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

        // [Constraint] latches the first closing activation answer (Refused or Failed) and answers whichever is
        //   latched, so a host that answered either once answers every later Activate the same.
        internal RunActivationAnswer CloseActivation(RunActivationAnswer answer)
        {
            lock (_gate)
            {
                if (_closingActivation == null) _closingActivation = answer;
                return _closingActivation;
            }
        }

        internal RunActivationAnswer ClosingActivation { get { lock (_gate) return _closingActivation; } }

        // [Constraint] true once: the caller then makes the one loss report.
        internal bool TryClaimLoss()
        {
            lock (_gate)
            {
                if (_lossClaimed) return false;
                _lossClaimed = true;
                return true;
            }
        }

        internal ProcessRef Runner { get { lock (_gate) return _runner; } }

        internal string InvocationId { get { lock (_gate) return _invocationId; } }

        internal ExecutionBinding Binding { get { lock (_gate) return _binding; } }
    }
}
