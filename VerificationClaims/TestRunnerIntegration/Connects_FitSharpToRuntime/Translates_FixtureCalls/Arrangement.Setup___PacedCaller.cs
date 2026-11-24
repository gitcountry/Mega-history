//◆ Scope: Owns a clock-paced caller, observes timer arming and preserves test and joined-caller failures.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    internal static class PacedCallerSetup
    {
        internal sealed class Clock : FakeTimeProvider
        {
            internal readonly ManualResetEventSlim TimerCreated = new ManualResetEventSlim(false);
            internal TimeSpan Due;

            internal Clock() : base(new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero)) { }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                Due = dueTime;
                TimerCreated.Set();
                return timer;
            }
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Withdraw and join the caller after the check. Dispose its signals only after the join.
        //◆               Keep the original assertion and any caller or join failure together.
        internal static void Run(Clock clock, Action<CancellationToken> call, Action<Thread> check)
        {
            var cancellation = new CancellationTokenSource();
            Exception primary = null, caller = null, withdrawal = null;
            var asking = new Thread(() =>
            {
                try { call(cancellation.Token); }
                catch (Exception error) { caller = error; }
            }) { IsBackground = true };
            asking.Start();
            try { check(asking); }
            catch (Exception error) { primary = error; }
            try { cancellation.Cancel(); }
            catch (Exception error) { withdrawal = error; }
            if (!asking.Join(TimeSpan.FromSeconds(20)))
                caller = new InvalidOperationException("the paced caller did not join after cancellation");
            else
            {
                cancellation.Dispose();
                clock.TimerCreated.Dispose();
            }
            if (withdrawal != null)
                caller = caller == null ? withdrawal : new AggregateException(caller, withdrawal);
            if (primary != null && caller != null) throw new AggregateException(primary, caller);
            if (caller != null) ExceptionDispatchInfo.Capture(caller).Throw();
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }
}
