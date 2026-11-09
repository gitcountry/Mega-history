//◆ Scope:        Reads exact process custody without granting process control.
//◆ Best-known arts: interface segregation; least authority.
//◇ Minimal sufficiency: observation-only capability; no terminate operation.

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessRead
    {
        //◆ ReadMembers [REQ-016, REQ-014]
        //◆ Scope:
        //◆   Owns:       Read this host’s exact identity and the exact processes registered in the requested scope,
        //◆               following launches, adoptions and retirements at each read.
        //◆   Excludes:   Process discovery by name or similarity, and all process control.
        OwnedMembers ReadMembers(OwnedScope scope);
    }
}
