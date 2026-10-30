// ◆ Cases for ExecutionLifecycle's line entry: the one arrival reading into LineContext, owed line facts first,
//   losses with their attribution and the loss election, over scripted collaborators.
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
    // [Constraint] Unit scope as ExecutionLifecycleStartupUnitTest.
    public sealed class ExecutionLifecycleLinesUnitTest
    {
        // [Constraint] The line's start is the one arrival reading: its raw timestamp and its Observed pass into
        //   LineContext unchanged, with the held grant, scope and frozen settings; no second reading is taken.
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

        // [Constraint] At Execute entry SettleOwed runs first; while it answers Owed the line is refused and no
        //   loss is read or recorded. Twin: once it answers None the loss is recorded after it, then the line runs.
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

        // [Constraint] Clock absence at arrival: no raw reading, no line; nothing is read, settled or run.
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

        // [Constraint] Attribution: the loss the returned line's own EndedByLoss named carries that line's whole
        //   CommandReference; another loss read at the same entry carries none; each keeps its own kind mapping,
        //   session and receipt. Twin: with no loss nothing is recorded.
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

        // [Constraint] A loss received with nothing outstanding is recorded at the next entry with Command null and
        //   is never rewritten when a later answer names it. Twin: a loss the line names before it is recorded
        //   carries that line's command.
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

        // [Constraint] The loss election: a loss whose own record elects the terminal ends the run at Execute entry
        //   (no line runs), retires the timer and requests every stop from the election's observation; the course
        //   then retires capture with that loss as basis and InterruptionOrBoundaryLoss, and End reports it.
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
                Assert.Equal("loss:1", retired.TerminalBasis.FactId);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, retired.TerminalClass);
                Assert.Same(loss.Received, retired.TerminalBoundary);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal("loss:1", end.Terminal.Basis.FactId);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.NormalEndIdentity));
            }
        }

        // [Constraint] Root's line-fault ruling: a line whose Run throws closes further admission and requests every
        //   source and browser stop at once (request-only, before any storage call), from the fault's own reading and
        //   not the ending's cutoff; it answers Unestablished with Stop, no terminal and NotApplicable. The next
        //   Execute is refused without any entry step. Twin: a line that returns keeps admission open.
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

        // [Constraint] After a line fault a real End is the normal end: its terminal step waits for the line owner's
        //   own settlement of the faulted line (SettleOwed Owed, then None) and records NormalEnd at End's receipt, not
        //   at the fault; the record's own election (Failed for the unfinished command) is reported. The lifecycle
        //   records no command fact and replays nothing.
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

        // [Constraint] After a line fault with no End, the original execution deadline supplies the terminal (Root
        //   accepts that wait); the timeout notice names no outstanding request, since the faulted Execute answered.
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

        // [Constraint] A terminal independently durable before the fault is kept in the Unestablished answer.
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

        // [Constraint] A line owner's Unestablished answer takes the line-fault course: line admission closes and every
        //   source and browser stop is requested at once (request-only) right after the line returns; the owner's own
        //   answer is returned whole, and the run then ends by its End or, here, the original deadline's terminal.
        //   Twin: an owner's FailedStop leaves admission to the owner and requests no stop, returned whole.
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

        // [Constraint] An entry step that throws admits no line (Refused); the loss frozen before it stays pending and
        //   the next entry resends the same frozen fact before its line runs.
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

        // [Constraint] One line at a time: an Execute arriving while a line runs is refused at once, before any entry
        //   step, and never replaces the running line's request id, which the timeout notice still names. Twin: the
        //   loss read later is not recorded early by the refused call.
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

        // [Constraint] The review's R5 race, made deterministic: an Execute whose arrival reading has returned, and
        //   which has passed every check made before the slot while no line runs, is parked there (at the lapse
        //   check's clock-frequency read, before it takes the slot) while another line begins and runs. Resuming, it
        //   takes the free slot, finds the running line under it and is refused (LineRunning) with no entry step: it
        //   settles nothing, reads no boundary, records no loss and leaves the running line's request id, which the
        //   timeout notice then names. Twin: an Execute refused at entry drops its id under the slot, so a later notice
        //   names none.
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

        // [Constraint] Execute's entry steps run within the held execution cut (the run's own bound), not an ending
        //   attempt's fixed bound.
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

        // [Constraint] The deadline lapsing while Execute's entry is in a store call admits no line: the entry
        //   re-checks the held cut before TryBeginLine, enters D1 itself and answers the terminal course.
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
