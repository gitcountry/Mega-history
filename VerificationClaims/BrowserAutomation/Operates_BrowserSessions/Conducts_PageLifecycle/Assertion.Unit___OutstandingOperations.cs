//◆ Scope: Check registration, start admission, cancellation delivery and join with held callbacks.
//◆ Best-known arts: deterministic rendezvous; state-transition testing.
//◇ Minimal sufficiency: One controlled clock avoids timing guesses about cancellation custody.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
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
        public void OutstandingOperations_RefusesANonAsciiExecutionIdBeforeTakingTheSlot()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            var invalid = new ExecutionBinding(Owned.Root, "exec-\u00c4", Owned.ActivationId);
            Assert.Equal(OperationRegistrationStatus.Invalid,
                operations.Register(invalid, Cut(clock, Budget), CancellationToken.None, out IOutstandingOperation bad));
            Assert.Null(bad);
            Assert.Equal(BindingStanding.Unbound, operations.ReadBinding(Owned));

            IOutstandingOperation healthy = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(OperationFinishStatus.Finished, healthy.Finish(Cut(clock, Budget), CancellationToken.None));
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
            Assert.Equal(OperationStopStatus.Foreign, operations.RequestStop(Foreign));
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
            Assert.Equal(OperationStopStatus.NothingRegistered, operations.RequestStop(Owned));
            Assert.Equal(BindingStanding.Owned, operations.ReadBinding(Owned));
            IOutstandingOperation operation;
            Assert.Equal(OperationRegistrationStatus.Closed, operations.Register(Owned, Cut(clock, Budget), CancellationToken.None, out operation));
            Assert.Null(operation);
            Assert.Equal(OperationStopStatus.Invalid, operations.RequestStop(null));
        }

        [Fact]
        public void OutstandingOperations_ClosesAdmissionAndDeliversCancellation_WhenTheStopPrecedesAnyAdmission()
        {
            var clock = new ArmedTimerClock();
            var operations = new OutstandingOperations(clock);
            IOutstandingOperation operation = Registered(operations, clock, CancellationToken.None);
            Assert.Equal(OperationStopStatus.ClosedBeforeAdmission, operations.RequestStop(Owned));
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
            Assert.Equal(OperationStopStatus.MayHaveStarted, operations.RequestStop(Owned));
            Assert.Equal(ProviderUseAdmission.Closed, operation.TryAdmitProviderUse());
            Assert.True(operation.Token.WaitHandle.WaitOne(ArmedTimerClock.Watchdog));
            Assert.Equal(OperationFinishStatus.Finished, new Background<OperationFinishStatus>(() => operation.Finish(Cut(clock, Budget), CancellationToken.None)).Result());
        }

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the provider’s callback after caller Cancel returns.
                //◇   Because:    A linked source or inline cancellation would block the caller or run the callback on
                //◇               its thread.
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

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Finish under a lapsed cut while delivery remains held.
                //◇   Because:    Disposal cannot establish the join; the delivery’s actual end must free the slot
                //◇               without another call.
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
            Assert.Equal(OperationStopStatus.MayHaveStarted, operations.RequestStop(Owned));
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

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Make the first timer fire early.
            //◇   Because:    Retire must rearm or it will lack a wake at its actual cut.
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
            Assert.Equal(OperationStopStatus.MayHaveStarted, new Background<OperationStopStatus>(() => operations.RequestStop(Owned)).Result());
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
            Assert.Equal(OperationStopStatus.ClosedBeforeAdmission, operations.RequestStop(Owned));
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
            Assert.Equal(OperationStopStatus.NothingRegistered, operations.RequestStop(Owned));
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
