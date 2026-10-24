// ◆ The one independent execution deadline; the timer is only a wake-up, decisions read elapsed time first.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Lifetime: one terminal slot for the lifecycle's life: Idle, then Armed, then Retired. Retired is
    //   published by one atomic transition and no transition leaves it, so no late Arm, elapsed re-check or callback
    //   can create a second timer or revive one (the earlier RunControl defects: two live timers, a skipped stop wait,
    //   a re-check resurrecting the timer after release). Construction is inert; the ITimer is created from the
    //   received TimeProvider only by an Arm that finds the slot Idle, and it is reachable for Change and disposal only
    //   through the slot. An Arm that loses its publication to Retire disposes the timer it created and arms nothing;
    //   Change is applied only to the published timer and never after Retire has taken it for disposal, so there is no
    //   revival and no use after disposal.
    // [Constraint] a callback first admits itself to this owner's running set, then reads the slot; an admitted
    //   callback that reads Retired does nothing. A runtime callback already queued when the timer is disposed may
    //   still begin, but it is not admitted to act, so it performs no consumer wake after retirement.
    internal sealed class ExecutionDeadline : IExecutionDeadline
    {
        internal ExecutionDeadline(TimeProvider time) { throw new NotImplementedException(); }

        public bool Arm(ExecutionBinding binding, MonotonicCut cut, Action onExpiry) { throw new NotImplementedException(); }

        public bool Lapsed(ExecutionBinding binding) { throw new NotImplementedException(); }

        // [Constraint] publishes Retired at once, idempotently (admission stops; Arm answers false), disposes the
        //   published timer exactly once (a real disposal of the ITimer, never only a disabled timer), then joins
        //   admitted callbacks: Retired once none is running. Called from inside an admitted callback it answers
        //   Retired without joining itself; that callback's own end is the last action, and a later external Retire
        //   performs the final join. From any other caller the join is bounded by that caller's own cut and token and
        //   answers Owed while one still runs; the caller asks again with its own operation's cut.
        public WorkerRetireAnswer Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
