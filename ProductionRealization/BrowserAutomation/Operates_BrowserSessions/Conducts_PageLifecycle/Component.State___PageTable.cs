//◆ Scope:        Own session capabilities, exact members and page-use admission.
//◆ Best-known arts: capability ownership; short critical sections.
//◇ Minimal sufficiency: one execution-local table; no provider call under its lock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum PageAdmission { InUse, Closed, Foreign }
    internal enum EstablishAdmission { Allowed, ActiveSessionExists, Closed }

    //◆ Invariant:    One gate spans only pure comparison and value construction. Retain every started session so later
    //◆               losses remain attributable and retirement reaches each page.
    //◆ Invariant:    A page use lasts through return of its last provider call. An unsettled SDK tail then stays with
    //◆               the mechanism and its Retire. Retirement may close only a page with no use.
    internal sealed class PageTable
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private int _occurrences;
        private bool _closed;
        private int _passes;

        internal EstablishAdmission CanEstablish()
        {
            lock (_gate)
            {
                if (_closed) return EstablishAdmission.Closed;
                return Active() != null ? EstablishAdmission.ActiveSessionExists : EstablishAdmission.Allowed;
            }
        }

        //◆ Invariant:    Assign the occurrence before any provider call, even when establishment later fails. A refusal
        //◆               consumes none; establishing counts as active.
        internal EstablishAdmission TryBeginEstablishment(ExecutionBinding binding, out SessionRef session)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            session = null;
            lock (_gate)
            {
                if (_closed) return EstablishAdmission.Closed;
                if (Active() != null) return EstablishAdmission.ActiveSessionExists;
                _occurrences++;
                session = ExactIdentity.Session(binding.ExecutionId, _occurrences);
                _entries.Add(new Entry(session, binding));
                return EstablishAdmission.Allowed;
            }
        }

        //◆ Invariant:    Keep exact members on any Open standing and the page only on Done. A page acquired after
        //◆               closure still belongs to retirement.
        internal void RecordOpened(SessionRef session, IProviderPage page, ImmutableArray<ProcessRef> members)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return;
                if (!members.IsDefault) entry.Members = members;
                if (page != null && entry.Page == null)
                {
                    entry.Page = page;
                    entry.Uses++;
                }
            }
        }

        internal void EndEstablishment(SessionRef session)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return;
                if (entry.Page == null) entry.Active = false;
                else if (entry.Uses > 0) entry.Uses--;
            }
        }

        //◆ Invariant:    Read-only work uses the exact stored establishment binding rather than requesting issuance.
        internal PageAdmission FindBinding(SessionRef session, out ExecutionBinding binding)
        {
            binding = null;
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return PageAdmission.Foreign;
                binding = entry.Binding;
                return Usable(entry) ? PageAdmission.InUse : PageAdmission.Closed;
            }
        }

        internal PageAdmission TryBeginUse(SessionRef session, out IProviderPage page)
        {
            page = null;
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return PageAdmission.Foreign;
                if (!Usable(entry)) return PageAdmission.Closed;
                entry.Uses++;
                page = entry.Page;
                return PageAdmission.InUse;
            }
        }

        //◆ Invariant:    End use after provider calls returned, including unsettled returns. Cancellation alone does
        //◆               not release it.
        internal void EndUse(SessionRef session)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry != null && entry.Uses > 0) entry.Uses--;
            }
        }

        //◆ Invariant:    EndSession closes admission and owns the page until its calls return, excluding concurrent
        //◆               close.
        internal PageAdmission TryBeginEnd(SessionRef session, out IProviderPage page)
        {
            page = null;
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return PageAdmission.Foreign;
                if (!Usable(entry)) return PageAdmission.Closed;
                entry.Ending = true;
                entry.Closing = true;
                entry.Uses++;
                page = entry.Page;
                return PageAdmission.InUse;
            }
        }

        //◆ Meaning:
        //◆   From:       Joined page close
        //◆   Warrants:   Done with no acting callback. Otherwise retirement retains the page for another close.
        internal void EndEnd(SessionRef session, bool joined)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return;
                entry.Active = false;
                entry.Closing = false;
                if (joined) entry.Joined = true;
                if (entry.Uses > 0) entry.Uses--;
            }
        }

        internal void CloseAdmission()
        {
            lock (_gate) _closed = true;
        }

        internal int BeginClosePass()
        {
            lock (_gate) return ++_passes;
        }

        //◆ Invariant:    One eligible unjoined page at most once per close pass; no acting use or concurrent close.
        internal bool TryTakePageToClose(int pass, out SessionRef session, out IProviderPage page)
        {
            session = null;
            page = null;
            lock (_gate)
            {
                foreach (Entry entry in _entries)
                {
                    if (entry.Page == null || entry.Joined || entry.Closing || entry.Uses > 0 || entry.Pass == pass) continue;
                    entry.Closing = true;
                    entry.Pass = pass;
                    session = entry.Session;
                    page = entry.Page;
                    return true;
                }
                return false;
            }
        }

        internal void PageCloseReturned(SessionRef session, bool joined)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry == null) return;
                entry.Closing = false;
                if (joined) entry.Joined = true;
            }
        }

        internal int UsesActing()
        {
            lock (_gate)
            {
                int uses = 0;
                foreach (Entry entry in _entries) uses += entry.Uses;
                return uses;
            }
        }

        internal bool TryPageAt(int index, out SessionRef session, out IProviderPage page)
        {
            session = null;
            page = null;
            lock (_gate)
            {
                int seen = 0;
                foreach (Entry entry in _entries)
                {
                    if (entry.Page == null) continue;
                    if (seen++ != index) continue;
                    session = entry.Session;
                    page = entry.Page;
                    return true;
                }
                return false;
            }
        }

        internal ImmutableArray<ProcessRef> Members()
        {
            lock (_gate)
            {
                var members = new List<ProcessRef>();
                foreach (Entry entry in _entries)
                {
                    if (entry.Members.IsDefault) continue;
                    foreach (ProcessRef member in entry.Members) members.Add(member);
                }
                return ImmutableArray.Create(members.ToArray());
            }
        }

        internal SessionRef SessionOf(ProcessRef member)
        {
            if (member == null) return null;
            lock (_gate)
            {
                foreach (Entry entry in _entries)
                {
                    if (entry.Members.IsDefault) continue;
                    foreach (ProcessRef known in entry.Members)
                    {
                        if (ExactIdentity.SameMember(known, member)) return entry.Session;
                    }
                }
                return null;
            }
        }

        //◆ Invariant:    Attribute the shared connection to the active session, else the latest begun; null before any
        //◆               session.
        internal SessionRef ConnectionSession()
        {
            lock (_gate)
            {
                Entry active = Active();
                if (active != null) return active.Session;
                return _entries.Count == 0 ? null : _entries[_entries.Count - 1].Session;
            }
        }

        private Entry Active()
        {
            foreach (Entry entry in _entries)
            {
                if (entry.Active) return entry;
            }
            return null;
        }

        private Entry Find(SessionRef session)
        {
            if (session == null) return null;
            foreach (Entry entry in _entries)
            {
                if (ExactIdentity.SameSession(entry.Session, session)) return entry;
            }
            return null;
        }

        private bool Usable(Entry entry)
        {
            return !_closed && entry.Active && !entry.Ending && entry.Page != null;
        }

        private sealed class Entry
        {
            internal Entry(SessionRef session, ExecutionBinding binding)
            {
                Session = session;
                Binding = binding;
                Active = true;
            }

            internal SessionRef Session { get; }
            internal ExecutionBinding Binding { get; }
            internal IProviderPage Page { get; set; }
            internal ImmutableArray<ProcessRef> Members { get; set; }
            internal bool Active { get; set; }
            internal bool Ending { get; set; }
            internal bool Closing { get; set; }
            internal bool Joined { get; set; }
            internal int Uses { get; set; }
            internal int Pass { get; set; }
        }
    }
}
