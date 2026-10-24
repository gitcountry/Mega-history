// ◆ The private trigger that keeps an owed ending or abandonment progressing when no public call arrives.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Lifetime: one terminal slot for the lifecycle's life: Idle, then Scheduled, then Retired, with the
    //   same publication, admission and disposal rules as ExecutionDeadline (one ITimer created by the first Schedule
    //   that finds the slot not Retired, changed only while published, disposed exactly once by Retire). It exists
    //   because after runner loss and a transient storage failure no End, AwaitRelease or host retirement may ever
    //   arrive, while this host still holds authority, so a later writer sees Busy. It wakes only; ExecutionLifecycle
    //   decides and performs every step. One private timer, never a thread per attempt, a new process or a supervisor;
    //   it settles only this live execution and never polls video. A wake-up arriving while an admitted attempt still
    //   runs is coalesced into that attempt's own Schedule at its end, so there are never two attempts at once.
    internal sealed class OwedEndingProgress : IOwedEndingProgress
    {
        internal OwedEndingProgress(TimeProvider time) { throw new NotImplementedException(); }

        // [Constraint] Idle or Scheduled to Scheduled: one wake-up after the next delay of a fixed bounded backoff,
        //   replacing any pending wake-up; never two pending, never a busy loop. The delay is 1 s when `established` is
        //   true (the caller's attempt established at least one step), otherwise double the previous delay, at most 60
        //   s. The Worker learns progress only from that argument; it never reads its owner's standing or infers it
        //   from `attempt`. Retired: false and nothing scheduled.
        public bool Schedule(ExecutionBinding binding, bool established, Action attempt) { throw new NotImplementedException(); }

        // [Constraint] as ExecutionDeadline.Retire: Retired published at once, the timer disposed exactly once,
        //   admitted attempts joined within the caller's own cut and token (Owed while one runs); from inside an
        //   admitted attempt it does not join itself.
        public WorkerRetireAnswer Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
