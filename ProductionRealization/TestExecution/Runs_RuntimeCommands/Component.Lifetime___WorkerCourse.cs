//◆ Scope: Paces dispatcher re-invocation and owns the worker's one idle decision.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Settles_ExecutionObligations;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    //◆ Scope:
    //◆   Covers:     Paced re-invocation and the launch's idle budget.
    //◆   Excludes:   A dispatcher idle decision or a monitor in Entry.
    internal sealed class WorkerCourse : IWorkerCourse
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Fixed resweep pace.
        //◇   Because:    It prevents spinning between passes. The launch's frozen idle bound decides when a trustworthy
        //◇               census may stop.
        private const int PaceMilliseconds = 250;

        private readonly object _pace = new object();
        private readonly IWorkDispatch _dispatch;
        //◆ Invariant:    The kicked target is this launch's immutable argument and is tried first on each pass.
        private readonly ExecutionBinding _kicked;
        private readonly TimeSpan _passBudget;
        private readonly TimeSpan _idleBound;
        private readonly TimeProvider _time;

        //◆ Scope:
        //◆   Covers:     Running page totals and flags for the current traversal plus the previous complete census. The
        //◆               blocked flag is local to the current traversal.
        //◆   Excludes:   An execution or job catalog.
        private int _visited;
        private int _settled;
        private int _pending;
        private bool _untrusted;
        private bool _blocked;
        private bool _censused;
        private int _wasVisited;
        private int _wasSettled;
        private int _wasPending;
        //◆ Invariant:    A clean page that has not reached the traversal end leaves the inactivity clock running.
        private bool _quiet;
        private MonotonicCut _quietSince;

        internal WorkerCourse(IWorkDispatch dispatch, ExecutionBinding kicked, TimeSpan passBudget,
            TimeSpan idleBound, TimeProvider time)
        {
            if (dispatch == null) throw new ArgumentNullException("dispatch");
            if (time == null) throw new ArgumentNullException("time");
            _dispatch = dispatch;
            _kicked = kicked;
            _passBudget = passBudget;
            _idleBound = idleBound;
            _time = time;
        }

        //◆ Invariant:    Pending, a partial read or an expired pass ends the current quiet interval. The queued
        //◆               successor keeps its place until it takes Run. Per-pass budget and idle expiry cannot expire,
        //◆               abandon or reclassify a job.
        //◆ BoundInference:
        //◆   From:       Coalesced.
        //◆   Warrants:   A holder and its queued successor already exist, so this worker owes no dispatch.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep retrying an expired pass.
        //◇   Because:    Deployment bounds each pass without supplying a job deadline. The unowned shipping worker also
        //◇               has no enclosing Job deadline.
        public WorkerDrain Drain()
        {
            while (true)
            {
                DispatchSummary pass = _dispatch.RunDispatch(new RunDispatchRequest(_kicked,
                    new MonotonicCut(_time.GetTimestamp(), _passBudget)), CancellationToken.None);
                if (pass == null) return WorkerDrain.Unavailable;
                //◆ BoundInference:
                //◆   From:       Unavailable with zero visited executions.
                //◆   Warrants:   A request or exclusion could not be taken. No reached execution was classified as
                //◆               durably blocked.
                if (pass.Standing == DispatchStanding.Cancelled
                    || (pass.Standing == DispatchStanding.Unavailable && pass.Visited == 0))
                    return WorkerDrain.Unavailable;
                if (pass.Standing == DispatchStanding.Coalesced)
                    return WorkerDrain.Coalesced;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Discard the expired traversal as a baseline and close its idle interval.
                //◇   Because:    The aborted pass contributes counts from a prefix the retry can visit again. Inflated
                //◇               totals could match a later census containing new work.
                if (pass.Partial || pass.Standing == DispatchStanding.Expired)
                {
                    _untrusted = true;
                    _censused = false;
                }
                _visited += pass.Visited;
                _settled += pass.Settled;
                _pending += pass.Pending;
                if (_untrusted || pass.Standing == DispatchStanding.Pending) _quiet = false;
                if (pass.Standing == DispatchStanding.Unavailable) _blocked = true;

                //◆ Invariant:    A blocked result needs a complete trustworthy traversal with no pending work.
                //◆               Untrusted observations are retried, and retirement owns remaining native custody.
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Retain the blocked flag across pages.
                //◇   Because:    A previous page can contain the blocked work and the final summary has no blocked
                //◇               count.
                if (pass.TraversalComplete && _blocked && !_untrusted && _pending == 0)
                    return WorkerDrain.Unavailable;

                if (pass.TraversalComplete && Quieted())
                    return WorkerDrain.Drained;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Pace on this thread's own kernel timeout rather than the clock's delay task.
                //◇   Because:    That task completes from a timer callback on a pool thread, which a lowered thread
                //◇               can keep from running.
                lock (_pace) Monitor.Wait(_pace, PaceMilliseconds);
            }
        }

        //◆ Duty:
        //◆   When:       A whole census ends.
        //◆   Actor:      Worker course.
        //◆   Do:         Compare only complete trustworthy censuses with no reached work owed. Start the clock at the
        //◆               first eligible census, restart on change and keep it running on a match. With zero bound,
        //◆               census once more and stop.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare whole eligible census totals.
        //◇   Because:    Settled executions keep their names and accepted work can add names. A retried prefix cannot
        //◇               enter a baseline, and the settled count includes old settlements rather than only fresh
        //◇               progress.
        //◆ BoundInference:
        //◆   From:       A changed page count in an eligible census.
        //◆   Warrants:   The kicked target contributes a visit per page, so a changed count can delay idle exit by a
        //◆               census. Aborted counts are discarded.
        private bool Quieted()
        {
            bool trustworthy = !_untrusted && _pending == 0;
            bool changed = _visited != _wasVisited || _settled != _wasSettled || _pending != _wasPending;
            if (trustworthy)
            {
                if (_censused && changed) _quiet = false;
                _wasVisited = _visited;
                _wasSettled = _settled;
                _wasPending = _pending;
                _censused = true;
            }
            else
            {
                _quiet = false;
                _censused = false;
            }
            _visited = 0;
            _settled = 0;
            _pending = 0;
            _untrusted = false;
            _blocked = false;
            if (!trustworthy) return false;
            if (!_quiet)
            {
                _quietSince = new MonotonicCut(_time.GetTimestamp(), _idleBound);
                _quiet = true;
                if (_idleBound == TimeSpan.Zero) return false;
            }
            return _quietSince.Lapsed(_time.GetElapsedTime(_quietSince.EntryTimestamp));
        }
    }
}
