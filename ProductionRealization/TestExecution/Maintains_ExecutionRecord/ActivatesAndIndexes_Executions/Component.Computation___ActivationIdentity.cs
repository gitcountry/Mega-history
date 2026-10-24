// ◆ The invocation's stable binding, exact activation retry versus conflicting reuse, original-tenure versus
//   later-epoch retry, and the frozen meaning digest.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] IsExactRetry and MeaningDigest use the frozen activation semantic fields, excluding the caller's
    //   process-local operation Cut. A fresh retry bound neither creates fresh meaning nor extends the execution
    //   deadline.
    internal static class ActivationIdentity
    {
        internal static bool IsExactRetry(ActivationSnapshot existing, ActivateRequest request) { throw new NotImplementedException(); }
        internal static string MeaningDigest(ActivateRequest request) { throw new NotImplementedException(); }
        internal static ExecutionBinding Bind(StorageRoot root, string invocationId) { throw new NotImplementedException(); }
        internal static bool IsOriginalTenure(ActivationSnapshot existing, WriterGrant grant) { throw new NotImplementedException(); }
    }
}
