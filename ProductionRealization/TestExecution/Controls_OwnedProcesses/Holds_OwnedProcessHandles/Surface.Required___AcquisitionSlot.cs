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
        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Each Begin starts this box's one native acquisition on the slot's activity, with the caller's
        //◆               original cut and token, when no other acquisition acts and root retirement has not begun. Busy
        //◆               or Closed otherwise: nothing submitted, nothing started, the caller keeps its reservation. A
        //◆               Begin that loses to retirement never starts an activity. A failure to create or start the
        //◆               activity is thrown with the slot unchanged and nothing submitted; the caller keeps its
        //◆               reservation. A started acquisition is submitted only if, at the activity's last check before
        //◆               the native call, its cut has not ended, its caller has not withdrawn and root retirement has
        //◆               not begun; otherwise nothing is submitted for it.
        AcquisitionStart BeginCreate(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginPin(Reservation reservation, int pid, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginIndependent(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         An OwnedJob launch (CreateContained) on the same slot, its reservation made by
        //◆               BeginContainedAcquisition. A lost handoff leaves any later Job and root to the slot's
        //◆               unpublished contained cleanup; nothing created settles the reservation with no Job; a fault
        //◆               takes the owned fault course (Stop on any root the host kept with its Job), the reservation
        //◆               staying pending until Settled.
        AcquisitionStart BeginCreateContained(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         One membership round (ObserveMembers) of the scope's owned Job, which the caller claimed
        //◆               through ClaimObservation; held are that claim's pins. The claim stays the caller's only when
        //◆               the round is delivered; a lost, faulted or never-submitted round returns it here, keeping each
        //◆               late pin owned but never admitted (FinishObservation with admit false), and never stops the
        //◆               Job or any member.
        AcquisitionStart BeginObserve(OwnedScope scope, ContainmentJob job, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Waits for the started acquisition's native result, elapsed first, until the caller's cut
        //◆               lapses, it withdraws or root retirement closes the slot. Delivered only when the result is
        //◆               ready and, at that handoff, the cut has not lapsed, the caller has not withdrawn and the slot
        //◆               is open; the caller then owns the result and the reservation. Otherwise Lapsed, Withdrawn or
        //◆               Closed, in that order, a bounded snapshot: the slot keeps the reservation and any later result
        //◆               and settles them itself (the unpublished cleanup, a never-owned release, or an independent
        //◆               creation's temporary release), never admitting. Wakes: the result, the caller's token,
        //◆               closure, and a timer of the cut's TimeProvider armed for the cut; while that timer's delivery
        //◆               is held, only those others wake the caller, and the elapsed-first check still decides. A
        //◆               delivery is decided after the wait's resources were released, so nothing that can throw
        //◆               follows it. Any exception before it (setting up or arming the wait, a reading, or releasing
        //◆               the wait) abandons the acquisition to the slot as a loss does, and is thrown.
        AcquisitionHandoff Await(AcquisitionTicket ticket);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         The unpublished cleanup of a created capability that will not be admitted, on the calling
        //◆               thread: Kill under this owner's own cut and no token, Release on an observed exit, else
        //◆               retained in its entry (also when the port throws); the reservation ends after it. Answers
        //◆               whether it was released.
        bool SettleUnpublished(Reservation reservation, PinnedProcess created);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Releases a pin that was never adopted, never terminating its target, then ends the
        //◆               reservation; a Release that throws leaves the reservation owed.
        void ReleaseNeverOwned(Reservation reservation, PinnedProcess pin);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Releases an independent creation's temporary pin; the process is never adopted or killed. A
        //◆               Release that throws leaves the pin held by the slot, owed in its retirement, and the exception
        //◆               is thrown.
        void ReleaseTemporary(PinnedProcess created);

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         The unpublished cleanup of a created OwnedJob launch that will not be admitted, on the calling
        //◆               thread, under this owner's own cut and no token: TerminateContainment, ReleaseContainment only
        //◆               after the Job was observed Empty; the root's stop is requested when the Job was not, then its
        //◆               exit awaited and Release only after it was observed. Whatever stays unreleased (also when the
        //◆               port throws) is settled into the scope's containment and entry (SettleContained), owed until
        //◆               the scope's Retire. Answers whether the root was released; an unreleased Job stays owed by the
        //◆               scope with no reference.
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

    //◆ Meaning:
    //◆   From:       Delivered
    //◆   Warrants:   Carries Created for Create, Pinned (possibly null if no call was submitted) for Pin, Contained for
    //◆               CreateContained, or Membership for an ObserveMembers round. If the port threw, the slot already
    //◆               ended the reservation, returned the observation claim, or kept the unissued owned process or Job
    //◆               owed until the host answers Settled. The caller only rethrows the Fault.
    //◆ Meaning:
    //◆   From:       Lapsed, Withdrawn or Closed
    //◆   Warrants:   No result is delivered.
    //◆   Excludes:   Whether a process was created or pinned.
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
