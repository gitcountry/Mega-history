// ◆ Construction surface of unit Leases_ExecutionWriteAuthority (box Enforces_SingleExecutionWriter): inert wiring of
//   its own components and Adapters.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] used only by Enforces_SingleExecutionWriter's box composition (boundary guard MEGA003); each call
    //   builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the write authority with its lock-file store Adapter, offered as authority, read and write tail.
        public static void Create(StorageRoot root, TimeProvider time, out IExecutionAuthority authority, out IAuthorityRead read, out IExecutionWriteTail writeTail)
        {
            WriteAuthority lease = new WriteAuthority(root, new AuthorityStore(root, time), time);
            authority = lease;
            read = lease;
            writeTail = lease;
        }
    }
}
