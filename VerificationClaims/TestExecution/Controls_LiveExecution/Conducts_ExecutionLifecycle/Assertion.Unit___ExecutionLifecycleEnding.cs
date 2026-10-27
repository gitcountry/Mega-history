// ◆ Cases for ExecutionLifecycle's endings: the Stop order before any wait, the normal end frozen at its receipt,
//   the deadline course (D1 to D4) against End and a line in progress, loss ordering, refused line facts and runner
//   loss, each with its healthy twin, over scripted collaborators and the WakeClock.
using System;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Unit scope as ExecutionLifecycleStartupUnitTest: a substitute's answer is only a contract-valid
    //   stand-in, and "before any wait" is the journal order of the step-2 requests against the first call that may
    //   wait (RetireBrowser) or a held store call.
    public sealed class ExecutionLifecycleEndingUnitTest
    {
        [Fact]
        public void End_KeepsTheKnownExitedMember_ThroughAnUncertainRecordRetry()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                var member = new ProcessRef(7002, new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.FromHours(2)),
                    new OwnedScope(rig.Binding.ExecutionId, OwnedScopeKind.Execution));
                BrowserLoss source = rig.Browser.Publish(BrowserLossKind.MemberExited,
                    new SessionRef(rig.Binding.ExecutionId, "session-1", 3), participant: member);
                rig.Record.Fail("loss:1", LifecycleStatus.Unavailable);

                Assert.Equal(EndStatus.Owed, rig.End().Status);
                rig.Wake();
                Assert.Equal(EndStatus.TerminalReported, rig.End().Status);

                LifecycleRequest[] retries = rig.Record.LifecycleRequests.Where(request => request.Fact.Identity == "loss:1").ToArray();
                Assert.Equal(2, retries.Length);
                Assert.Same(retries[0].Fact, retries[1].Fact);
                LifecycleFact stored = rig.Record.Fact("loss:1");
                Assert.Equal(member.Pid, stored.Participant.Pid);
                Assert.Equal(member.StartTime, stored.Participant.StartTime);
                Assert.Equal(member.StartTime.Offset, stored.Participant.StartTime.Offset);
                Assert.Equal("BrowserMember", stored.Participant.Role);
                Assert.Same(source.Received, stored.Observed);
                Assert.False(stored.Source.SourceKnown);
                Assert.Equal(Disposition.Unavailable, stored.Source.UtcDisposition);
                Assert.Equal(3, stored.Session.Occurrence);
                Assert.Equal(TerminalOutcome.Succeeded, rig.Record.Terminal.Outcome);
            }
        }

        private static readonly string[] StopOrder = { "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned" };

        // [Constraint] The healthy normal end: the receipt is End's first act, every stop is requested before the
        //   first call that may wait and before any record write, the NormalEnd fact carries the receipt itself (its
        //   tick in the held domain, UTC Unavailable), the timer is retired, and the terminal is reported; a repeated
        //   End records nothing again.
        [Fact]
        public void End_BeforeTheLapse_RequestsEveryStopFirst_AndFreezesNormalEndAtItsReceipt()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Clock.Advance(TimeSpan.FromSeconds(30));
                long receipt = rig.Clock.GetTimestamp();
                int mark = rig.Journal.Mark();

                EndAnswer end = rig.End();
                string[] calls = rig.Journal.Since(mark);
                EndAnswer again = rig.End();

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(TerminalOutcome.Succeeded, end.Terminal.Outcome);
                Assert.True(end.ReleaseOwed);
                Assert.Equal(StopOrder, new[] { calls[0], calls[1], calls[2], calls[3] });
                AssertOrder(calls, "RetireOwned", "SettleOwed", "ReadBoundary", "RecordLifecycle:normal-end", "RetireCapture");
                LifecycleFact normalEnd = rig.Record.Fact(LifecycleTranslation.NormalEndIdentity);
                Assert.Equal(ObservedDuration.ToPersistedUnits(receipt, rig.Clock.TimestampFrequency), normalEnd.Observed.ReceiptTick);
                Assert.Equal(LifecycleRig.Domain, normalEnd.Observed.ClockDomain);
                Assert.Equal(Disposition.Unavailable, normalEnd.Observed.UtcDisposition);
                Assert.Equal(OwnClosureScope.Execution, normalEnd.ClosureScope);
                Assert.Same(normalEnd.Observed, rig.Capture.StopRequests[0].Cutoff);
                RetireCaptureRequest retired = Assert.Single(rig.Capture.RetireRequests);
                Assert.Equal(TerminalOutcome.Succeeded, retired.Terminal.Outcome);
                Assert.Null(retired.TerminalClass);
                Assert.Same(normalEnd.Observed, retired.SourceCutoff);
                Assert.Equal(1, rig.Clock.Timer(0).Disposals);
                Assert.Equal(EndStatus.TerminalReported, again.Status);
                Assert.Equal(1, rig.Journal.Count("RecordLifecycle:normal-end"));
            }
        }

        // [Constraint] A32: a store call acting under the attempt slot (Execute entry's loss record) does not delay
        //   End's receipt or its stop requests; End answers Owed (TerminalOwed) and records nothing; when the store
        //   call returns, the line is refused, its holder schedules the ending, and the wake-up records NormalEnd
        //   after that loss. The healthy twin is the case above.
        [Fact]
        public void End_WhileAStoreCallHoldsTheSlot_RequestsEveryStopWithoutIt_ThenOwedProgressRecordsTheNormalEnd()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                Hold store = rig.Record.HoldFact("loss:1", rig.NewHold("store"));
                LineAnswer line = null;
                CaseThread entry = rig.Start(() => line = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(store.AwaitEntered());
                int mark = rig.Journal.Mark();

                EndAnswer owed = rig.Watched(() => rig.End());
                string[] whileHeld = rig.Journal.Since(mark);
                store.Release();
                Assert.True(entry.Join(LifecycleRig.Watchdog));
                rig.Wake();
                EndAnswer reported = rig.End();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.TerminalOwed, owed.Blockers);
                Assert.Equal(StopOrder, whileHeld);
                Assert.Equal(LineStatus.Terminal, line.Status);
                Assert.Equal(TerminalPersistence.Unconfirmed, line.Persistence);
                Assert.Empty(rig.Lines.Contexts);
                Assert.True(rig.Record.FactIndex("loss:1") < rig.Record.FactIndex(LifecycleTranslation.NormalEndIdentity));
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
            }
        }

        // [Constraint] A34: the same held store call does not delay D1 to D3 either: the timer's callback requests
        //   every stop and answers the outstanding Execute's timeout (Unconfirmed), and D4 is owed until the store
        //   call returns; the wake-up then records the Deadline before the intervention fact.
        [Fact]
        public void Deadline_WhileAStoreCallHoldsTheSlot_RunsD1ToD3WithoutIt_AndD4AfterItReturns()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                Hold store = rig.Record.HoldFact("loss:1", rig.NewHold("store"));
                CaseThread entry = rig.Start(() => rig.Run.Execute(rig.Line("line-7"), CancellationToken.None));
                Assert.True(store.AwaitEntered());
                int mark = rig.Journal.Mark();

                rig.Lapse();
                string[] whileHeld = rig.Journal.Since(mark);
                store.Release();
                Assert.True(entry.Join(LifecycleRig.Watchdog));
                rig.Wake();

                Assert.Equal(new[] { "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned", "AnswerTimeout" }, whileHeld);
                ScriptStopRequest notice = Assert.Single(rig.Stop.Requests);
                Assert.Equal("line-7", notice.RequestId);
                Assert.Equal(TerminalPersistence.Unconfirmed, notice.Notice.Persistence);
                Assert.Equal(StopStanding.Observed, notice.Notice.Stop);
                Assert.True(rig.Record.FactIndex(LifecycleTranslation.DeadlineIdentity) < rig.Record.FactIndex(LifecycleTranslation.InterventionIdentity));
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.InterventionIdentity).Effect);
                Assert.Equal(TerminalOutcome.Failed, rig.Record.Terminal.Outcome);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, rig.Record.Terminal.Basis.FactId);
                Assert.Equal(EndStatus.TerminalReported, rig.End().Status);
            }
        }

        // [Constraint] Held collaborators: with the slot held, StopCaptureSources answering Owed and End's own cut
        //   already lapsed and its token withdrawn, End still makes every stop request (none is skipped or waits on
        //   the held store call); after release a later attempt re-drives the source stop to Stopped with the same
        //   frozen cutoff and asks no Retired retirement again.
        [Fact]
        public void End_WithHeldCollaboratorsALapsedCutAndAWithdrawnToken_SkipsNoStopRequest_AndALaterAttemptReadsStopped()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                Hold store = rig.Record.HoldFact("loss:1", rig.NewHold("store"));
                CaseThread entry = rig.Start(() => rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(store.AwaitEntered());
                rig.Capture.QueueStop(CaptureStopStatus.Owed);
                var withdrawn = new CancellationTokenSource();
                withdrawn.Cancel();
                var lapsed = new EndRequest(rig.Binding, "end-1", new MonotonicCut(rig.Clock.GetTimestamp(), TimeSpan.Zero));
                int mark = rig.Journal.Mark();

                EndAnswer owed = rig.Watched(() => rig.Run.End(lapsed, withdrawn.Token));
                string[] whileHeld = rig.Journal.Since(mark);
                store.Release();
                Assert.True(entry.Join(LifecycleRig.Watchdog));
                rig.Wake();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(StopOrder, whileHeld);
                Assert.True(rig.Browser.RetireTokensCancelled[0]);
                StopCaptureSourcesRequest[] stops = rig.Capture.StopRequests;
                Assert.Equal(2, stops.Length);
                Assert.Same(stops[0].Cutoff, stops[1].Cutoff);
                Assert.Equal(1, rig.Journal.Count("RetireBrowser"));
                Assert.Equal(1, rig.Journal.Count("RetireOwned"));
                Assert.NotNull(rig.Record.Fact(LifecycleTranslation.NormalEndIdentity));
            }
        }

        // [Constraint] End received before the lapse with ReadBoundary Unavailable and the history slow: Ending at
        //   the receipt, the timer retired, End Owed (TerminalOwed); a lapse afterwards elects nothing; recovery
        //   records the loss received before the receipt, then NormalEnd still observed at the receipt, never a
        //   Deadline. The twin (readable and fast) is the first case above.
        [Fact]
        public void End_WithTheBoundaryUnreadableAndHistorySlow_KeepsTheReceipt_AndLaterRecordsTheLossThenNormalEnd()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                BrowserLoss before = rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Clock.Advance(TimeSpan.FromSeconds(1));
                long receipt = rig.Clock.GetTimestamp();
                rig.Browser.QueueReadFailure(BoundaryReadingStatus.Unavailable);
                rig.Record.Fail(LifecycleTranslation.NormalEndIdentity, LifecycleStatus.Unavailable);

                EndAnswer owed = rig.End();
                int disposals = rig.Clock.Timer(0).Disposals;
                rig.Lapse();
                rig.Wake();
                EndAnswer reported = rig.End();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed }, owed.Blockers);
                Assert.Equal(1, disposals);
                Assert.Empty(rig.Stop.Requests);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.True(rig.Record.FactIndex("loss:1") < rig.Record.FactIndex(LifecycleTranslation.NormalEndIdentity));
                Assert.Same(before.Received, rig.Record.Fact("loss:1").Observed);
                Assert.Equal(ObservedDuration.ToPersistedUnits(receipt, rig.Clock.TimestampFrequency), rig.Record.Fact(LifecycleTranslation.NormalEndIdentity).Observed.ReceiptTick);
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
                Assert.Equal(TerminalOutcome.Succeeded, reported.Terminal.Outcome);
            }
        }

        // [Constraint] End received after the lapse while the timer callback is late is no normal end: End enters
        //   D1 itself (one timeout notice), records the Deadline and reports Failed; the late callback then does
        //   nothing. Twin: an End one tick before the lapse is the normal end, and the callback after it does
        //   nothing either.
        [Fact]
        public void End_AfterTheLapseWithALateCallback_EntersTheDeadlineCourse_WhileOneTickEarlierIsTheNormalEnd()
        {
            using (var late = new LifecycleRig())
            using (var early = new LifecycleRig())
            {
                late.Admit();
                early.Admit();
                late.Clock.Advance(LifecycleRig.Duration);
                early.Clock.Advance(LifecycleRig.Duration - TimeSpan.FromTicks(1));

                EndAnswer failed = late.End();
                late.Clock.Timer(0).Fire();
                EndAnswer normal = early.End();
                early.Clock.Advance(TimeSpan.FromTicks(1));
                early.Clock.Timer(0).Fire();

                Assert.Equal(EndStatus.TerminalReported, failed.Status);
                Assert.Equal(TerminalOutcome.Failed, failed.Terminal.Outcome);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, failed.Terminal.Basis.FactId);
                Assert.Null(late.Record.Fact(LifecycleTranslation.NormalEndIdentity));
                Assert.Single(late.Stop.Requests);
                Assert.Equal(1, late.Journal.Count("RecordLifecycle:deadline"));
                Assert.Equal(EndStatus.TerminalReported, normal.Status);
                Assert.Equal(TerminalOutcome.Succeeded, normal.Terminal.Outcome);
                Assert.Empty(early.Stop.Requests);
                Assert.Null(early.Record.Fact(LifecycleTranslation.DeadlineIdentity));
            }
        }

        // [Constraint] The deadline with a line in progress whose provider must stop: D1 to D3 and D4 run without
        //   waiting for it (the loss the course reads while it runs has Command null), RetireCapture waits for its
        //   return, and its late facts are settled before capture retires with the Deadline basis. Twin: with no
        //   line in progress, capture retires in the D4 attempt itself.
        [Fact]
        public void Deadline_WithALineInProgress_StopsWithoutWaitingForIt_AndRetiresCaptureOnlyAfterItReturns()
        {
            using (var rig = new LifecycleRig())
            using (var idle = new LifecycleRig())
            {
                rig.Admit();
                idle.Admit();
                Hold provider = rig.NewHold("provider");
                rig.Lines.RunHold = provider;
                CaseThread line = rig.Start(() => rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(provider.AwaitEntered());
                rig.Browser.Publish(BrowserLossKind.ControlDisconnected, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Lines.Attribute(1, new CommandReference("exec-" + LifecycleRig.Invocation, "admission-1", 1));

                rig.Lapse();
                int retiresWhileRunning = rig.Capture.RetireRequests.Length;
                LifecycleFact unknownCleanup = rig.Record.Fact(LifecycleTranslation.CleanupIdentity(1));
                int settlesWhileRunning = rig.Journal.Count("SettleOwed");
                provider.Release();
                Assert.True(line.Join(LifecycleRig.Watchdog));
                rig.Wake();
                idle.Lapse();

                Assert.Equal(0, retiresWhileRunning);
                Assert.NotNull(rig.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.Null(rig.Record.Fact("loss:1").Command);
                Assert.Equal("line-1", Assert.Single(rig.Stop.Requests).RequestId);
                Assert.Equal(ObservedEffect.Unknown, unknownCleanup.Effect);
                Assert.Equal(1, settlesWhileRunning);
                AssertOrder(rig.Journal.Calls(), "RunReturned", "SettleOwed", "RetireCapture");
                RetireCaptureRequest retired = Assert.Single(rig.Capture.RetireRequests);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, retired.Terminal.Basis.FactId);
                Assert.Equal(TriggerClass.ExecutionTimeout, retired.TerminalClass);
                Assert.Same(rig.Record.Fact(LifecycleTranslation.DeadlineIdentity).Observed, retired.SourceCutoff);
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.CleanupIdentity(2)).Effect);
                Assert.Single(idle.Capture.RetireRequests);
                Assert.Equal(ObservedEffect.Observed, idle.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
            }
        }

        // [Constraint] D2: a line still running when the original deadline elects the terminal is answered with its own
        //   status and message (never Terminal), carrying the deadline's durable terminal with Stop. Twins: an owner
        //   answer that carries the terminal its own command elected is returned whole; a line returning after End
        //   began the ending, with no durable terminal yet, keeps its status with Stop and Unconfirmed and no snapshot.
        [Fact]
        public void LineRunningAtTheDeadline_AnswersItsOwnResult_CarryingTheDeadlineTerminal_NeverAsTerminal()
        {
            using (var rig = new LifecycleRig())
            using (var elected = new LifecycleRig())
            using (var ending = new LifecycleRig())
            {
                rig.Admit();
                elected.Admit();
                ending.Admit();
                LineAnswer own = null;
                LineAnswer whole = null;
                LineAnswer unconfirmed = null;
                Hold first = rig.NewHold("provider");
                Hold second = elected.NewHold("provider");
                Hold third = ending.NewHold("provider");
                rig.Lines.RunHold = first;
                elected.Lines.RunHold = second;
                ending.Lines.RunHold = third;
                CaseThread line = rig.Start(() => own = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                CaseThread electing = elected.Start(() => whole = elected.Run.Execute(elected.Line("line-1"), CancellationToken.None));
                CaseThread late = ending.Start(() => unconfirmed = ending.Run.Execute(ending.Line("line-1"), CancellationToken.None));
                Assert.True(first.AwaitEntered());
                Assert.True(second.AwaitEntered());
                Assert.True(third.AwaitEntered());

                rig.Lapse();
                elected.Lapse();
                EndAnswer endOwed = ending.End();
                var electedAnswer = new LineAnswer(LineStatus.Terminal, "elected", ContinuationKind.Stop, elected.Record.Terminal, TerminalPersistence.Durable);
                elected.Lines.Answer = electedAnswer;
                first.Release();
                second.Release();
                third.Release();
                Assert.True(line.Join(LifecycleRig.Watchdog));
                Assert.True(electing.Join(LifecycleRig.Watchdog));
                Assert.True(late.Join(LifecycleRig.Watchdog));

                Assert.Equal(LineStatus.Passed, own.Status);
                Assert.Equal("passed", own.Message);
                Assert.Equal(ContinuationKind.Stop, own.Continuation);
                Assert.Equal(TerminalPersistence.Durable, own.Persistence);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, own.Terminal.Basis.FactId);
                Assert.Equal(rig.Record.Terminal.Identity, own.Terminal.Identity);
                Assert.Same(electedAnswer, whole);
                Assert.Equal(EndStatus.Owed, endOwed.Status);
                Assert.Equal(LineStatus.Passed, unconfirmed.Status);
                Assert.Equal(ContinuationKind.Stop, unconfirmed.Continuation);
                Assert.Null(unconfirmed.Terminal);
                Assert.Equal(TerminalPersistence.Unconfirmed, unconfirmed.Persistence);
            }
        }

        // [Constraint] End while a line is still in progress: the stops are requested at the receipt without waiting
        //   for the line, End answers Owed (TerminalOwed), and NormalEnd and RetireCapture follow only that line's
        //   return and its settlement. The twin with no line in progress is the first case above.
        [Fact]
        public void End_WithALineInProgress_RequestsTheStopsAtOnce_AndRecordsNormalEndOnlyAfterTheLineReturns()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                Hold provider = rig.NewHold("provider");
                rig.Lines.RunHold = provider;
                CaseThread line = rig.Start(() => rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(provider.AwaitEntered());
                int mark = rig.Journal.Mark();

                EndAnswer owed = rig.Watched(() => rig.End());
                string[] whileRunning = rig.Journal.Since(mark);
                provider.Release();
                Assert.True(line.Join(LifecycleRig.Watchdog));
                rig.Wake();
                EndAnswer reported = rig.End();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed }, owed.Blockers);
                Assert.True(CallJournal.InOrder(whileRunning, StopOrder), string.Join(", ", whileRunning));
                Assert.DoesNotContain("RecordLifecycle:normal-end", whileRunning);
                Assert.DoesNotContain("RetireCapture", whileRunning);
                AssertOrder(rig.Journal.Calls(), "RunReturned", "SettleOwed", "RecordLifecycle:normal-end", "RetireCapture");
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
            }
        }

        // [Constraint] A returned line whose result write failed leaves its result owed in the line unit, never in
        //   LineInProgress: End's terminal step runs SettleOwed itself (Owed: TerminalOwed and LineFactsOwed, nothing
        //   recorded), and once it answers None records the loss and then NormalEnd. Twin: settled at once, as the
        //   first case.
        [Fact]
        public void End_WithAReturnedLinesResultOwed_SettlesItItself_BeforeTheLossAndNormalEnd()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Lines.QueueSettle(OwedLineFacts.Owed);

                EndAnswer owed = rig.End();
                int settled = rig.Journal.Mark();
                rig.Wake();
                string[] recovery = rig.Journal.Since(settled);

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactsOwed }, owed.Blockers);
                Assert.False(rig.Lines.Running);
                AssertOrder(recovery, "SettleOwed", "RecordLifecycle:loss:1", "RecordLifecycle:normal-end");
                Assert.Equal(EndStatus.TerminalReported, rig.End().Status);
            }
        }

        // [Constraint] Losses by receipt: one received before End's receipt is recorded before NormalEnd; the exits
        //   the ending's own RetireBrowser caused are received after it and append after the terminal, each with its
        //   exact session. Twin: with no loss only NormalEnd is recorded.
        [Fact]
        public void Losses_ReceivedBeforeTheReceiptPrecedeNormalEnd_AndTheEndingsOwnExitsAppendAfterIt()
        {
            using (var rig = new LifecycleRig())
            using (var quiet = new LifecycleRig())
            {
                rig.Admit();
                quiet.Admit();
                var ended = new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1);
                rig.Browser.Publish(BrowserLossKind.MemberExited, ended);
                rig.Clock.Advance(TimeSpan.FromSeconds(1));
                rig.Browser.OnFirstRetire = () =>
                {
                    rig.Clock.Advance(TimeSpan.FromTicks(1));
                    rig.Browser.Publish(BrowserLossKind.MemberExited, ended);
                };

                rig.End();
                quiet.End();

                int first = rig.Record.FactIndex("loss:1");
                int normalEnd = rig.Record.FactIndex(LifecycleTranslation.NormalEndIdentity);
                int own = rig.Record.FactIndex("loss:2");
                Assert.True(first < normalEnd && normalEnd < own);
                Assert.Equal(LifecycleTranslation.NormalEndIdentity, rig.Record.Terminal.Basis.FactId);
                Assert.Equal("session-1", rig.Record.Fact("loss:2").Session.SessionId);
                Assert.Equal(1, rig.Record.Fact("loss:2").Session.Occurrence);
                Assert.DoesNotContain(quiet.Record.Facts, fact => fact.Kind == LifecycleFactKind.BoundaryObservation);
                Assert.NotNull(quiet.Record.Fact(LifecycleTranslation.NormalEndIdentity));
            }
        }

        // [Constraint] A permanently refused owed line result: no NormalEnd and no other terminal, even after the
        //   lapse; End and AwaitRelease report LineFactRefused; physical retirement still reaches Retired; host
        //   retirement stays Owed. Twin: a Participant-only refusal does not hold NormalEnd (the case below).
        [Fact]
        public void RefusedLineResult_KeepsNormalEndUnrecorded_AndReportsLineFactRefused_WhileTheBrowserStillRetires()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Lines.SettleDefault = OwedLineFacts.Refused;
                rig.Browser.QueueRetire(BrowserRetireStatus.Owed);

                EndAnswer end = rig.End();
                rig.Lapse();
                rig.Wake();
                ReleaseAnswer release = rig.AwaitRelease("terminal-1");

                Assert.Equal(EndStatus.Owed, end.Status);
                Assert.Contains(ReleaseBlocker.LineFactRefused, end.Blockers);
                Assert.Contains(ReleaseBlocker.TerminalOwed, end.Blockers);
                Assert.Null(rig.Record.Terminal);
                Assert.Empty(rig.Record.LifecycleRequests);
                Assert.Empty(rig.Stop.Requests);
                Assert.Equal(2, rig.Journal.Count("RetireBrowser"));
                Assert.Equal(ReleaseStatus.Owed, release.Status);
                Assert.Contains(ReleaseBlocker.LineFactRefused, release.Blockers);
                Assert.Empty(rig.Authority.ReleaseRequests);
                Assert.Equal(RunRetireStatus.Owed, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] Root's ending ruling: after a real pre-lapse End, a permanently refused result never becomes a
        //   deadline terminal. That End froze the winning receipt and retired the timer, so after the lapse neither a
        //   wake-up nor a repeated End elects anything: no Deadline fact, no timeout notice, the source cutoff stays
        //   End's receipt, and TerminalOwed with LineFactRefused hold recording close, handoff and release.
        [Fact]
        public void RealEnd_ThenARefusedResult_NeverElectsTheDeadline_AndKeepsTheHold()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Lines.SettleDefault = OwedLineFacts.Refused;
                long receipt = rig.Clock.GetTimestamp();

                EndAnswer first = rig.End();
                rig.Lapse();
                rig.Wake();
                EndAnswer again = rig.End();
                ReleaseAnswer release = rig.AwaitRelease("terminal-1");

                Assert.Equal(EndStatus.Owed, first.Status);
                Assert.Equal(EndStatus.Owed, again.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused }, again.Blockers);
                Assert.Null(rig.Record.Terminal);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.Empty(rig.Stop.Requests);
                Assert.Equal(ObservedDuration.ToPersistedUnits(receipt, rig.Clock.TimestampFrequency), rig.Capture.StopRequests[0].Cutoff.ReceiptTick);
                Assert.Empty(rig.Record.CloseRequests);
                Assert.Empty(rig.Obligations.HandoffRequests);
                Assert.Empty(rig.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Owed, release.Status);
                Assert.Contains(ReleaseBlocker.LineFactRefused, release.Blockers);
            }
        }

        // [Constraint] Root's no-terminal capture course: after a real End whose result is refused for good (no line in
        //   progress, SettleOwed attempted), capture is physically retired with Terminal null (not established, never
        //   success), no TerminalClass and End's frozen receipt as the source cutoff, while TerminalOwed and
        //   LineFactRefused still hold recording close, handoff and release. Twin: a transient Owed retires nothing.
        [Fact]
        public void RefusedResult_WithNoTerminal_RetiresCapturePhysically_AndReleaseStaysHeld()
        {
            using (var refused = new LifecycleRig())
            using (var owed = new LifecycleRig())
            {
                refused.Admit();
                owed.Admit();
                refused.Run.Execute(refused.Line("line-1"), CancellationToken.None);
                owed.Run.Execute(owed.Line("line-1"), CancellationToken.None);
                refused.Lines.SettleDefault = OwedLineFacts.Refused;
                owed.Lines.SettleDefault = OwedLineFacts.Owed;
                long receipt = refused.Clock.GetTimestamp();

                EndAnswer end = refused.End();
                ReleaseAnswer held = refused.AwaitRelease("terminal-1");
                owed.End();
                owed.Wake();

                RetireCaptureRequest retired = Assert.Single(refused.Capture.RetireRequests);
                Assert.Null(retired.Terminal);
                Assert.Null(retired.TerminalClass);
                Assert.Equal(ObservedDuration.ToPersistedUnits(receipt, refused.Clock.TimestampFrequency), retired.SourceCutoff.ReceiptTick);
                Assert.Same(refused.Capture.StopRequests[0].Cutoff, retired.SourceCutoff);
                Assert.Null(refused.Record.Terminal);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused }, end.Blockers);
                Assert.Equal(ReleaseStatus.Owed, held.Status);
                Assert.Empty(refused.Record.CloseRequests);
                Assert.Empty(refused.Obligations.HandoffRequests);
                Assert.Empty(refused.Authority.ReleaseRequests);
                Assert.Empty(owed.Capture.RetireRequests);
            }
        }

        // [Constraint] The no-terminal course's other answers. While RetireCapture answers Owed, End and AwaitRelease
        //   report CaptureOwed beside TerminalOwed and LineFactRefused and each attempt asks again with Terminal still
        //   null; once it answers Retired only CaptureOwed drops, and release stays held throughout. Twin: a stale
        //   grant (StaleAuthority) fences the host as anywhere in the ending: End and AwaitRelease answer Refused,
        //   nothing more is written, and only the stale grant is released, so no next-test release follows.
        [Fact]
        public void NoTerminalRetirement_OwedOrStale_KeepsReleaseHeld_ReportingCaptureOwed()
        {
            using (var owed = new LifecycleRig())
            using (var stale = new LifecycleRig())
            {
                owed.Admit();
                stale.Admit();
                owed.Run.Execute(owed.Line("line-1"), CancellationToken.None);
                stale.Run.Execute(stale.Line("line-1"), CancellationToken.None);
                owed.Lines.SettleDefault = OwedLineFacts.Refused;
                stale.Lines.SettleDefault = OwedLineFacts.Refused;
                var notYet = new RetireCaptureAnswer(RetireCaptureStatus.Owed, CaptureOwedStage.Frames, 0, 0, 0, 0, 0, 0, true);
                owed.Capture.QueueRetire(notYet, notYet);
                stale.Capture.QueueRetire(new RetireCaptureAnswer(RetireCaptureStatus.StaleAuthority, CaptureOwedStage.None, 0, 0, 0, 0, 0, 0, false));

                EndAnswer ended = owed.End();
                ReleaseAnswer whileOwed = owed.AwaitRelease("terminal-1");
                owed.Wake();
                ReleaseAnswer afterRetired = owed.AwaitRelease("terminal-1");
                EndAnswer fenced = stale.End();
                ReleaseAnswer staleRelease = stale.AwaitRelease("terminal-1");

                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused, ReleaseBlocker.CaptureOwed }, ended.Blockers);
                Assert.Equal(ReleaseStatus.Owed, whileOwed.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused, ReleaseBlocker.CaptureOwed }, whileOwed.Blockers);
                Assert.Equal(ReleaseStatus.Owed, afterRetired.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactRefused }, afterRetired.Blockers);
                Assert.Equal(3, owed.Capture.RetireRequests.Length);
                Assert.All(owed.Capture.RetireRequests, request => Assert.Null(request.Terminal));
                Assert.Empty(owed.Authority.ReleaseRequests);
                Assert.Empty(owed.Record.CloseRequests);
                Assert.Equal(EndStatus.Refused, fenced.Status);
                Assert.Equal(ReleaseStatus.Refused, staleRelease.Status);
                Assert.Null(Assert.Single(stale.Capture.RetireRequests).Terminal);
                Assert.Empty(stale.Record.LifecycleRequests);
                Assert.Empty(stale.Record.CloseRequests);
                Assert.Empty(stale.Obligations.HandoffRequests);
                Assert.Single(stale.Authority.ReleaseRequests);
            }
        }

        // [Constraint] The line owner's Participant-only refusal (OwedLineFacts.RefusedParticipantOnly) is never read
        //   as None: Execute is refused with no loss recorded and no line run. At the normal end it holds no terminal
        //   election: the loss received before the receipt and then NormalEnd are recorded, capture is retired and
        //   Cleanup recorded and the TerminalDelivery fact recorded (it does not depend on line facts), while the
        //   close step's own settlement check holds close, handoff and release (LineFactRefused). Twin: a refused
        //   result holds NormalEnd itself (the case above).
        [Fact]
        public void ParticipantOnlyRefusal_RefusesNewWork_LetsTheNormalEndElect_AndHoldsCloseHandoffAndRelease()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Lines.SettleDefault = OwedLineFacts.RefusedParticipantOnly;
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));

                LineAnswer refused = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                int recordsAtEntry = rig.Record.LifecycleRequests.Length;
                EndAnswer end = rig.End();
                ReleaseAnswer held = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Single(rig.Lines.Contexts);
                Assert.Equal(0, recordsAtEntry);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.True(rig.Record.FactIndex("loss:1") < rig.Record.FactIndex(LifecycleTranslation.NormalEndIdentity));
                Assert.Single(rig.Capture.RetireRequests);
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                Assert.Equal(TerminalDeliveryStanding.Delivered, rig.Record.Fact(LifecycleTranslation.DeliveryIdentity).Delivery);
                Assert.Empty(rig.Record.CloseRequests);
                Assert.Empty(rig.Obligations.HandoffRequests);
                Assert.Empty(rig.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Owed, held.Status);
                Assert.Equal(new[] { ReleaseBlocker.LineFactRefused }, held.Blockers);
            }
        }

        // [Constraint] Runner loss while Admitting: latched at once (Recorded), it closes line admission and runs the
        //   Stop order's step 2 from the latch's own observation; the run ends by its deadline, whose terminal is
        //   the deadline's, and delivery becomes Undeliverable with that observation, so release needs no
        //   AwaitRelease. Twin: without the loss, delivery stays owed until AwaitRelease (the release cases).
        [Fact]
        public void RunnerLoss_WhileAdmitting_StopsFromTheLatch_AndTheDeadlineElectsLater_WithDeliveryUndeliverable()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                ObservationTime observed = rig.Observed();
                var loss = new BoundaryObservationRequest(LifecycleRig.Invocation, null, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, LifecycleRig.Runner(), observed);
                int mark = rig.Journal.Mark();

                ObservationAnswer recorded = rig.Run.ObserveBoundary(loss, CancellationToken.None);
                string[] latched = rig.Journal.Since(mark);
                LineAnswer refused = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                int factsBeforeLapse = rig.Record.LifecycleRequests.Length;
                rig.Lapse();

                Assert.Equal(ObservationAnswer.Recorded, recorded);
                Assert.Equal(StopOrder, latched);
                Assert.Same(observed, rig.Capture.StopRequests[0].Cutoff);
                Assert.Equal(TimeSpan.Zero, rig.Browser.RetireRequests[0].Cut.Bound);
                Assert.Equal(TimeSpan.Zero, rig.Processes.Requests[0].Cut.Bound);
                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Empty(rig.Lines.Contexts);
                Assert.Equal(0, factsBeforeLapse);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, rig.Record.Terminal.Basis.FactId);
                LifecycleFact delivery = rig.Record.Fact(LifecycleTranslation.DeliveryIdentity);
                Assert.Equal(TerminalDeliveryStanding.Undeliverable, delivery.Delivery);
                Assert.Same(observed, delivery.Observed);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(RunRetireStatus.Retired, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] One latch per host: a duplicate report is Recorded without a second stop, another
        //   invocation's report and any other observation are Ignored.
        [Fact]
        public void RunnerLoss_Duplicate_IsRecordedOnce_AndAnotherInvocationOrObservationIsIgnored()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                ObservationTime observed = rig.Observed();

                ObservationAnswer other = rig.Run.ObserveBoundary(new BoundaryObservationRequest("invocation-9", null, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, null, observed), CancellationToken.None);
                ObservationAnswer host = rig.Run.ObserveBoundary(new BoundaryObservationRequest(LifecycleRig.Invocation, null, BoundaryKind.RuntimeHost, BoundaryObservationKind.Disconnected, null, observed), CancellationToken.None);
                ObservationAnswer first = rig.Run.ObserveBoundary(new BoundaryObservationRequest(null, rig.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, null, observed), CancellationToken.None);
                ObservationAnswer duplicate = rig.Run.ObserveBoundary(new BoundaryObservationRequest(LifecycleRig.Invocation, rig.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, null, observed), CancellationToken.None);

                Assert.Equal(ObservationAnswer.Ignored, other);
                Assert.Equal(ObservationAnswer.Ignored, host);
                Assert.Equal(ObservationAnswer.Recorded, first);
                Assert.Equal(ObservationAnswer.Recorded, duplicate);
                Assert.Single(rig.Capture.StopRequests);
                Assert.Empty(rig.Record.LifecycleRequests);
            }
        }

        // [Constraint] The runner-loss report needs no slot: while Execute's entry holds it in a store call, the
        //   report is latched at once (Recorded) and every stop is requested on the reporting thread; the held entry
        //   then admits no line.
        [Fact]
        public void RunnerLoss_WhileAStoreCallHoldsTheSlot_IsLatchedAndStopsAtOnce_AndTheEntryAdmitsNoLine()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                Hold store = rig.Record.HoldFact("loss:1", rig.NewHold("store"));
                LineAnswer line = null;
                CaseThread entry = rig.Start(() => line = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(store.AwaitEntered());
                var loss = new BoundaryObservationRequest(LifecycleRig.Invocation, rig.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, null, rig.Observed());
                int mark = rig.Journal.Mark();

                ObservationAnswer recorded = rig.Watched(() => rig.Run.ObserveBoundary(loss, CancellationToken.None));
                string[] whileHeld = rig.Journal.Since(mark);
                store.Release();
                Assert.True(entry.Join(LifecycleRig.Watchdog));

                Assert.Equal(ObservationAnswer.Recorded, recorded);
                Assert.Equal(StopOrder, whileHeld);
                Assert.Equal(LineStatus.Refused, line.Status);
                Assert.Empty(rig.Lines.Contexts);
            }
        }

        // [Constraint] Runner loss in Ending: the latch alone changes delivery. It is answered Recorded with no record
        //   write on the reporting thread; a wake-up then records Undeliverable from the latch and the course reaches
        //   release with no AwaitRelease.
        [Fact]
        public void RunnerLoss_AfterTheNormalEnd_RecordsUndeliverable_AndReleasesWithoutAwaitRelease()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                ObservationTime observed = rig.Observed();
                int mark = rig.Journal.Mark();

                ObservationAnswer recorded = rig.Run.ObserveBoundary(new BoundaryObservationRequest(LifecycleRig.Invocation, rig.Binding, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, null, observed), CancellationToken.None);
                string[] onTheReportingThread = rig.Journal.Since(mark);
                rig.Wake();

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(ObservationAnswer.Recorded, recorded);
                Assert.Empty(onTheReportingThread);
                LifecycleFact delivery = rig.Record.Fact(LifecycleTranslation.DeliveryIdentity);
                Assert.Equal(TerminalDeliveryStanding.Undeliverable, delivery.Delivery);
                Assert.Same(observed, delivery.Observed);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Single(rig.Obligations.Kicks);
            }
        }

        // [Constraint] D4 decides the intervention fact only from D2's own Intervene answer: while the timer's
        //   callback is still inside Intervene, an End's attempt records the Deadline terminal but no intervention
        //   fact (writers owed); the callback's own attempt then records it from that answer.
        [Fact]
        public void D4_WhileTheCallbacksInterveneIsUnanswered_RecordsOnlyTheDeadline_AndTheCallbackRecordsTheIntervention()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                Hold intervene = rig.NewHold("intervene");
                rig.Browser.InterveneHold = intervene;
                CaseThread callback = rig.Start(() => rig.Lapse());
                Assert.True(intervene.AwaitEntered());

                EndAnswer end = rig.Watched(() => rig.End());
                LifecycleFact whileUnanswered = rig.Record.Fact(LifecycleTranslation.InterventionIdentity);
                intervene.Release();
                Assert.True(callback.Join(LifecycleRig.Watchdog));

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, end.Terminal.Basis.FactId);
                Assert.Null(whileUnanswered);
                Assert.True(rig.Record.FactIndex(LifecycleTranslation.DeadlineIdentity) < rig.Record.FactIndex(LifecycleTranslation.InterventionIdentity));
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.InterventionIdentity).Effect);
            }
        }

        // [Constraint] Root's window ruling 3: once the Deadline terminal is durable, no line is in progress and step 2
        //   has run SettleOwed, a definitive refusal does not gate RetireCapture (actual basis, class and the lapse
        //   cutoff), the Cleanup fact or the TerminalDelivery fact; the close step's own settlement check then holds
        //   recording close, handoff and release on LineFactRefused. Twin: a transient Owed retires no capture, keeping
        //   the frozen endpoints and joins.
        [Fact]
        public void RefusedLineFact_AfterADurableDeadline_StillRetiresCapture_AndHoldsCloseHandoffAndRelease()
        {
            using (var refused = new LifecycleRig())
            using (var owed = new LifecycleRig())
            {
                refused.Admit();
                owed.Admit();
                refused.Run.Execute(refused.Line("line-1"), CancellationToken.None);
                owed.Run.Execute(owed.Line("line-1"), CancellationToken.None);
                refused.Lines.SettleDefault = OwedLineFacts.Refused;
                owed.Lines.SettleDefault = OwedLineFacts.Owed;

                refused.Lapse();
                owed.Lapse();
                refused.Wake();
                owed.Wake();
                ReleaseAnswer held = refused.AwaitRelease("terminal-1");

                RetireCaptureRequest retired = Assert.Single(refused.Capture.RetireRequests);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, retired.Terminal.Basis.FactId);
                Assert.Equal(TriggerClass.ExecutionTimeout, retired.TerminalClass);
                Assert.Same(refused.Record.Fact(LifecycleTranslation.DeadlineIdentity).Observed, retired.SourceCutoff);
                Assert.Equal(ObservedEffect.Observed, refused.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                Assert.Equal(TerminalDeliveryStanding.Delivered, refused.Record.Fact(LifecycleTranslation.DeliveryIdentity).Delivery);
                Assert.Empty(refused.Record.CloseRequests);
                Assert.Empty(refused.Obligations.HandoffRequests);
                Assert.Empty(refused.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Owed, held.Status);
                Assert.Equal(new[] { ReleaseBlocker.LineFactRefused }, held.Blockers);
                Assert.NotNull(owed.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.Empty(owed.Capture.RetireRequests);
                Assert.Empty(owed.Authority.ReleaseRequests);
            }
        }

        // [Constraint] A collaborator throwing inside an ending attempt leaves that step owed with its frozen fact
        //   (End answers Owed, nothing escapes the caller) and the next wake-up records it; a throwing Intervene in the
        //   deadline callback skips only itself: every other stop, the timeout notice (Stop Unknown) and D4 follow.
        [Fact]
        public void CollaboratorExceptions_LeaveTheStepOwed_AndSkipOnlyTheThrowingStopRequest()
        {
            using (var ending = new LifecycleRig())
            using (var deadline = new LifecycleRig())
            {
                ending.Admit();
                deadline.Admit();
                ending.Record.ThrowOnce(LifecycleTranslation.NormalEndIdentity);
                deadline.Browser.InterveneThrows = true;

                EndAnswer owed = ending.End();
                ending.Wake();
                EndAnswer reported = ending.End();
                deadline.Lapse();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
                LifecycleRequest[] sends = Array.FindAll(ending.Record.LifecycleRequests, request => request.Fact.Identity == LifecycleTranslation.NormalEndIdentity);
                Assert.Equal(2, sends.Length);
                Assert.Same(sends[0].Fact, sends[1].Fact);
                AssertOrder(deadline.Journal.Calls(), "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned", "AnswerTimeout", "RecordLifecycle:deadline");
                Assert.Equal(StopStanding.Unknown, Assert.Single(deadline.Stop.Requests).Notice.Stop);
                Assert.Equal(ObservedEffect.Unknown, deadline.Record.Fact(LifecycleTranslation.InterventionIdentity).Effect);
                Assert.NotNull(deadline.Record.Fact(LifecycleTranslation.DeadlineIdentity));
            }
        }

        // [Constraint] An Intervene that throws in D2 establishes neither a request nor an answer, so the timeout
        //   notice says Unknown and D4 records the Intervention fact with an Unknown effect at the lapse, after the
        //   Deadline.
        //   Twin: Intervene's NothingOutstanding claims only Requested in the notice and records no Intervention fact.
        [Fact]
        public void Deadline_WhenInterveneThrows_NoticesUnknown_AndRecordsAnUnknownIntervention()
        {
            using (var thrown = new LifecycleRig())
            using (var nothing = new LifecycleRig())
            {
                thrown.Admit();
                nothing.Admit();
                thrown.Browser.InterveneThrows = true;
                nothing.Browser.InterveneStatus = BrowserInterveneStatus.NothingOutstanding;

                thrown.Lapse();
                nothing.Lapse();

                Assert.Equal(StopStanding.Unknown, Assert.Single(thrown.Stop.Requests).Notice.Stop);
                LifecycleFact intervention = thrown.Record.Fact(LifecycleTranslation.InterventionIdentity);
                LifecycleFact lapse = thrown.Record.Fact(LifecycleTranslation.DeadlineIdentity);
                Assert.Equal(ObservedEffect.Unknown, intervention.Effect);
                Assert.Equal(lapse.Observed.ReceiptTick, intervention.Observed.ReceiptTick);
                Assert.True(thrown.Record.FactIndex(LifecycleTranslation.DeadlineIdentity) < thrown.Record.FactIndex(LifecycleTranslation.InterventionIdentity));
                Assert.Equal(StopStanding.Requested, Assert.Single(nothing.Stop.Requests).Notice.Stop);
                Assert.Null(nothing.Record.Fact(LifecycleTranslation.InterventionIdentity));
                Assert.NotNull(nothing.Record.Fact(LifecycleTranslation.DeadlineIdentity));
            }
        }

        // [Constraint] Release waits for the deadline's Retired asked by the releasing attempt itself: while the
        //   deadline callback still runs its D3, a release by another thread joins it within that caller's cut and
        //   answers Owed (AuthorityOwed) with no Release; the callback's own attempt then releases once.
        [Fact]
        public void Release_ByAnotherThread_WaitsForTheRunningDeadlineCallback_AndTheCallbackReleasesOnce()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                Hold notice = rig.NewHold("notice");
                rig.Stop.AnswerHold = notice;
                CaseThread callback = rig.Start(() => rig.Lapse());
                Assert.True(notice.AwaitEntered());

                EndAnswer end = rig.End();
                var lapsed = new AwaitReleaseRequest(rig.Binding, end.Terminal.Identity, new MonotonicCut(rig.Clock.GetTimestamp(), TimeSpan.Zero));
                ReleaseAnswer owed = rig.Run.AwaitRelease(lapsed, CancellationToken.None);
                int releasesWhileRunning = rig.Authority.ReleaseRequests.Length;
                notice.Release();
                Assert.True(callback.Join(LifecycleRig.Watchdog));

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.AuthorityOwed }, owed.Blockers);
                Assert.Equal(0, releasesWhileRunning);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease(end.Terminal.Identity).Status);
            }
        }

        private static void AssertOrder(string[] journal, params string[] calls)
        {
            Assert.True(CallJournal.InOrder(journal, calls), string.Join(", ", calls) + " out of order in: " + string.Join(", ", journal));
        }
    }
}
