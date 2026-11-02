//◆ Acquire and close one execution course over Commands and Evidence.
//◆ Best-known arts: single-writer append log; explicit resource lifetime.
//◇ Minimal sufficiency: two owned files replace grants, catalogs, registries and database transactions.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordControl
    {
        //◆ Recovery never restarts an accepted activation; Commands exclusion closes last after Evidence and native
        //◆ custody.
        //◆ Execution IDs are 1..96 ASCII letters/digits/-_. with no edge dot or reserved Windows device name;
        //◆ ASCII letter case aliases one execution, while ActivationId remains exact.
        RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation);
        RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
