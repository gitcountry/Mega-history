// ◆ The active session, its page capability, page-use counts and the admission-closed flag (never held across a
//   provider call).
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum PageAdmission { InUse, Closed, Foreign }

    internal sealed class PageTable
    {
        // [Constraint] Records the page and exact establishment binding for this session; at most one session is
        //   active. Read-only operations use this held binding, never issuance as a lookup.
        internal bool TryActivate(SessionRef session, ExecutionBinding binding, IProviderPage page) { throw new NotImplementedException(); }

        // [Constraint] Counts one use and hands back the page for one provider call; refused once retirement has closed
        //   admission.
        internal PageAdmission TryBeginUse(SessionRef session, out IProviderPage page, out ExecutionBinding binding) { throw new NotImplementedException(); }

        // [Constraint] Called after the provider call has settled, never on cancellation alone.
        internal void EndUse(SessionRef session) { throw new NotImplementedException(); }

        // [Constraint] Closes admission and answers how many uses still act; the page is closed only at zero.
        internal int CloseAndCountUses(SessionRef session, out IProviderPage page) { throw new NotImplementedException(); }
    }
}
