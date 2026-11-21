//◆ Scope: Check frame-stream binding, start refusal and nonblocking retirement progress.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    public sealed class ScreencastFrameStreamUnitTest : IDisposable
    {
        private static readonly TimeSpan WaitBound = TimeSpan.FromSeconds(10);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly FrameIngressQueue _queue;
        private readonly ScriptedFrameDelivery _delivery;
        private readonly ScreencastFrameStream _stream;
        private readonly RecordingFrameSink _sink = new RecordingFrameSink();

        public ScreencastFrameStreamUnitTest()
        {
            _queue = new FrameIngressQueue(_clock);
            _delivery = new ScriptedFrameDelivery(_queue);
            _stream = new ScreencastFrameStream(_queue, _delivery, _clock, new FrameClockObservation(_clock));
        }

        //◆ Scope:
        //◆   Covers:     One explicit selection through protocol and queue.
        //◆   Excludes:   An actual delivery thread.
        private IngressAnswer Select()
        {
            FrameEvent due;
            TimeSpan untilDue;
            Assert.True(_queue.TryClaimDue(out due, out untilDue), "no candidate was due for selection");
            return _queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded));
        }

        public void Dispose()
        {
            Exception failure = null;
            try { _delivery.Dispose(); }
            catch (Exception cleanup) { failure = cleanup; }
            try { _sink.Dispose(); }
            catch (Exception cleanup)
            {
                failure = failure == null ? cleanup : new AggregateException("delivery and sink cleanup failed", failure, cleanup);
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void Started()
        {
            FrameControlAnswer started = _stream.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None);
            Assert.True(started.Status == FrameControlStatus.Started && started.Refusal == BrowserRefusal.None, started.Status + " " + started.Refusal);
        }

        [Fact]
        public void StartFrames_RechecksItsOriginalCutAfterReadingTheProducingClock()
        {
            using (var delivery = new ScriptedFrameDelivery(_queue))
            {
                var observation = new FrameClockObservation(_clock);
                observation.DuringRead = () => _clock.Advance(TimeSpan.FromSeconds(31));
                var stream = new ScreencastFrameStream(_queue, delivery, _clock, observation);
                var request = new StartFramesRequest(FrameSamples.Binding(), FrameSamples.Bounds(),
                    new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)));
                Assert.Equal(FrameControlStatus.Expired, stream.StartFrames(request, _sink, CancellationToken.None).Status);
                Assert.Empty(delivery.Sinks);
                Assert.Equal(FrameSubscriptionStatus.NotConfigured, stream.Read(FrameSamples.Execution).Status);
                observation.DuringRead = null;
                Assert.Equal(FrameControlStatus.Started, stream.StartFrames(new StartFramesRequest(
                    FrameSamples.Binding(), FrameSamples.Bounds(), new MonotonicCut(_clock.GetTimestamp(),
                        TimeSpan.FromSeconds(30))), _sink, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StartFrames_CarriesItsActualClockDomainToClosingCadenceWithoutChangingFirstActivity()
        {
            foreach (string domain in new[] { FrameSamples.Domain, null, "another-producing-clock" })
            {
                var clock = new FrameCadenceClock();
                var queue = new FrameIngressQueue(clock);
                using (var delivery = new ScriptedFrameDelivery(queue))
                {
                    var stream = new ScreencastFrameStream(queue, delivery, clock, new FrameClockObservation(clock, domain));
                    Assert.Equal(FrameControlStatus.Started, stream.StartFrames(new StartFramesRequest(
                        FrameSamples.Binding(), FrameSamples.Bounds(), new MonotonicCut(clock.GetTimestamp(),
                            TimeSpan.FromSeconds(10))), _sink, CancellationToken.None).Status);
                    Action selectAndTake = () =>
                    {
                        FrameEvent due;
                        TimeSpan wait;
                        Assert.True(queue.TryClaimDue(out due, out wait));
                        Assert.Equal(IngressAnswer.Accepted, queue.Admit(due, EncodedFrameSample.Decoded(due.Encoded)));
                        QueuedFrame selected;
                        Assert.True(queue.TryTake(out selected));
                    };
                    Assert.Equal(IngressAnswer.Buffered, stream.Enqueue(FrameSamples.Frame(10000000L)));
                    selectAndTake();
                    clock.AdvanceMilliseconds(40);
                    Assert.Equal(IngressAnswer.Buffered, stream.Enqueue(FrameSamples.Frame(10400000L)));
                    clock.AdvanceMilliseconds(10);
                    var retire = new RetireFramesRequest(FrameSamples.Binding(), FrameSamples.Point(10500000L));
                    Assert.Equal(FrameRetireStatus.Owed, stream.RetireFrames(retire).Status);
                    clock.AdvanceMilliseconds(200);
                    Assert.Equal(IngressAnswer.Buffered, stream.Enqueue(FrameSamples.Frame(10450000L)));
                    if (domain == FrameSamples.Domain) Assert.Empty(queue.Losses());
                    else
                    {
                        FrameLoss uncertainty = Assert.Single(queue.Losses());
                        Assert.Equal(FrameLossGroup.Cutoff, uncertainty.Group);
                        Assert.Equal(FrameLossReason.UnorderedCutoff, uncertainty.Reasons);
                        Assert.Equal(0, uncertainty.KnownCount);
                        Assert.False(uncertainty.CountComplete || uncertainty.SourceComplete);
                        Assert.Null(uncertainty.FirstSource);
                    }
                    Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime first;
                    Assert.True(stream.TryReadFirstFrameActivity(FrameSamples.Binding(), out first));
                    Assert.Equal(10000000L, first.ReceiptTick);
                    selectAndTake();
                    Assert.Equal(FrameRetireStatus.Retired, stream.RetireFrames(retire).Status);
                }
            }
        }

        private static void AssertRefused(BrowserRefusal refusal, FrameControlAnswer answer)
        {
            Assert.True(answer.Status == FrameControlStatus.Refused && answer.Refusal == refusal, answer.Status + " " + answer.Refusal);
        }

        [Fact]
        public void StartFrames_RefusesInvalidExpiredOrCancelled_WithoutBinding()
        {
            FrameBounds bounds = FrameSamples.Bounds();
            AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock), null, CancellationToken.None));
            AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock, null, bounds), _sink, CancellationToken.None));
            AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(null, FrameSamples.Execution, FrameSamples.Activation), bounds), _sink, CancellationToken.None));
            AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), new FrameBounds(0, 640, 480, TimeSpan.FromMilliseconds(100), 60)), _sink, CancellationToken.None));
            AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), new FrameBounds(64, 640, 480, TimeSpan.Zero, 60)), _sink, CancellationToken.None));

            var lapsing = new StartFramesRequest(FrameSamples.Binding(), bounds, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(5)));
            _clock.Advance(TimeSpan.FromSeconds(5));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(FrameControlStatus.Expired, _stream.StartFrames(lapsing, _sink, withdrawn.Token).Status);
                Assert.Equal(FrameControlStatus.Cancelled, _stream.StartFrames(FrameSamples.Start(_clock), _sink, withdrawn.Token).Status);
            }
            Assert.Equal(FrameSubscriptionStatus.NotConfigured, _stream.Read(FrameSamples.Execution).Status);
            Assert.Empty(_delivery.Sinks);

            Started();
            Assert.Same(_sink, Assert.Single(_delivery.Sinks));
        }

        [Fact]
        public void StartFrames_RefusesQualityOutsideTheInclusivePolicyRange_BeforeBindingOrDelivery_ThenStarts()
        {
            foreach (int quality in new[] { 0, 101 })
            {
                var bounds = new FrameBounds(64, 640, 480, TimeSpan.FromMilliseconds(100), quality);
                AssertRefused(BrowserRefusal.Invalid, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), bounds), _sink, CancellationToken.None));
                Assert.Equal(FrameSubscriptionStatus.NotConfigured, _stream.Read(FrameSamples.Execution).Status);
                Assert.Empty(_delivery.Sinks);
            }
            var accepted = new FrameBounds(64, 640, 480, TimeSpan.FromMilliseconds(100), 73);
            Assert.Equal(FrameControlStatus.Started, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), accepted), _sink, CancellationToken.None).Status);
            Assert.Same(accepted, _stream.Read(FrameSamples.Execution).Bounds);
            Assert.Equal(73, _stream.Read(FrameSamples.Execution).Bounds.JpegQuality);
            Assert.Same(_sink, Assert.Single(_delivery.Sinks));
        }

        [Fact]
        public void StartFrames_AcceptsBothInclusiveQualityBounds_AndPreservesTheExactBounds()
        {
            foreach (int quality in new[] { 1, 100 })
            {
                var queue = new FrameIngressQueue(_clock);
                using (var delivery = new ScriptedFrameDelivery(queue))
                using (var sink = new RecordingFrameSink())
                {
                    var stream = new ScreencastFrameStream(queue, delivery, _clock, new FrameClockObservation(_clock));
                    var bounds = new FrameBounds(64, 640, 480, TimeSpan.FromMilliseconds(100), quality);
                    Assert.Equal(FrameControlStatus.Started, stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), bounds), sink, CancellationToken.None).Status);
                    FrameSubscriptionReading active = stream.Read(FrameSamples.Execution);
                    Assert.Equal(FrameSubscriptionStatus.Active, active.Status);
                    Assert.Same(bounds, active.Bounds);
                    Assert.Equal(quality, active.Bounds.JpegQuality);
                    Assert.Same(sink, Assert.Single(delivery.Sinks));
                    Assert.Equal(FrameRetireStatus.Retired, stream.RetireFrames(FrameSamples.Retire(1000)).Status);
                }
            }
        }

        [Fact]
        public void StartFrames_RefusesNonAsciiBindingsBeforeDelivery_ThenAcceptsTheGeneratedBinding()
        {
            var root = new StorageRoot("root-1");
            FrameBounds bounds = FrameSamples.Bounds();
            foreach (string invalid in new[] { "exec-\u00c4", "exec-\u00e4" })
            {
                var binding = new ExecutionBinding(root, invalid, FrameSamples.Activation);
                AssertRefused(BrowserRefusal.Invalid,
                    _stream.StartFrames(FrameSamples.Start(_clock, binding, bounds), _sink, CancellationToken.None));
                Assert.Equal(FrameSubscriptionStatus.NotConfigured, _stream.Read(invalid).Status);
                Assert.Empty(_delivery.Sinks);
            }

            ExecutionBinding generated = ExecutionIdentity.BindInvocation(root, "invocation-\u00c4");
            Assert.Equal(FrameControlStatus.Started,
                _stream.StartFrames(FrameSamples.Start(_clock, generated, bounds), _sink, CancellationToken.None)
                    .Status);
            var caseVariant = new ExecutionBinding(root, generated.ExecutionId.ToUpperInvariant(),
                generated.ActivationId);
            AssertRefused(BrowserRefusal.ActiveSessionExists,
                _stream.StartFrames(FrameSamples.Start(_clock, caseVariant, bounds), _sink, CancellationToken.None));
            Assert.Same(_sink, Assert.Single(_delivery.Sinks));
        }

        [Fact]
        public void StartFrames_BindsOnce_AndReadReportsTheBinding()
        {
            Assert.Equal(FrameSubscriptionStatus.NotConfigured, _stream.Read(FrameSamples.Execution).Status);
            FrameBounds bounds = FrameSamples.Bounds();
            Assert.Equal(FrameControlStatus.Started, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), bounds), _sink, CancellationToken.None).Status);
            using (var other = new RecordingFrameSink())
            {
                AssertRefused(BrowserRefusal.Foreign, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding("root-1", "execution-2", FrameSamples.Activation), bounds), other, CancellationToken.None));
                AssertRefused(BrowserRefusal.ActiveSessionExists, _stream.StartFrames(FrameSamples.Start(_clock, FrameSamples.Binding(), bounds), other, CancellationToken.None));
            }
            Assert.Same(_sink, Assert.Single(_delivery.Sinks));

            FrameSubscriptionReading active = _stream.Read(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.Active, active.Status);
            Assert.Same(bounds, active.Bounds);
            FrameSubscriptionReading other2 = _stream.Read("execution-2");
            Assert.True(other2.Status == FrameSubscriptionStatus.OtherExecution && other2.Bounds == null, other2.Status.ToString());

            Assert.True(_stream.BeginSubscription());
            Assert.Equal(FrameRetireStatus.Owed, _stream.RetireFrames(FrameSamples.Retire(1000)).Status);
            FrameSubscriptionReading retired = _stream.Read(FrameSamples.Execution);
            Assert.True(retired.Status == FrameSubscriptionStatus.Retired && retired.Bounds == null, retired.Status.ToString());
        }

        //◆ Scope:
        //◆   Covers:     A real partial binding after a scripted Start throws. It stays inactive and retained until
        //◆               retirement, without a fabricated loss or admission mark.
        //◆   Excludes:   An observed operating-system thread start failure.
        [Fact]
        public void StartFrames_PublishesNoActiveConfiguration_WhenDeliveryStartFailsAfterBinding()
        {
            _delivery.ThrowOnStart = true;
            Assert.Throws<InvalidOperationException>(
                () => _stream.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None));
            Assert.Empty(_delivery.Sinks);

            FrameSubscriptionReading inactive = _stream.Read(FrameSamples.Execution);
            Assert.Equal(FrameSubscriptionStatus.NotConfigured, inactive.Status);
            Assert.Null(inactive.Bounds);
            Assert.Equal(FrameSubscriptionStatus.OtherExecution, _stream.Read("execution-2").Status);
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            Assert.True(_stream.BeginSubscription(), "a failed delivery start must not close subscription admission");
            _stream.EndSubscription();

            FrameRetireAnswer retired = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Owed == FrameOwedStage.None,
                retired.Status + " " + retired.Owed);
            Assert.Equal(0, retired.Delivered);
            Assert.Equal(0, retired.Discarded);
            Assert.False(retired.Losses.IsDefault);
            Assert.Empty(retired.Losses);
            Assert.Equal(FrameSubscriptionStatus.Retired, _stream.Read(FrameSamples.Execution).Status);
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void RetireFrames_AnswersRetiredBeforeStart_AndALaterStartNeverOpens()
        {
            FrameRetireAnswer retired = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Owed == FrameOwedStage.None && retired.Delivered == 0, retired.Status + " " + retired.Owed);
            Assert.False(retired.Losses.IsDefault);
            Assert.Empty(retired.Losses);

            AssertRefused(BrowserRefusal.SessionClosed, _stream.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None));
            Assert.Empty(_delivery.Sinks);
            Assert.Equal(FrameSubscriptionStatus.Retired, _stream.Read(FrameSamples.Execution).Status);
            Assert.False(_stream.BeginSubscription());
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void RetireFrames_IsOwedCallbacksWhileAReservationIsHeld_AndTheLastEndSubscriptionStopsDelivery()
        {
            Started();
            Assert.True(_stream.BeginSubscription());
            Assert.Equal(IngressAnswer.Buffered, _stream.Enqueue(FrameSamples.Frame(100)));
            Assert.Equal(1, _delivery.Wakes);
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(IngressAnswer.Accepted, _stream.Enqueue(FrameSamples.Degradation(FrameSamples.Reported(2, 40, 60), 105, null)));
            Assert.Equal(IngressAnswer.Oversize, _stream.Enqueue(FrameSamples.Frame(FrameSamples.Execution, FrameEventKind.Frame, 110, null, 65, 100, 100)));
            Assert.Equal(1, _delivery.Wakes);

            _delivery.DeliveredSoFar = 1;
            FrameRetireAnswer owed = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(owed.Status == FrameRetireStatus.Owed && owed.Owed == FrameOwedStage.Callbacks && owed.Delivered == 1 && owed.Discarded == 1, owed.Status + " " + owed.Owed);
            Assert.True(owed.Losses.IsDefault, "an Owed answer observes no summaries");
            Assert.Equal(FrameOwedStage.Callbacks, _stream.RetireFrames(FrameSamples.Retire(5000)).Owed);
            Assert.Equal(IngressAnswer.Closed, _stream.Enqueue(FrameSamples.Frame(2000)));
            Assert.Equal(0, _delivery.Stops);
            Assert.Equal(3, _delivery.Wakes);

            _delivery.StopJoined = false;
            _delivery.StopDelivered = 1;
            _stream.EndSubscription();
            Assert.Equal(1, _delivery.Stops);
            Assert.True(_queue.IsClosed);

            FrameRetireAnswer draining = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(draining.Status == FrameRetireStatus.Owed && draining.Owed == FrameOwedStage.Delivery && draining.Delivered == 1 && draining.Losses.IsDefault, draining.Status + " " + draining.Owed);

            _delivery.StopJoined = true;
            FrameRetireAnswer retired = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Owed == FrameOwedStage.None && retired.Delivered == 1 && retired.Discarded == 2, retired.Status + " " + retired.Discarded);
            Assert.Equal("Provider|Ordinary|8|2|True|1|0|2|True|40/40|60/60|105/105|105/105|0;Ingress|Ordinary|2|1|True|1|0|1|True|110/110|110/110|110/110|110/110|0;", FrameSamples.Describe(retired.Losses));
            FrameRetireAnswer again = _stream.RetireFrames(FrameSamples.Retire(7000));
            Assert.Equal(FrameSamples.Describe(retired.Losses), FrameSamples.Describe(again.Losses));
            Assert.Equal(FrameRetireStatus.Retired, again.Status);
            Assert.Equal(0, _delivery.StopsBeforeSeal);
            Assert.Equal(1, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(1, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2")).AdmittedThrough);
        }

        //◆ Scope: An announced arrival keeps retirement owed; its actual stream exit seals and stops delivery.
        [Fact]
        public void AnnouncedArrival_KeepsRetirementOwed_AndItsEndSealsWithoutAnotherRetireCall()
        {
            Started();
            _stream.BeginArrival();
            Assert.True(_stream.ReadAdmission(FrameSamples.Binding()).UnnumberedImageMayRemain);
            FrameRetireAnswer owed = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.Equal(FrameRetireStatus.Owed, owed.Status);
            Assert.Equal(FrameOwedStage.Callbacks, owed.Owed);
            Assert.False(_queue.IsClosed);
            Assert.Equal(0, _delivery.Stops);
            _stream.EndArrival();
            Assert.True(_queue.IsClosed);
            Assert.Equal(1, _delivery.Stops);
            Assert.Equal(0, _delivery.StopsBeforeSeal);
            Assert.False(_stream.ReadAdmission(FrameSamples.Binding()).UnnumberedImageMayRemain);
            Assert.Equal(FrameRetireStatus.Retired, _stream.RetireFrames(FrameSamples.Retire(1000)).Status);
        }

        [Fact]
        public void RetireFrames_IsOwedCallbacksWhileAnIngressCallbackIsHeld_AndThatCallbackStopsDeliveryWhenItLeaves()
        {
            Started();
            _delivery.HoldNextWake();
            Task<IngressAnswer> callback = Task.Run(() => _stream.Enqueue(FrameSamples.Frame(100)));
            try
            {
                Assert.True(_delivery.AwaitHeldWake(), "the ingress callback never reached its wake");
                Task<FrameRetireAnswer> retiring = Task.Run(() => _stream.RetireFrames(FrameSamples.Retire(1000)));
                Assert.True(retiring.Wait(WaitBound), "RetireFrames waited for a held callback");
                Assert.True(retiring.Result.Status == FrameRetireStatus.Owed && retiring.Result.Owed == FrameOwedStage.Callbacks, retiring.Result.Status + " " + retiring.Result.Owed);
                Assert.Equal(0, _delivery.Stops);
            }
            finally
            {
                _delivery.ReleaseWake();
            }
            Assert.True(callback.Wait(WaitBound), "the held callback never returned");
            Assert.Equal(IngressAnswer.Buffered, callback.Result);
            Assert.Equal(0, _delivery.Stops);

            FrameRetireAnswer pending = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(pending.Status == FrameRetireStatus.Owed && pending.Owed == FrameOwedStage.Delivery,
                "a pending selection with no provider work left is owed at the delivery stage: " + pending.Status + " " + pending.Owed);
            Assert.Equal(IngressAnswer.Accepted, Select());
            Assert.Equal(FrameRetireStatus.Retired, _stream.RetireFrames(FrameSamples.Retire(1000)).Status);
            Assert.Equal(1, _delivery.Stops);
            Assert.Equal(0, _delivery.StopsBeforeSeal);
            Assert.Equal(1, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
        }

        [Fact]
        public void StartFrames_AdmitsNothing_WhenDeliveryRefusesToStart()
        {
            _delivery.StartAnswer = FrameDeliveryStart.Stopped;
            AssertRefused(BrowserRefusal.SessionClosed, _stream.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None));
            Assert.True(_stream.BeginSubscription());
            Assert.Equal(IngressAnswer.NotStarted, _stream.Enqueue(FrameSamples.Frame(100)));
            _stream.EndSubscription();
            Assert.Equal(0, _delivery.Wakes);
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            FrameRetireAnswer retired = _stream.RetireFrames(FrameSamples.Retire(1000));
            Assert.True(retired.Status == FrameRetireStatus.Retired && retired.Delivered == 0 && retired.Discarded == 1 && retired.Losses.IsEmpty, retired.Status + " " + retired.Discarded);
            Assert.Equal(0, _stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);

            var queue = new FrameIngressQueue(_clock);
            using (var delivery = new ScriptedFrameDelivery(queue))
            {
                delivery.StartAnswer = FrameDeliveryStart.AlreadyStarted;
                var stream = new ScreencastFrameStream(queue, delivery, _clock, new FrameClockObservation(_clock));
                AssertRefused(BrowserRefusal.ActiveSessionExists, stream.StartFrames(FrameSamples.Start(_clock), _sink, CancellationToken.None));
                Assert.Equal(IngressAnswer.NotStarted, stream.Enqueue(FrameSamples.Frame(100)));
                Assert.Equal(0, stream.ReadAdmission(FrameSamples.Binding()).AdmittedThrough);
            }
        }

        [Fact]
        public void RetireFrames_RefusesAnotherBindingWithoutLatching_AndAcceptsTheBoundIdInAnyLetterCase()
        {
            Started();
            ExecutionBinding upper = FrameSamples.Binding("root-1", "EXECUTION-1", FrameSamples.Activation);
            AssertRefused(BrowserRefusal.ActiveSessionExists, _stream.StartFrames(FrameSamples.Start(_clock, upper, FrameSamples.Bounds()), _sink, CancellationToken.None));
            Assert.Throws<ArgumentException>(() => _stream.RetireFrames(new RetireFramesRequest(FrameSamples.Binding("root-1", FrameSamples.Execution, "activation-2"), FrameSamples.Point(1000))));
            Assert.Throws<ArgumentException>(() => _stream.RetireFrames(new RetireFramesRequest(FrameSamples.Binding("root-1", "execution-2", FrameSamples.Activation), FrameSamples.Point(1000))));
            Assert.Equal(FrameSubscriptionStatus.Active, _stream.Read(FrameSamples.Execution).Status);
            Assert.True(_stream.BeginSubscription(), "a refused retirement must latch nothing");
            _stream.EndSubscription();
            Assert.Equal(0, _delivery.Stops);

            FrameRetireAnswer retired = _stream.RetireFrames(new RetireFramesRequest(upper, FrameSamples.Point(1000)));
            Assert.Equal(FrameRetireStatus.Retired, retired.Status);
            Assert.Equal(FrameSubscriptionStatus.Retired, _stream.Read(FrameSamples.Execution).Status);
        }
    }
}
