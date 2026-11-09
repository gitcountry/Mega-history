//◆ Scope: Acquire and close one execution course over Commands and Evidence.
//◆ Best-known arts: single-writer append log; explicit resource lifetime.
//◇ Minimal sufficiency: two owned files replace grants, catalogs, registries and database transactions.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordControl
    {
        //◆ BoundInference:
        //◆   From:       An accepted Open.
        //◆   Warrants:   Commands is acquired. A null Evidence prefix is lazy and unestablished. ReadSources
        //◆               establishes the actual pair.
        //◆   LeavesOpen: Whether Evidence is a healthy empty source.
        //◆ Precondition: The same course cannot open twice. Its owner keeps and resumes the accepted course until
        //◆               Close.
        //◆ Invariant:    Recovery never restarts an accepted activation. Close observes Evidence and its native custody
        //◆               before releasing Commands exclusion.
        //◆ Precondition: Execution IDs are 1 to 96 ASCII letters, digits, hyphens, underscores or dots. Edge dots and
        //◆               reserved Windows device names are refused. ASCII case aliases one execution, while
        //◆               ActivationId stays exact.
        RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation);
        RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
