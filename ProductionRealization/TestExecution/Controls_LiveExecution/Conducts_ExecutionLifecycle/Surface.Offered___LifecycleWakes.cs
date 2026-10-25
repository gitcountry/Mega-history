// ◆ The lifecycle's two wake-only activities, received by ExecutionLifecycle from this unit's composition.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] the one independent execution deadline. Its callback only wakes: ExecutionLifecycle decides and
    //   performs every step.
    internal interface IExecutionDeadline
    {
        // [Constraint] Idle to Armed, holding `cut` unchanged (the execution's absolute cut, stamped once by the
        //   lifecycle from this same TimeProvider); nothing is converted or restamped, so a delay before Arm cannot
        //   extend the deadline, and a cut already lapsed wakes at once. Already Armed with the same cut: true, nothing
        //   new. Retired: false and nothing armed. `onExpiry` is called at most once, only by an admitted callback that
        //   read the slot not Retired. An Arm whose timer cannot be armed throws and returns the slot to Idle, so a
        //   later Arm creates and arms a timer instead of answering true with none armed: the course is Armed, then
        //   Idle again after a failed arming, then Armed. If Retire took the timer during that failed arming, the slot
        //   stays Retired and every later Arm answers false.
        bool Arm(ExecutionBinding binding, MonotonicCut cut, Action onExpiry);

        // [Constraint] elapsed first: the held cut's Lapsed(elapsed since its entry timestamp), whatever the timer did.
        bool Lapsed(ExecutionBinding binding);

        // [Constraint] see Retire on the Lifetime: stop admission, dispose the timer, join admitted callbacks within
        //   the caller's own cut.
        WorkerRetireAnswer Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
    }

    // [Constraint] the private trigger that keeps an owed ending or abandonment progressing when no public call
    //   arrives; wake-only.
    internal interface IOwedEndingProgress
    {
        // [Constraint] one pending wake-up after the next bounded backoff delay, replacing any pending one; `attempt`
        //   is called once per due by an admitted callback that read the slot not Retired. Retired: false and nothing
        //   scheduled. Precondition: calls never overlap (the holder of the lifecycle attempt slot schedules).
        bool Schedule(ExecutionBinding binding, bool established, Action attempt);

        // [Constraint] as IExecutionDeadline.Retire.
        WorkerRetireAnswer Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
    }
}
