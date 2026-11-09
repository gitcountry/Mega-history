//◆ Scope: Keep the exact one native attempt and session until observed physical retirement.
//◆ Best-known arts: linear resource ownership; explicit state transitions.
//◇ Minimal sufficiency: one actual slot replaces multi-job custody arrays and fictional managed-byte reservations.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ BoundInference:
    //◆   From:       Free or SameAttempt.
    //◆   Warrants:   This caller entered. Free admits a new attempt and SameAttempt gives the already held attempt and
    //◆               its established session.
    //◆ BoundInference:
    //◆   From:       OtherAttempt, InCall or Retiring.
    //◆   Warrants:   The caller did not enter. A different attempt is held, a turn is entered, or admission is closed,
    //◆               respectively.
    internal enum SlotStanding { Free, SameAttempt, OtherAttempt, InCall, Retiring }

    internal sealed class EncodeJobSlot
    {
        private readonly object _gate = new object();
        private EncodeJob _held;
        private IEncodeSession _session;
        private bool _entered;
        private bool _closed;

        //◆ Precondition:
        //◆   Requires:   The request's accepted binding, job and attempt identities. An unidentifiable request receives
        //◆               OtherAttempt.
        //◆   By:         The caller.
        //◆ Duty:
        //◆   Actor:      The caller that entered.
        //◆   Do:         End the turn exactly once through Retain to keep custody or ReleaseAfterRetirement to end
        //◆               custody.
        //◆ Invariant:    An entered turn excludes every other caller, including callers of the same attempt, from
        //◆               borrowing its session. After closure only retirement reads the held attempt to observe or
        //◆               drain it.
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

        //◆ Invariant:    Retain ends the exact held attempt's turn and records any established session while keeping
        //◆               custody. An existing session stays bound. A foreign or released attempt cannot retain custody.
        internal void Retain(EncodeJob job, IEncodeSession session)
        {
            lock (_gate)
            {
                if (!Same(_held, job)) return;
                if (_session == null) _session = session;
                _entered = false;
            }
        }

        //◆ Precondition:
        //◆   Requires:   An observed native ending and resolved scratch for the exact attempt. An elapsed wait,
        //◆               cancellation or a missing reply supplies neither.
        //◆   By:         The releasing caller.
        //◆ BoundInference:
        //◆   From:       ReleaseAfterRetirement for the exact held attempt.
        //◆   Warrants:   The turn and its custody end together. Stale, repeated or foreign releases clear nothing.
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

        //◆ Invariant:    CloseAdmission bars all later entry, including the held attempt's caller. The held attempt,
        //◆               its session and any entered turn remain in custody until an observed release.
        internal void CloseAdmission()
        {
            lock (_gate) _closed = true;
        }

        //◆ BoundInference:
        //◆   From:       ReadActive.
        //◆   Warrants:   The first-admitted attempt with its retained windows, specification, scratch locator and
        //◆               identity, or null when free.
        internal EncodeJob ReadActive()
        {
            lock (_gate) return _held;
        }

        //◆ BoundInference:
        //◆   From:       InCall.
        //◆   Warrants:   An admitted turn may still submit native work or release a hold after a collaborator returns.
        //◆               It reads the same state as TryEnter's InCall standing.
        //◆               This observation changes no custody and establishes no native completion.
        internal bool InCall
        {
            get { lock (_gate) return _entered; }
        }

        //◆ Invariant:    Attempt identity includes the exact storage root, activation, merged job and attempt.
        //◆               Execution matches without regard to ASCII digest case. An absent identity cannot match.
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
