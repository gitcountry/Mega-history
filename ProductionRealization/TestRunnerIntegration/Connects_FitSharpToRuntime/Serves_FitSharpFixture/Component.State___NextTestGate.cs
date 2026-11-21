//◆ Scope: Owns the originating runner's next-test admission across fixture objects.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Invariant:    An open gate closes for the first invocation before dispatch. A closed gate carries its
    //◆               predecessor into a successor request. An answer can refine it with a binding; only an exact
    //◆               Released answer discharges that binding. No refusal or uncertain answer discharges a
    //◆               binding. Only its closer may withdraw a fresh unbound hold after establishing no new activation.
    //◆ BoundInference:
    //◆   From:       ActivationAcknowledged for the exact held predecessor.
    //◆   Warrants:   True records that the fixture acknowledged this exact predecessor. False records no
    //◆               acknowledgement in this gate.
    //◆   LeavesOpen: Current liveness, and whether activation occurred when acknowledgement is absent.
    //◆ Invariant:    Acknowledgement survives fixture replacement, failure and unknown input for the same exact
    //◆               predecessor. A different invocation or binding starts false. The same invocation can retain its
    //◆               latch through binding refinement.
    //◆ Invariant:    The first lost invocation is retained separately from the older predecessor. Only a later answer
    //◆               naming that same invocation's binding clears the hold. Time, older release and other invocations
    //◆               leave the hold intact.
    //◆ Invariant:    One short lock protects state without calling out. Exact execution uses ordinal root and
    //◆               activation IDs and an ordinal case-insensitive execution ID. Missing root or execution ID never
    //◆               matches.
    internal sealed class NextTestGate : IRunnerGate
    {
        private readonly object _gate = new object();
        private bool _closed;
        private string _invocationId;
        private ProcessRef _host;
        private ExecutionBinding _execution;
        private string _reportedTerminal;
        private bool _acknowledged;
        private string _lostInvocation;

        //◆ BoundInference:
        //◆   From:       The gate snapshot.
        //◆   Warrants:   Open is Standing None with no predecessor and false acknowledgement. Closed reports the held
        //◆               invocation, host, optional binding, reported terminal and latch.
        internal RunnerPredecessor Read()
        {
            lock (_gate)
            {
                if (!_closed) return new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null);
                return new RunnerPredecessor(PredecessorStanding.Unreleased, _invocationId, _execution, _reportedTerminal, _acknowledged, _host);
            }
        }

        //◆ BoundInference:
        //◆   From:       TryCloseForInvocation.
        //◆   Warrants:   True closed an open gate for this invocation and host with false acknowledgement. False leaves
        //◆               the earlier predecessor unchanged.
        internal bool TryCloseForInvocation(string invocationId, ProcessRef host)
        {
            lock (_gate)
            {
                if (_closed) return false;
                _closed = true;
                _invocationId = invocationId;
                _host = host;
                _execution = null;
                _reportedTerminal = null;
                _acknowledged = false;
                return true;
            }
        }

        //◆ Precondition: The caller won this close and established no submission or a decoded refusal with no binding.
        //◆ Invariant:    Withdraw only the same invocation and host while still unbound and unacknowledged. A terminal
        //◆               or lost-activation hold leaves it closed. No prior binding or lost hold is discharged.
        internal void WithdrawUnboundInvocation(string invocationId, ProcessRef host)
        {
            lock (_gate)
            {
                if (!_closed || !string.Equals(_invocationId, invocationId, StringComparison.Ordinal)
                    || !ReferenceEquals(_host, host) || _execution != null || _acknowledged
                    || _reportedTerminal != null || _lostInvocation != null) return;
                _closed = false;
                _invocationId = null;
                _host = null;
            }
        }

        //◆ Invariant:    A non-null binding refines the same held invocation if it was unbound or already matched.
        //◆               Refinement keeps the latch and terminal. A different predecessor replaces it and clears both.
        //◆               Null changes nothing.
        internal void CloseFor(string invocationId, ProcessRef host, ExecutionBinding activated)
        {
            if (activated == null) return;
            lock (_gate)
            {
                if (string.Equals(_lostInvocation, invocationId, StringComparison.Ordinal)) _lostInvocation = null;
                bool refine = _closed && string.Equals(_invocationId, invocationId, StringComparison.Ordinal)
                    && (_execution == null || Same(_execution, activated));
                if (refine)
                {
                    _execution = activated;
                    return;
                }
                _closed = true;
                _invocationId = invocationId;
                _host = host;
                _execution = activated;
                _reportedTerminal = null;
                _acknowledged = false;
            }
        }

        internal void HoldAfterLostActivation(string invocationId)
        {
            lock (_gate)
            {
                if (_lostInvocation == null) _lostInvocation = invocationId;
            }
        }

        internal string ReadLostActivation()
        {
            lock (_gate)
            {
                return _lostInvocation;
            }
        }

        //◆ Invariant:    Only acknowledgement for the exact held binding sets the latch.
        internal void RecordActivationAcknowledged(ExecutionBinding activated)
        {
            lock (_gate)
            {
                if (_closed && Same(_execution, activated)) _acknowledged = true;
            }
        }

        //◆ Invariant:    Record the reported End terminal only for the exact held binding.
        internal void RecordReportedTerminal(ExecutionBinding execution, string terminalIdentity)
        {
            lock (_gate)
            {
                if (_closed && Same(_execution, execution)) _reportedTerminal = terminalIdentity;
            }
        }

        //◆ Invariant:    Only a release for the exact held binding opens the gate.
        internal void OpenAfterRelease(ExecutionBinding released)
        {
            lock (_gate)
            {
                if (!_closed || !Same(_execution, released)) return;
                _closed = false;
                _invocationId = null;
                _host = null;
                _execution = null;
                _reportedTerminal = null;
                _acknowledged = false;
            }
        }

        private static bool Same(ExecutionBinding held, ExecutionBinding other)
        {
            if (held == null || other == null || held.Root == null || other.Root == null) return false;
            if (held.ExecutionId == null || other.ExecutionId == null) return false;
            return string.Equals(held.Root.Identity, other.Root.Identity, StringComparison.Ordinal)
                && string.Equals(held.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(held.ActivationId, other.ActivationId, StringComparison.Ordinal);
        }
    }
}
