// ◆ Owns the memory-only acquisition and retirement ledger; no process-handle operation runs under this State's lock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] One entry per acquisition: pending from BeginAcquisition until EndAcquisition, holding at most one
    //   capability once admitted (a member) or retained (owned, not a member). An entry leaves the ledger only when
    //   its acquisition ended with no capability, or when a claim of it finishes released. A scope is one exact
    //   (kind, id) pair compared ordinally; ClaimRetirement closes that scope's admission for good, the only closure
    //   kept. Capabilities are held and enumerated, never called; an entry is found by its reservation's number, and
    //   a claim by its capability's reference.
    internal sealed class OwnedProcessRegistry
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<OwnedScope> _closed = new List<OwnedScope>();
        private long _reservations;

        // [Constraint] a pending entry exists before the native call and remains owed until that call's ownership is
        //   settled. Its Reservation names the entry for that acquisition's owner; it grants no native access.
        // [Constraint] null when the scope's admission is already closed by its retirement: nothing is reserved.
        internal Reservation BeginAcquisition(OwnedScope scope)
        {
            lock (_gate)
            {
                if (IsClosed(scope)) return null;
                var entry = new Entry(new Reservation(++_reservations, scope));
                _entries.Add(entry);
                return entry.Reservation;
            }
        }

        // [Constraint] Only an established identity becomes a member; an unidentified capability can only be retained.
        // [Constraint] false, admitting nothing, once the scope's admission closed or for a capability without a start
        //   time; the caller still owns the capability.
        internal bool TryAdmit(Reservation reservation, PinnedProcess process)
        {
            lock (_gate)
            {
                Entry entry = Find(reservation);
                if (entry == null || entry.Process != null || process.StartTime == null || IsClosed(entry.Scope)) return false;
                entry.Process = process;
                entry.Member = true;
                return true;
            }
        }

        // [Constraint] The entry keeps the capability owned, not a member, until a claim of it finishes released.
        internal void Retain(Reservation reservation, PinnedProcess process)
        {
            lock (_gate)
            {
                Entry entry = Find(reservation);
                if (entry == null || entry.Process != null) return;
                entry.Process = process;
                entry.Member = false;
            }
        }

        internal void EndAcquisition(Reservation reservation)
        {
            lock (_gate)
            {
                Entry entry = Find(reservation);
                if (entry == null) return;
                entry.Pending = false;
                if (entry.Process == null) Remove(entry);
            }
        }

        internal ImmutableArray<ProcessRef> Members(OwnedScope scope)
        {
            lock (_gate)
            {
                var members = new List<ProcessRef>();
                foreach (Entry entry in _entries)
                {
                    if (entry.Member && SameScope(entry.Scope, scope)) members.Add(Reference(entry));
                }
                return ImmutableArray.Create(members.ToArray());
            }
        }

        // [Constraint] each entry has at most one native-use claimant. It stays owed until Release has returned and
        //   Finish runs.
        // [Constraint] Closes the scope's admission first, then claims every unclaimed entry of the scope that holds a
        //   capability, member or retained, identified or not. A pending entry without one cannot be claimed and keeps
        //   the scope owed.
        internal ImmutableArray<PinnedProcess> ClaimRetirement(OwnedScope scope)
        {
            lock (_gate)
            {
                if (!IsClosed(scope)) _closed.Add(scope);
                var claims = new List<PinnedProcess>();
                foreach (Entry entry in _entries)
                {
                    if (entry.Process == null || entry.Claimed || !SameScope(entry.Scope, scope)) continue;
                    entry.Claimed = true;
                    claims.Add(entry.Process);
                }
                return ImmutableArray.Create(claims.ToArray());
            }
        }

        // [Constraint] claim only matching exact PID/start/scope entries, exclusively against retirement and passive
        //   release. An unidentified retained capability never matches a reference, by pid or otherwise; only scope
        //   retirement claims it. Present distinguishes no matching pin from an existing claim held by another
        //   operation. No scope tombstone or admission closure is added. FinishRetirement returns each claim, retaining
        //   it until actual Release completed.
        // [Constraint] All or nothing: when any matching entry is already claimed, nothing is claimed and present is
        //   true, so a caller never settles part of the matching pins as if it were all of them.
        internal ImmutableArray<PinnedProcess> ClaimPins(ProcessRef process, out bool present)
        {
            lock (_gate)
            {
                var matching = new List<Entry>();
                bool contended = false;
                foreach (Entry entry in _entries)
                {
                    if (!Matches(entry, process)) continue;
                    matching.Add(entry);
                    if (entry.Claimed) contended = true;
                }
                present = matching.Count > 0;
                var claims = new List<PinnedProcess>();
                if (contended) return ImmutableArray.Create(claims.ToArray());
                foreach (Entry entry in matching)
                {
                    entry.Claimed = true;
                    claims.Add(entry.Process);
                }
                return ImmutableArray.Create(claims.ToArray());
            }
        }

        internal void FinishRetirement(PinnedProcess process, bool released)
        {
            lock (_gate)
            {
                for (int at = 0; at < _entries.Count; at++)
                {
                    Entry entry = _entries[at];
                    if (entry.Process != process || !entry.Claimed) continue;
                    entry.Claimed = false;
                    if (released && !entry.Pending) _entries.RemoveAt(at);
                    else if (released)
                    {
                        entry.Process = null;
                        entry.Member = false;
                    }
                    return;
                }
            }
        }

        // [Constraint] StillOwned lists established identities only; an unidentified retained capability is owed with
        //   no reference.
        // [Constraint] Retired only when the scope has no entry at all: no pending acquisition, no capability, no
        //   claim.
        internal RetireOwnedResult ReadRetirement(OwnedScope scope)
        {
            lock (_gate)
            {
                bool owed = false;
                var stillOwned = new List<ProcessRef>();
                foreach (Entry entry in _entries)
                {
                    if (!SameScope(entry.Scope, scope)) continue;
                    owed = true;
                    if (entry.Process != null && entry.Process.StartTime != null) stillOwned.Add(Reference(entry));
                }
                return new RetireOwnedResult(owed ? RetireOwnedStatus.Owed : RetireOwnedStatus.Retired, ImmutableArray.Create(stillOwned.ToArray()));
            }
        }

        private Entry Find(Reservation reservation)
        {
            if (reservation == null) return null;
            foreach (Entry entry in _entries)
            {
                if (entry.Reservation.Number == reservation.Number) return entry;
            }
            return null;
        }

        private void Remove(Entry entry)
        {
            for (int at = 0; at < _entries.Count; at++)
            {
                if (_entries[at] != entry) continue;
                _entries.RemoveAt(at);
                return;
            }
        }

        private bool IsClosed(OwnedScope scope)
        {
            foreach (OwnedScope closed in _closed)
            {
                if (SameScope(closed, scope)) return true;
            }
            return false;
        }

        private static bool Matches(Entry entry, ProcessRef process)
        {
            if (entry.Process == null || entry.Process.StartTime == null || process == null) return false;
            return entry.Process.Pid == process.Pid && entry.Process.StartTime.Value.UtcTicks == process.StartTime.UtcTicks && SameScope(entry.Scope, process.Scope);
        }

        private static bool SameScope(OwnedScope left, OwnedScope right)
        {
            if (left == null || right == null) return false;
            return left.Kind == right.Kind && string.Equals(left.ScopeId, right.ScopeId, StringComparison.Ordinal);
        }

        private static ProcessRef Reference(Entry entry)
        {
            return new ProcessRef(entry.Process.Pid, entry.Process.StartTime.Value, entry.Scope);
        }

        private sealed class Entry
        {
            internal Entry(Reservation reservation)
            {
                Reservation = reservation;
                Scope = reservation.Scope;
                Pending = true;
            }

            internal Reservation Reservation { get; }
            internal OwnedScope Scope { get; }
            internal PinnedProcess Process { get; set; }
            internal bool Member { get; set; }
            internal bool Pending { get; set; }
            internal bool Claimed { get; set; }
        }
    }
}
