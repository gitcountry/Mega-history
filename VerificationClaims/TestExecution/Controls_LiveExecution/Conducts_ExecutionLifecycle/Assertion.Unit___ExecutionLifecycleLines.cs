//◆ Cases for ExecutionLifecycle's line entry: the one arrival reading into LineContext, owed line facts first,
//◆  losses with their attribution and the loss election, over scripted collaborators.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Unit scope as ExecutionLifecycleStartupUnitTest.
    public sealed class ExecutionLifecycleLinesUnitTest
    {
        [Fact]
        public void Execute_PassesTheOneArrivalReading_AndTheHeldStartupFacts_IntoTheLine()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Clock.Advance(TimeSpan.FromSeconds(3));
                int readings = rig.Host.Readings.Length;

                LineAnswer answer = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);

                Assert.Equal(LineStatus.Passed, answer.Status);
                ClockReading arrival = rig.Host.Readings[readings];
                Assert.Equal(readings + 1, rig.Host.Readings.Length);
                LineContext context = Assert.Single(rig.Lines.Contexts);
                Assert.Equal(arrival.Timestamp, context.ArrivalTimestamp);
                Assert.Same(arrival.Observed, context.Arrival);
                ActivateRequest inputs = Assert.Single(rig.Record.ActivateRequests);
                Assert.Same(inputs.Grant, context.Grant);
                Assert.Same(inputs.Settings, context.Settings);
                Assert.Equal("exec-" + LifecycleRig.Invocation, context.Scope.ScopeId);
            }
        }

        [Fact]
        public void Execute_WithOwedLineFacts_SettlesThemFirst_AndRecordsNoLossUntilTheyAreDurable()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Lines.QueueSettle(OwedLineFacts.Owed);
                int mark = rig.Journal.Mark();

                LineAnswer held = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                string[] heldCalls = rig.Journal.Since(mark);
                LineAnswer run = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);

                Assert.Equal(LineStatus.Refused, held.Status);
                Assert.Equal(new[] { "ReadClock", "SettleOwed" }, heldCalls);
                Assert.Equal(LineStatus.Passed, run.Status);
                Assert.True(rig.Journal.Last("SettleOwed") < rig.Journal.First("RecordLifecycle:loss:1"));
                Assert.True(rig.Journal.First("RecordLifecycle:loss:1") < rig.Journal.First("Run"));
                Assert.Single(rig.Lines.Contexts);
            }
        }

        [Fact]
        public void Execute_WithoutAnArrivalReading_RefusesAndRunsNothing()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Host.FailReadings(1);
                int mark = rig.Journal.Mark();

                LineAnswer refused = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);

                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(new[] { "ReadClock" }, rig.Journal.Since(mark));
                Assert.Equal(LineStatus.Passed, rig.Run.Execute(rig.Line("line-2"), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Losses_AtTheNextEntry_CarryTheNamingLinesCommand_AndOthersNone_WithTheirOwnKindAndSession()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                var named = new CommandReference("exec-" + LifecycleRig.Invocation, "admission-1", 1);
                var first = new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1);
                var second = new SessionRef("exec-" + LifecycleRig.Invocation, "session-2", 2);
                BrowserLoss disconnect = rig.Browser.Publish(BrowserLossKind.ControlDisconnected, first);
                BrowserLoss page = rig.Browser.Publish(BrowserLossKind.PageClosed, second);
                BrowserLoss exit = rig.Browser.Publish(BrowserLossKind.MemberExited, second);
                rig.Lines.Attribute(1, named);
                rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);

                LifecycleFact control = rig.Record.Fact("loss:1");
                LifecycleFact closed = rig.Record.Fact("loss:2");
                LifecycleFact exited = rig.Record.Fact("loss:3");
                Assert.Same(named, control.Command);
                Assert.Equal(BoundaryKind.Chrome, control.Boundary);
                Assert.Equal(BoundaryObservationKind.Disconnected, control.Observation);
                Assert.Equal("session-1", control.Session.SessionId);
                Assert.Same(disconnect.Received, control.Observed);
                Assert.Null(closed.Command);
                Assert.Equal(BoundaryKind.PageLifecycle, closed.Boundary);
                Assert.Equal(BoundaryObservationKind.StopObserved, closed.Observation);
                Assert.Equal(2, closed.Session.Occurrence);
                Assert.Same(page.Received, closed.Observed);
                Assert.Null(exited.Command);
                Assert.Equal(BoundaryKind.Chrome, exited.Boundary);
                Assert.Equal(BoundaryObservationKind.StopObserved, exited.Observation);
                Assert.Same(exit.Received, exited.Observed);
                Assert.Equal(OwnClosureScope.None, exited.ClosureScope);
                Assert.Equal(string.Empty, exited.Source.ClockDomain);
                Assert.True(rig.Journal.Last("RecordLifecycle:loss:3") < rig.Journal.Last("Run"));
                int none = rig.Journal.Mark();
                rig.Run.Execute(rig.Line("line-3"), CancellationToken.None);
                Assert.DoesNotContain(rig.Journal.Since(none), call => call.StartsWith("RecordLifecycle", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void Loss_RecordedBeforeAnyLineNamedIt_IsNeverRewritten_WhileALossNamedFirstCarriesItsCommand()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                var session = new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1);
                rig.Browser.Publish(BrowserLossKind.MemberExited, session);
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                var late = new CommandReference("exec-" + LifecycleRig.Invocation, "admission-1", 1);
                rig.Lines.Attribute(1, late);
                rig.Lines.DuringRun = () => rig.Browser.Publish(BrowserLossKind.ControlDisconnected, session);
                rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                rig.Lines.DuringRun = null;
                var naming = new CommandReference("exec-" + LifecycleRig.Invocation, "admission-2", 2);
                rig.Lines.Attribute(2, naming);

                rig.Run.Execute(rig.Line("line-3"), CancellationToken.None);

                Assert.Null(rig.Record.Fact("loss:1").Command);
                Assert.Equal(1, rig.Journal.Count("RecordLifecycle:loss:1"));
                Assert.Same(naming, rig.Record.Fact("loss:2").Command);
                Assert.Equal(new long[] { 0, 1, 1 }, rig.Browser.ReadsAfter);
            }
        }

        [Fact]
        public void LossElection_AtExecuteEntry_EndsTheRunFromTheElectionsObservation_AndEndReportsIt()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Record.ElectAttributedLoss = true;
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                BrowserLoss loss = rig.Browser.Publish(BrowserLossKind.ControlDisconnected, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Lines.Attribute(1, new CommandReference("exec-" + LifecycleRig.Invocation, "admission-1", 1));
                int mark = rig.Journal.Mark();

                LineAnswer ended = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                string[] calls = rig.Journal.Since(mark);
                rig.Wake();
                EndAnswer end = rig.End();

                Assert.Equal(LineStatus.Terminal, ended.Status);
                Assert.Equal(TerminalPersistence.Durable, ended.Persistence);
                Assert.Equal(TerminalOutcome.Interrupted, ended.Terminal.Outcome);
                Assert.Equal("loss:1", ended.Terminal.Basis.FactId);
                Assert.Single(rig.Lines.Contexts);
                Assert.DoesNotContain("Run", calls);
                AssertOrder(calls, "RecordLifecycle:loss:1", "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned");
                Assert.Same(loss.Received, rig.Capture.StopRequests[0].Cutoff);
                Assert.Equal(1, rig.Clock.Timer(0).Disposals);
                RetireCaptureRequest retired = Assert.Single(rig.Capture.RetireRequests);
                Assert.Equal("loss:1", retired.Terminal.Basis.FactId);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, retired.TerminalClass);
                Assert.Same(loss.Received, retired.SourceCutoff);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal("loss:1", end.Terminal.Basis.FactId);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.NormalEndIdentity));
            }
        }

        [Fact]
        public void LineFault_ClosesAdmission_RequestsEveryStopAtOnce_AndAnswersUnestablished()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                LineAnswer healthy = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Clock.Advance(TimeSpan.FromSeconds(3));
                long fault = rig.Clock.GetTimestamp();
                rig.Lines.RunThrows = new InvalidOperationException("operation ended without an answer");

                LineAnswer unestablished = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                string[] atTheFault = rig.Journal.Since(rig.Journal.Last("RunReturned"));
                rig.Lines.RunThrows = null;
                int next = rig.Journal.Mark();
                LineAnswer refused = rig.Run.Execute(rig.Line("line-3"), CancellationToken.None);
                string[] nextCalls = rig.Journal.Since(next);

                Assert.Equal(LineStatus.Passed, healthy.Status);
                Assert.Equal(LineStatus.Unestablished, unestablished.Status);
                Assert.Equal(ContinuationKind.Stop, unestablished.Continuation);
                Assert.Null(unestablished.Terminal);
                Assert.Equal(TerminalPersistence.NotApplicable, unestablished.Persistence);
                Assert.Equal(new[] { "RunReturned", "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned" }, atTheFault);
                Assert.Equal(ObservedDuration.ToPersistedUnits(fault, rig.Clock.TimestampFrequency), rig.Capture.StopRequests[0].Cutoff.ReceiptTick);
                Assert.Equal(LifecycleRig.Domain, rig.Capture.StopRequests[0].Cutoff.ClockDomain);
                Assert.Equal(TimeSpan.Zero, rig.Browser.RetireRequests[0].Cut.Bound);
                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(new[] { "ReadClock" }, nextCalls);
                Assert.Equal(2, rig.Lines.Contexts.Length);
                Assert.Empty(rig.Record.LifecycleRequests);
            }
        }

        [Fact]
        public void LineFault_ThenEnd_EndsThroughTheNormalEnd_AfterTheLineOwnersSettlement()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Record.NormalEndOutcome = TerminalOutcome.Failed;
                rig.Lines.RunThrows = new InvalidOperationException("operation ended without an answer");
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Clock.Advance(TimeSpan.FromSeconds(5));
                long receipt = rig.Clock.GetTimestamp();
                rig.Lines.QueueSettle(OwedLineFacts.Owed);

                EndAnswer owed = rig.End();
                rig.Wake();
                EndAnswer reported = rig.End();

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed, ReleaseBlocker.LineFactsOwed }, owed.Blockers);
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
                Assert.Equal(TerminalOutcome.Failed, reported.Terminal.Outcome);
                Assert.Equal(LifecycleTranslation.NormalEndIdentity, reported.Terminal.Basis.FactId);
                Assert.Equal(ObservedDuration.ToPersistedUnits(receipt, rig.Clock.TimestampFrequency), rig.Record.Fact(LifecycleTranslation.NormalEndIdentity).Observed.ReceiptTick);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.Single(rig.Lines.Contexts);
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease(reported.Terminal.Identity).Status);
            }
        }

        [Fact]
        public void LineFault_WithoutAnEnd_LeavesTheTerminalToTheExecutionDeadline()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Lines.RunThrows = new InvalidOperationException("operation ended without an answer");
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                rig.Wake();
                int beforeLapse = rig.Record.LifecycleRequests.Length;

                rig.Lapse();

                Assert.Equal(0, beforeLapse);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, rig.Record.Terminal.Basis.FactId);
                Assert.Equal(TerminalOutcome.Failed, rig.Record.Terminal.Outcome);
                Assert.Null(Assert.Single(rig.Stop.Requests).RequestId);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.NormalEndIdentity));
                Assert.Equal(EndStatus.TerminalReported, rig.End().Status);
            }
        }

        [Fact]
        public void LineFault_AfterAnEarlierDurableTerminal_KeepsThatTerminalInItsAnswer()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Record.ElectFromCommand("admission-1", TerminalOutcome.Failed, rig.Observed());
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Lines.RunThrows = new InvalidOperationException("operation ended without an answer");

                LineAnswer unestablished = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);

                Assert.Equal(LineStatus.Unestablished, unestablished.Status);
                Assert.Equal("terminal-1", unestablished.Terminal.Identity);
                Assert.Equal(TerminalPersistence.Durable, unestablished.Persistence);
            }
        }

        [Fact]
        public void UnestablishedLineAnswer_ClosesAdmission_RequestsEveryStopAtOnce_AndTheDeadlineSuppliesTheTerminal()
        {
            using (var rig = new LifecycleRig())
            using (var failed = new LifecycleRig())
            {
                rig.Admit();
                failed.Admit();
                var unestablished = new LineAnswer(LineStatus.Unestablished, "result owed", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
                var failure = new LineAnswer(LineStatus.FailedStop, "observed failure", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
                rig.Lines.Answer = unestablished;
                failed.Lines.Answer = failure;

                LineAnswer answer = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                string[] afterReturn = rig.Journal.Since(rig.Journal.Last("RunReturned"));
                rig.Lines.Answer = new LineAnswer(LineStatus.Passed, "passed", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
                int next = rig.Journal.Mark();
                LineAnswer refused = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                string[] nextCalls = rig.Journal.Since(next);
                rig.Lapse();
                LineAnswer kept = failed.Run.Execute(failed.Line("line-1"), CancellationToken.None);
                failed.Run.Execute(failed.Line("line-2"), CancellationToken.None);

                Assert.Same(unestablished, answer);
                Assert.Equal(new[] { "RunReturned", "StopCaptureSources", "Intervene", "RetireBrowser", "RetireOwned" }, afterReturn);
                Assert.Equal(TimeSpan.Zero, rig.Browser.RetireRequests[0].Cut.Bound);
                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(new[] { "ReadClock" }, nextCalls);
                Assert.Single(rig.Lines.Contexts);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, rig.Record.Terminal.Basis.FactId);
                Assert.Same(failure, kept);
                Assert.Empty(failed.Capture.StopRequests);
                Assert.Equal(2, failed.Lines.Contexts.Length);
            }
        }

        [Fact]
        public void Execute_WhenAnEntryStepThrows_AdmitsNoLine_AndTheNextEntryResendsTheFrozenLoss()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                rig.Record.ThrowOnce("loss:1");

                LineAnswer refused = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                LineAnswer passed = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);

                Assert.Equal(LineStatus.Refused, refused.Status);
                Assert.Equal(LineStatus.Passed, passed.Status);
                Assert.Single(rig.Lines.Contexts);
                LifecycleRequest[] sends = Array.FindAll(rig.Record.LifecycleRequests, request => request.Fact.Identity == "loss:1");
                Assert.Equal(2, sends.Length);
                Assert.Same(sends[0].Fact, sends[1].Fact);
            }
        }

        //◇ A loss is published before the second Execute so that any entry step by the refused call would record it
        //◇  early; here it is recorded only after the Deadline.
        [Fact]
        public void Execute_DuringARunningLine_IsRefusedAtOnce_AndKeepsTheRunningLinesRequestId()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                Hold provider = rig.NewHold("provider");
                rig.Lines.RunHold = provider;
                CaseThread running = rig.Start(() => rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(provider.AwaitEntered());
                rig.Browser.Publish(BrowserLossKind.ControlDisconnected, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                int mark = rig.Journal.Mark();

                LineAnswer second = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                string[] secondCalls = rig.Journal.Since(mark);
                rig.Lapse();
                provider.Release();
                Assert.True(running.Join(LifecycleRig.Watchdog));

                Assert.Equal(LineStatus.Refused, second.Status);
                Assert.Equal(new[] { "ReadClock" }, secondCalls);
                Assert.Equal("line-1", Assert.Single(rig.Stop.Requests).RequestId);
                Assert.Null(rig.Record.Fact("loss:1").Command);
                Assert.True(rig.Record.FactIndex(LifecycleTranslation.DeadlineIdentity) < rig.Record.FactIndex("loss:1"));
            }
        }

        //◇ The race is made deterministic by parking the Execute at the lapse check's clock-frequency read, after every
        //◇  check made before the slot and before it takes the slot, while another line begins and runs. Twin (the owed
        //◇  rig): an Execute refused at entry drops its id under the slot, so a later notice names none; that is what
        //◇  makes keeping the running line's request id non-vacuous.
        [Fact]
        public void Execute_ArrivingBeforeAnotherLineBegan_IsRefusedUnderTheSlot_AndLeavesTheRunningLinesRequestId()
        {
            using (var rig = new LifecycleRig())
            using (var owed = new LifecycleRig())
            {
                rig.Admit();
                owed.Admit();
                Hold beforeSlot = rig.NewHold("before-slot");
                Hold provider = rig.NewHold("provider");
                LineAnswer late = null;
                var racer = new int[1];
                var armed = new int[1];
                rig.Host.AfterRead = () =>
                {
                    if (Thread.CurrentThread.ManagedThreadId == Volatile.Read(ref racer[0])) Volatile.Write(ref armed[0], 1);
                };
                rig.Clock.BeforeFrequency = () =>
                {
                    if (Thread.CurrentThread.ManagedThreadId != Volatile.Read(ref racer[0])) return;
                    if (Interlocked.Exchange(ref armed[0], 0) == 1) beforeSlot.Pass();
                };
                CaseThread second = rig.Start(() =>
                {
                    Volatile.Write(ref racer[0], Thread.CurrentThread.ManagedThreadId);
                    late = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                });
                Assert.True(beforeSlot.AwaitEntered());
                rig.Lines.RunHold = provider;
                CaseThread first = rig.Start(() => rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(provider.AwaitEntered());
                rig.Browser.Publish(BrowserLossKind.ControlDisconnected, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                int mark = rig.Journal.Mark();

                beforeSlot.Release();
                Assert.True(second.Join(LifecycleRig.Watchdog));
                string[] lateCalls = rig.Journal.Since(mark);
                rig.Host.AfterRead = null;
                rig.Clock.BeforeFrequency = null;
                rig.Lapse();
                provider.Release();
                Assert.True(first.Join(LifecycleRig.Watchdog));
                owed.Lines.QueueSettle(OwedLineFacts.Owed);
                LineAnswer held = owed.Run.Execute(owed.Line("line-3"), CancellationToken.None);
                owed.Lapse();

                Assert.Equal(LineStatus.Refused, late.Status);
                Assert.Empty(lateCalls);
                Assert.Single(rig.Lines.Contexts);
                Assert.Equal("line-1", Assert.Single(rig.Stop.Requests).RequestId);
                Assert.True(rig.Record.FactIndex(LifecycleTranslation.DeadlineIdentity) < rig.Record.FactIndex("loss:1"));
                Assert.Equal(LineStatus.Refused, held.Status);
                Assert.Null(Assert.Single(owed.Stop.Requests).RequestId);
            }
        }

        [Fact]
        public void Execute_RunsItsEntryStepsWithinTheHeldExecutionCut()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Clock.Advance(TimeSpan.FromSeconds(7));

                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);

                StartCaptureRequest started = Assert.Single(rig.Capture.StartRequests);
                MonotonicCut settle = Assert.Single(rig.Lines.SettleCuts);
                Assert.Equal(started.ExecutionCut.EntryTimestamp, settle.EntryTimestamp);
                Assert.Equal(LifecycleRig.Duration, settle.Bound);
            }
        }

        [Fact]
        public void Execute_WhenTheDeadlineLapsesDuringItsEntry_AdmitsNoLine_AndEntersTheDeadlineCourse()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Browser.Publish(BrowserLossKind.MemberExited, new SessionRef("exec-" + LifecycleRig.Invocation, "session-1", 1));
                Hold store = rig.Record.HoldFact("loss:1", rig.NewHold("store"));
                LineAnswer answer = null;
                CaseThread entry = rig.Start(() => answer = rig.Run.Execute(rig.Line("line-1"), CancellationToken.None));
                Assert.True(store.AwaitEntered());

                rig.Clock.Advance(LifecycleRig.Duration);
                store.Release();
                Assert.True(entry.Join(LifecycleRig.Watchdog));
                rig.Wake();

                Assert.Equal(LineStatus.Terminal, answer.Status);
                Assert.Empty(rig.Lines.Contexts);
                Assert.Single(rig.Stop.Requests);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, rig.Record.Terminal.Basis.FactId);
            }
        }

        private static void AssertOrder(string[] journal, params string[] calls)
        {
            Assert.True(CallJournal.InOrder(journal, calls), string.Join(", ", calls) + " out of order in: " + string.Join(", ", journal));
        }
    }
}
