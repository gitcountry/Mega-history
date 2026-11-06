//◆ Own the paced re-invocation the dispatcher deliberately does not own, and the one idle decision.
//◆ Best-known arts: bounded polling; supplied time; separate control and completion.
//◇ Minimal sufficiency: one clock and one whole-census total replace a scheduler, queue or work catalog.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    //◆ The dispatcher states that RunDispatch never waits and that the caller owns paced re-invocation and its
    //◆  own idle budget; Dispatches_OwedWork.UnitFactory.CreateDispatch takes no idle argument at all, so no
    //◆  owner below this one can read the idle bound. This Lifetime is that caller. It lives here rather than
    //◆  in the Entry because the Entry kind may hold no asynchronous activity or monitor at all (CONVENTIONS
    //◆  permission rows), so the Entry makes one call to this owner and maps its answer to a process exit.
    internal sealed class WorkerCourse : IWorkerCourse
    {
        //◆ Fixed resweep pace, not a configured product setting or policy: only this Lifetime's own anti-spin
        //◆  choice. The frozen idle bound alone decides whether a pass may stop; this interval only decides when
        //◆  one is asked.
        private const int PaceMilliseconds = 250;

        private readonly IWorkDispatch _dispatch;
        //◆ The kicked target this launch was given, attempted first by every pass: it is retained because it is
        //◆  this process's own immutable argument, not a queue of one.
        private readonly ExecutionBinding _kicked;
        private readonly TimeSpan _passBudget;
        private readonly TimeSpan _idleBound;
        private readonly TimeProvider _time;

        //◆ Running census totals (from the dispatcher's bounded pages) and the worker's last completed census.
        //◆  Flat counters/flags only — no identity, job, outcome or history — so this is neither a work
        //◆  catalog nor a second job record; both reset at every traversal boundary.
        //◆ `_blocked`: whether any page of the in-progress census reached work no later pass advances. It
        //◆  names nothing and is discarded with the census.
        private int _visited;
        private int _settled;
        private int _pending;
        private bool _untrusted;
        private bool _blocked;
        private bool _censused;
        private int _wasVisited;
        private int _wasSettled;
        private int _wasPending;
        //◆ The inactivity clock: one stamp, retained across the clean partial pages of a traversal, so a root
        //◆  larger than one folder page can actually reach a positive idle bound.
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

        //◆ The inactivity clock is an actual clock, not a per-pass flag. A traversal is one whole census of the
        //◆  root, summed over however many bounded pages the configured window needs; a clean page that merely
        //◆  did not reach the end of the listing leaves the clock running, so a root larger than one page can
        //◆  reach a positive bound at all. This course stops QUIET only when a whole traversal was positively
        //◆  complete and trustworthy, nothing it reached was still owed, and that census equalled the previous
        //◆  whole census, so nothing was accepted in between.
        //◆ Its other stop is honest rather than quiet: a complete trustworthy traversal whose unsettled work is
        //◆  all durably blocked ends this attempt Unavailable, because no pass of this launch advances it. That
        //◆  answer reclassifies nothing — the work stays owed in its own folder (ROOT-HOST392/393).
        //◆ Three observations close the clock again at once, before any traversal ends: Pending standing,
        //◆  which is either reached work still owed or this worker's own queued place; a partial read, which
        //◆  this worker cannot trust; and an expired pass, which was aborted mid-census and whose counts its
        //◆  own retry will reach again. None can certify a root quiet, and queued Pending stays distinct from
        //◆  a holder's idle and from a third worker's Coalesced.
        //◆ The queued successor therefore never stops on time: it keeps its one place and keeps asking across
        //◆  its paced passes until it actually takes Run, which is how work accepted after the holder's last
        //◆  sweep progresses with no later kick (RULING29). Coalesced alone means a holder and a successor
        //◆  already exist, so this worker owes nothing and may stop. Nothing here expires, abandons or
        //◆  reclassifies durable owed work: ReconciliationBudget bounds one pass, never a job.
        //◇ A pass that keeps answering Expired is a pass budget too small to finish one reconcile; this loop
        //◇ keeps trying rather than inventing a bound the deployment does not configure, and it never answers
        //◇ Drained on such a pass. A shipping worker is launched unowned, so no Job bounds it from outside.
        public WorkerDrain Drain()
        {
            bool custody = false;
            while (true)
            {
                DispatchSummary pass = _dispatch.RunDispatch(new RunDispatchRequest(_kicked,
                    new MonotonicCut(_time.GetTimestamp(), _passBudget)), CancellationToken.None);
                if (pass == null) return WorkerDrain.Unavailable;
                if (pass.NativeCustodyOwed) custody = true;
                //◆ A request the dispatcher could not act on, or an exclusion it could not take, reaches no
                //◆  execution at all, so it ends this course at once. Its blocked-work standing always reached
                //◆  one, which is what separates the two here rather than ending on a page that swept nothing.
                if (pass.Standing == DispatchStanding.Cancelled
                    || (pass.Standing == DispatchStanding.Unavailable && pass.Visited == 0))
                    return WorkerDrain.Unavailable;
                if (pass.Standing == DispatchStanding.Coalesced)
                    return custody ? WorkerDrain.CustodyOwed : WorkerDrain.Coalesced;

                //◆ An expired pass is aborted, not merely incomplete, and it invalidates this census and the
                //◆  baseline and window with it. It stopped between executions without advancing the
                //◆  dispatcher's cursor, and its counts stay in the summary, so its retry re-reaches the very
                //◆  same prefix: the two totals together exceed the root. An inflated total can equal a later
                //◆  real total that includes newly accepted work, so it may never become a baseline and may
                //◆  never certify that nothing changed. A partial read is untrustworthy for its own reason.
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

                //◆ A whole traversal whose only unsettled work is durably owed and advanceable by nothing this
                //◆  worker does: no later pass of this launch can change that answer, and lingering out the idle
                //◆  bound could only report a still-owed root as Drained. The work stays owed in its folder.
                //◆ Eligible work comes first, so the whole census must carry nothing pending and nothing
                //◆  untrusted: Busy, queued and native-held work of this same traversal keep progressing, and an
                //◆  untrusted page is retried rather than abandoned. Retirement, not this answer, holds custody.
                //◇ Blocked work on an earlier page of this traversal still counts, which is why the flag spans
                //◇ the census: the summary carries no blocked count of its own to read at the end.
                if (pass.TraversalComplete && _blocked && !_untrusted && _pending == 0)
                    return WorkerDrain.Unavailable;

                if (pass.TraversalComplete && Quieted())
                    return custody ? WorkerDrain.CustodyOwed : WorkerDrain.Drained;

                _time.Delay(TimeSpan.FromMilliseconds(PaceMilliseconds), CancellationToken.None).Wait();
            }
        }

        //◆ One whole census just ended. A census is trustworthy only when no page of it was partial and nothing
        //◆  it reached was still owed; an untrusted or still-owed census is no baseline either, so it is
        //◆  discarded rather than compared. A trustworthy census that differs from the previous one is this
        //◆  root actually changing under this worker, which is the activity the inactivity clock restarts on.
        //◆  An unchanged census leaves the running clock alone, so a quiet root accumulates real elapsed time
        //◆  across its traversals, and the first trustworthy census starts the clock: a frozen zero bound then
        //◆  means census once more and stop.
        //◆ What makes the comparison sound is the producer's own retained-name law: a settled execution keeps
        //◆  its folder and its name, so accepting work can only add a name to the listing. Two whole censuses
        //◆  that agree therefore saw the same executions, and only censuses with no expired or untrusted page
        //◆  are ever compared, which is what keeps a retried prefix out of a total.
        //◇ Proof limit, not a shortcut: DispatchSummary.Settled counts reached executions whose reconcile
        //◇ answered Settled, which the producer does not promise is new progress, so resetting on Settled > 0
        //◇ alone would keep a root holding one long-settled folder awake for ever. Comparing whole censuses
        //◇ uses only what the counts do promise. The pass-local committed-versus-existing distinction belongs
        //◇ to the dispatch owner, and this clock tightens by itself once that is exposed.
        //◇ Within those compared censuses the kicked target is attempted once per pass, so a total also
        //◇ carries one visit per page of its own traversal: a root whose page count moves reads as changed and
        //◇ costs one more census, which delays a stop. That bound is claimed for compared censuses only, never
        //◇ for the aborted passes above, whose totals are discarded instead of reasoned about.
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
            }
            return _quietSince.Lapsed(_time.GetElapsedTime(_quietSince.EntryTimestamp));
        }
    }
}
