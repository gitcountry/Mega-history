// ◆ ActivationCatalog hands its decided activation to the record's only writer.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public interface IActivationCommit
    {
        // [Constraint] Precondition: ActivationCatalog alone calls this, after its decision and after it wrote the
        //   binding's catalog entry under its own tail; HistoryCommitter stays the history's only writer. The entry may
        //   therefore be discoverable before the freeze: a reader then finds the history Absent, which means only that
        //   no activation is frozen yet.
        ActivationCommitAnswer Freeze(ActivationFreeze freeze, CancellationToken cancellation);
    }
}
