//◆ Inert construction of the write authority over its lock-file store.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    //◆ used only by Enforces_SingleExecutionWriter's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static void Create(StorageRoot root, TimeProvider time, out IExecutionAuthority authority, out IAuthorityRead read, out IExecutionWriteTail writeTail)
        {
            WriteAuthority lease = new WriteAuthority(root, new AuthorityStore(root, time), time);
            authority = lease;
            read = lease;
            writeTail = lease;
        }
    }
}
