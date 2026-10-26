// ◆ Unit cases for OutstandingOperations: registration, start admission, owned cancellation delivery and its join, on
//   the controlled clock with test-owned held callbacks.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class OutstandingOperationsUnitTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);
        private static readonly ExecutionBinding Owned = new ExecutionBinding(new StorageRoot("root-1"), "exec-1", "activation-1");
        private static readonly ExecutionBinding Foreign = new ExecutionBinding(new StorageRoot("root-1"), "exec-2", "activation-1");

        private static MonotonicCut Cut(ArmedTimerClock clock, TimeSpan bound)
        {
            return new MonotonicCut(clock.GetTimestamp(), bound);
        }

        private static IOutstandingOperation Registered(OutstandingOperations operations, ArmedTimerClock clock, CancellationToken caller)
        {
            IOutstandingOperation operation;
            Assert.Equal(OperationRegistrationStatus.Registered, operations.Register(Owned, Cut(clock, Budget), caller, out operation));
            Assert.NotNull(operation);
            return operation;
        }

        [Fact]
        public void OutstandingOperations_FreesItsOneSlotOnlyAfterFinish_WhenTheUseIsHealthy()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation first = Registered(operations, clock, CancellationToken.None);
            Assert.False(first.Token.IsCancellationRequested);
            Assert.Equal(ProviderUseAdmission.Admitted, first.TryAdmitProviderUse());
            IOutstandingOperation refused;
            Assert.Equal(OperationRegistrationStatus.Busy, operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out refused));
            Assert.Null(refused);
            Assert.Equal(OperationFinishStatus.Finished, first.Finish(Cut(clock, Budget), CancellationToken.None));
            Assert.Equal(ProviderUseAdmission.Closed, first.TryAdmitProviderUse());
            IOutstandingOperation second = Registered(operations, clock, CancellationToken.None);
            Assert.NotSame(first, second);
            Assert.Equal(OperationFinishStatus.Finished, second.Finish(Cut(clock, Budget), CancellationToken.None));
            int outstanding;
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, Budget), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
        }

        [Fact]
        public void OutstandingOperations_PublishesNoCapability_WhenTheCallerWithdrewOrTheCutLapsed()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var withdrawn = new CancellationTokenSource();
            withdrawn.Cancel();
            IOutstandingOperation operation;
            Assert.Equal(OperationRegistrationStatus.Cancelled, operations.Register(Owned, Cut(clock, Budget), withdrawn.Token, out operation));
            Assert.Null(operation);
            Assert.Equal(OperationRegistrationStatus.Expired, operations.Register(Owned, Cut(clock, TimeSpan.Zero), CancellationToken.None, out operation));
            Assert.Null(operation);
            Assert.Equal(OperationRegistrationStatus.Expired, operations.Register(Owned, Cut(clock, TimeSpan.Zero), withdrawn.Token, out operation));
            Assert.Equal(OperationRegistrationStatus.Invalid, operations.Register(null, Cut(clock, Budget), CancellationToken.None, out operation));
            Assert.Null(operation);
            Registered(operations, clock, CancellationToken.None);
        }

        [Fact]
        public void OutstandingOperations_RefusesAForeignBinding_WithoutChangingTheOwnedOne()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            Assert.Equal(BindingStanding.Unbound, operations.ReadBinding(Owned));
            IOutstandingOperation first = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(OperationFinishStatus.Finished, first.Finish(Cut(clock, Budget), CancellationToken.None));
            IOutstandingOperation foreign;
            Assert.Equal(OperationRegistrationStatus.Foreign, operations.Register(Foreign, Cut(clock, Budget), CancellationToken.None, out foreign));
            Assert.Null(foreign);
            Assert.Equal(OperationStopRequest.Foreign, operations.RequestStop(Foreign));
            Assert.Throws<ArgumentException>(() => { int count; operations.Retire(Foreign, Cut(clock, Budget), CancellationToken.None, out count); });
            Assert.Equal(BindingStanding.Foreign, operations.ReadBinding(Foreign));
            var sameIgnoringCase = new ExecutionBinding(new StorageRoot("root-1"), "EXEC-1", "activation-1");
            Assert.Equal(BindingStanding.Owned, operations.ReadBinding(sameIgnoringCase));
            IOutstandingOperation later;
            Assert.Equal(OperationRegistrationStatus.Registered, operations.Register(sameIgnoringCase, Cut(clock, Budget), CancellationToken.None, out later));
            Assert.Equal(ProviderUseAdmission.Admitted, later.TryAdmitProviderUse());
        }

        [Fact]
        public void OutstandingOperations_RefusesLaterRegistration_WhenAStopLatchedClosureFirst()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            Assert.Equal(OperationStopRequest.NothingRegistered, operations.RequestStop(Owned));
            Assert.Equal(BindingStanding.Owned, operations.ReadBinding(Owned));
            IOutstandingOperation operation;
            Assert.Equal(OperationRegistrationStatus.Closed, operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out operation));
            Assert.Null(operation);
            Assert.Equal(OperationStopRequest.Invalid, operations.RequestStop(null));
        }

        [Fact]
        public void OutstandingOperations_ClosesAdmissionAndDeliversCancellation_WhenTheStopPrecedesAnyAdmission()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(OperationStopRequest.ClosedBeforeAdmission, operations.RequestStop(Owned));
            Assert.Equal(ProviderUseAdmission.Closed, operation.TryAdmitProviderUse());
            Assert.True(operation.Token.WaitHandle.WaitOne(ArmedTimerClock.Watchdog));
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
            int outstanding;
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, Budget), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
        }

        [Fact]
        public void OutstandingOperations_AnswersMayHaveStarted_WhenAProviderUseWasAdmittedBeforeTheStop()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            Assert.Equal(OperationStopRequest.MayHaveStarted, operations.RequestStop(Owned));
            Assert.Equal(ProviderUseAdmission.Closed, operation.TryAdmitProviderUse());
            Assert.True(operation.Token.WaitHandle.WaitOne(ArmedTimerClock.Watchdog));
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
        }

        // [Constraint] discriminates a linked source or inline Cancel: the caller's Cancel must return while the
        //   provider's token callback is still held, and that callback runs on another thread.
        [Fact]
        public void OutstandingOperations_DeliversCancelOffTheCallersThread_WhenTheCallerWithdraws()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var caller = new CancellationTokenSource();
            IOutstandingOperation operation = Registered(operations, clock, caller.Token);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            var providerCallback = new Hold();
            operation.Token.Register(() => providerCallback.Enter(CancellationToken.None, false));
            int cancellingThread = 0;
            var cancel = new Background<bool>(() =>
            {
                cancellingThread = Thread.CurrentThread.ManagedThreadId;
                caller.Cancel();
                return true;
            });
            providerCallback.AwaitEntered();
            Assert.True(cancel.Result());
            Assert.NotEqual(cancellingThread, providerCallback.EnteredOn);
            Assert.Equal(ProviderUseAdmission.Cancelled, operation.TryAdmitProviderUse());
            Assert.Equal(OperationFinishStatus.Expired, operation.Finish(Cut(clock, TimeSpan.Zero), CancellationToken.None));
            providerCallback.Release();
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
        }

        // [Constraint] discriminates disposal-as-join: Finish under a lapsed cut answers Expired and the slot stays
        //   owed while the delivery is held; the delivery's own end then frees it with no further Finish or Retire.
        [Fact]
        public void OutstandingOperations_KeepsTheSlotOwedUntilTheHeldDeliveryEnds_ThenItsEndFreesIt()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var caller = new CancellationTokenSource();
            IOutstandingOperation operation = Registered(operations, clock, caller.Token);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            var providerCallback = new Hold();
            operation.Token.Register(() => providerCallback.Enter(CancellationToken.None, false));
            Assert.True(new Background<bool>(() => { caller.Cancel(); return true; }).Result());
            providerCallback.AwaitEntered();
            Assert.Equal(OperationFinishStatus.Expired, operation.Finish(Cut(clock, TimeSpan.Zero), CancellationToken.None));
            IOutstandingOperation replacement;
            Assert.Equal(OperationRegistrationStatus.Busy, operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out replacement));
            providerCallback.Release();
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            OperationRegistrationStatus next;
            while ((next = operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out replacement)) == OperationRegistrationStatus.Busy && DateTime.UtcNow < deadline) Thread.Sleep(5);
            Assert.Equal(OperationRegistrationStatus.Registered, next);
            Assert.False(replacement.Token.IsCancellationRequested);
        }

        [Fact]
        public void OutstandingOperations_JoinsADeliveryWhoseProviderCallbackThrew()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            operation.Token.Register(() => { throw new InvalidOperationException("provider cancellation callback failed"); });
            Assert.Equal(OperationStopRequest.MayHaveStarted, operations.RequestStop(Owned));
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
            int outstanding;
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, Budget), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
        }

        [Fact]
        public void OutstandingOperations_AwaitsTheWholePollIntervalOnTheReceivedClock()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            var waiting = new Background<bool>(() => { operation.AwaitNextPoll(interval); return true; });
            clock.AwaitArmed(interval, 1);
            clock.Advance(interval);
            Assert.True(waiting.Result());
        }

        // [Constraint] F1 regression: a wake that fires early on the received clock is followed by a re-arm for the
        //   rest of the interval (observed as that arming), and the wait still ends at the interval, not before.
        [Fact]
        public void OutstandingOperations_ReArmsAPollWait_WhenItsWakeFiresEarly()
        {
            var clock = new ArmedTimerClock(TimeSpan.FromMilliseconds(1));
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            TimeSpan interval = TimeSpan.FromMilliseconds(100);
            var waiting = new Background<bool>(() => { operation.AwaitNextPoll(interval); return true; });
            clock.AwaitArmed(interval, 1);
            clock.Advance(TimeSpan.FromMilliseconds(99));
            clock.AwaitArmed(TimeSpan.FromMilliseconds(1), 1);
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.True(waiting.Result());
        }

        // [Constraint] F1 regression for Retire: an early wake re-arms for the cut's remainder, and Retire answers
        //   Expired with the acting use at the cut instead of waiting with nothing left to wake it.
        [Fact]
        public void OutstandingOperations_ReArmsARetireWait_WhenItsWakeFiresEarly()
        {
            var clock = new ArmedTimerClock(TimeSpan.FromMilliseconds(1));
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            TimeSpan bound = TimeSpan.FromSeconds(1);
            int outstanding = -1;
            var retire = new Background<BrowserRetireStatus>(() => operations.Retire(Owned, Cut(clock, bound), CancellationToken.None, out outstanding));
            clock.AwaitArmed(bound, 1);
            clock.Advance(TimeSpan.FromMilliseconds(999));
            clock.AwaitArmed(TimeSpan.FromMilliseconds(1), 1);
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(BrowserRetireStatus.Expired, retire.Result());
            Assert.Equal(1, outstanding);
        }

        // [Constraint] F1 regression for Finish: while its delivery is held, an early wake re-arms and Finish answers
        //   Expired at its cut, keeping the tail owed.
        [Fact]
        public void OutstandingOperations_ReArmsAFinishWait_WhenItsWakeFiresEarly()
        {
            var clock = new ArmedTimerClock(TimeSpan.FromMilliseconds(1));
            var operations = new OutstandingOperations(clock);
            var caller = new CancellationTokenSource();
            IOutstandingOperation operation = Registered(operations, clock, caller.Token);
            var providerCallback = new Hold();
            operation.Token.Register(() => providerCallback.Enter(CancellationToken.None, false));
            Assert.True(new Background<bool>(() => { caller.Cancel(); return true; }).Result());
            providerCallback.AwaitEntered();
            TimeSpan bound = TimeSpan.FromSeconds(1);
            var finish = new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, bound), CancellationToken.None));
            clock.AwaitArmed(bound, 1);
            clock.Advance(TimeSpan.FromMilliseconds(999));
            clock.AwaitArmed(TimeSpan.FromMilliseconds(1), 1);
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(OperationFinishStatus.Expired, finish.Result());
            providerCallback.Release();
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
        }

        // [Constraint] a stop arriving while the caller's delivery is held inside a provider callback returns at
        //   once without a second delivery, and the held tail stays owed until it ends.
        [Fact]
        public void OutstandingOperations_ReturnsAStopAtOnce_WhileTheDeliveryIsHeld()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var caller = new CancellationTokenSource();
            IOutstandingOperation operation = Registered(operations, clock, caller.Token);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            var providerCallback = new Hold();
            int deliveries = 0;
            operation.Token.Register(() =>
            {
                Interlocked.Increment(ref deliveries);
                providerCallback.Enter(CancellationToken.None, false);
            });
            Assert.True(new Background<bool>(() => { caller.Cancel(); return true; }).Result());
            providerCallback.AwaitEntered();
            Assert.Equal(OperationStopRequest.MayHaveStarted, new Background<OperationStopRequest>(() => operations.RequestStop(Owned)).Result());
            int outstanding;
            Assert.Equal(BrowserRetireStatus.Expired, operations.Retire(Owned, Cut(clock, TimeSpan.Zero), CancellationToken.None, out outstanding));
            Assert.Equal(1, outstanding);
            providerCallback.Release();
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
            Assert.Equal(1, Volatile.Read(ref deliveries));
        }

        [Fact]
        public void OutstandingOperations_EndsAPollWaitAtOnce_WhenAStopClosesTheRegistration()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            TimeSpan interval = TimeSpan.FromSeconds(10);
            var waiting = new Background<bool>(() => { operation.AwaitNextPoll(interval); return true; });
            clock.AwaitArmed(interval, 1);
            Assert.Equal(OperationStopRequest.ClosedBeforeAdmission, operations.RequestStop(Owned));
            Assert.True(waiting.Result());
            Assert.Equal(ProviderUseAdmission.Closed, operation.TryAdmitProviderUse());
        }

        [Fact]
        public void OutstandingOperations_RetiresRepeatedly_WhenNothingWasRegistered()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            int outstanding;
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, Budget), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, TimeSpan.Zero), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
            IOutstandingOperation operation;
            Assert.Equal(OperationRegistrationStatus.Closed, operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out operation));
            Assert.Equal(OperationStopRequest.NothingRegistered, operations.RequestStop(Owned));
        }

        [Fact]
        public void OutstandingOperations_NeverLetsAnOldCapabilityAdmitOrCancelItsReplacement()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var firstCaller = new CancellationTokenSource();
            IOutstandingOperation first = Registered(operations, clock, firstCaller.Token);
            Assert.Equal(OperationFinishStatus.Finished, first.Finish(Cut(clock, Budget), CancellationToken.None));
            IOutstandingOperation second = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(ProviderUseAdmission.Closed, first.TryAdmitProviderUse());
            firstCaller.Cancel();
            Assert.Equal(OperationFinishStatus.Finished, first.Finish(Cut(clock, Budget), CancellationToken.None));
            Assert.False(second.Token.IsCancellationRequested);
            Assert.Equal(ProviderUseAdmission.Admitted, second.TryAdmitProviderUse());
        }

        [Fact]
        public void OutstandingOperations_RetireAnswersExpiredWithTheActingUse_ThenRetiredAfterItsFinish()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(ProviderUseAdmission.Admitted, operation.TryAdmitProviderUse());
            TimeSpan bound = TimeSpan.FromSeconds(1);
            int outstanding = -1;
            var retire = new Background<BrowserRetireStatus>(() => operations.Retire(Owned, Cut(clock, bound), CancellationToken.None, out outstanding));
            clock.AwaitArmed(bound, 1);
            Assert.True(operation.Token.WaitHandle.WaitOne(ArmedTimerClock.Watchdog));
            Assert.False(retire.Finished);
            clock.Advance(bound);
            Assert.Equal(BrowserRetireStatus.Expired, retire.Result());
            Assert.Equal(1, outstanding);
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
            Assert.Equal(BrowserRetireStatus.Retired, operations.Retire(Owned, Cut(clock, Budget), CancellationToken.None, out outstanding));
            Assert.Equal(0, outstanding);
        }
    }
}
