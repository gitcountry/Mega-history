//◆ Scope:        Requests scope cleanup and exposes its actual activity join.
//◆ Best-known arts: cooperative shutdown; explicit resource lifetime.
//◇ Minimal sufficiency: one cleanup owner; bounded callers do not abandon native work.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IScopeCleanup
    {
        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         A scope retirement's cleanup request: memory only, nonblocking and irrevocable whatever any
        //◆               cut or token. The claims the retirement just took become this owner's from this call on, and
        //◆               the scope stays requested, so every entry later retained into it, and its owned Job
        //◆               (OwnedJob), is claimed and stopped too, until the registry reads the scope Retired. Starts the
        //◆               activity when none runs. Answers the number of the first attempt that will include this
        //◆               request, for AwaitSettled. A failure to start the activity is thrown with the request kept:
        //◆               the claims stay this owner's, owed and reported by root retirement.
        long Request(OwnedScope scope, ImmutableArray<PinnedProcess> claims);

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         Waits until the registry reads the scope Retired, or the attempt numbered by ticket (the first
        //◆               to include the request) finished with the scope still unsettled (the cleanup goes on), or the
        //◆               cut lapses or the caller withdraws; wakes on each finished attempt, on the token and on a
        //◆               timer of the cut's TimeProvider armed for the cut. It requests, stops and ends nothing: the
        //◆               cut bounds only this wait.
        void AwaitSettled(OwnedScope scope, long ticket, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         Root retirement of the cleanup: wakes the activity once, then Retired once no activity runs
        //◆               and the last one was joined within the cut, with nothing held and no requested scope left;
        //◆               Owed otherwise. It refuses no later request; a later one is covered only by a later root
        //◆               retirement. Repeated calls are safe.
        AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
