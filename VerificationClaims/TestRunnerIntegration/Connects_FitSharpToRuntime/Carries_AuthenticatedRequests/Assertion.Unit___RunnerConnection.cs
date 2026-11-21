//◆ Scope: Checks reader/dispatcher/writer startup, loss handling and joined Stop over controlled transport.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class RunnerConnectionUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written harness reply.
        //◇   Fact:       Answered (0), ID r1 and payload 5A.
        private static readonly byte[] AnsweredR1 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x01, 0x00, 0x00, 0x00, 0x5A };
        private static readonly byte[] AnsweredR2 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x32, 0x00, 0x01, 0x00, 0x00, 0x00, 0x5A };
        private static readonly byte[] AnsweredR3 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x33, 0x00, 0x01, 0x00, 0x00, 0x00, 0x5A };
        private static readonly byte[] TimedOutR1 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x01, 0x00, 0x00, 0x00, 0x7E };
        private static readonly byte[] RefusedR2 = { 0x02, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x32, 0x00, 0x00, 0x00, 0x00, 0x00 };
        private static readonly byte[] RefusedR3 = { 0x02, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x33, 0x00, 0x00, 0x00, 0x00, 0x00 };

        private static byte[] Request(char id)
        {
            return new byte[] { 0x01, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, (byte)id, 0x00, 0x03, 0x00, 0x00, 0x00, 0xAA, 0x00, 0xFF };
        }

        [Fact]
        public void ScriptedTransport_RefusesAnExpiredHold_AndReleasedHoldsKeepTheirAnswers()
        {
            var cut = new MonotonicCut(0, TimeSpan.FromSeconds(1));
            Action<ScriptedTransport>[] calls =
            {
                transport => transport.Accept("endpoint", null, "digest", cut, CancellationToken.None),
                transport => transport.Write(ImmutableArray<byte>.Empty, cut, CancellationToken.None),
                transport => transport.Close(cut, CancellationToken.None)
            };
            string[] names = { "Accept", "Write", "Close" };
            for (int at = 0; at < calls.Length; at++)
            {
                var transport = new ScriptedTransport { HoldBound = TimeSpan.Zero };
                transport.AcceptGate.Reset();
                transport.WriteGate.Reset();
                transport.CloseGate.Reset();
                TimeoutException failure = Assert.Throws<TimeoutException>(() => calls[at](transport));
                Assert.Contains(names[at], failure.Message);
                Assert.Same(failure, transport.HoldFailure);
                transport.ReleaseAll();
                calls[at](transport);
            }
        }

        [Fact]
        public void HarnessCleanup_ReportsAnUnjoinedStopWithoutReplacingThePrimaryFailure()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                var primary = new InvalidOperationException("primary case failure");
                h.Transport.CloseDefault = TransportCloseStatus.Acting;
                h.StopWait = TimeSpan.Zero;
                try
                {
                    AggregateException combined = Assert.Throws<AggregateException>(() =>
                        Run(h, owned => throw primary));
                    Assert.Contains(primary, combined.Flatten().InnerExceptions);
                    Assert.Contains(combined.Flatten().InnerExceptions,
                        error => error.Message.StartsWith("connection cleanup remains owed", StringComparison.Ordinal));
                }
                finally
                {
                    h.Transport.CloseDefault = TransportCloseStatus.Closed;
                    h.StopWait = ScriptedTransport.Watchdog;
                }
            });
        }

        [Fact]
        public void Start_DispatchesAnAdmittedRequestWithItsReceiptTimestamp_AndTheWriterWritesItsAnswerWithinItsCut()
        {
            Run(new Harness(), h =>
            {
                Assert.Equal(ConnectionStart.Started, h.Start());
                long started = h.Clock.GetTimestamp();
                h.Clock.Advance(TimeSpan.FromSeconds(3));
                long receipt = h.Clock.GetTimestamp();
                Assert.NotEqual(started, receipt);
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.Transport.AwaitWrites(1));
                Assert.Equal(AnsweredR1, h.Transport.Written[0]);
                Dispatched only = Assert.Single(h.Dispatched);
                Assert.Equal(ChannelFrameKind.Execute, only.Frame.Kind);
                Assert.Equal("r1", only.Frame.RequestId);
                Assert.Equal(new byte[] { 0xAA, 0x00, 0xFF }, only.Frame.Payload.ToArray());
                Assert.Equal(receipt, only.Receipt);
                Assert.Equal(receipt, h.Transport.WriteCuts[0].EntryTimestamp);
                Assert.Equal(Harness.ExchangeBudget, h.Transport.WriteCuts[0].Bound);
                ConnectionStop stop = h.StopWithin();
                Assert.True(stop.Joined);
                Assert.Equal(ConnectionActivity.None, stop.Acting);
                Assert.Equal(new[] { false }, h.Transport.TokenDisposedAtClose);
                Assert.True(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                Assert.Empty(h.Losses);
                Assert.True(h.StopWithin().Joined);
                Assert.Equal(1, h.Transport.CloseCalls);
                Assert.Equal(ConnectionStart.Stopped, h.Start());
            });
        }

        [Fact]
        public void Start_AnswersAlreadyStarted_ToASecondStart()
        {
            Run(new Harness(), h =>
            {
                Assert.Equal(ConnectionStart.Started, h.Start());
                Assert.Equal(ConnectionStart.AlreadyStarted, h.Start());
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Reader_ReportsTransportLossOnce_WhileTheDispatchIsStillBlocked()
        {
            Run(new Harness(), h =>
            {
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                long dispatchedAt = h.Dispatched[0].Receipt;
                h.Clock.Advance(TimeSpan.FromSeconds(2));
                long lossTime = h.Clock.GetTimestamp();
                h.Transport.QueueRead(TransportStatus.Disconnected, null);
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                Assert.False(h.DispatchReturned.IsSet);
                ConnectionLoss loss = Assert.Single(h.Losses);
                Assert.Equal(ConnectionLossKind.TransportLost, loss.Kind);
                Assert.Equal(lossTime, loss.ReceiptTimestamp);
                Assert.NotEqual(dispatchedAt, loss.ReceiptTimestamp);
                h.DispatchGate.Set();
                Assert.True(h.StopWithin().Joined);
                Assert.Single(h.Losses);
            });
        }

        [Fact]
        public void Reader_AnswersRequestsBusyWithOverBoundWithoutDispatch_AndReportsPeerOverrunWhenNoRefusalPlaceIsLeft()
        {
            Run(new Harness(), h =>
            {
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                h.Transport.WriteGate.Reset();
                h.Clock.Advance(TimeSpan.FromSeconds(1));
                long refusedAt = h.Clock.GetTimestamp();
                h.Transport.QueueRead(TransportStatus.Done, Request('2'));
                Assert.True(h.Transport.AwaitWrites(1));
                Assert.Equal(RefusedR2, h.Transport.Written[0]);
                Assert.Equal(refusedAt, h.Transport.WriteCuts[0].EntryTimestamp);
                Assert.Equal(TimeSpan.FromSeconds(5), h.Transport.WriteCuts[0].Bound);
                Assert.NotEqual(h.Dispatched[0].Receipt, refusedAt);
                h.Transport.QueueRead(TransportStatus.Done, Request('3'));
                h.Transport.QueueRead(TransportStatus.Done, Request('4'));
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ConnectionLossKind.PeerOverrun, Assert.Single(h.Losses).Kind);
                h.Transport.WriteGate.Set();
                Assert.True(h.Transport.AwaitWrites(2));
                Assert.Equal(RefusedR3, h.Transport.Written[1]);
                Assert.Single(h.Dispatched);
                h.DispatchGate.Set();
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Reader_ReportsARetireFrameAsItsLoss_WithoutDispatchingIt()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                long started = h.Clock.GetTimestamp();
                h.Clock.Advance(TimeSpan.FromSeconds(4));
                long receipt = h.Clock.GetTimestamp();
                Assert.NotEqual(started, receipt);
                h.Transport.QueueRead(TransportStatus.Done, new byte[] { 0x05, 0x01, 0x00, 0x00, 0x00, 0x71, 0x00, 0x00, 0x00, 0x00, 0x00 });
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                ConnectionLoss loss = Assert.Single(h.Losses);
                Assert.Equal(ConnectionLossKind.RetireFrame, loss.Kind);
                Assert.Equal(receipt, loss.ReceiptTimestamp);
                Assert.True(h.StopWithin().Joined);
                Assert.Empty(h.Dispatched);
            });
        }

        [Fact]
        public void Reader_ReportsTransportLost_ForAnOverBoundOrUndecodableFrame()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, new byte[] { 0x01, 0x02 });
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ConnectionLossKind.TransportLost, Assert.Single(h.Losses).Kind);
                Assert.True(h.StopWithin().Joined);
                Assert.Empty(h.Dispatched);
            });
            Run(new Harness(), h =>
            {
                h.Start();
                h.Transport.QueueRead(TransportStatus.OverBound, null);
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ConnectionLossKind.TransportLost, Assert.Single(h.Losses).Kind);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Reader_TreatsExpiredReadsAsSilence_AndKeepsReading()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                h.Transport.QueueRead(TransportStatus.Expired, null);
                h.Transport.QueueRead(TransportStatus.Expired, null);
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.Transport.AwaitWrites(1));
                Assert.Equal(AnsweredR1, h.Transport.Written[0]);
                Assert.Empty(h.Losses);
                Assert.True(h.Transport.ReadCalls >= 3);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Writer_ReportsWriteFailed_WhenAnAnswerCannotBeWritten()
        {
            Run(new Harness(), h =>
            {
                h.Transport.QueueWriteAnswer(TransportStatus.Disconnected);
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                h.Clock.Advance(TimeSpan.FromSeconds(2));
                long failure = h.Clock.GetTimestamp();
                h.DispatchGate.Set();
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                ConnectionLoss loss = Assert.Single(h.Losses);
                Assert.Equal(ConnectionLossKind.WriteFailed, loss.Kind);
                Assert.Equal(failure, loss.ReceiptTimestamp);
                Assert.NotEqual(h.Dispatched[0].Receipt, loss.ReceiptTimestamp);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Reader_ReportsTransportLost_WhenATransportReadThrows()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                h.Transport.ThrowNextRead = true;
                h.Clock.Advance(TimeSpan.FromSeconds(1));
                long thrownAt = h.Clock.GetTimestamp();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                ConnectionLoss loss = Assert.Single(h.Losses);
                Assert.Equal(ConnectionLossKind.TransportLost, loss.Kind);
                Assert.Equal(thrownAt, loss.ReceiptTimestamp);
                Assert.Empty(h.Dispatched);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Writer_ReportsWriteFailed_WhenATransportWriteThrows()
        {
            Run(new Harness(), h =>
            {
                h.Transport.ThrowNextWrite = true;
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.LossSeen.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(ConnectionLossKind.WriteFailed, Assert.Single(h.Losses).Kind);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Writer_WritesATimeoutAnswerWhileTheDispatchIsBlocked_AndTheLateDispatchAnswerIsAlreadyAnswered()
        {
            var held = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            int armed = 0;
            Action writerIdle = () =>
            {
                if (Interlocked.Exchange(ref armed, 0) == 0) return;
                held.Set();
                if (!release.Wait(ScriptedTransport.Watchdog))
                    throw new TimeoutException("the writer-idle hold was not released");
            };
            Run(new Harness(thread => thread.Start(), writerIdle), h =>
            {
                h.Release = release.Set;
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                Volatile.Write(ref armed, 1);
                h.Subject.NotifyReplyQueued();
                Assert.True(held.Wait(ScriptedTransport.Watchdog));
                var timedOut = new ChannelReply(ChannelReplyStatus.Answered, "r1", ImmutableArray.Create<byte>(0x7E));
                var timeoutCut = new MonotonicCut(h.Clock.GetTimestamp(), TimeSpan.FromSeconds(3));
                Assert.Equal(AnswerAdmission.First, h.Requests.TryAnswerFirst("r1", timedOut, timeoutCut));
                Assert.Empty(h.Transport.Written);
                release.Set();
                h.Subject.NotifyReplyQueued();
                Assert.True(h.Transport.AwaitWrites(1));
                Assert.Equal(TimedOutR1, h.Transport.Written[0]);
                Assert.Equal(TimeSpan.FromSeconds(3), h.Transport.WriteCuts[0].Bound);
                Assert.False(h.DispatchReturned.IsSet);
                h.Transport.QueueRead(TransportStatus.Done, Request('2'));
                Assert.True(h.Transport.AwaitWrites(2));
                Assert.Equal(RefusedR2, h.Transport.Written[1]);
                Assert.Single(h.Dispatched);
                h.DispatchGate.Set();
                Assert.True(h.DispatchReturned.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(AnswerAdmission.AlreadyAnswered, h.Answers[0]);
                h.DispatchReturned.Reset();
                h.Transport.QueueRead(TransportStatus.Done, Request('3'));
                Assert.True(h.Transport.AwaitWrites(3));
                Assert.Equal(AnsweredR3, h.Transport.Written[2]);
                Assert.Equal(2, h.Dispatched.Count);
                Assert.Equal("r3", h.Dispatched[1].Frame.RequestId);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Writer_IsWokenByAReplyQueuedBetweenItsEmptyLookAndItsWait_WhileTheDispatchIsHeld()
        {
            var idleOnce = new ManualResetEventSlim(false);
            Harness h = null;
            int armed = 0;
            int fired = 0;
            AnswerAdmission raced = AnswerAdmission.NoOutstanding;
            Action writerIdle = () =>
            {
                if (Volatile.Read(ref armed) == 0 || Interlocked.Exchange(ref fired, 1) != 0) return;
                var answer = new ChannelReply(ChannelReplyStatus.Answered, "r1", ImmutableArray.Create<byte>(0x7E));
                raced = h.Requests.TryAnswerFirst("r1", answer, new MonotonicCut(h.Clock.GetTimestamp(), TimeSpan.FromSeconds(3)));
                h.Subject.NotifyReplyQueued();
                idleOnce.Set();
            };
            Run(h = new Harness(thread => thread.Start(), writerIdle), _ =>
            {
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                Volatile.Write(ref armed, 1);
                h.Subject.NotifyReplyQueued();
                Assert.True(idleOnce.Wait(ScriptedTransport.Watchdog));
                Assert.Equal(AnswerAdmission.First, raced);
                Assert.True(h.Transport.AwaitWrites(1));
                Assert.Equal(TimedOutR1, h.Transport.Written[0]);
                Assert.False(h.DispatchReturned.IsSet);
                h.DispatchGate.Set();
                Assert.True(h.DispatchReturned.Wait(ScriptedTransport.Watchdog));
                h.DispatchReturned.Reset();
                h.Transport.QueueRead(TransportStatus.Done, Request('2'));
                Assert.True(h.Transport.AwaitWrites(2));
                Assert.Equal(AnsweredR2, h.Transport.Written[1]);
                Assert.True(h.StopWithin().Joined);
            });
        }

        [Fact]
        public void Start_FailsWithoutAnyRead_WhenAnActivityCannotStart_AndStopJoinsTheStartedOnes()
        {
            Run(new Harness(thread =>
            {
                if (thread.Name.EndsWith("writer", StringComparison.Ordinal)) throw new InvalidOperationException("injected writer start failure");
                thread.Start();
            }), h =>
            {
                Assert.Equal(ConnectionStart.Failed, h.Start());
                Assert.Equal(ConnectionStart.Failed, h.Start());
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                ConnectionStop stop = h.StopWithin();
                Assert.True(stop.Joined);
                Assert.Equal(0, h.Transport.ReadCalls);
                Assert.Equal(1, h.Transport.PendingReads);
                Assert.Empty(h.Dispatched);
                Assert.Equal(ConnectionStart.Stopped, h.Start());
            });
        }

        [Fact]
        public void Stop_RacingPendingSetup_ReportsSetup_AndLateSetupNeverAdmits()
        {
            var starterEntered = new ManualResetEventSlim(false);
            var starterGate = new ManualResetEventSlim(false);
            Run(new Harness(thread =>
            {
                if (thread.Name.EndsWith("writer", StringComparison.Ordinal))
                {
                    starterEntered.Set();
                    if (!starterGate.Wait(ScriptedTransport.Watchdog))
                        throw new TimeoutException("the activity-start hold was not released");
                }
                thread.Start();
            }), h =>
            {
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                ConnectionStart started = ConnectionStart.Started;
                Exception starterFailure = null;
                var failures = new List<Exception>();
                var starter = new Thread(() =>
                {
                    try { started = h.Start(); }
                    catch (Exception error) { starterFailure = error; }
                }) { IsBackground = true };
                bool callerStarted = false;
                try
                {
                    starter.Start();
                    callerStarted = true;
                    Assert.True(starterEntered.Wait(ScriptedTransport.Watchdog));
                    ConnectionStop early = h.Subject.Stop(h.Lapsed(), CancellationToken.None);
                    Assert.False(early.Joined);
                    Assert.Equal(ConnectionActivity.Setup, early.Acting);
                }
                catch (Exception error) { failures.Add(error); }
                starterGate.Set();
                if (callerStarted)
                {
                    if (!starter.Join(ScriptedTransport.Watchdog))
                        failures.Add(new TimeoutException("the arranged startup caller did not join after release"));
                    else if (starterFailure != null) failures.Add(starterFailure);
                }
                if (failures.Count != 0) throw new AggregateException("the arranged startup failed", failures);
                Assert.Equal(ConnectionStart.Stopped, started);
                Assert.True(h.StopWithin().Joined);
                Assert.Equal(0, h.Transport.ReadCalls);
                Assert.Empty(h.Dispatched);
            });
        }

        [Fact]
        public void Stop_ReportsABlockedDispatchAfterNotifyingCancellation_ThenJoinsOnceItReturns()
        {
            Run(new Harness(), h =>
            {
                h.DispatchGate.Reset();
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchEntered.Wait(ScriptedTransport.Watchdog));
                Assert.True(h.Transport.AwaitReadCalls(2));
                ConnectionStop early = h.Subject.Stop(h.Lapsed(), CancellationToken.None);
                Assert.True(h.Transport.CancellationNotified.IsSet);
                Assert.Equal(1, h.Transport.CloseCalls);
                early = h.StopUntil(ConnectionActivity.Dispatch);
                Assert.False(early.Joined);
                Assert.Equal(ConnectionActivity.Dispatch, early.Acting);
                Assert.False(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                h.DispatchGate.Set();
                Assert.True(h.StopWithin().Joined);
                Assert.True(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                Assert.Empty(h.Losses);
            });
        }

        [Fact]
        public void Stop_KeepsTheSourceUntilTransportCloseAnswersClosed()
        {
            Run(new Harness(), h =>
            {
                h.Transport.CloseDefault = TransportCloseStatus.Acting;
                h.Start();
                Assert.True(h.Transport.AwaitReadCalls(1));
                ConnectionStop stop = h.StopUntil(ConnectionActivity.Transport);
                Assert.False(stop.Joined);
                Assert.Equal(ConnectionActivity.Transport, stop.Acting);
                Assert.False(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                h.Transport.CloseDefault = TransportCloseStatus.Closed;
                Assert.True(h.StopWithin().Joined);
                Assert.True(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                Assert.DoesNotContain(true, h.Transport.TokenDisposedAtClose);
            });
        }

        [Fact]
        public void Stop_ConcurrentCallsBothJoin_AndTheSourceOutlivesEveryClose()
        {
            Run(new Harness(), h =>
            {
                h.Start();
                Assert.True(h.Transport.AwaitReadCalls(1));
                h.Transport.CloseGate.Reset();
                ConnectionStop first = null, second = null;
                Exception firstFailure = null, secondFailure = null;
                var failures = new List<Exception>();
                var a = new Thread(() =>
                {
                    try { first = h.StopWithin(); }
                    catch (Exception error) { firstFailure = error; }
                }) { IsBackground = true };
                var b = new Thread(() =>
                {
                    try { second = h.StopWithin(); }
                    catch (Exception error) { secondFailure = error; }
                }) { IsBackground = true };
                bool firstStarted = false, secondStarted = false;
                try
                {
                    a.Start();
                    firstStarted = true;
                    b.Start();
                    secondStarted = true;
                    Stopwatch waited = Stopwatch.StartNew();
                    while (h.Transport.CloseCalls < 2 && waited.Elapsed < ScriptedTransport.Watchdog) Thread.Sleep(5);
                    Assert.Equal(2, h.Transport.CloseCalls);
                    Assert.False(ScriptedTransport.IsDisposed(h.Transport.LastToken));
                }
                catch (Exception error) { failures.Add(error); }
                h.Transport.CloseGate.Set();
                if (firstStarted)
                {
                    if (!a.Join(ScriptedTransport.Watchdog))
                        failures.Add(new TimeoutException("the first arranged stop caller did not join after release"));
                    else if (firstFailure != null) failures.Add(firstFailure);
                }
                if (secondStarted)
                {
                    if (!b.Join(ScriptedTransport.Watchdog))
                        failures.Add(new TimeoutException("the second arranged stop caller did not join after release"));
                    else if (secondFailure != null) failures.Add(secondFailure);
                }
                if (failures.Count != 0) throw new AggregateException("the arranged stop callers failed", failures);
                Assert.True(first.Joined);
                Assert.True(second.Joined);
                Assert.Equal(new[] { false, false }, h.Transport.TokenDisposedAtClose);
                Assert.True(ScriptedTransport.IsDisposed(h.Transport.LastToken));
            });
        }

        [Fact]
        public void Stop_FromInsideOnRequest_ReportsItsOwnDispatchWithoutWaitingForIt()
        {
            Run(new Harness(), h =>
            {
                ConnectionStop inner = null;
                TimeSpan innerTook = TimeSpan.Zero;
                h.OnDispatch = frame =>
                {
                    Stopwatch took = Stopwatch.StartNew();
                    inner = h.StopWithin();
                    innerTook = took.Elapsed;
                };
                h.Start();
                h.Transport.QueueRead(TransportStatus.Done, Request('1'));
                Assert.True(h.DispatchReturned.Wait(ScriptedTransport.Watchdog));
                Assert.False(inner.Joined);
                Assert.Equal(ConnectionActivity.Dispatch, inner.Acting);
                Assert.True(innerTook < TimeSpan.FromSeconds(10));
                Assert.True(h.StopWithin().Joined);
            });
        }

        private sealed class Dispatched
        {
            internal Dispatched(ChannelFrame frame, long receipt)
            {
                Frame = frame;
                Receipt = receipt;
            }

            internal readonly ChannelFrame Frame;
            internal readonly long Receipt;
        }

        private static void Run(Harness harness, Action<Harness> check)
        {
            Exception primary = null;
            try { check(harness); }
            catch (Exception error) { primary = error; }
            try { harness.Dispose(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Invariant:    The controlled server queues 5A only after dispatch admission with its receipt-derived
        //◆               exchange cut. First answer wakes the writer. Cleanup releases holds and joins while preserving
        //◆               the primary failure.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Assert each case's own join.
        //◇   Because:    Dispose alone cannot witness the product stop result.
        private sealed class Harness : IDisposable
        {
            internal static readonly TimeSpan ExchangeBudget = TimeSpan.FromSeconds(7);
            private readonly object _gate = new object();
            private readonly List<Dispatched> _dispatched = new List<Dispatched>();
            private readonly List<ConnectionLoss> _losses = new List<ConnectionLoss>();
            private readonly List<AnswerAdmission> _answers = new List<AnswerAdmission>();
            internal readonly ScriptedTransport Transport = new ScriptedTransport();
            internal readonly OutstandingRequests Requests = new OutstandingRequests();
            internal readonly FakeTimeProvider Clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 21, 0, 0, TimeSpan.Zero));
            internal readonly RunnerConnection Subject;
            internal readonly ManualResetEventSlim DispatchGate = new ManualResetEventSlim(true);
            internal readonly ManualResetEventSlim DispatchEntered = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim DispatchReturned = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim LossSeen = new ManualResetEventSlim(false);
            internal Action<ChannelFrame> OnDispatch;
            internal Action Release;
            internal TimeSpan StopWait = ScriptedTransport.Watchdog;
            private Exception _holdFailure;

            internal Harness()
            {
                Subject = new RunnerConnection(Transport, Requests, 4096, Clock);
            }

            internal Harness(Action<Thread> startActivity, Action writerIdle = null)
            {
                Subject = new RunnerConnection(Transport, Requests, 4096, Clock, startActivity, writerIdle);
            }

            internal ConnectionStart Start()
            {
                return Subject.Start(OnRequest, OnLoss);
            }

            internal MonotonicCut Lapsed()
            {
                return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Bound a Stop with the watchdog token.
            //◇   Because:    The controlled clock is unmoved, so its cut cannot lapse.
            internal ConnectionStop StopWithin()
            {
                using (var watchdog = new CancellationTokenSource())
                {
                    if (StopWait == TimeSpan.Zero) watchdog.Cancel();
                    else watchdog.CancelAfter(StopWait);
                    return Subject.Stop(new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromHours(1)), watchdog.Token);
                }
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Observe repeated lapsed-cut stops under a watchdog.
            //◇   Because:    An activity that is still ending can be named ahead of the particular acting work under
            //◇               test.
            internal ConnectionStop StopUntil(ConnectionActivity acting)
            {
                ConnectionStop stop = Subject.Stop(Lapsed(), CancellationToken.None);
                Stopwatch waited = Stopwatch.StartNew();
                while (stop.Acting != acting && !stop.Joined && waited.Elapsed < ScriptedTransport.Watchdog)
                {
                    Thread.Sleep(10);
                    stop = Subject.Stop(Lapsed(), CancellationToken.None);
                }
                return stop;
            }

            internal List<Dispatched> Dispatched { get { lock (_gate) return new List<Dispatched>(_dispatched); } }

            internal List<ConnectionLoss> Losses { get { lock (_gate) return new List<ConnectionLoss>(_losses); } }

            internal List<AnswerAdmission> Answers { get { lock (_gate) return new List<AnswerAdmission>(_answers); } }

            private void OnRequest(ChannelFrame frame, long receipt)
            {
                lock (_gate) _dispatched.Add(new Dispatched(frame, receipt));
                DispatchEntered.Set();
                try
                {
                    if (!DispatchGate.Wait(ScriptedTransport.Watchdog))
                    {
                        _holdFailure = new TimeoutException("the dispatch hold was not released");
                        throw _holdFailure;
                    }
                    if (OnDispatch != null)
                    {
                        OnDispatch(frame);
                        return;
                    }
                    var reply = new ChannelReply(ChannelReplyStatus.Answered, frame.RequestId, ImmutableArray.Create<byte>(0x5A));
                    AnswerAdmission answered = Requests.TryAnswerFirst(frame.RequestId, reply, new MonotonicCut(receipt, ExchangeBudget));
                    if (answered == AnswerAdmission.First) Subject.NotifyReplyQueued();
                    lock (_gate) _answers.Add(answered);
                }
                finally
                {
                    DispatchReturned.Set();
                }
            }

            private void OnLoss(ConnectionLoss loss)
            {
                lock (_gate) _losses.Add(loss);
                LossSeen.Set();
            }

            public void Dispose()
            {
                Release?.Invoke();
                DispatchGate.Set();
                Transport.ReleaseAll();
                ConnectionStop stop = StopWithin();
                var failures = new List<Exception>();
                if (!stop.Joined || stop.Acting != ConnectionActivity.None)
                    failures.Add(new InvalidOperationException("connection cleanup remains owed: " + stop.Acting));
                if (_holdFailure != null) failures.Add(_holdFailure);
                if (Transport.HoldFailure != null) failures.Add(Transport.HoldFailure);
                if (failures.Count != 0) throw new AggregateException("connection harness cleanup failed", failures);
            }
        }
    }
}
