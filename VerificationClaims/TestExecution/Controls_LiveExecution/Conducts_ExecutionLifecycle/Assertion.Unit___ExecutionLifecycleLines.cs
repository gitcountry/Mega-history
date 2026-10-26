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

        private static void AssertOrder(string[] journal, params string[] calls)
        {
            Assert.True(CallJournal.InOrder(journal, calls), string.Join(", ", calls) + " out of order in: " + string.Join(", ", journal));
        }
    }
}
