// ◆ Live control of one execution from activation through release.
using System.Threading;

namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IRunControl
    {
        // [Constraint] ActivateRun [REQ-001, REQ-033, REQ-021, REQ-030, REQ-017]: While the runner names an unreleased
        //   predecessor, answer PredecessorUnsettled before acquiring or writing anything unless that execution's
        //   settlement reads Settled; otherwise derive the invocation's stable binding, acquire, stamp and arm the one
        //   deadline, then resolve policy, activate durably and start capture before any browser effect, the whole
        //   startup attempt holding the one lifecycle attempt slot so concurrent Activate calls never run a stage
        //   twice; a retry on the same host keeps the same grant and activation inputs and completes only unfinished
        //   startup steps, never re-resolving policy, moving the deadline or running a step twice; startup steps run
        //   only while the run is still starting and before its deadline, and a step that returns after the deadline
        //   course began never makes the run admitting (it answers Failed with the binding); answer Activated or
        //   Existing only once startup is complete; an execution another host activated is refused and nothing is
        //   started; a startup that cannot complete closes this private host, retiring its deadline before releasing,
        //   with no write after release and no further invocation; the stop contract is held until release.
        //   After durable activation, an optional neutral RuntimeHost association uses only actual received Self;
        //   absent identity/timing or an unconfirmed diagnostic write adds no startup/release prerequisite. Unknown
        //   timing stays explicit. The existing deadline check still applies after the optional association.
        //   Established StaleAuthority still applies the existing fence.
        RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation);

        // [Constraint] ExecuteAuthoredLine [REQ-021, REQ-022, REQ-023, REQ-036]: Run one authored line with one budget
        //   through admission, issuance, effect and result; after the cut admit nothing and answer the terminal. A line
        //   that ends with no truthful final answer (its operation ended with no answer to freeze, or the line owner
        //   answered Unestablished) answers Unestablished with Stop, closes further line admission and requests every
        //   source and browser stop at once; the run then ends by its End or the execution deadline, and nothing is
        //   replayed. A line's answer keeps its own status, never rewritten to Terminal: a terminal established
        //   independently of the line is carried with it (Durable, Stop), and a begun ending without one is
        //   Unconfirmed.
        LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation);

        // [Constraint] ObserveBoundary [REQ-015, REQ-019]: The authenticated runner channel's loss report: an accepted
        //   Runner Disconnected for this host's invocation or binding is latched at once, without the lifecycle attempt
        //   slot or storage, and answered Recorded (a duplicate too); from then on no line is admitted and terminal
        //   delivery is Undeliverable unless Delivered was already established; the observation alone never ends the
        //   run. This legacy channel retirement/loss latch is not persisted as an observed disconnection or OS exit.
        //   Unsupported input and an observation for another invocation or binding are Ignored and record nothing.
        //   Browser, control connection and page losses are not reported here: IBrowserSessions.ReadBoundary carries
        //   them, read at Execute entry, the normal end and the deadline course with their exact sequence and
        //   attribution.
        ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation);

        // [Constraint] EndRun [REQ-001, REQ-042]: Its receipt is its first act. An End received before the original
        //   execution cut lapsed (elapsed first at that receipt, however late the timer callback runs) is the normal
        //   end: it closes admission and requests every source and browser stop before any wait, and the normal end
        //   stays frozen at that receipt whatever a later boundary reading or persistence does. It reports the terminal
        //   once durable, or Owed with its blockers while a classification input (owed line facts, the boundary
        //   reading, a line still in progress) or the commit is owed; it never assumes no loss or Succeeded from an
        //   unreadable input. An End received after the lapse is no normal end: it reports the deadline course,
        //   entering it itself when the timer callback is late. Before startup completed, never elect one of its own
        //   (never Succeeded): report the terminal the deadline course established, Owed until it is durable, or
        //   Refused for an abandoned startup; a terminal report alone never releases the next test.
        EndAnswer End(EndRequest request, CancellationToken cancellation);

        // [Constraint] AwaitRelease [REQ-017, REQ-034]: Treat this request after the terminal report as its delivery,
        //   run the ending course and answer Released only once the handoff is bound and authority released; for a
        //   startup abandoned with nothing durable, Released once authority is released (nothing to settle); for one
        //   abandoned with a possibly durable execution of another tenure or a fenced grant, Refused, so the runner
        //   gate stays closed. Existing slot-held ending turns also probe the exact associated Runner independently
        //   of channel/delivery standing and optionally record neutral Exited/NotPresent facts with the complete
        //   supplied source/finding, including explicit unavailable time; never wait for death, extend the cut or
        //   lifetime, change the terminal, grant cleanup ownership or block release for a missing diagnostic.
        //   A durable supplemental commit counts as established ending progress for the existing wake/backoff;
        //   an absent or unconfirmed diagnostic establishes no step.
        ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation);

        // [Constraint] RetireRunControl [REQ-034]: Answer whether this host's live control may end with its process:
        //   Retired only when it owns nothing more (Released, or nothing was ever acquired) and both of its Workers are
        //   retired and joined within the cut; otherwise Owed within the cut, never waiting longer; it elects no
        //   terminal, records no delivery, starts no attempt and never says the runner gate may open: host retirement
        //   is not release of the next test.
        RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation);
    }
}
