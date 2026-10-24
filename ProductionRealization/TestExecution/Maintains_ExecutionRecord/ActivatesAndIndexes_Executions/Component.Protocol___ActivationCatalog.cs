// ◆ Decides activation retries and conflicts, freezes through the history committer, indexes the catalog entry, reads
//   the frozen activation and pages discovery.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] Protocol: Activate writes the binding's index entry (keyed by the binding, idempotent) under its own
    //   tail before the history freeze, then freezes; an exact retry finds both and answers Existing. So every
    //   committed freeze is already indexed, whatever happens after it (host death included) and without replaying
    //   startup; an entry whose history reads definitively Absent has no frozen activation yet: its startup may still
    //   freeze, or never will; readers cannot tell which (ActivationAbsent, unresolved), and only ReadSettlement's
    //   observed exit of the exact original host makes it final.
    internal sealed class ActivationCatalog : IExecutionActivation, IInvocationRead
    {
        internal ActivationCatalog(StorageRoot root, IActivationCommit commit, IExecutionRead history, ICatalogStore catalog, TimeProvider time) { throw new NotImplementedException(); }
        public ActivateResult Activate(ActivateRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ExecutionBinding BindInvocation(string invocationId) { throw new NotImplementedException(); }
        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
