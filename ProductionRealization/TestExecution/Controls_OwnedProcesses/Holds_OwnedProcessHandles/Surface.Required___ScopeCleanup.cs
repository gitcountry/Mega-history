//◆ Scope: Requests scope cleanup and exposes its actual activity join.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IScopeCleanup
    {
        //◆ Duty:
        //◆   Actor:      The cleanup activity
        //◆   Do:         Take the claims irrevocably without waiting for native work. Start an activity if needed and
        //◆               return the first attempt’s number. Keep later resources in the same scope requested until the
        //◆               ledger is Retired. If startup throws, the claims and request remain owed here.
        long Request(OwnedScope scope, ImmutableArray<PinnedProcess> claims);

        //◆ Invariant:    AwaitSettled stops waiting on ledger Retired, completion of the ticket’s first attempt, lapse
        //◆               or withdrawal, and with stopAcceptedEndsWait on ledger StopAccepted. Finished attempts,
        //◆               releases, accepted stops, the token and the supplied clock’s timer can wake it. It does not
        //◆               stop or request cleanup.
        void AwaitSettled(OwnedScope scope, long ticket, bool stopAcceptedEndsWait, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    Root retirement wakes the activity. Retired needs an actual join within the cut and no held
        //◆               resource or requested scope. Owed otherwise. A later request needs its own later root
        //◆               retirement.
        AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
