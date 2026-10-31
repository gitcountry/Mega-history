//◆ Own entered ending progression and join it before the private runtime host exits.
//◆ Best-known arts: explicit activity ownership; event-driven progress; nonblocking stop request.
//◇ Minimal sufficiency: one activity retains the actual cleanup duty without an unbounded scheduler or watcher.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class EndingProgress : IEndingProgress
    {
        internal EndingProgress(TimeProvider time)
        { throw new System.NotImplementedException(); }
        public void RequestAdvance(IEndingAdvance owner)
        { throw new System.NotImplementedException(); }
        public RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
