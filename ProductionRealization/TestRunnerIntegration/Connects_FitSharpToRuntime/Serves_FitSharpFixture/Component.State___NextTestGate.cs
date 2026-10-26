// ◆ The originating runner's next-test gate, held for the runner process across fixture objects.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] Closed by the invocation id before a fixture's first Activate frame is sent (only while open: a
    //   closed gate keeps its earlier predecessor, which the new Activate names), then refined to the execution binding
    //   once an answer names it. Opened only by a Released answer for that exact execution. ReleaseOwed, Expired,
    //   Cancelled, RuntimeGone, Refused, a fixture retired before Released, a channel that failed before any answer, or
    //   a fixture object FitSharp replaced all leave it Closed: none of them establishes cleanup or a durable handoff.
    // [Constraint] Activation acknowledgement, latched per exact retained predecessor: a past fact that the fixture
    //   received this predecessor's own successful activation, never a probe of whether it is active now.
    //   RecordActivationAcknowledged sets it only for the predecessor the gate holds for that exact binding (anything
    //   else changes nothing). Once set it survives a later Failed or Unavailable reply, a channel loss, a fixture
    //   object FitSharp replaced and any repeated unknown input; Read reports it in RunnerPredecessor's
    //   ActivationAcknowledged. It starts false whenever the held predecessor changes to a different invocation or
    //   binding, by whichever path, and is kept only while the same invocation is refined from its invocation id to
    //   its binding (CloseFor), so an earlier execution's true never carries into a new one. False means unknown,
    //   never that activation did not happen.
    // [Constraint] Lost-activation hold: a second fact beside the held predecessor. It records the invocation whose first
    //   Activate reply was lost or unknown while an older predecessor was held, so that a newer invocation may have
    //   started that no answer ever named. The older predecessor is neither replaced nor discharged by it, and the gate
    //   is not opened or closed by it. It is cleared only when a later Activate for that same invocation id has an
    //   answer that names its binding (CloseFor): nothing else clears it, not the older predecessor's release, not
    //   time and not another invocation. Until then the fixture refuses every other invocation's activation. If that
    //   outcome cannot be learned with the supported operations, the runner process stays blocked.
    // [Constraint] State: every member reads or changes the held predecessor under this gate's own short lock and
    //   calls nothing. Two bindings are the same execution when their storage root identities match exactly, their
    //   execution ids match ignoring ASCII letter case (ExecutionBinding's rule) and their activation ids match
    //   exactly; a binding naming no root or execution id is never the held one.
    // [Constraint] Lifetime: one per runner process, created by UnitFactory.CreateGate and carried outside this unit
    //   only as its opaque IRunnerGate (in the box composition's RunnerScope); only FixtureEndpoint, given it back,
    //   operates it. The acknowledgement adds no owner, store or lifetime: it lives in this gate's held predecessor.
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

        // [Constraint] Open reads Standing None with nothing named and ActivationAcknowledged false; Closed reads
        //   Unreleased with the held invocation, host, binding (null until an answer named it), reported terminal and
        //   latch.
        internal RunnerPredecessor Read()
        {
            lock (_gate)
            {
                if (!_closed) return new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null);
                return new RunnerPredecessor(PredecessorStanding.Unreleased, _invocationId, _execution, _reportedTerminal, _acknowledged, _host);
            }
        }

        // [Constraint] true when the gate was open and is now closed for this invocation and host (nothing else held,
        //   latch false); false when it was already closed, which leaves the earlier predecessor unchanged.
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

        // [Constraint] an answer for this invocation named its binding. The same held invocation, not yet bound or
        //   bound to that same execution, is refined and keeps its latch and reported terminal. Any other held
        //   predecessor (another invocation, or the same invocation bound to a different execution) is replaced by
        //   this one, closed, with nothing reported and its latch false. A null binding changes nothing.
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


        // [Constraint] the invocation id of the first activation whose reply was lost or unknown while an older
        //   predecessor was held, or null. The older predecessor is not touched and the gate is not closed for the lost
        //   invocation (it cannot be bound); the two facts live side by side. The first lost invocation is kept: a
        //   later call changes nothing while one is held.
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

        // [Constraint] latches the acknowledgement only when the held predecessor is this exact execution.
        internal void RecordActivationAcknowledged(ExecutionBinding activated)
        {
            lock (_gate)
            {
                if (_closed && Same(_execution, activated)) _acknowledged = true;
            }
        }

        // [Constraint] records the terminal End reported for the held execution only.
        internal void RecordReportedTerminal(ExecutionBinding execution, string terminalIdentity)
        {
            lock (_gate)
            {
                if (_closed && Same(_execution, execution)) _reportedTerminal = terminalIdentity;
            }
        }

        // [Constraint] opens the gate only for a Released answer naming the held execution exactly; anything else
        //   leaves it as it is.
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
