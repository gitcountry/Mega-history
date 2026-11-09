//◆ Scope:        Starts one native acquisition and bounds its caller's delivery wait.
//◆ Best-known arts: structured concurrency; explicit uncertain completion.
//◇ Minimal sufficiency: one reusable slot; late native work remains owned rather than detached.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IAcquisitionSlot
    {
        //◆ Invariant:    Begin submits at most one acquisition on the slot activity. Busy, Closed or startup failure
        //◆               submits nothing and leaves any reservation with the caller. Recheck the original cut and token
        //◆               and root closure immediately before native submission.
        AcquisitionStart BeginCreate(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginPin(Reservation reservation, int pid, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginIndependent(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    BeginCreateContained uses the registry’s contained reservation. An abandoned result leaves the
        //◆               root and Job to unpublished cleanup. No creation settles with no Job. An unissued creation
        //◆               stays reserved until host settlement.
        AcquisitionStart BeginCreateContained(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    BeginObserve uses the claimed Job and held pins. Never stop the Job or its members.
        //◆ Duty:
        //◆   When:       Delivery succeeds, or Begin refuses or throws before a round starts.
        //◆   Actor:      Caller.
        //◆   Do:         Finish the observation claim in the registry.
        //◆ Duty:
        //◆   When:       A started round is lost, faults, or never submits native work.
        //◆   Actor:      Acquisition slot.
        //◆   Do:         Finish the claim without admission. Keep issued late pins owned but unadmitted.
        AcquisitionStart BeginObserve(OwnedScope scope, ContainmentJob job, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Await wakes on result, withdrawal, closure or the supplied clock’s timer. If timer delivery is
        //◆               held, only the other wakes act. Check elapsed time first at delivery. Transfer result and
        //◆               reservation only with a live cut, an open slot and no withdrawal. Otherwise report Lapsed,
        //◆               Withdrawn or Closed in that order and keep settlement on the slot. Release wait resources
        //◆               before delivery. Nothing fallible follows transfer. An earlier exception abandons to the slot
        //◆               and is rethrown.
        AcquisitionHandoff Await(AcquisitionTicket ticket);

        //◆ Invariant:    The caller cleans up its unpublished process using the slot’s own cut without cancellation.
        //◆               Kill, then release only after observed exit. Unestablished or throwing cleanup retains the
        //◆               pin. Settle the reservation after that result.
        bool SettleUnpublished(Reservation reservation, PinnedProcess created);

        //◆ Invariant:    Release a never-adopted pin without terminating its target, then end the reservation. A
        //◆               throwing release keeps the reservation owed.
        void ReleaseNeverOwned(Reservation reservation, PinnedProcess pin);

        //◆ Invariant:    Return an independent temporary pin without adopting or killing its process. A throwing
        //◆               release keeps the pin owed to the slot’s retirement and is rethrown.
        void ReleaseTemporary(PinnedProcess created);

        //◆ Invariant:    On the calling thread, use the slot’s own cut without cancellation. Terminate the Job and
        //◆               release it only after Empty. If it was not Empty, request the root’s stop. Release the root
        //◆               only after observing its exit. Keep anything not released, including on a throw, in scope
        //◆               custody. The answer only reports root release.
        bool SettleUnpublishedContained(Reservation reservation, NativeContainedLaunch created);
    }

    internal enum AcquisitionStartStatus { Started, Busy, Closed }

    //◆ Scope:        The one acquisition a slot started for its caller: its number, unique within one slot.
    internal sealed class AcquisitionTicket
    {
        internal AcquisitionTicket(long number) { Number = number; }
        internal long Number { get; }
    }

    //◆ Invariant:    Ticket is present only with Started.
    internal sealed class AcquisitionStart
    {
        internal AcquisitionStart(AcquisitionStartStatus status, AcquisitionTicket ticket) { Status = status; Ticket = ticket; }
        internal AcquisitionStartStatus Status { get; }
        internal AcquisitionTicket Ticket { get; }
    }

    internal enum HandoffStatus { Delivered, Lapsed, Withdrawn, Closed }

    //◆ Invariant:    Delivered carries the native result for the requested course or a fault already owned by the slot.
    //◆               The caller rethrows a delivered fault. Lapsed, Withdrawn and Closed carry no result and establish
    //◆               neither creation nor pinning.
    internal sealed class AcquisitionHandoff
    {
        internal AcquisitionHandoff(HandoffStatus status, NativeLaunchOutcome created, NativePin pinned, NativeContainedLaunch contained, NativeMembership membership, Exception fault)
        { Status = status; Created = created; Pinned = pinned; Contained = contained; Membership = membership; Fault = fault; }
        internal HandoffStatus Status { get; }
        internal NativeLaunchOutcome Created { get; }
        internal NativePin Pinned { get; }
        internal NativeContainedLaunch Contained { get; }
        internal NativeMembership Membership { get; }
        internal Exception Fault { get; }
    }
}
