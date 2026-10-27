// ◆ One tenure per execution: grant, epoch, fence, admission-closed and acting count, under one lock.
using System;
using System.Collections.Generic;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal enum LedgerAcquire { Reserved, Existing, Busy, Pending }
    internal enum LedgerRelease { Ready, Acting, Pending, Released, Stale }
    internal enum LedgerSettle { Released, Retained }
    internal enum LedgerTenure { Held, Ended, Unknown }
    internal enum LedgerStanding { Valid, Retained, Released, Stale, Unknown }

    // [Constraint] Keys are ExecutionDirectory names, so one entry governs one lock file. Per execution: at most one
    //   acquisition in progress, then the last installed tenure, which moves Live -> Closing (admission closed) ->
    //   Retained (a release not confirmed) or Released, never back; only a Released tenure may be replaced. A grant
    //   matches only when equal in every field (binding, holder, epoch, fence, purpose).
    // [Constraint] Each admitted tail has its own identity; ending it decrements its tenure's acting count once, so a
    //   repeated or foreign disposal can never hide work that still acts.
    internal sealed class AuthorityLedger
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, Execution> _executions = new Dictionary<string, Execution>();
        private readonly Dictionary<long, Execution> _tails = new Dictionary<long, Execution>();
        private long _lastTail;
        private long _lastSerial;

        private enum Phase { Live, Closing, Retained, Released }

        private sealed class Execution
        {
            internal WriterGrant Grant;
            internal Phase Phase;
            internal int Acting;
            internal bool Releasing;
            internal bool Acquiring;
            internal string AcquiringHolder;
        }

        // [Constraint] Existing only for the same binding, holder and purpose while the tenure is Live; Pending when
        //   the same holder's earlier attempt is still acquiring; Busy for anyone else while any unreleased tenure or
        //   attempt exists.
        internal LedgerAcquire ReserveAcquire(string key, ExecutionBinding binding, string holder, GrantPurpose purpose, out WriterGrant existing)
        {
            existing = null;
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution))
                {
                    execution = new Execution();
                    _executions.Add(key, execution);
                }
                if (execution.Acquiring) return execution.AcquiringHolder == holder ? LedgerAcquire.Pending : LedgerAcquire.Busy;
                if (execution.Grant != null && execution.Phase != Phase.Released)
                {
                    if (execution.Phase == Phase.Live && SameBinding(execution.Grant.Binding, binding) && execution.Grant.Holder == holder && execution.Grant.Purpose == purpose)
                    {
                        existing = execution.Grant;
                        return LedgerAcquire.Existing;
                    }
                    return LedgerAcquire.Busy;
                }
                execution.Acquiring = true;
                execution.AcquiringHolder = holder;
                return LedgerAcquire.Reserved;
            }
        }

        // [Constraint] The highest epoch this process has granted for the execution (0 for none); a new grant must
        //   exceed it.
        internal long GrantedEpoch(string key)
        {
            lock (_gate)
            {
                Execution execution;
                return _executions.TryGetValue(key, out execution) && execution.Grant != null ? execution.Grant.Epoch : 0;
            }
        }

        internal long NextSerial()
        {
            lock (_gate)
            {
                _lastSerial++;
                return _lastSerial;
            }
        }

        internal void CompleteAcquire(string key, WriterGrant grant)
        {
            lock (_gate)
            {
                Execution execution = _executions[key];
                execution.Grant = grant;
                execution.Phase = Phase.Live;
                execution.Acting = 0;
                execution.Releasing = false;
                execution.Acquiring = false;
                execution.AcquiringHolder = null;
            }
        }

        internal void AbandonAcquire(string key)
        {
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || !execution.Acquiring) return;
                execution.Acquiring = false;
                execution.AcquiringHolder = null;
                if (execution.Grant == null) _executions.Remove(key);
            }
        }

        internal BeginTailStatus TryAdmit(string key, WriterGrant grant, out long tailIdentity)
        {
            tailIdentity = 0;
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || execution.Grant == null || !SameGrant(execution.Grant, grant)) return BeginTailStatus.Stale;
                if (execution.Phase != Phase.Live) return BeginTailStatus.Closed;
                _lastTail++;
                tailIdentity = _lastTail;
                execution.Acting++;
                _tails.Add(tailIdentity, execution);
                return BeginTailStatus.Admitted;
            }
        }

        internal void EndActing(long tailIdentity)
        {
            lock (_gate)
            {
                Execution execution;
                if (!_tails.TryGetValue(tailIdentity, out execution)) return;
                _tails.Remove(tailIdentity);
                execution.Acting--;
            }
        }

        // [Constraint] Closes admission and reads the acting count in one step. Ready reserves the single native
        //   release attempt (Releasing) until Settle; a concurrent release meanwhile is Pending.
        internal LedgerRelease CloseAdmission(string key, WriterGrant grant, out int acting)
        {
            acting = 0;
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || execution.Grant == null || !SameGrant(execution.Grant, grant)) return LedgerRelease.Stale;
                if (execution.Phase == Phase.Released) return LedgerRelease.Released;
                if (execution.Releasing) return LedgerRelease.Pending;
                if (execution.Phase == Phase.Live) execution.Phase = Phase.Closing;
                acting = execution.Acting;
                if (acting > 0) return LedgerRelease.Acting;
                execution.Releasing = true;
                return LedgerRelease.Ready;
            }
        }

        // [Constraint] Ends the reserved release attempt: Released once the native release is confirmed; otherwise
        //   Retained, since the attempt may have closed the handle without confirming it.
        internal void Settle(string key, WriterGrant grant, LedgerSettle settle)
        {
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || execution.Grant == null || !execution.Releasing || !SameGrant(execution.Grant, grant)) return;
                execution.Releasing = false;
                execution.Phase = settle == LedgerSettle.Released ? Phase.Released : Phase.Retained;
            }
        }

        // [Constraint] The standing of `grant` (or, when null, of the execution's last tenure) as this process knows
        //   it; holdsExclusion is true only while that tenure surely keeps the exclusion (Live or Closing), so its
        //   epoch is still the durable one. Retained is uncertain and Released is free: both leave the epoch to the
        //   durable record.
        internal LedgerStanding Standing(string key, WriterGrant grant, out long epoch, out bool holdsExclusion)
        {
            epoch = 0;
            holdsExclusion = false;
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || execution.Grant == null) return LedgerStanding.Unknown;
                epoch = execution.Grant.Epoch;
                holdsExclusion = execution.Phase == Phase.Live || execution.Phase == Phase.Closing;
                if (grant != null && !SameGrant(execution.Grant, grant)) return LedgerStanding.Stale;
                if (execution.Phase == Phase.Released) return LedgerStanding.Released;
                return execution.Phase == Phase.Retained ? LedgerStanding.Retained : LedgerStanding.Valid;
            }
        }

        // [Constraint] Held while this process's tenure of exactly that epoch is unreleased; Ended once it is Released
        //   or this process has granted a later epoch; Unknown otherwise (the durable record and the exclusion decide).
        //   holdsExclusion as for Standing: only then is `current` surely the durable epoch.
        internal LedgerTenure Tenure(string key, long epoch, out long current, out bool holdsExclusion)
        {
            current = 0;
            holdsExclusion = false;
            lock (_gate)
            {
                Execution execution;
                if (!_executions.TryGetValue(key, out execution) || execution.Grant == null) return LedgerTenure.Unknown;
                current = execution.Grant.Epoch;
                holdsExclusion = execution.Phase == Phase.Live || execution.Phase == Phase.Closing;
                if (current > epoch) return LedgerTenure.Ended;
                if (current < epoch) return LedgerTenure.Unknown;
                return execution.Phase == Phase.Released ? LedgerTenure.Ended : LedgerTenure.Held;
            }
        }

        private static bool SameGrant(WriterGrant held, WriterGrant presented)
        {
            return SameBinding(held.Binding, presented.Binding) && held.Holder == presented.Holder && held.Epoch == presented.Epoch && held.Fence == presented.Fence && held.Purpose == presented.Purpose;
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution, so only
        //   the ExecutionId ignores case; Root and ActivationId stay exact.
        private static bool SameBinding(ExecutionBinding held, ExecutionBinding presented)
        {
            return held.Root.Identity == presented.Root.Identity && string.Equals(held.ExecutionId, presented.ExecutionId, StringComparison.OrdinalIgnoreCase) && held.ActivationId == presented.ActivationId;
        }
    }
}
