//◆ Scope:        Owns the memory ledger for process acquisition and retirement.
//◆ Best-known arts: single state owner; short critical sections.
//◇ Minimal sufficiency: memory-only bookkeeping; no native handle operation under its lock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    One entry per acquisition: pending from BeginAcquisition until EndAcquisition, holding at most one
    //◆               capability once admitted (a member) or retained (owned, not a member). An entry leaves the ledger
    //◆               only when its acquisition ended with no capability, or when a claim of it finishes released. A
    //◆               scope is one exact (kind, id) pair compared ordinally; ClaimRetirement closes that scope's
    //◆               admission for good, the only closure kept. Capabilities are held and enumerated, never called; an
    //◆               entry is found by its reservation's number, and a claim by its capability's reference. Entries of
    //◆               a scope's OwnedJob (its root and each observed member) are marked contained; ordinary None entries
    //◆               never are. Each scope has at most one containment record, pending on one reservation or owning one
    //◆               Job.
    internal sealed class OwnedProcessRegistry
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<OwnedScope> _closed = new List<OwnedScope>();
        private readonly List<Containment> _containments = new List<Containment>();
        private long _reservations;

        //◆ Invariant:    An OwnedJob launch's reservation, decided atomically with the scope's containment: null with
        //◆               duplicate false when the scope's admission is closed, null with duplicate true when the scope
        //◆               already has an OwnedJob pending or owned. Otherwise a pending entry exactly as
        //◆               BeginAcquisition makes, and the scope's one containment record is pending on it. A scope whose
        //◆               earlier OwnedJob launch ended without a Job may reserve again.
        internal Reservation BeginContainedAcquisition(OwnedScope scope, out bool duplicate)
        {
            lock (_gate)
            {
                duplicate = false;
                if (IsClosed(scope)) return null;
                Containment containment = FindContainment(scope);
                if (containment != null && (containment.Pending != null || containment.Job != null))
                {
                    duplicate = true;
                    return null;
                }
                if (containment == null)
                {
                    containment = new Containment(scope);
                    _containments.Add(containment);
                }
                var entry = new Entry(new Reservation(++_reservations, scope)) { Contained = true };
                _entries.Add(entry);
                containment.Pending = entry.Reservation;
                return entry.Reservation;
            }
        }

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         Admits the contained root as an ordinary exact member and makes its Job the scope's owned Job;
        //◆               false, taking nothing, under TryAdmit's conditions (the caller still owns both).
        internal bool TryAdmitContained(Reservation reservation, PinnedProcess root, ContainmentJob job)
        {
            lock (_gate)
            {
                Entry entry = Find(reservation);
                Containment containment = FindContainment(reservation.Scope);
                if (entry == null || containment == null || entry.Process != null || root.StartTime == null || IsClosed(entry.Scope)) return false;
                entry.Process = root;
                entry.Member = true;
                containment.Pending = null;
                containment.Job = job;
                return true;
            }
        }

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         The settlement of an OwnedJob launch's reservation: a Job still owned (not observed empty and
        //◆               released) becomes the scope's owned Job, a root not released stays retained (owned, not a
        //◆               member), the containment is no longer pending, and the acquisition ends. With neither, the
        //◆               scope keeps no Job.
        internal void SettleContained(Reservation reservation, ContainmentJob job, PinnedProcess root)
        {
            lock (_gate)
            {
                Entry entry = Find(reservation);
                Containment containment = FindContainment(reservation.Scope);
                if (containment != null && containment.Pending == reservation)
                {
                    containment.Pending = null;
                    if (job != null) containment.Job = job;
                }
                if (entry == null) return;
                if (root != null && entry.Process == null)
                {
                    entry.Process = root;
                    entry.Member = false;
                }
                entry.Pending = false;
                if (entry.Process == null) Remove(entry);
            }
        }

        //◆ Invariant:    Which containment a scope has for an observation. Closed: its admission is closed. None: no
        //◆               OwnedJob launch was ever reserved in it. Unestablished: one was, but no Job is owned now
        //◆               (pending, or ended without one). Busy: its Job is claimed by another native use. Owned: its
        //◆               Job is now claimed for this observation, with held the pins of its contained entries, until
        //◆               FinishObservation.
        internal ContainmentView ClaimObservation(OwnedScope scope, out ContainmentJob job, out ImmutableArray<PinnedProcess> held)
        {
            lock (_gate)
            {
                job = null;
                held = ImmutableArray.Create(new PinnedProcess[0]);
                if (IsClosed(scope)) return ContainmentView.Closed;
                Containment containment = FindContainment(scope);
                if (containment == null) return ContainmentView.None;
                if (containment.Job == null) return ContainmentView.Unestablished;
                if (containment.Claimed) return ContainmentView.Busy;
                containment.Claimed = true;
                containment.Observing = true;
                job = containment.Job;
                var pins = new List<PinnedProcess>();
                foreach (Entry entry in _entries)
                {
                    if (entry.Contained && entry.Process != null && SameScope(entry.Scope, scope)) pins.Add(entry.Process);
                }
                held = ImmutableArray.Create(pins.ToArray());
                return ContainmentView.Owned;
            }
        }

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         Return the Job observation claim. Register every new pin as a contained entry. Admit it as an
        //◆               exact member only if admission remains open, admission was requested, and start time is
        //◆               established. Otherwise retain custody without membership until scope retirement or, for an
        //◆               exact identified pin, passive release after exit.
        internal void FinishObservation(OwnedScope scope, ImmutableArray<PinnedProcess> pins, bool admit)
        {
            lock (_gate)
            {
                Containment containment = FindContainment(scope);
                if (containment != null)
                {
                    containment.Claimed = false;
                    containment.Observing = false;
                }
                if (pins.IsDefault) return;
                bool open = !IsClosed(scope);
                foreach (PinnedProcess pin in pins)
                {
                    var entry = new Entry(new Reservation(++_reservations, scope)) { Contained = true, Pending = false, Process = pin };
                    entry.Member = admit && open && pin.StartTime != null;
                    _entries.Add(entry);
                }
            }
        }

        //◆ Invariant:    The exact established members of the scope's Job: contained entries that are members.
        internal ImmutableArray<ProcessRef> ContainedMembers(OwnedScope scope)
        {
            lock (_gate)
            {
                var members = new List<ProcessRef>();
                foreach (Entry entry in _entries)
                {
                    if (entry.Contained && entry.Member && SameScope(entry.Scope, scope)) members.Add(Reference(entry));
                }
                return ImmutableArray.Create(members.ToArray());
            }
        }

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         Claims the scope's owned Job for its retirement cleanup (null when it has none or another use
        //◆               holds it); FinishContainment returns the claim, dropping the Job only when released. While a
        //◆               membership round holds the Job, it is answered as lent instead (null claimed): the retirement
        //◆               may request its stop and read it, but never releases it, until the round returns its claim and
        //◆               a later call claims it.
        internal ContainmentJob ClaimContainmentRetirement(OwnedScope scope, out ContainmentJob lent)
        {
            lock (_gate)
            {
                lent = null;
                Containment containment = FindContainment(scope);
                if (containment == null || containment.Job == null) return null;
                if (containment.Claimed)
                {
                    if (containment.Observing) lent = containment.Job;
                    return null;
                }
                containment.Claimed = true;
                return containment.Job;
            }
        }

        internal void FinishContainment(OwnedScope scope, bool released)
        {
            lock (_gate)
            {
                Containment containment = FindContainment(scope);
                if (containment == null) return;
                containment.Claimed = false;
                if (released) containment.Job = null;
            }
        }

        //◆ Invariant:    a pending entry exists before the native call and remains owed until that call's ownership is
        //◆               settled. Its Reservation names the entry for that acquisition's owner; it grants no native
        //◆               access. null when the scope's admission is already closed by its retirement: nothing is
        //◆               reserved.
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

        //◆ Invariant:    Only an established identity becomes a member; an unidentified capability can only be
        //◆               retained. false, admitting nothing, once the scope's admission closed or for a capability
        //◆               without a start time; the caller still owns the capability.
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

        //◆ Invariant:    The entry keeps the capability owned, not a member, until a claim of it finishes released.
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

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         each entry has at most one native-use claimant. It stays owed until Release has returned and
        //◆               Finish runs. Closes the scope's admission first, then claims every unclaimed entry of the
        //◆               scope that holds a capability, member or retained, identified or not. A pending entry without
        //◆               one cannot be claimed and keeps the scope owed.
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

        //◆ Duty:
        //◆   Actor:      The ownership registry
        //◆   Do:         claim only matching exact PID/start/scope entries, exclusively against retirement and passive
        //◆               release. An unidentified retained capability never matches a reference, by pid or otherwise;
        //◆               only scope retirement claims it. Present distinguishes no matching pin from an existing claim
        //◆               held by another operation. No scope tombstone or admission closure is added. FinishRetirement
        //◆               returns each claim, retaining it until actual Release completed. All or nothing: when any
        //◆               matching entry is already claimed, nothing is claimed and present is true, so a caller never
        //◆               settles part of the matching pins as if it were all of them.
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

        //◆ Invariant:    StillOwned lists established identities only; an unidentified retained capability is owed with
        //◆               no reference. Retired only when the scope has no entry at all (no pending acquisition, no
        //◆               capability, no claim) and no Job pending or owned.
        internal RetireOwnedResult ReadRetirement(OwnedScope scope)
        {
            lock (_gate)
            {
                Containment containment = FindContainment(scope);
                bool owed = containment != null && (containment.Pending != null || containment.Job != null);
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
            internal bool Contained { get; set; }
        }

        //◆ Invariant:    A scope's one containment record, kept once an OwnedJob launch was reserved in it: the pending
        //◆               reservation, else the owned Job (never both), whether one native use claims that Job, and
        //◆               whether that use is a membership round (which lends the Job to retirement for stop requests
        //◆               and readings only).
        private sealed class Containment
        {
            internal Containment(OwnedScope scope) { Scope = scope; }
            internal OwnedScope Scope { get; }
            internal Reservation Pending { get; set; }
            internal ContainmentJob Job { get; set; }
            internal bool Claimed { get; set; }
            internal bool Observing { get; set; }
        }

        private Containment FindContainment(OwnedScope scope)
        {
            foreach (Containment containment in _containments)
            {
                if (SameScope(containment.Scope, scope)) return containment;
            }
            return null;
        }
    }
}
