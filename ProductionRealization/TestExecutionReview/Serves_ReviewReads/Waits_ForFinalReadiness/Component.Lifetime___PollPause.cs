//◆ Own timer callbacks and actual retirement for bounded final polling.
//◆ Best-known arts: structured activity lifetime; supplied time.
//◇ Minimal sufficiency: one pause owner closes and joins without a disposal-retry subsystem.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal sealed class PollPause : IPollPause
    {
        public PollPause(TimeProvider time)
        { throw new NotImplementedException(); }
        public bool Pause(TimeSpan poll, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotImplementedException(); }
    }
}
