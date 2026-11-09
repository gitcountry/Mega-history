//◆ Scope:        Launch and drain ordinary durable owed work through bounded observed folder sweeps.
//◆ Best-known arts: bounded streaming discovery; exact resource lifetime; separate control and completion.
//◇ Minimal sufficiency: coalesced Run/Waiter exclusions replace a permanent background service or durable scheduler.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IWorkKick
    {
        //◆ Kick [REQ-017, REQ-028]
        //◆ Scope:
        //◆   Owns:       at most one launch attempt for the named execution.
        //◆   Excludes:   waiting for the launch, the worker's own work or background completion.
        //◆ Invariant:
        //◆   Holds:      the admitted attempt carries one cut of the owner's configured launch budget,
        //◆               stamped once at admission. It is a separately named independent operation: no
        //◆               caller operation cut bounds, extends or restarts it, which is why a kick taken
        //◆               from an already lapsed ending pass still launches.
        //◆ Meaning:
        //◆   From:       Busy
        //◆   Warrants:   nothing was admitted and no settlement is claimed; the bounded sweep owns
        //◆               whatever a Busy or unlaunched kick leaves behind.
        KickAnswer Kick(KickRequest request);
    }
    public interface IKickRetirement
    {
        //◆ Retire [REQ-034]
        //◆ Scope:
        //◆   Owns:       closing admission, then observing the owner's own launch call actually end
        //◆               within this cut, elapsed first.
        //◆   Excludes:   adopting, killing or waiting for the independent worker, whose own native
        //◆               acquisition tail the process root retires separately.
        //◆ Invariant:    A returned bound is not an ended call: a call still acting keeps an
        //◆               unestablished effect and no invented identity.
        KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    public interface IWorkDispatch
    {
        //◆ RunDispatch [REQ-010, REQ-017, REQ-028]
        //◆ Scope:
        //◆   Owns:       one bounded pass under the request's own cut: the kicked execution first, then
        //◆               one bounded forward folder page. Each execution is attempted at most once per
        //◆               invocation, so a Pending attempt yields to the other healthy folders of that
        //◆               page and is retried only by a later invocation.
        //◆   Excludes:   waiting; the caller owns paced re-invocation and its own idle budget.
        //◆ Invariant:
        //◆   Holds:      a folder name is an observation, never a binding: the record reader validates
        //◆               it, and only a validated binding is reconciled.
        //◆ Invariant:
        //◆   Holds:      a retired Pending attempt yields to healthy work before retry; a still-held
        //◆               native call cannot yield exclusion.
        //◆ Invariant:
        //◆   Holds:      coalescing is the two exclusion handles themselves, with no queue, registry or
        //◆               scheduler. The Run holder keeps Run across its paced calls until its own
        //◆               retirement closes it, so one worker sweeps at a time; one other worker keeps
        //◆               Waiter as the queued successor and, on the call that actually takes Run,
        //◆               attempts to release Waiter before sweeping. A release that did not end is
        //◆               disclosed as owed native custody and that pass still sweeps, rather than
        //◆               refusing its work.
        //◆ Meaning:
        //◆   From:       Idle
        //◆   Warrants:   this pass reached nothing still owed.
        //◆   Excludes:   a whole-root idle. Only Idle with TraversalComplete and no Pending establishes
        //◆               that this root had nothing owed; a queued or Coalesced answer never authorizes
        //◆               treating the root as drained.
        //◆ Meaning:
        //◆   From:       this summary's counts and flags
        //◆   Warrants:   Visited counts the folder observations this pass reached, a healthy absence
        //◆               with no readable activation included, and is zero when no folder was reached at
        //◆               all. Settled and Pending count only executions this invocation actually
        //◆               reconciled. TraversalComplete says this pass reached the end of the folder
        //◆               listing; Partial discloses any read it could not trust; NativeCustodyOwed is
        //◆               true when a reconciled execution disclosed owed custody or a release this
        //◆               invocation attempted did not observe its own close.
        DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation);
    }
    public interface IWorkDispatchRetirement
    {
        //◆ Retire [REQ-034]
        //◆ Meaning:
        //◆   From:       Retired
        //◆   Warrants:   admission is closed, both this dispatcher's own Run and Waiter handles are
        //◆               actually closed, and no acquisition, enumeration or close of its own remains
        //◆               acting.
        //◆   Excludes:   anything still acting, or a release that did not end: that stays Owed with its
        //◆               fault, never treated as handed back. A handle is never cleared before its
        //◆               actual close, so a later Retire closes exactly what an earlier one could not.
        //◆ Invariant:    After admission closes, every further acquisition and folder read of that owner
        //◆               is refused, and an acquisition already in flight closes the handle it opened
        //◆               rather than issuing it.
        //◆ Duty:
        //◆   Actor:      the process root.
        //◆   Do:         reach this call. The dispatcher keeps its Run place between passes, so this is
        //◆               the only call that gives it back; a root that never reaches it leaves that place
        //◆               held for its whole process lifetime.
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
