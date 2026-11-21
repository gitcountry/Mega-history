//◆ Scope: Checks real Record tail standing, public Review and final wait under one controlled observer cut.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class IncompleteFinalWaitCooperationTest
    {
        private static readonly TimeSpan Join = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

        //◆ Scope:
        //◆   Covers:     A real incomplete read, its later readable Running state and expiry at the original cut.
        //◆   Excludes:   Writer repair itself; restoring accepted length stands in for completion or owned repair.
        [Fact]
        public void Wait_ReadsTheHealedPhysicalTail_WithoutRestartingTheOriginalCut()
        {
            CheckTail(heals: true, corrupt: false);
        }

        [Fact]
        public void Wait_ReadsTheHealedEvidenceTail_WithoutRestartingTheOriginalCut()
        {
            CheckTail(heals: true, corrupt: false, stream: RecordStream.Evidence);
        }

        [Fact]
        public void Wait_LeavesANeverHealedPhysicalTailUnresolved_AtTheOriginalCut()
        {
            CheckTail(heals: false, corrupt: false);
        }

        [Fact]
        public void Wait_RefusesADamagedCompleteFrame_WithoutArmingAPoll()
        {
            CheckTail(heals: false, corrupt: true);
        }

        private static void CheckTail(bool heals, bool corrupt, RecordStream stream = RecordStream.Commands)
        {
            using (var clock = new ObservedPollClock())
            {
                new ReadSelectionRecordCourse("wait-tail-" + stream + "-" + heals + "-" + corrupt, clock).Run(course =>
                {
                    ExecutionFactsOffer facts = course.Records();
                    Assert.Equal(RecordOpenStatus.Opened, course.Open(facts).Status);
                    FactWriteAnswer activated = facts.Commands.Activate(course.Activation(), course.Cut(),
                        CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Committed, activated.Status);
                    Assert.Equal(FactWriteStatus.Committed,
                        facts.Capture.RecordSample(course.Sample(1), course.Cut(), CancellationToken.None).Status);
                    RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                    Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                    SourceRead accepted = facts.Read.ReadSources(course.Root, course.Binding, course.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, accepted.Status);
                    ReviewReadsOffer review = course.Reviews(facts.Read);
                    ReviewAnswer healthy = review.Review.OpenReview(new OpenReviewRequest(course.Binding,
                        course.Cut()), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, healthy.Status);
                    Assert.Equal(ReadinessKind.Running, healthy.Readiness.Kind);
                    RecordPrefix prefix = stream == RecordStream.Commands ? accepted.Commands : accepted.Evidence;
                    Assert.NotNull(prefix);
                    string path = Path.Combine(course.RootPath, course.Binding.ExecutionId,
                        stream == RecordStream.Commands ? "commands.mrf" : "evidence.mrf");
                    byte[] bytes = File.ReadAllBytes(path);
                    Assert.Equal(prefix.End, bytes.LongLength);
                    if (corrupt)
                    {
                        bytes[bytes.Length - 1] ^= 1;
                        File.WriteAllBytes(path, bytes);
                    }
                    else
                    {
                        using (var append = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                        {
                            append.Write(new byte[] { 1, 2, 3 }, 0, 3);
                            append.Flush(true);
                        }
                    }

                    ReviewAnswer initial = review.Review.OpenReview(new OpenReviewRequest(course.Binding,
                        course.Cut()), CancellationToken.None);
                    Assert.Equal(corrupt ? ReviewStatus.Unavailable : ReviewStatus.Partial, initial.Status);
                    Assert.Equal(corrupt ? ReviewFault.Corrupt : ReviewFault.Incomplete, initial.Fault);
                    if (stream == RecordStream.Evidence) Assert.NotNull(initial.Overview);
                    var request = new FinalWaitRequest(ImmutableArray.Create(course.Binding), Poll + Poll, Poll);
                    using (var withdrawal = new CancellationTokenSource())
                    {
                        Task<FinalWaitAnswer> waiting = null;
                        Exception primary = null;
                        try
                        {
                            waiting = Task.Run(() => review.Wait.Wait(request, withdrawal.Token));
                            if (!corrupt)
                            {
                                ReachedArming(clock.FirstArmed, waiting);
                                if (heals)
                                {
                                    using (var repair = new FileStream(path, FileMode.Open, FileAccess.Write,
                                        FileShare.ReadWrite)) repair.SetLength(prefix.End);
                                }
                                clock.Advance(clock.Due[0]);
                                ReachedArming(clock.SecondArmed, waiting);
                                clock.Advance(clock.Due[1]);
                            }
                            Assert.True(SpinWait.SpinUntil(() => waiting.IsCompleted, Join), "the wait did not end");
                            FinalWaitAnswer answer = waiting.GetAwaiter().GetResult();
                            Assert.Equal(corrupt ? FinalWaitExit.InvalidOrReportFailure
                                : FinalWaitExit.DeadlineUnresolved, answer.Exit);
                            Assert.Equal(corrupt ? 0 : 2, clock.ArmedCount);
                            if (!corrupt)
                            {
                                Assert.Equal(Poll, clock.Due[0]);
                                Assert.Equal(Poll, clock.Due[1]);
                                Readiness latest = Assert.Single(answer.Readiness);
                                Assert.Equal(heals ? ReadinessKind.Running : ReadinessKind.Unavailable, latest.Kind);
                                if (!heals) Assert.Equal(ReadinessUnavailable.Incomplete, latest.Unavailable);
                                else Assert.Equal(bytes, File.ReadAllBytes(path));
                            }
                        }
                        catch (Exception error) { primary = error; throw; }
                        finally { WithdrawAndJoin(waiting, withdrawal, primary, clock); }
                    }
                });
            }
        }

        private static void ReachedArming(ManualResetEventSlim armed, Task<FinalWaitAnswer> waiting)
        {
            Assert.True(SpinWait.SpinUntil(() => armed.IsSet || waiting.IsCompleted, Join),
                "neither polling nor a completed wait was observed");
            if (!armed.IsSet)
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, waiting.GetAwaiter().GetResult().Exit);
            Assert.True(armed.IsSet, "the wait ended before the required poll");
        }

        //◆ Duty:
        //◆   Actor:      This case, before the course's Review retirement or physical-root cleanup.
        //◆   Do:         Withdraw and independently join the admitted wait, preserving primary and cleanup failures.
        private static void WithdrawAndJoin(Task<FinalWaitAnswer> waiting, CancellationTokenSource withdrawal,
            Exception primary, ObservedPollClock clock)
        {
            var failures = new List<Exception>();
            try { withdrawal.Cancel(); }
            catch (Exception error) { failures.Add(error); }
            if (waiting != null)
            {
                if (!SpinWait.SpinUntil(() => waiting.IsCompleted, Join))
                    failures.Add(new InvalidOperationException("the owned final wait did not join after withdrawal"));
                else if (waiting.IsFaulted)
                {
                    Exception error = waiting.Exception.InnerException;
                    if (!ReferenceEquals(error, primary)) failures.Add(error);
                }
            }
            clock.Unjoined = waiting != null && !waiting.IsCompleted;
            if (failures.Count == 0) return;
            if (primary != null) failures.Insert(0, primary);
            throw new AggregateException(failures);
        }

        //◆ Scope:        Observe the actual delay registrations; only the base fake clock fires their callbacks.
        private sealed class ObservedPollClock : FakeTimeProvider, IDisposable
        {
            internal readonly ManualResetEventSlim FirstArmed = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim SecondArmed = new ManualResetEventSlim(false);
            internal readonly TimeSpan[] Due = new TimeSpan[2];
            private int count;
            internal bool Unjoined;
            internal int ArmedCount { get { return Volatile.Read(ref count); } }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                int ordinal = Interlocked.Increment(ref count);
                if (ordinal <= 2)
                {
                    Due[ordinal - 1] = dueTime;
                    (ordinal == 1 ? FirstArmed : SecondArmed).Set();
                }
                return timer;
            }

            public void Dispose()
            {
                if (Unjoined) return;
                FirstArmed.Dispose();
                SecondArmed.Dispose();
            }
        }
    }
}
