// ◆ This box's one native acquisition activity as the unit's Protocol uses it: start one Create or Pin, then wait for
//   its delivery at most until the caller's cut.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal interface IAcquisitionSlot
    {
        // [Constraint] Each Begin starts this box's one native acquisition on the slot's activity, with the caller's
        //   original cut and token, when no other acquisition acts and root retirement has not begun. Busy or Closed
        //   otherwise: nothing submitted, nothing started, the caller keeps its reservation. A Begin that loses to
        //   retirement never starts an activity. A failure to create or start the activity is thrown with the slot
        //   unchanged and nothing submitted; the caller keeps its reservation. A started acquisition is submitted only
        //   if, at the activity's last check before the native call, its cut has not ended, its caller has not
        //   withdrawn and root retirement has not begun; otherwise nothing is submitted for it.
        AcquisitionStart BeginCreate(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginPin(Reservation reservation, int pid, MonotonicCut cut, CancellationToken cancellation);
        AcquisitionStart BeginIndependent(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Waits for the started acquisition's native result, elapsed first, until the caller's cut lapses,
        //   it withdraws or root retirement closes the slot. Delivered only when the result is ready and, at that
        //   handoff, the cut has not lapsed, the caller has not withdrawn and the slot is open; the caller then owns
        //   the result and the reservation. Otherwise Lapsed, Withdrawn or Closed, in that order, a bounded snapshot:
        //   the slot keeps the reservation and any later result and settles them itself (the unpublished cleanup, a
        //   never-owned release, or an independent creation's temporary release), never admitting. Wakes: the
        //   result, the caller's token, closure, and a timer of the cut's TimeProvider armed for the cut; while that
        //   timer's delivery is held, only those others wake the caller, and the elapsed-first check still decides. A
        //   delivery is decided after the wait's resources were released, so nothing that can throw follows it. Any
        //   exception before it (setting up or arming the wait, a reading, or releasing the wait) abandons the
        //   acquisition to the slot as a loss does, and is thrown.
        AcquisitionHandoff Await(AcquisitionTicket ticket);

        // [Constraint] The unpublished cleanup of a created capability that will not be admitted, on the calling
        //   thread: Kill under this owner's own cut and no token, Release on an observed exit, else retained in its
        //   entry (also when the port throws); the reservation ends after it. Answers whether it was released.
        bool SettleUnpublished(Reservation reservation, PinnedProcess created);

        // [Constraint] Releases a pin that was never adopted, never terminating its target, then ends the
        //   reservation; a Release that throws leaves the reservation owed.
        void ReleaseNeverOwned(Reservation reservation, PinnedProcess pin);

        // [Constraint] Releases an independent creation's temporary pin; the process is never adopted or killed. A
        //   Release that throws leaves the pin held by the slot, owed in its retirement, and the exception is thrown.
        void ReleaseTemporary(PinnedProcess created);
    }

    internal enum AcquisitionStartStatus { Started, Busy, Closed }

    // [Constraint] Ticket is present only with Started.
    internal sealed class AcquisitionStart
    {
        internal AcquisitionStart(AcquisitionStartStatus status, AcquisitionTicket ticket) { Status = status; Ticket = ticket; }
        internal AcquisitionStartStatus Status { get; }
        internal AcquisitionTicket Ticket { get; }
    }

    internal enum HandoffStatus { Delivered, Lapsed, Withdrawn, Closed }

    // [Constraint] Delivered carries the native result: Created for a Create, Pinned for a Pin (null when the port
    //   pinned nothing), or Fault when the port threw. A Fault arrives already settled by the slot: its reservation
    //   ended, or, while the host still keeps an owned creation it could not issue, held owed by the slot until its
    //   root retirement; the caller only rethrows it. Lapsed, Withdrawn and Closed carry nothing: none of them
    //   establishes whether anything was created or pinned.
    internal sealed class AcquisitionHandoff
    {
        internal AcquisitionHandoff(HandoffStatus status, NativeLaunchOutcome created, PinnedProcess pinned, Exception fault) { Status = status; Created = created; Pinned = pinned; Fault = fault; }
        internal HandoffStatus Status { get; }
        internal NativeLaunchOutcome Created { get; }
        internal PinnedProcess Pinned { get; }
        internal Exception Fault { get; }
    }
}
