//◆ Reads exact process custody without granting process control.
//◆ Best-known arts: interface segregation; least authority.
//◇ Minimal sufficiency: observation-only capability; no terminate operation.
using System.Threading;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessRead
    {
        //◆ ReadMembers [REQ-016, REQ-014]: Answer this host process's own exact identity and the exact
        //◆  identities currently registered in `scope` (launched or adopted, not yet retired); a read at each call, so
        //◆  the set follows registration and retirement during the run; never discovers processes by name or similarity
        //◆  and grants no control.
        OwnedMembers ReadMembers(OwnedScope scope);
    }
}
