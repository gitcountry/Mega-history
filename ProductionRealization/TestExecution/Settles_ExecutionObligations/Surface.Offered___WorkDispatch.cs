//◆ Launch and drain ordinary durable owed work through bounded observed folder sweeps.
//◆ Best-known arts: bounded streaming discovery; exact resource lifetime; separate control and completion.
//◇ Minimal sufficiency: coalesced Run/Waiter exclusions replace a permanent background service or durable scheduler.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IWorkKick
    {
        //◆ Kick [REQ-017, REQ-028]: Admitted means one launch attempt only, and that attempt carries one cut of
        //◆  the owner's configured launch budget, stamped once at admission. It is a separately named independent
        //◆  operation: no caller operation cut bounds, extends or restarts it, which is why a kick taken from an
        //◆  already lapsed ending pass still launches. Busy admits nothing, has no effect and never claims
        //◆  settlement, and the bounded sweep owns whatever a Busy or unlaunched kick leaves behind. Closed admits
        //◆  nothing once the owner's retirement closed admission; Refused names a request with no execution to
        //◆  hand over. It never waits for the launch, the worker's own work or background completion.
        KickAnswer Kick(KickRequest request);
    }
    public interface IKickRetirement
    {
        //◆ Retire [REQ-034]: closes admission, then observes the owner's own launch call actually end within this
        //◆  cut, elapsed first. Retired carries that call's observed effect and the exact worker identity it
        //◆  reported; a call still acting stays Owed, Expired or Cancelled with an unestablished effect and no
        //◆  invented identity, because a returned bound is not an ended call. It never adopts, kills or waits for
        //◆  the independent worker, whose own native acquisition tail the process root retires separately.
        KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    public interface IWorkDispatch
    {
        //◆ A retired Pending attempt yields to healthy work before retry; a still-held native call cannot yield
        //◆ exclusion.
        //◆ RunDispatch [REQ-010, REQ-017, REQ-028]: one invocation makes one bounded pass under the request's own
        //◆  cut: the kicked execution first, then one bounded forward folder page. Each execution is attempted at
        //◆  most once per invocation, so a Pending attempt yields to the other healthy folders of that page and is
        //◆  retried only by a later invocation. A folder name is an observation: the record reader validates it
        //◆  into a binding, and only a validated binding is reconciled. This operation never waits; the caller
        //◆  owns paced re-invocation and its own idle budget.
        //◆ Coalescing is the two exclusion handles themselves, with no queue, registry or scheduler. The Run
        //◆  holder keeps Run across its paced calls until its own retirement closes it, so one worker sweeps at a
        //◆  time; one other worker keeps Waiter as the queued successor and, on the call that actually takes Run,
        //◆  releases Waiter before sweeping, which frees that one successor place for a later kick.
        //◆ Outcomes: Idle means this pass reached nothing still owed. Pending means at least one reached
        //◆   execution is still owed, or this worker holds the queued Waiter place and swept nothing; queued
        //◆   Pending is not idle. Coalesced means another worker holds Run and a third holds Waiter, so this
        //◆   worker holds neither, swept nothing and may exit. Unavailable names a request this dispatcher cannot
        //◆   act on, an exclusion it could not take, or reached owed work with no runnable attempt. Visited is
        //◆   zero when no execution was reached; TraversalComplete and Partial bound any blocked-work census.
        //◆   Expired and Cancelled report the request's own cut.
        //◆ Precondition on the caller: Idle alone is not a whole-root idle. Only Idle with TraversalComplete and
        //◆  no Pending establishes that this root had nothing owed; the caller owns idle timing and its exit
        //◆  decision, and a queued or Coalesced answer never authorizes treating the root as drained.
        //◆ Visited, Settled and Pending count only executions this invocation actually reached; TraversalComplete
        //◆  says this pass reached the end of the folder listing; Partial discloses any read it could not trust;
        //◆  NativeCustodyOwed is true when a reconciled execution disclosed owed custody or a release this
        //◆  invocation attempted did not observe its own close.
        DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation);
    }
    public interface IWorkDispatchRetirement
    {
        //◆ Retire [REQ-034]: closes this dispatcher's native admission, then closes its own Run and Waiter
        //◆  exclusion handles and observes whether any acquisition, enumeration or close of its own is still
        //◆  acting. Retired is answered only once both handles are actually closed and no such operation remains;
        //◆  anything still acting, or a release that did not end, stays Owed with its fault so the process root
        //◆  learns that native custody was not handed back. A handle is never cleared before its actual close, so
        //◆  a later Retire closes exactly what an earlier one could not.
        //◆ Precondition: after it closes admission, every further acquisition and folder read of that owner is
        //◆  refused, and an acquisition already in flight retains its handle and closes it rather than issuing it.
        //◆ Obligation on the process root: the dispatcher keeps its Run place between passes, so this is the
        //◆  only call that gives it back. A root that reaches the dispatcher and never reaches this leaves that
        //◆  place held for its whole process lifetime, and every other worker stays Coalesced or queued behind
        //◆  it. An Owed answer is unfinished native custody and is reported, never treated as handed back.
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
