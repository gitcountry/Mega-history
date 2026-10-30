//◆ Real record/browser gate: refused binding causes no issuance or native effect; matching issuance clicks once,
//◆  and replay of that issued, uncompleted attempt cannot click again. No shipping coordinator is claimed.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class SessionLineIssuanceCooperationTest
    {
        [Fact]
        public void RealRecordAndBrowser_RefuseMismatchedBinding_PerformMatchingActionOnce_AndNeverReplayItsIssuedAttempt()
        {
            var participants = new SessionLineParticipants();
            Exception primary = null;
            try
            {
                participants.Prepare();
                ClockReading arrival = participants.Reading();
                var establishCut = new MonotonicCut(arrival.Timestamp, SessionLineParticipants.LineBudget);
                ProtectedCommandMeaning establish = SessionLineParticipants.Meaning("establish", 1, CommandIntent.EstablishSession, "", participants.PageUrl, ImmutableArray<string>.Empty);
                AdmitResult establishedLine = participants.Record.History.AdmitCommand(new AdmitRequest(participants.Grant, establish, arrival.Observed, establishCut), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, establishedLine.Status);
                var establishAttempt = new EffectAttempt(participants.Grant, establishedLine.Admission.Reference, "establish-once", EffectReason.First, null);
                SessionAnswer session = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(participants.Binding, participants.Scope, participants.PageUrl, establishAttempt, establishCut), CancellationToken.None);
                Assert.Equal(SessionStatus.Established, session.Status);
                Assert.Equal(IssueStatus.FreshIssued, session.IssueAnswer);
                Assert.NotNull(session.Issued);
                Assert.True(session.DeliveryObserved && session.CompletionObserved);
                Assert.NotNull(session.Session);
                participants.HoldRoot(Assert.Single(session.Members));
                ExecutionReadPage establishedState = Read(participants);
                Assert.Equal<long?>(1, establishedState.Summary.DistinctCommandCount);
                CommandFact establishedFact = ReadCommand(participants, establishedState.Pin, establishedLine.Admission.Reference);
                Assert.Equal(CommandStage.Issued, establishedFact.Stage);
                Assert.Equal("establish-once", establishedFact.Issuance.AttemptId);
                Assert.Equal(session.Issued.IssuedRevision, establishedFact.Issuance.IssuedRevision);

                arrival = participants.Reading();
                var actionCut = new MonotonicCut(arrival.Timestamp, SessionLineParticipants.LineBudget);
                ProtectedCommandMeaning action = SessionLineParticipants.Meaning("click", 2, CommandIntent.ActivateTarget, session.Session.SessionId, "#act", ImmutableArray.Create((string)null));
                AdmitResult actionLine = participants.Record.History.AdmitCommand(new AdmitRequest(participants.Grant, action, arrival.Observed, actionCut), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, actionLine.Status);
                var attempt = new EffectAttempt(participants.Grant, actionLine.Admission.Reference, "click-once", EffectReason.First, null);
                ExecutionReadPage admitted = Read(participants);

                EffectFacts refused = participants.Browser.Effects.Perform(new PerformRequest(session.Session, CommandIntent.ActivateTarget, "#blocked", null, ImmutableArray<string>.Empty, attempt, TimeSpan.FromMilliseconds(100), actionCut, BrowserReadSelection.None), CancellationToken.None);
                Assert.Equal(EffectStatus.NotStarted, refused.Status);
                Assert.Equal(IssueStatus.Refused, refused.IssueAnswer);
                Assert.Null(refused.Started);
                Assert.False(refused.DeliveryObserved || refused.CompletionObserved);
                ExecutionReadPage afterRefusal = Read(participants);
                Assert.Equal(admitted.Pin.Revision, afterRefusal.Pin.Revision);
                CommandFact stillAdmitted = ReadCommand(participants, afterRefusal.Pin, actionLine.Admission.Reference);
                Assert.Equal(CommandStage.Admitted, stillAdmitted.Stage);
                Assert.Null(stillAdmitted.Issuance);
                Assert.Equal(0, participants.EffectCount);

                var matching = new PerformRequest(session.Session, CommandIntent.ActivateTarget, "#act", null, ImmutableArray<string>.Empty, attempt, TimeSpan.FromMilliseconds(100), actionCut, BrowserReadSelection.None);
                EffectFacts performed = participants.Browser.Effects.Perform(matching, CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, performed.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, performed.Conclusion);
                Assert.Equal(IssueStatus.FreshIssued, performed.IssueAnswer);
                Assert.NotNull(performed.Issued);
                Assert.True(performed.DeliveryObserved && performed.CompletionObserved);
                Assert.True(participants.AwaitEffects(1), "the native click never reached the independent HTTP witness");
                Assert.Equal(new[] { "/effect?button=act" }, participants.Effects);
                ExecutionReadPage issued = Read(participants);
                CommandFact issuedFact = ReadCommand(participants, issued.Pin, actionLine.Admission.Reference);
                Assert.Equal(CommandStage.Issued, issuedFact.Stage);
                Assert.Equal("click-once", issuedFact.Issuance.AttemptId);
                Assert.Equal(performed.Issued.IssuedRevision, issuedFact.Issuance.IssuedRevision);

                EffectFacts replay = participants.Browser.Effects.Perform(matching, CancellationToken.None);
                Assert.Equal(EffectStatus.NotStarted, replay.Status);
                Assert.Equal(IssueStatus.ExistingIssuance, replay.IssueAnswer);
                Assert.Null(replay.Started);
                Assert.False(replay.DeliveryObserved || replay.CompletionObserved);
                ExecutionReadPage afterReplay = Read(participants);
                Assert.Equal(issued.Pin.Revision, afterReplay.Pin.Revision);
                Assert.Equal(CommandStage.Issued, ReadCommand(participants, afterReplay.Pin, actionLine.Admission.Reference).Stage);
                EffectFacts counter = participants.Browser.Effects.Perform(new PerformRequest(session.Session, CommandIntent.VerifyProperty, "#count", null, ImmutableArray.Create("1"), null, TimeSpan.FromMilliseconds(100), participants.Cut(), new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, counter.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, counter.Conclusion);
                Assert.Null(counter.IssueAnswer);
                Assert.Equal(new[] { "/effect?button=act" }, participants.Effects);
            }
            catch (Exception failure) { primary = failure; }
            SessionLineParticipants.Conclude(primary, participants.Cleanup());
        }

        private static ExecutionReadPage Read(SessionLineParticipants participants)
        {
            ExecutionReadPage page = null;
            ReadExecutionResult read = BoundedCooperationReads.History(participants.Record.Read,
                new ReadExecutionRequest(participants.Binding, null, ExecutionReadSelection.ForSummary(),
                    new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), null, participants.Cut()),
                current => page = current);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.NotNull(page);
            Assert.NotNull(page.Summary);
            return page;
        }

        private static CommandFact ReadCommand(SessionLineParticipants participants, ExecutionHistoryPin pin, CommandReference reference)
        {
            CommandFact fact = null;
            ReadExecutionResult read = BoundedCooperationReads.History(participants.Record.Read,
                new ReadExecutionRequest(participants.Binding, new ExecutionReadExpectation(pin, 0, null),
                    ExecutionReadSelection.ForCommandReference(reference), new ExecutionReadPageBudget(1, 65536),
                    new ExecutionReadWorkBudget(65536, 16), null, participants.Cut()), page =>
                    {
                        Assert.NotNull(page.Commands);
                        Assert.False(page.Commands.Items.IsDefault);
                        fact = Assert.Single(page.Commands.Items);
                        Assert.Equal(reference.ExecutionId, fact.Admission.Reference.ExecutionId);
                        Assert.Equal(reference.AdmissionId, fact.Admission.Reference.AdmissionId);
                        Assert.Equal(reference.Sequence, fact.Admission.Reference.Sequence);
                    });
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.NotNull(fact);
            return fact;
        }
    }
}
