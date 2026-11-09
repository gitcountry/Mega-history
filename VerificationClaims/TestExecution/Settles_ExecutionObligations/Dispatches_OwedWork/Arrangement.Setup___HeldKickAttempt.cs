//◆ Scope:        Owns one arranged kick: its launch port, the kick and retirement, and the end of its launch call.
//◆ Best-known arts: explicit resource lifetime; composed primary and cleanup failures.
//◇ Minimal sufficiency: one scope ends the one activity, so the cases need no duplicated try/finally leg.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Scope:
    //◆   Owns:       Own the one arranged launch call, kick and teardown so a failing case cannot leave an unreported
    //◆               held call.
    //◆   Excludes:   Assertions about the subject.
    internal sealed class HeldKickAttempt
    {
        internal static readonly TimeSpan LaunchBudget = TimeSpan.FromSeconds(7);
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

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         End the fresh scenario on every case exit. Preserve a primary failure and its stack and report
        //◆               cleanup failure alongside it.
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

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Release the held launch, retire under a fresh cleanup cut, and require the actual call to end
        //◆               before disposing its gates. Keep both gates and report custody if retirement is unsettled.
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
