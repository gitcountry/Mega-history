// ◆ Every session begun in this execution: the active one, each page capability, establishment binding, exact members,
//   page-use counts and the admission-closed flag (never held across a provider call).
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum PageAdmission { InUse, Closed, Foreign }
    internal enum EstablishAdmission { Allowed, ActiveSessionExists, Closed }

    // [Constraint] State: one private gate guards every field; nothing is called under it except pure comparison and
    //   Value construction, so every member answers at once. Every session ever begun stays recorded (its binding,
    //   page and exact members), so ended sessions' exits stay attributable and retirement reaches every page.
    // [Constraint] a page use is one operation's hold of the page from its first provider call to the return of its
    //   last, whether that call settled or returned unsettled (Expired, CompletionUnknown, a loss): an unsettled
    //   call's SDK tail outlives the use and is the Mechanism's, serialized before that page's next call and joined by
    //   IChromeProvider.Retire. Retirement closes a page only at zero uses; an operation's own calls are stopped
    //   through its cancellation and the provider's Retire instead.
    internal sealed class PageTable
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private int _occurrences;
        private bool _closed;
        private int _passes;

        // [Constraint] whether an establishment could begin now, changing nothing (checked before issuance).
        internal EstablishAdmission CanEstablish()
        {
            lock (_gate)
            {
                if (_closed) return EstablishAdmission.Closed;
                return Active() != null ? EstablishAdmission.ActiveSessionExists : EstablishAdmission.Allowed;
            }
        }

        // [Constraint] at most one session is active: refused while one is (an establishing one included) and once
        //   retirement closed admission. Allowed assigns the next occurrence and its identity before any provider call,
        //   so frames and losses during Open already carry it; a refused attempt consumes no occurrence.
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

        // [Constraint] records what this session's Open returned: its exact members on any status, and the page only
        //   when Open answered Done. A page arriving after retirement closed admission is still recorded, so retirement
        //   closes it. While the establishment continues it holds one use of that page.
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

        // [Constraint] the establishment's own calls have returned: its held use ends, and a session left without a
        //   page stops being active (its members stay observed).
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

        // [Constraint] Records the page and exact establishment binding for this session; at most one session is
        //   active. Read-only operations use this held binding, never issuance as a lookup. Closed for an ended,
        //   ending or page-less session or once retirement closed admission; Foreign for a session never begun here.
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

        // [Constraint] Counts one use and hands back the page for one operation's provider calls; refused once
        //   retirement has closed admission, or for an ended, ending or page-less session (as FindBinding).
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

        // [Constraint] Called when the operation's provider calls have returned (settled or not), never on cancellation
        //   alone.
        internal void EndUse(SessionRef session)
        {
            lock (_gate)
            {
                Entry entry = Find(session);
                if (entry != null && entry.Uses > 0) entry.Uses--;
            }
        }

        // [Constraint] EndSession of the exact active session: closes its use admission at once and holds one use for
        //   the end's own calls, marking its page as being closed so retirement does not close it concurrently.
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

        // [Constraint] the end's calls have returned: the session is no longer active and its held use ends. joined:
        //   its page's Close answered Done with no callback still running; otherwise retirement closes it again.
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

        // [Constraint] Closes admission for every session and establishment; repeated calls change nothing.
        internal void CloseAdmission()
        {
            lock (_gate) _closed = true;
        }

        // [Constraint] a new close pass; each pass hands out every eligible page at most once.
        internal int BeginClosePass()
        {
            lock (_gate) return ++_passes;
        }

        // [Constraint] the next page of this pass whose close has not joined, with no use acting, no close in progress
        //   and not yet taken in this pass; it is marked as being closed until PageCloseReturned.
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

        // [Constraint] pages whose close has not yet joined, those being closed included.
        internal int PagesUnjoined()
        {
            lock (_gate)
            {
                int pages = 0;
                foreach (Entry entry in _entries)
                {
                    if (entry.Page != null && !entry.Joined) pages++;
                }
                return pages;
            }
        }

        // [Constraint] the index-th recorded page (establishment order) and its session, for non-blocking loss reads.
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

        // [Constraint] every session's exact members, in establishment order.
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

        // [Constraint] the session whose Open returned this exact member (pid, start time and scope), else null.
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

        // [Constraint] the session the provider's one shared control connection serves now: the active one, else the
        //   latest begun; null before any session began.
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
