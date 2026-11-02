//◆ Owns one arranged kick: its launch port, the kick and retirement, and the end of its launch call.
//◆ Best-known arts: explicit resource lifetime; composed primary and cleanup failures.
//◇ Minimal sufficiency: one scope ends the one activity, so the cases need no duplicated try/finally leg.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ The arrangement, not an oracle: it claims nothing about the subject and leaves every expectation to its
    //◆ case. It owns the one launch activity an admitted kick starts, so a case may hold that call and fail
    //◆ anywhere without leaving it running, and nothing here reports cleanup that was not observed.
    internal sealed class HeldKickAttempt
    {
        //◆ The configured launch budget of every kick arranged here, so a case can compare the cut this owner
        //◆ stamped against what it was actually configured with.
        internal static readonly TimeSpan LaunchBudget = TimeSpan.FromSeconds(7);
        //◆ This arrangement's own finite bound for ending its activity, never a case's cut.
        private static readonly TimeSpan CleanupBound = TimeSpan.FromSeconds(30);
        private readonly HeldIndependentLaunch _port = new HeldIndependentLaunch();
        private readonly IWorkKick _kick;
        private readonly IKickRetirement _retirement;
        private bool _ended;

        private HeldKickAttempt()
        {
            IWorkKick kick;
            IKickRetirement retirement;
            UnitFactory.CreateKick(_port, LaunchBudget, TimeProvider.System, out kick, out retirement);
            _kick = kick;
            _retirement = retirement;
        }

        internal HeldIndependentLaunch Port { get { return _port; } }
        internal IWorkKick Kick { get { return _kick; } }
        internal IKickRetirement Retirement { get { return _retirement; } }

        //◆ Runs one case body against a fresh arrangement and ends that arrangement on every exit, an assertion
        //◆ or admission fault included. A primary failure keeps its own stack, and a cleanup failure beside it is
        //◆ surfaced together with it instead of replacing it.
        internal static void Run(Action<HeldKickAttempt> body)
        {
            var arranged = new HeldKickAttempt();
            try
            {
                body(arranged);
            }
            catch (Exception primary)
            {
                Exception cleanup = arranged.EndQuietly();
                if (cleanup != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            arranged.End();
        }

        //◆ Ends this arrangement's own lifetime in order: release the held call, retire the kick under a fresh
        //◆ cleanup cut, which is what joins the launch activity, require that the activity actually ended, and
        //◆ only then dispose the gates. A retirement that did not report Retired leaves the call's custody and
        //◆ both gates retained and says so, rather than reporting an end it did not observe.
        private void End()
        {
            if (_ended) return;
            _port.Release();
            KickRetireAnswer answer = _retirement.Retire(
                new MonotonicCut(TimeProvider.System.GetTimestamp(), CleanupBound), CancellationToken.None);
            if (answer == null)
                throw new InvalidOperationException(
                    "the arranged kick answered no retirement, so its launch activity and gates stay retained");
            if (answer.Status != KickRetireStatus.Retired)
                throw new InvalidOperationException(
                    "the arranged launch call was not observed ended, so its activity and gates stay retained: "
                    + answer.Status);
            _ended = true;
            _port.Dispose();
        }

        private Exception EndQuietly()
        {
            try
            {
                End();
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        }
    }
}
