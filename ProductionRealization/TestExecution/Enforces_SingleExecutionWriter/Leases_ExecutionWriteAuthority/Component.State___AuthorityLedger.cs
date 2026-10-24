// ◆ One tenure per execution: grant, epoch, fence, admission-closed and acting count, under one class-L lock.
using System;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal sealed class AuthorityLedger
    {
        internal BeginTailStatus TryAdmit(WriterGrant grant, out long tailIdentity) { throw new NotImplementedException(); }
        internal int CloseAdmissionAndCountActing(WriterGrant grant) { throw new NotImplementedException(); }
        internal void EndActing(long tailIdentity) { throw new NotImplementedException(); }
        internal AuthorityStanding Standing(ExecutionBinding binding, WriterGrant grant) { throw new NotImplementedException(); }
    }
}
