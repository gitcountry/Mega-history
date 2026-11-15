//◆ Scope: Owns the memory ledger for process acquisition and retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    One entry per acquisition keeps a pending reservation or one admitted or retained pin. Remove it
    //◆               only after no capability was created or its release finished. Scope keys are exact ordinal kind
    //◆               and ID. Retirement closes admission permanently. At most one Job is pending or owned per scope.
    //◆               Registry operations never call native capabilities.
    internal sealed class OwnedProcessRegistry
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<OwnedScope> _closed = new List<OwnedScope>();
        private readonly List<Containment> _containments = new List<Containment>();
        private long _reservations;

        //◆ Invariant:    Reserve the one Job atomically. Closed admission and duplicate pending or owned Job refuse
        //◆               distinctly. A previous attempt that ended without a Job does not prevent another reservation.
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

        //◆ Invariant:    A scope with no prior reservation has no Job. A pending or ended-without-Job reservation is
        //◆               Unestablished. A Job claim is exclusive until FinishObservation returns it.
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

        //◆ Invariant:    Retirement can borrow a Job held by membership for stop and accounting only. Release requires
        //◆               the observation to return it and retirement to claim it. Remove only after release completes.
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

        //◆ Invariant:    Latch an accepted stop only for this closed scope's exact owned Job with nothing pending.
        //◆               After closure that Job cannot change. True only when this call set the latch. The latch keeps
        //◆               the native receipt whenever it returned, even after the attempt cut that bounded its
        //◆               submission. It claims no timely acceptance, empty Job, observed exit or completed retirement.
        //◆               Each public caller's own cut decides whether that caller receives it.
        internal bool NoteContainmentStop(OwnedScope scope, ContainmentJob job)
        {
            lock (_gate)
            {
                Containment containment = FindContainment(scope);
                if (containment == null || job == null || !IsClosed(scope) || containment.Pending != null) return false;
                if (containment.Job != job || containment.StopAccepted) return false;
                containment.StopAccepted = true;
                return true;
            }
        }

        //◆ Invariant:    True only for a pin of an entry outside the Job its scope still owns. Any other pin, or none,
        //◆               is false.
        internal bool OutsideOwnedJob(PinnedProcess pin)
        {
            lock (_gate)
            {
                if (pin == null) return false;
                foreach (Entry entry in _entries)
                {
                    if (entry.Process != pin) continue;
                    Containment containment = FindContainment(entry.Scope);
                    return !entry.Contained && containment != null && containment.Job != null;
                }
                return false;
            }
        }

        //◆ Invariant:    A pending reservation precedes submission and stays owed through settlement. It grants no
        //◆               native access.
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

        //◆ Invariant:    Close scope admission, then exclusively claim every unclaimed pin, admitted or retained,
        //◆               identified or not. A pending reservation remains owed but is not claimable.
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

        //◆ Invariant:    Match exact PID, start and scope. An unidentified pin is only scope-retirable. Claim all
        //◆               matching entries or none. An existing conflicting claim sets present without granting native
        //◆               use. No scope closes here.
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
        //◆               capability, no claim) and no Job pending or owned. StopAccepted needs Owed, the latch and
        //◆               every remaining entry contained and not pending.
        internal RetireOwnedResult ReadRetirement(OwnedScope scope)
        {
            lock (_gate)
            {
                Containment containment = FindContainment(scope);
                bool owed = containment != null && (containment.Pending != null || containment.Job != null);
                bool inJob = containment != null && containment.StopAccepted;
                var stillOwned = new List<ProcessRef>();
                foreach (Entry entry in _entries)
                {
                    if (!SameScope(entry.Scope, scope)) continue;
                    owed = true;
                    if (!entry.Contained || entry.Pending) inJob = false;
                    if (entry.Process != null && entry.Process.StartTime != null) stillOwned.Add(Reference(entry));
                }
                return new RetireOwnedResult(owed ? RetireOwnedStatus.Owed : RetireOwnedStatus.Retired, ImmutableArray.Create(stillOwned.ToArray()), owed && inJob);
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
        //◆               and readings only). StopAccepted latches a stop Windows accepted after closure.
        private sealed class Containment
        {
            internal Containment(OwnedScope scope) { Scope = scope; }
            internal OwnedScope Scope { get; }
            internal Reservation Pending { get; set; }
            internal ContainmentJob Job { get; set; }
            internal bool Claimed { get; set; }
            internal bool Observing { get; set; }
            internal bool StopAccepted { get; set; }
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
