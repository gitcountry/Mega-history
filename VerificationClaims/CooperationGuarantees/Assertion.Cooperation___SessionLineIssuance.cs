// ◆ Real record/browser gate: refused binding causes no issuance or native effect; matching issuance clicks once,
//   and replay of that issued, uncompleted attempt cannot click again. Its owned roots survive any writer release
//   that is not Released. No shipping coordinator is claimed.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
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
                Assert.Equal(IssueStatus.FreshIssued, session.Issuance);
                Assert.NotNull(session.Issued);
                Assert.True(session.DeliveryObserved && session.CompletionObserved);
                Assert.NotNull(session.Session);
                participants.HoldRoot(Assert.Single(session.Members));
                CommandFact establishedFact = Read(participants).Commands.Single();
                Assert.Equal(CommandStage.Issued, establishedFact.Stage);
                Assert.Equal("establish-once", establishedFact.Issuance.AttemptId);
                Assert.Equal(session.Issued.IssuedRevision, establishedFact.Issuance.IssuedRevision);

                arrival = participants.Reading();
                var actionCut = new MonotonicCut(arrival.Timestamp, SessionLineParticipants.LineBudget);
                ProtectedCommandMeaning action = SessionLineParticipants.Meaning("click", 2, CommandIntent.ActivateTarget, session.Session.SessionId, "#act", ImmutableArray.Create((string)null));
                AdmitResult actionLine = participants.Record.History.AdmitCommand(new AdmitRequest(participants.Grant, action, arrival.Observed, actionCut), CancellationToken.None);
                Assert.Equal(AdmitStatus.Accepted, actionLine.Status);
                var attempt = new EffectAttempt(participants.Grant, actionLine.Admission.Reference, "click-once", EffectReason.First, null);
                ExecutionSnapshot admitted = Read(participants);

                EffectFacts refused = participants.Browser.Effects.Perform(new PerformRequest(session.Session, CommandIntent.ActivateTarget, "#blocked", null, ImmutableArray<string>.Empty, attempt, TimeSpan.FromMilliseconds(100), actionCut), CancellationToken.None);
                Assert.Equal(EffectStatus.NotStarted, refused.Status);
                Assert.Equal(IssueStatus.Refused, refused.Issuance);
                Assert.Null(refused.Started);
                Assert.False(refused.DeliveryObserved || refused.CompletionObserved);
                ExecutionSnapshot afterRefusal = Read(participants);
                Assert.Equal(admitted.Revision, afterRefusal.Revision);
                CommandFact stillAdmitted = afterRefusal.Commands.Single(fact => fact.Admission.Reference.AdmissionId == actionLine.Admission.Reference.AdmissionId);
                Assert.Equal(CommandStage.Admitted, stillAdmitted.Stage);
                Assert.Null(stillAdmitted.Issuance);
                Assert.Equal(0, participants.EffectCount);

                var matching = new PerformRequest(session.Session, CommandIntent.ActivateTarget, "#act", null, ImmutableArray<string>.Empty, attempt, TimeSpan.FromMilliseconds(100), actionCut);
                EffectFacts performed = participants.Browser.Effects.Perform(matching, CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, performed.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, performed.Conclusion);
                Assert.Equal(IssueStatus.FreshIssued, performed.Issuance);
                Assert.NotNull(performed.Issued);
                Assert.True(performed.DeliveryObserved && performed.CompletionObserved);
                Assert.True(participants.AwaitEffects(1), "the native click never reached the independent HTTP witness");
                Assert.Equal(new[] { "/effect?button=act" }, participants.Effects);
                ExecutionSnapshot issued = Read(participants);
                CommandFact issuedFact = issued.Commands.Single(fact => fact.Admission.Reference.AdmissionId == actionLine.Admission.Reference.AdmissionId);
                Assert.Equal(CommandStage.Issued, issuedFact.Stage);
                Assert.Equal("click-once", issuedFact.Issuance.AttemptId);
                Assert.Equal(performed.Issued.IssuedRevision, issuedFact.Issuance.IssuedRevision);

                EffectFacts replay = participants.Browser.Effects.Perform(matching, CancellationToken.None);
                Assert.Equal(EffectStatus.NotStarted, replay.Status);
                Assert.Equal(IssueStatus.UncertainIssued, replay.Issuance);
                Assert.Null(replay.Started);
                Assert.False(replay.DeliveryObserved || replay.CompletionObserved);
                ExecutionSnapshot afterReplay = Read(participants);
                Assert.Equal(issued.Revision, afterReplay.Revision);
                Assert.Equal(CommandStage.Issued, afterReplay.Commands.Single(fact => fact.Admission.Reference.AdmissionId == actionLine.Admission.Reference.AdmissionId).Stage);
                EffectFacts counter = participants.Browser.Effects.Perform(new PerformRequest(session.Session, CommandIntent.VerifyProperty, "#count", null, ImmutableArray.Create("1"), null, TimeSpan.FromMilliseconds(100), participants.Cut()), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, counter.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, counter.Conclusion);
                Assert.Null(counter.Issuance);
                Assert.Equal(new[] { "/effect?button=act" }, participants.Effects);
            }
            catch (Exception failure) { primary = failure; }
            Rethrow(SessionLineParticipants.Combine(primary, participants.Cleanup()));
        }

        // [Constraint] The real authority answers Expired for a release whose cut has already lapsed and leaves the
        //   writer held. The roots still hold that writer's record and must then stay, whole, and be reported beside
        //   the authored primary failure; the repeated cleanup with a live cut then releases and removes them.
        [Fact]
        public void Cleanup_RetainsAndReportsTheOwnedRoots_AndKeepsThePrimaryFailure_WhenTheWriterReleaseIsNotReleased()
        {
            var participants = new SessionLineParticipants();
            Exception authored = new InvalidOperationException("authored primary failure");
            Exception assertion = null;
            try
            {
                participants.Prepare();
                string[] before = Entries(participants.OwnedRoot);
                Assert.NotEmpty(before);
                Exception concluded = SessionLineParticipants.Combine(authored, participants.Cleanup(TimeSpan.Zero));

                Assert.True(Directory.Exists(participants.OwnedRoot), "the owned root was removed although the writer release was not Released");
                Assert.Empty(before.Except(Entries(participants.OwnedRoot)));
                Exception[] reported = Assert.IsType<AggregateException>(concluded).Flatten().InnerExceptions.ToArray();
                Assert.Contains(authored, reported);
                Assert.Contains(reported, reason => reason.Message == "writer cleanup answered Expired with 0 acting");
                Assert.Contains(reported, reason => reason.Message == "owned session-line roots remain: " + participants.OwnedRoot);
            }
            catch (Exception failure) { assertion = failure; }
            Rethrow(SessionLineParticipants.Combine(assertion, participants.Cleanup()));
            Assert.False(Directory.Exists(participants.OwnedRoot), "the owned root remained after a Released writer");
        }

        private static string[] Entries(string root)
        {
            if (!Directory.Exists(root)) return new string[0];
            return Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => path.Substring(root.Length)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }

        private static void Rethrow(Exception failure)
        {
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static ExecutionSnapshot Read(SessionLineParticipants participants)
        {
            ReadExecutionResult read = participants.Record.Read.ReadExecution(new ReadExecutionRequest(participants.Binding, 0, "", participants.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            return read.Snapshot;
        }
    }
}
