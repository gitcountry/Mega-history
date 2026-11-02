//◆ Keep the exact one native attempt and session until observed physical retirement.
//◆ Best-known arts: linear resource ownership; explicit state transitions.
//◇ Minimal sufficiency: one actual slot replaces multi-job custody arrays and fictional managed-byte reservations.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Free admitted this caller's new attempt; SameAttempt admitted it to the attempt this slot already
    //◆  holds, with whatever native session that attempt actually left; OtherAttempt and InCall admitted nothing
    //◆  (another attempt holds the slot, or this attempt's own native call still acts); Retiring admitted nothing
    //◆  because admission is closed, whether or not an attempt is still held. Only Free and SameAttempt enter.
    internal enum SlotStanding { Free, SameAttempt, OtherAttempt, InCall, Retiring }

    internal sealed class EncodeJobSlot
    {
        private readonly object _gate = new object();
        private EncodeJob _held;
        private IEncodeSession _session;
        private bool _entered;
        private bool _closed;

        //◆ Claims the slot for one caller's turn and returns what that turn may act on. An entered turn
        //◆  ends exactly once, through Retain (custody kept) or ReleaseAfterRetirement (custody ended); until it
        //◆  does, every other caller, this attempt's own included, is told InCall, so one native session is never
        //◆  handed to two callers.
        //◆ Once admission is closed NOTHING enters, the held attempt's own owner included. Closure is the
        //◆  beginning of this native owner's own lifetime retirement, and no offered promise lets native work
        //◆  start or resume past it: only retirement itself observes and drains what that owner still holds, and
        //◆  it reads this slot directly rather than entering it. Entering to "finish the tail" would be new or
        //◆  resumed native work on an owner already closed for good.
        //◆ Closure changes nothing it finds: the held attempt, its session and any turn already entered all
        //◆  survive untouched. A turn that entered BEFORE closure still owns its custody and still ends exactly
        //◆  once through its own Retain or ReleaseAfterRetirement; closure neither stops it nor abandons it.
        //◆ Precondition: job and its binding, job and attempt identities are the request the caller already
        //◆  accepted; an attempt this slot cannot identify enters nothing and is told OtherAttempt.
        internal SlotStanding TryEnter(EncodeJob job, out IEncodeSession session)
        {
            session = null;
            lock (_gate)
            {
                if (_closed) return SlotStanding.Retiring;
                if (_held != null)
                {
                    if (!Same(_held, job)) return SlotStanding.OtherAttempt;
                    if (_entered) return SlotStanding.InCall;
                    _entered = true;
                    session = _session;
                    return SlotStanding.SameAttempt;
                }
                if (job == null) return SlotStanding.OtherAttempt;
                _held = job;
                _entered = true;
                return SlotStanding.Free;
            }
        }

        //◆ Ends this caller's turn while the attempt keeps the slot, and records the native session it
        //◆  actually established. An already retained session is never replaced, so a lapsed wait, a withdrawn
        //◆  caller or a repeated Begin cannot swap the session the native owner still acts on; a turn that
        //◆  established none leaves the attempt held with no session, to be resumed or retired.
        //◆ A foreign or already released attempt retains nothing.
        internal void Retain(EncodeJob job, IEncodeSession session)
        {
            lock (_gate)
            {
                if (!Same(_held, job)) return;
                if (_session == null) _session = session;
                _entered = false;
            }
        }

        //◆ Ends this caller's turn and the attempt's custody together. Precondition: the caller has
        //◆  actually observed this attempt's native work ended and its scratch resolved; no cut, cancellation or
        //◆  unobserved reply establishes that.
        //◆ Only the exact held attempt releases: a stale, repeated or foreign release clears nothing, so it
        //◆  can never admit another job over native work that still acts.
        internal void ReleaseAfterRetirement(EncodeJob job)
        {
            lock (_gate)
            {
                if (!Same(_held, job)) return;
                _held = null;
                _session = null;
                _entered = false;
            }
        }

        //◆ Refuses every later entrance, the held attempt's own included. It joins nothing and releases
        //◆  nothing: the held attempt, its session and any turn already entered all survive untouched until an
        //◆  actual ReleaseAfterRetirement, which retirement performs by reading this slot rather than entering it.
        internal void CloseAdmission()
        {
            lock (_gate) _closed = true;
        }

        //◆ The exact attempt still holding custody, as it was first admitted, or null when the slot holds
        //◆  none. A resumed request never rebinds it, so the retained windows, specification, scratch locator and
        //◆  attempt identity stay the ones the native owner was given.
        internal EncodeJob ReadActive()
        {
            lock (_gate) return _held;
        }

        //◆ True while a turn this slot admitted has not ended, whatever that turn is waiting in: its own
        //◆  caller may still submit native work or release a hold after any one collaborator has returned. It
        //◆  claims and ends nothing, and reads the same memory under the same gate as TryEnter's InCall standing.
        internal bool InCall
        {
            get { lock (_gate) return _entered; }
        }

        //◆ One attempt: the same storage root, execution (the accepted ASCII digest spelling, so case
        //◆  alone never separates one execution), activation, merged job and native attempt. Any absent identity
        //◆  is not a match, so nothing is admitted on an unidentifiable pair.
        private static bool Same(EncodeJob held, EncodeJob asked)
        {
            if (held == null || asked == null) return false;
            ExecutionBinding one = held.Binding;
            ExecutionBinding other = asked.Binding;
            if (one == null || other == null || held.Job == null || asked.Job == null) return false;
            string ownRoot = one.Root == null ? null : one.Root.Identity;
            string askedRoot = other.Root == null ? null : other.Root.Identity;
            return string.Equals(ownRoot, askedRoot)
                && string.Equals(one.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(one.ActivationId, other.ActivationId)
                && string.Equals(held.Job.JobId, asked.Job.JobId)
                && string.Equals(held.AttemptId, asked.AttemptId);
        }
    }
}
