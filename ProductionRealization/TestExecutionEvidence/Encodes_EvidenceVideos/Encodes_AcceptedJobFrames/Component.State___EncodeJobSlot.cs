// ◆ The exact-job slot and settlement custody: encoding/session/exclusion, candidate identity and call standing;
//   machine samples and attempt ordinals across ProcessVideo calls. Owns memory until settlement/native retirement;
//   durable attempt and scratch duties remain after a crash.
using System.Collections.Generic;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Free: the job was neither held nor owed, and the slot is now reserved for it; SameJob: the held job
    //   is the one asked for and no other call acts on it (resume its session, open no attempt); Settle: the job's
    //   settlement is owed and no other call settles it (this call now settles it, retrying only that phase); InCall:
    //   another call is acting on or settling that same job; OtherJob: a different job is held; Retiring: retirement
    //   began. For InCall, OtherJob and Retiring the caller answers Busy and the job stays Pending. Free, SameJob and
    //   Settle mark this call as acting until Leave, Release, Owe, Settled or Unsettle.
    internal enum SlotClaim { Free, SameJob, Settle, InCall, OtherJob, Retiring }

    // [Constraint] It holds the encode job, session and exclusion answer and never calls them: the effect steps belong
    //   to EncodingAttempt, and the native thread, Unfinished/Busy and physical retirement to the Media Foundation
    //   Mechanism. Every member takes one short critical section, so concurrent calls and a concurrent Retire agree.
    //   A job is always in exactly one place (free, held by the slot, or owed in custody) and the one question "may
    //   this call act on the job" (Enter) reads all three under that one lock, so a hand-off between them (Hand,
    //   Reclaim) is never seen half done.
    // [Constraint] Every key keeps the JobRef from ProcessVideoRequest.Job: only execution is ordinal case-insensitive;
    //   job, trigger and accepted revision remain exact. A late result for A/job1 cannot satisfy B/job1. No registry or
    //   comparison by local JobId alone.
    internal sealed class EncodeJobSlot
    {
        private readonly object _gate = new object();
        private JobRef _job;
        private bool _acting;
        private EncodeJob _encode;
        private ContentBinding _candidateBinding;
        private IEncodeSession _session;
        private ExclusionAnswer _exclusion;
        private AttemptOpening _opening;
        private EncodeStatus? _answer;
        private PendingReason _abandoning;
        private bool _retiring;
        private MachineSample _previous;
        private long _attempts;
        private readonly List<Owing> _owed = new List<Owing>();

        // [Constraint] The one question a call asks before acting on job, answered under one lock over the custody and
        //   the slot together: Settle when the job's settlement is owed and no call settles it (owed is that
        //   settlement,
        //   now settled by this call), InCall when a call settles it, otherwise the slot's own answer (Free,
        //   SameJob, InCall, OtherJob or Retiring). owed is null unless Settle.
        internal SlotClaim Enter(JobRef job, out OwedSettlement owed)
        {
            lock (_gate)
            {
                owed = null;
                if (_retiring) return SlotClaim.Retiring;
                for (int i = 0; i < _owed.Count; i++)
                {
                    Owing entry = _owed[i];
                    if (!Same(entry.Owed.Encode.Job, job)) continue;
                    if (entry.Settling) return SlotClaim.InCall;
                    entry.Settling = true;
                    owed = entry.Owed;
                    return SlotClaim.Settle;
                }
                return ClaimLocked(job);
            }
        }

        // [Constraint] The slot's own answer, and itself never Free for a job whose settlement is owed in custody (that
        //   job is InCall). EncodingAttempt asks only Enter, which returns for any owed job before it reaches the
        //   slot's
        //   answer, so this custody check is a redundant second guard and a test seam, not a path ProcessVideo takes:
        //   it keeps a caller that looked at the custody before a hand-off and claims after it from finding the job
        //   unclaimed, which the State-level case drives in that order. Enter's one lock is what makes the production
        //   path safe.
        internal SlotClaim Claim(JobRef job)
        {
            lock (_gate)
            {
                return ClaimLocked(job);
            }
        }

        // Precondition: _gate is held.
        private SlotClaim ClaimLocked(JobRef job)
        {
            if (_retiring) return SlotClaim.Retiring;
            if (_job == null)
            {
                for (int i = 0; i < _owed.Count; i++)
                    if (Same(_owed[i].Owed.Encode.Job, job)) return SlotClaim.InCall;
                _job = job;
                _acting = true;
                _encode = null;
                _candidateBinding = null;
                _session = null;
                _exclusion = null;
                _opening = null;
                _answer = null;
                _abandoning = PendingReason.None;
                return SlotClaim.Free;
            }
            if (!Same(_job, job)) return SlotClaim.OtherJob;
            if (_acting) return SlotClaim.InCall;
            _acting = true;
            return SlotClaim.SameJob;
        }

        // [Constraint] Precondition: this call claimed job (Free or SameJob). Records what is held so far: the
        //   exclusion answer, which alone can release that hold, then the encode job, then the session the encoder
        //   returned (null while Begin itself has not answered Started).
        internal void Hold(JobRef job, ExclusionAnswer exclusion, EncodeJob encode, IEncodeSession session)
        {
            lock (_gate)
            {
                if (!Same(_job, job)) return;
                _exclusion = exclusion;
                _encode = encode;
                _session = session;
            }
        }

        // [Constraint] the held session for job, or null when another job (or none) is held or Begin has not answered
        //   Started.
        internal IEncodeSession HeldSession(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _session : null;
            }
        }

        // [Constraint] the held encode job (with its scratch locator) for job, or null.
        internal EncodeJob HeldEncode(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _encode : null;
            }
        }

        // [Constraint] the held exclusion answer for job, or null when another job (or none) is held.
        internal ExclusionAnswer HeldExclusion(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _exclusion : null;
            }
        }

        // [Constraint] the held attempt's frozen AttemptOpening, kept from its accepted Processing commit so a deferral
        //   that ends it resends exactly that value; null before that commit or when another job (or none) is held.
        internal void Opened(JobRef job, AttemptOpening opening)
        {
            lock (_gate)
            {
                if (Same(_job, job)) _opening = opening;
            }
        }

        internal AttemptOpening HeldOpening(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _opening : null;
            }
        }

        internal void Note(JobRef job, EncodeStatus answer)
        {
            lock (_gate)
            {
                if (Same(_job, job)) _answer = answer;
            }
        }

        // [Constraint] the last answer noted for job, or null when none was noted or another job (or none) is held.
        internal EncodeStatus? LastAnswer(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _answer : (EncodeStatus?)null;
            }
        }

        // [Constraint] why job's session is being abandoned (the Pending reason its abandonment records), kept so a
        //   call that resumes an Unfinished abandonment records the same reason; None when no abandonment began.
        internal void Abandoning(JobRef job, PendingReason reason)
        {
            lock (_gate)
            {
                if (Same(_job, job)) _abandoning = reason;
            }
        }

        internal PendingReason AbandonReason(JobRef job)
        {
            lock (_gate)
            {
                return Same(_job, job) ? _abandoning : PendingReason.None;
            }
        }

        // [Constraint] This call stops acting on job but the slot keeps holding it (a native call still acts or a live
        //   session waits), so the next call for job resumes and another job stays Busy.
        internal void Leave(JobRef job)
        {
            lock (_gate)
            {
                if (Same(_job, job)) _acting = false;
            }
        }

        // [Constraint] Precondition: no native call of job's session acts (none was held, or its finalization or
        //   abandonment answered, never Unfinished); clears the slot for job only, so another job may claim it.
        internal void Release(JobRef job)
        {
            lock (_gate)
            {
                if (!Same(_job, job)) return;
                _job = null;
                _acting = false;
                _encode = null;
                _candidateBinding = null;
                _session = null;
                _exclusion = null;
                _opening = null;
                _answer = null;
                _abandoning = PendingReason.None;
            }
        }

        // [Constraint] Marks retirement begun: every later Claim answers Retiring. The held job, session and exclusion
        //   stay as they are; the encoder's own retirement joins the native tail.
        internal void Retire()
        {
            lock (_gate)
            {
                _retiring = true;
            }
        }

        // [Constraint] the attempt's own last successful machine sample, the Previous of its next sample (null before
        //   the first); machine-wide, so it is kept across jobs and calls and never shared with another caller.
        internal MachineSample Previous()
        {
            lock (_gate)
            {
                return _previous;
            }
        }

        internal void Sampled(MachineSample sample)
        {
            lock (_gate)
            {
                if (sample != null) _previous = sample;
            }
        }

        // [Constraint] a new ordinal per attempt opening of this instance, from 1, so two openings never share an
        //   AttemptId even at one clock reading.
        internal long NextAttempt()
        {
            lock (_gate)
            {
                _attempts++;
                return _attempts;
            }
        }

        // [Constraint] Records (or replaces) the job's owed settlement and ends this call's settling of it.
        internal void Owe(OwedSettlement owed)
        {
            lock (_gate)
            {
                for (int i = 0; i < _owed.Count; i++)
                {
                    if (!Same(_owed[i].Owed.Encode.Job, owed.Encode.Job)) continue;
                    _owed[i].Owed = owed;
                    _owed[i].Settling = false;
                    return;
                }
                _owed.Add(new Owing { Owed = owed });
            }
        }

        // [Constraint] The job's settlement is no longer owed (recorded, dropped as unestablished, or found terminal).
        internal void Settled(JobRef job)
        {
            lock (_gate)
            {
                for (int i = 0; i < _owed.Count; i++)
                {
                    if (!Same(_owed[i].Owed.Encode.Job, job)) continue;
                    _owed.RemoveAt(i);
                    return;
                }
            }
        }

        // [Constraint] The handoff once job's native work joined, in one critical section: the slot lets go of job (the
        //   exclusion answer it held is returned for the caller to release) and job's settlement becomes owed, being
        //   settled by this call, so a concurrent call for job is InCall and never finds it unclaimed.
        internal ExclusionAnswer Hand(JobRef job, OwedSettlement owed)
        {
            lock (_gate)
            {
                ExclusionAnswer held = null;
                if (Same(_job, job))
                {
                    held = _exclusion;
                    _job = null;
                    _acting = false;
                    _encode = null;
                    _candidateBinding = null;
                    _session = null;
                    _exclusion = null;
                    _opening = null;
                    _answer = null;
                    _abandoning = PendingReason.None;
                }
                for (int i = 0; i < _owed.Count; i++)
                {
                    if (!Same(_owed[i].Owed.Encode.Job, job)) continue;
                    _owed[i].Owed = owed;
                    _owed[i].Settling = true;
                    return held;
                }
                _owed.Add(new Owing { Owed = owed, Settling = true });
                return held;
            }
        }

        // [Constraint] The reverse handoff for native decode work, in one critical section: when the slot is free,
        //   job's owed settlement (which this call is settling) leaves custody and job is held again, acting, with its
        //   encode job, the exclusion answer this call took and Finalized as its last answer; false when the slot holds
        //   another job, leaving the settlement owed and still being settled by this call.
        internal bool Reclaim(JobRef job, ExclusionAnswer exclusion)
        {
            lock (_gate)
            {
                if (_job != null) return false;
                for (int i = 0; i < _owed.Count; i++)
                {
                    if (!Same(_owed[i].Owed.Encode.Job, job)) continue;
                    _job = job;
                    _acting = true;
                    _encode = _owed[i].Owed.Encode;
                    _candidateBinding = _owed[i].Owed.Binding;
                    _session = null;
                    _exclusion = exclusion;
                    _opening = null;
                    _answer = EncodeStatus.Finalized;
                    _abandoning = PendingReason.None;
                    _owed.RemoveAt(i);
                    return true;
                }
                return false;
            }
        }

        // [Constraint] An exception left the settling call: the settlement stays owed as last recorded.
        internal void Unsettle(JobRef job)
        {
            lock (_gate)
            {
                for (int i = 0; i < _owed.Count; i++)
                    if (Same(_owed[i].Owed.Encode.Job, job)) _owed[i].Settling = false;
            }
        }

        private sealed class Owing
        {
            internal OwedSettlement Owed;
            internal bool Settling;
        }

        // [Constraint] A reclaimed candidate keeps its established bytes through an unfinished decode's native tail;
        //   the later same-job resume must compare that binding before it can settle the candidate.
        internal ContentBinding HeldCandidate(JobRef job)
        {
            lock (_gate) return Same(_job, job) ? _candidateBinding : null;
        }

        // [Constraint] The first actual binding is identity evidence even while decode is unfinished; later
        //   observations cannot replace it. Hand/Reclaim carry it through the existing settlement custody.
        internal void ObserveCandidate(JobRef job, ContentBinding binding)
        {
            lock (_gate)
                if (Same(_job, job) && _candidateBinding == null) _candidateBinding = binding;
        }

        private static bool Same(JobRef held, JobRef asked)
        {
            if (held == null || asked == null) return false;
            return string.Equals(held.ExecutionId, asked.ExecutionId, System.StringComparison.OrdinalIgnoreCase) && string.Equals(held.JobId, asked.JobId) && string.Equals(held.TriggerId, asked.TriggerId) && held.AcceptedRevision == asked.AcceptedRevision;
        }
    }
}
