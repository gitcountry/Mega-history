//◆ Continue entered foreground ending after an owed reply or runner loss without another caller.
//◆ Best-known arts: owner-driven completion; explicit lifetime; stop independent from native waits.
//◇ Minimal sufficiency: one owned ending activity replaces a persistent service, queue or periodic probe framework.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal interface IEndingAdvance
    {
        EndingAdvanceAnswer AdvanceEnding();
    }

    internal interface IEndingProgress
    {
        //◆ Nonblocking; the deadline and stop callback never wait for this activity or its collaborator I/O.
        void RequestAdvance(IEndingAdvance owner);
        RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
