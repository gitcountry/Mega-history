//◆ Own the deadline callback until admission closes and the actual callback joins.
//◆ Best-known arts: owner-driven shutdown; monotonic original cut; explicit callback custody.
//◇ Minimal sufficiency: one owned deadline callback; no event bus or permanent scheduler.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LiveDeadline : ILiveDeadline
    {
        internal LiveDeadline(TimeProvider time)
        { throw new System.NotImplementedException(); }
        public void Arm(MonotonicCut executionCut, Action onLapse)
        { throw new System.NotImplementedException(); }
        public void RequestStop()
        { throw new System.NotImplementedException(); }
        public RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
