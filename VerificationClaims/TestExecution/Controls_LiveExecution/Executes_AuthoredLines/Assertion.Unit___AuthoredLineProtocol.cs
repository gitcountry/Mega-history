// ◆ Cases for AuthoredLineProtocol.Run over scripted record, browser and capture offers and controlled time: the one
//   cut, the meaning, the settings, observation and outcome mapping, sessions and the capture boundary.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class AuthoredLineProtocolUnitTest
    {
        [Fact]
        public void Run_RefusesAMalformedLine_BeforeAdmissionWithNoCall()
        {
            var arrangement = new LineArrangement();
            var malformed = new AuthoredLine("a-1", 1, "click", CommandIntent.ActivateTarget, WaitIntent.Neutral, null, "#go", "", ImmutableArray<string>.Empty, "", "", ImmutableArray.Create("click"), "");

            LineAnswer answer = arrangement.Run(malformed);

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Empty(arrangement.Log.Calls());
        }

        // [Constraint] the line's one cut is stamped from the context's arrival timestamp and the budget snapshot, so a
        //   delay before Run spends the line's own budget; every seam receives that same cut and the arrival
        //   observation is the admission's Started, unchanged.
        [Fact]
        public void Run_StampsOneCutFromArrival_AndPassesItUnchangedToEverySeam()
        {
            var arrangement = new LineArrangement();
            LineContext context = arrangement.Arrive();
            arrangement.Time.Advance(TimeSpan.FromSeconds(3));
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "typed value");

            LineAnswer answer = arrangement.Protocol.Run(context, line, CancellationToken.None);

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal(new[] { "record:admit", "capture:Start", "browser:perform", "record:result", "capture:EndSucceeded" }, arrangement.Log.Calls());
            AdmitRequest admit = Assert.Single(arrangement.Record.Admits);
            Assert.Same(LineInputs.Grant, admit.Grant);
            Assert.Same(context.Arrival, admit.Started);
            Assert.Equal(context.ArrivalTimestamp, admit.Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(10), admit.Cut.Bound);
            PerformRequest perform = Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(admit.Cut, perform.Cut);
            Assert.Equal(TimeSpan.FromMilliseconds(20), perform.PollInterval);
            Assert.Equal("#name", perform.AuthoredTarget);
            Assert.Equal("typed value", perform.Value);
            CommandAdmission admission = arrangement.Record.LastAdmission;
            Assert.Same(LineInputs.Grant, perform.Attempt.Grant);
            Assert.Same(admission.Reference, perform.Attempt.Command);
            Assert.Equal(EffectReason.First, perform.Attempt.Reason);
            Assert.Null(perform.Attempt.Justification);
            ResultRequest result = Assert.Single(arrangement.Record.Results);
            Assert.Equal(admit.Cut, result.Cut);
            Assert.Same(admission.Reference, result.Command);
            Assert.Equal(perform.Attempt.AttemptId, result.AttemptId);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            foreach (BoundaryRequest boundary in arrangement.Capture.Boundaries)
            {
                Assert.Equal(admit.Cut, boundary.Cut);
                Assert.Same(admission.Reference, boundary.Command);
                Assert.Equal(TimeSpan.FromSeconds(10), boundary.LineTimeout);
                Assert.False(boundary.Verification);
            }
            Assert.Same(context.Arrival, arrangement.Capture.Boundaries[0].Observed);
            Assert.Equal(6000, arrangement.Capture.Boundaries[1].Observed.ReceiptTick);
            Assert.Null(arrangement.Capture.Boundaries[1].TriggerClass);
        }

        // [Constraint] REQ-022: authored identity, order, command, target, group, page, fields and row key reach the
        //   record verbatim, with the budget and its source the line arrived under and the digest of its consumed
        //   values.
        [Fact]
        public void Run_GivesTheRecordTheExactAuthoredMeaning()
        {
            var arrangement = new LineArrangement();
            AuthoredLine line = LineInputs.Line("a-17", CommandIntent.SelectOption, " #Menu ", " Option B");

            arrangement.Run(line);

            ProtectedCommandMeaning meaning = Assert.Single(arrangement.Record.Admits).Meaning;
            Assert.Equal("a-17", meaning.AuthoredId);
            Assert.Equal(7, meaning.Row);
            Assert.Equal(CommandIntent.SelectOption, meaning.Intent);
            Assert.Same(line.Command, meaning.OriginalCommand);
            Assert.Equal(" #Menu ", meaning.OriginalTarget);
            Assert.Equal("group-a", meaning.Group);
            Assert.Equal("page-a", meaning.Page);
            Assert.Equal(2, meaning.OriginalFields.Length);
            Assert.Equal("|cell 1|", meaning.OriginalFields[0]);
            Assert.Equal("cell  2 ", meaning.OriginalFields[1]);
            Assert.Equal("row-k", meaning.CollectionRowKey);
            Assert.Equal(WaitIntent.NotAWait, meaning.WaitIntent);
            Assert.Equal("", meaning.SessionId);
            Assert.Equal(TimeSpan.FromSeconds(10), meaning.EffectiveTimeout);
            Assert.Equal("default", meaning.TimeoutSource);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(" Option B")), meaning.ProtectedInputDigest);
        }

        // [Constraint] elapsed time is read first: a line whose budget already lapsed is Expired and admits nothing;
        //   the same line arriving now is admitted and passes (healthy twin).
        [Fact]
        public void Run_AnswersExpiredWithoutAdmission_WhenItsArrivalBudgetAlreadyLapsed()
        {
            var arrangement = new LineArrangement();
            LineContext late = arrangement.Arrive();
            arrangement.Time.Advance(TimeSpan.FromSeconds(10));
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.Navigate, "https://site/start", "");

            LineAnswer expired = arrangement.Protocol.Run(late, line, CancellationToken.None);

            Assert.Equal(LineStatus.Expired, expired.Status);
            Assert.Empty(arrangement.Log.Calls());
            LineAnswer passed = arrangement.Run(line);
            Assert.Equal(LineStatus.Passed, passed.Status);
            Assert.Single(arrangement.Record.Admits);
        }

        [Fact]
        public void Run_AnswersCancelledWithoutAdmission_WhenWithdrawnBeforeAdmission()
        {
            var arrangement = new LineArrangement();
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();

                LineAnswer answer = arrangement.Protocol.Run(arrangement.Arrive(), LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""), withdrawal.Token);

                Assert.Equal(LineStatus.Cancelled, answer.Status);
                Assert.Empty(arrangement.Log.Calls());
            }
        }

        [Fact]
        public void Run_AnswersTheAdmissionsOwnRefusal_AndOpensNoProtection()
        {
            var arrangement = new LineArrangement();
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Expired, null, RefusalExplanation.None);
            Assert.Equal(LineStatus.Expired, arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", "")).Status);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Refused, null, RefusalExplanation.CommandLimitReached);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", "")).Status);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Unavailable, null, RefusalExplanation.None);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-3", CommandIntent.Navigate, "u", "")).Status);

            Assert.Equal(new[] { "record:admit", "record:admit", "record:admit" }, arrangement.Log.Calls());
        }

        // [Constraint] REQ-021: the accepted endpoints and a reset govern later lines only; each line keeps the budget
        //   and source it arrived under, and a setting line is no browser operation.
        [Fact]
        public void SetAndReset_GovernLaterLinesOnly_EachLineKeepingItsArrivalBudget()
        {
            var arrangement = new LineArrangement();

            arrangement.Run(LineInputs.SetTimeout("s-1", TimeSpan.FromMilliseconds(100)));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            arrangement.Run(LineInputs.SetTimeout("s-2", TimeSpan.FromSeconds(90)));
            arrangement.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", ""));
            arrangement.Run(LineInputs.ResetTimeout("r-1"));
            arrangement.Run(LineInputs.Line("a-3", CommandIntent.Navigate, "u", ""));

            var admits = arrangement.Record.Admits;
            Assert.Equal(TimeSpan.FromSeconds(10), admits[0].Meaning.EffectiveTimeout);
            Assert.Equal("default", admits[0].Meaning.TimeoutSource);
            Assert.Equal(TimeSpan.FromMilliseconds(100), admits[1].Cut.Bound);
            Assert.Equal("set", admits[1].Meaning.TimeoutSource);
            Assert.Equal(TimeSpan.FromMilliseconds(100), admits[2].Meaning.EffectiveTimeout);
            Assert.Equal(TimeSpan.FromSeconds(90), admits[3].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(90), admits[4].Meaning.EffectiveTimeout);
            Assert.Equal("set", admits[4].Meaning.TimeoutSource);
            Assert.Equal(TimeSpan.FromSeconds(10), admits[5].Cut.Bound);
            Assert.Equal("reset", admits[5].Meaning.TimeoutSource);
            Assert.Equal(3, arrangement.Browser.Performs.Count);
            Assert.Equal(TimeSpan.FromMilliseconds(100), arrangement.Browser.Performs[0].Cut.Bound);
            ResultRequest set = arrangement.Record.Results[0];
            Assert.Equal(ObjectiveResultKind.Succeeded, set.Result.Kind);
            Assert.Null(set.AttemptId);
            Assert.Equal(DiagnosticsCollection.NotApplicable, set.Result.Observations.DiagnosticsCollection);
        }

        // [Constraint] a set just outside 100 ms to 90 s is admitted and recorded as a truthful failure with no
        //   browser call and no issuance; the old setting and its source stay for later lines.
        [Fact]
        public void SetOutsideTheRange_RecordsABlockingFailure_WithoutBrowserCall_AndKeepsTheSetting()
        {
            var arrangement = new LineArrangement();
            arrangement.Run(LineInputs.SetTimeout("s-1", TimeSpan.FromMilliseconds(100)));

            LineAnswer below = arrangement.Run(LineInputs.SetTimeout("s-2", TimeSpan.FromMilliseconds(99)));
            LineAnswer above = arrangement.Run(LineInputs.SetTimeout("s-3", TimeSpan.FromMilliseconds(90001)));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));

            Assert.Equal(LineStatus.FailedStop, below.Status);
            Assert.Equal(LineStatus.FailedStop, above.Status);
            ResultRequest failed = arrangement.Record.Results[1];
            Assert.Equal(ObjectiveResultKind.Failed, failed.Result.Kind);
            Assert.Null(failed.AttemptId);
            CommandObservations observations = failed.Result.Observations;
            Assert.Equal(DiagnosticsCollection.NotApplicable, observations.DiagnosticsCollection);
            Assert.Null(observations.EffectStarted);
            Assert.False(observations.CompletionObserved);
            Assert.Null(observations.Elapsed);
            Assert.Null(observations.Observed);
            Assert.Equal(ObjectiveResultKind.Failed, arrangement.Record.Results[2].Result.Kind);
            AdmitRequest later = arrangement.Record.Admits[3];
            Assert.Equal(TimeSpan.FromMilliseconds(100), later.Cut.Bound);
            Assert.Equal("set", later.Meaning.TimeoutSource);
            Assert.Single(arrangement.Browser.Performs);
            BoundaryRequest end = arrangement.Capture.Boundaries[3];
            Assert.Equal(BoundaryPhase.EndFailed, end.Phase);
            Assert.Equal(TriggerClass.BlockingFailure, end.TriggerClass);
        }

        // [Constraint] observation mapping field by field: the browser's details, diagnostics, polls (false stays
        //   false), collection standing, provider code, start, delivery, completion and closing observation are
        //   copied unchanged; Elapsed is measured from arrival to that closing observation.
        [Fact]
        public void Run_MapsAConcludedOperationsObservations_FieldByField()
        {
            var arrangement = new LineArrangement();
            EffectFacts facts = LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            arrangement.Browser.OnPerform = request => facts;

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal(ContinuationKind.Continue, answer.Continuation);
            CommandObservations observed = Assert.Single(arrangement.Record.Results).Result.Observations;
            Assert.Equal("provider-7", observed.ProviderCode);
            Assert.Equal(facts.Details, observed.Details);
            ResultDiagnostic diagnostic = Assert.Single(observed.Diagnostics);
            Assert.Equal("console", diagnostic.Kind);
            Assert.Equal("bounded message", diagnostic.Message);
            Assert.Equal(17, diagnostic.OmittedBytes);
            Assert.Same(facts.Diagnostics[0].Observed, diagnostic.Observed);
            Assert.Equal(DiagnosticsCollection.Interrupted, observed.DiagnosticsCollection);
            Assert.Equal(2, observed.Polls.Length);
            Assert.Equal(0, observed.Polls[0].Index);
            Assert.False(observed.Polls[0].Satisfied);
            Assert.Same(facts.Polls[0].Observed, observed.Polls[0].Observed);
            Assert.True(observed.Polls[1].Satisfied);
            Assert.Null(observed.Session);
            Assert.Same(facts.Started, observed.EffectStarted);
            Assert.True(observed.EffectObserved);
            Assert.True(observed.CompletionObserved);
            Assert.Same(facts.Ended, observed.Observed);
            Assert.Equal(TimeSpan.FromTicks(5000), observed.Elapsed);
        }

        // [Constraint] a missing closing observation is no duration: Elapsed and Observed stay null and no other clock
        //   is read; a measured zero stays a known zero.
        [Fact]
        public void Elapsed_IsNull_WhenNoClosingObservationWasObtained()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.FreshIssued, 0, true, null);

            arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));

            CommandObservations observed = Assert.Single(arrangement.Record.Results).Result.Observations;
            Assert.Null(observed.Elapsed);
            Assert.Null(observed.Observed);
            Assert.Null(arrangement.Capture.Boundaries[1].Observed);
        }

        [Fact]
        public void Elapsed_KeepsAMeasuredZero_WhenTheClosingObservationEqualsArrival()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, IssueStatus.FreshIssued, 0, true, LineInputs.At(LineInputs.ArrivalTick));

            arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));

            TimeSpan? elapsed = Assert.Single(arrangement.Record.Results).Result.Observations.Elapsed;
            Assert.True(elapsed.HasValue);
            Assert.Equal(TimeSpan.Zero, elapsed.Value);
        }

        // [Constraint] an arrival whose domain is unestablished stays exactly so: it is the admission's Started
        //   unchanged and gives no duration; the line still runs on its raw arrival timestamp.
        [Fact]
        public void Elapsed_IsNull_WhenTheArrivalDomainIsUnestablished()
        {
            var arrangement = new LineArrangement();
            ObservationTime unestablished = LineInputs.Unestablished(LineInputs.ArrivalTick);
            LineContext context = LineInputs.Context(arrangement.Time.GetTimestamp(), unestablished);

            LineAnswer answer = arrangement.Protocol.Run(context, LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""), CancellationToken.None);

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Same(unestablished, Assert.Single(arrangement.Record.Admits).Started);
            Assert.Null(Assert.Single(arrangement.Record.Results).Result.Observations.Elapsed);
        }

        // [Constraint] an issued operation answering unknown records uncertainty under its own attempt by its own
        //   facts: ProviderLost when EndedByLoss names a loss, else CompletionUnobserved when delivery was observed,
        //   else DeliveryUnconfirmed; never a result.
        [Fact]
        public void UnknownIssuedOperation_RecordsUncertaintyByItsOwnFacts()
        {
            Assert.Equal(UncertaintyKind.ProviderLost, IssuedUnknown(4, false).Kind);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, IssuedUnknown(0, true).Kind);
            UncertaintyRequest unconfirmed = IssuedUnknown(0, false);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, unconfirmed.Kind);
            Assert.NotNull(unconfirmed.AttemptId);
            Assert.Equal("provider-7", unconfirmed.Observations.ProviderCode);
            Assert.Equal(2, unconfirmed.Observations.Polls.Length);
        }

        private static UncertaintyRequest IssuedUnknown(long endedByLoss, bool delivered)
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, endedByLoss, delivered, LineInputs.At(6000));

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));

            Assert.Equal(LineStatus.FailedStop, answer.Status);
            Assert.Empty(arrangement.Record.Results);
            UncertaintyRequest recorded = Assert.Single(arrangement.Record.Uncertainties);
            Assert.Equal(arrangement.Browser.Performs[0].Attempt.AttemptId, recorded.AttemptId);
            BoundaryRequest end = arrangement.Capture.Boundaries[1];
            Assert.Equal(BoundaryPhase.EndFailed, end.Phase);
            Assert.Equal(endedByLoss > 0 ? TriggerClass.InterruptionOrBoundaryLoss : (TriggerClass?)null, end.TriggerClass);
            return recorded;
        }

        // [Constraint] a conclusion records Completed even when its answer also names a loss (twin of ProviderLost).
        [Fact]
        public void ConcludedOperation_RecordsItsConclusion_EvenWithALossNamed()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.FreshIssued, 4, true, LineInputs.At(6000));

            arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));

            Assert.Empty(arrangement.Record.Uncertainties);
            ResultRequest result = Assert.Single(arrangement.Record.Results);
            Assert.Equal(ObjectiveResultKind.Failed, result.Result.Kind);
            Assert.NotNull(result.AttemptId);
        }

        // [Constraint] an unissued state-changing withdrawal records nothing and gains no permission: its protection
        //   closes NotPerformed and the line answers Cancelled; a non-fresh issuance (NotStarted) likewise records
        //   nothing and answers Refused.
        [Fact]
        public void UnissuedStateChangingAnswer_RecordsNothing_AndClosesItsProtectionNotPerformed()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Cancelled, null, null, 0, false, LineInputs.At(2000));
            LineAnswer withdrawn = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.NotStarted, null, IssueStatus.Uncertain, 0, false, LineInputs.At(2000));
            LineAnswer notStarted = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "x"));

            Assert.Equal(LineStatus.Cancelled, withdrawn.Status);
            Assert.Equal(LineStatus.Refused, notStarted.Status);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Capture.Boundaries[3].Phase);
            Assert.Null(arrangement.Capture.Boundaries[3].TriggerClass);
        }

        // [Constraint] a verification whose answer names a loss records Completed Unobservable with a null attempt,
        //   keeping its returned polls, details and diagnostics; without a loss its unknown stays unfinished as
        //   Uncertain(CompletionUnobserved).
        [Fact]
        public void VerificationEndedByLoss_RecordsUnobservable_KeepingItsEvidence()
        {
            var arrangement = new LineArrangement();
            EffectFacts facts = LineInputs.Effect(EffectStatus.CompletionUnknown, null, null, 2, false, LineInputs.At(6000));
            arrangement.Browser.OnPerform = request => facts;

            LineAnswer answer = arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyCollection, "expected"));

            PerformRequest perform = Assert.Single(arrangement.Browser.Performs);
            Assert.Null(perform.Attempt);
            Assert.Equal("expected", Assert.Single(perform.ExpectedValues));
            ResultRequest result = Assert.Single(arrangement.Record.Results);
            Assert.Null(result.AttemptId);
            Assert.Equal(ObjectiveResultKind.Unobservable, result.Result.Kind);
            Assert.Equal(facts.Details, result.Result.Observations.Details);
            Assert.Equal(2, result.Result.Observations.Polls.Length);
            Assert.Single(result.Result.Observations.Diagnostics);
            BoundaryRequest end = arrangement.Capture.Boundaries[1];
            Assert.True(end.Verification);
            Assert.Equal(BoundaryPhase.EndFailed, end.Phase);
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, end.TriggerClass);
            Assert.Equal(LineStatus.FailedContinue, answer.Status);

            var twin = new LineArrangement();
            twin.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, null, 0, false, LineInputs.At(6000));
            twin.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "expected"));
            Assert.Empty(twin.Record.Results);
            UncertaintyRequest unfinished = Assert.Single(twin.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, unfinished.Kind);
            Assert.Null(unfinished.AttemptId);
        }

        // [Constraint] a Neutral standalone wait ended by a loss records Uncertain(ProviderLost) with a null attempt,
        //   never a neutral result it did not reach; an actual neutral expiry is WaitExpired and answers Neutral; a
        //   verification wait ended by a loss records Unobservable.
        [Fact]
        public void Waits_MapTheirLossAndExpiry_ByWaitIntent()
        {
            var lost = new LineArrangement();
            lost.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, null, 3, false, LineInputs.At(6000));
            lost.Run(LineInputs.Wait("w-1", WaitIntent.Neutral));
            Assert.Empty(lost.Record.Results);
            UncertaintyRequest providerLost = Assert.Single(lost.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.ProviderLost, providerLost.Kind);
            Assert.Null(providerLost.AttemptId);
            Assert.Equal("provider-7", providerLost.Observations.ProviderCode);

            var expired = new LineArrangement();
            expired.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, null, 0, false, LineInputs.At(6000));
            LineAnswer neutral = expired.Run(LineInputs.Wait("w-2", WaitIntent.Neutral));
            Assert.Equal(LineStatus.Neutral, neutral.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, Assert.Single(expired.Record.Results).Result.Kind);
            Assert.Equal(BoundaryPhase.EndSucceeded, expired.Capture.Boundaries[1].Phase);

            var verification = new LineArrangement();
            verification.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, null, 3, false, LineInputs.At(6000));
            verification.Run(LineInputs.Wait("w-3", WaitIntent.Verification));
            Assert.Equal(ObjectiveResultKind.Unobservable, Assert.Single(verification.Record.Results).Result.Kind);
            Assert.True(verification.Capture.Boundaries[0].Verification);
        }

        // [Constraint] an admitted read-only line's withdrawn response keeps its returned observations as
        //   Uncertain(CompletionUnobserved), null attempt, with no result, delivery or loss claimed.
        [Fact]
        public void ReadOnlyWithdrawal_KeepsItsReturnedObservations_AsCompletionUnobserved()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Cancelled, null, null, 0, false, LineInputs.At(3000));

            LineAnswer answer = arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));

            Assert.Equal(LineStatus.Cancelled, answer.Status);
            UncertaintyRequest kept = Assert.Single(arrangement.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, kept.Kind);
            Assert.Null(kept.AttemptId);
            Assert.False(kept.Observations.EffectObserved);
            Assert.Equal(3000, kept.Observations.Observed.ReceiptTick);
            Assert.Empty(arrangement.Record.Results);
        }

        // [Constraint] verification and wait polling at the private 20 ms interval, unchanged, with no attempt; one
        //   operation call per line, also when its answer is unknown.
        [Fact]
        public void ReadOnlyLines_PollAtTheTwentyMillisecondInterval_AndAreAskedOnce()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, null, 0, false, LineInputs.At(6000));

            arrangement.Run(LineInputs.Wait("w-1", WaitIntent.Verification));
            arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));

            Assert.Equal(2, arrangement.Browser.Performs.Count);
            foreach (PerformRequest request in arrangement.Browser.Performs)
            {
                Assert.Equal(TimeSpan.FromMilliseconds(20), request.PollInterval);
                Assert.Null(request.Attempt);
            }
        }

        // [Constraint] an establish line admits with an empty session id; each distinct member process is recorded
        //   once as a Participant before the result; the session answer's reference becomes the record's session and,
        //   as Established, the current one later lines act in.
        [Fact]
        public void EstablishSession_RecordsParticipantsOnceBeforeTheResult_AndMakesTheSessionCurrent()
        {
            var arrangement = new LineArrangement();
            SessionRef session = LineInputs.Session(1);
            var members = ImmutableArray.Create(LineInputs.Member(41, 1), LineInputs.Member(42, 2), LineInputs.Member(41, 1));
            arrangement.Browser.OnEstablish = request => LineInputs.Established(session, members, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);

            LineAnswer answer = arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "https://site/login", ""));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "https://site/next", ""));

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal("", arrangement.Record.Admits[0].Meaning.SessionId);
            EstablishSessionRequest establish = Assert.Single(arrangement.Browser.Establishes);
            Assert.Equal("https://site/login", establish.StartLocation);
            Assert.Same(LineInputs.Binding, establish.Binding);
            Assert.Same(LineInputs.Scope, establish.Scope);
            Assert.Equal(new[] { "record:admit", "capture:Start", "browser:establish", "record:lifecycle", "record:lifecycle", "record:result", "capture:EndSucceeded" }, Head(arrangement.Log.Calls(), 7));
            Assert.Equal(2, arrangement.Record.Lifecycles.Count);
            LifecycleFact first = arrangement.Record.Lifecycles[0].Fact;
            Assert.Equal(LifecycleFactKind.Participant, first.Kind);
            Assert.Equal(41, first.Participant.Pid);
            Assert.Equal(members[0].StartTime, first.Participant.StartTime);
            Assert.Equal("BrowserMember", first.Participant.Role);
            Assert.Equal(42, arrangement.Record.Lifecycles[1].Fact.Participant.Pid);
            Assert.NotEqual(first.Identity, arrangement.Record.Lifecycles[1].Fact.Identity);
            ResultRequest result = arrangement.Record.Results[0];
            Assert.Equal(establish.Attempt.AttemptId, result.AttemptId);
            CommandObservations observed = result.Result.Observations;
            Assert.Equal("session-1", observed.Session.SessionId);
            Assert.Equal(1, observed.Session.Occurrence);
            Assert.Equal(DiagnosticsCollection.NotCollected, observed.DiagnosticsCollection);
            Assert.Empty(observed.Diagnostics);
            Assert.Equal("open-code", observed.ProviderCode);
            Assert.Equal("session-1", arrangement.Record.Admits[1].Meaning.SessionId);
            Assert.Same(session, arrangement.Browser.Performs[0].Session);
        }

        // [Constraint] a session reference on a Failed answer is a known association, not success: it is recorded
        //   but no session becomes current; an Established answer with no reference claims none.
        [Fact]
        public void EstablishSession_RecordsAFailedAnswersAssociation_WithoutACurrentSession()
        {
            var failed = new LineArrangement();
            failed.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), ImmutableArray<ProcessRef>.Empty, SessionStatus.Failed, IssueStatus.FreshIssued, 0, false);
            LineAnswer answer = failed.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            failed.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.FailedStop, answer.Status);
            ResultRequest result = failed.Record.Results[0];
            Assert.Equal(ObjectiveResultKind.Failed, result.Result.Kind);
            Assert.Equal("session-1", result.Result.Observations.Session.SessionId);
            Assert.Equal("", failed.Record.Admits[1].Meaning.SessionId);
            Assert.Null(failed.Browser.Performs[0].Session);

            var anonymous = new LineArrangement();
            anonymous.Browser.OnEstablish = request => LineInputs.Established(null, ImmutableArray<ProcessRef>.Empty, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);
            anonymous.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            anonymous.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            Assert.Null(anonymous.Record.Results[0].Result.Observations.Session);
            Assert.Null(anonymous.Browser.Performs[0].Session);
        }

        // [Constraint] an establish line whose own call a loss ended records ProviderLost under its attempt with the
        //   association kept, makes no session current, and attributes that loss to itself; an Expired establishment,
        //   its own cut lapsing before provider work, records Failed.
        [Fact]
        public void EstablishSession_EndedByALoss_RecordsProviderLost_AndAnExpiryRecordsFailed()
        {
            var lost = new LineArrangement();
            lost.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), ImmutableArray<ProcessRef>.Empty, SessionStatus.Unknown, IssueStatus.FreshIssued, 5, false);
            LineAnswer answer = lost.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            lost.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.FailedStop, answer.Status);
            UncertaintyRequest uncertain = Assert.Single(lost.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.ProviderLost, uncertain.Kind);
            Assert.Equal(lost.Browser.Establishes[0].Attempt.AttemptId, uncertain.AttemptId);
            Assert.Equal("session-1", uncertain.Observations.Session.SessionId);
            Assert.Null(lost.Browser.Performs[0].Session);

            var attributed = new LineArrangement();
            attributed.Browser.OnEstablish = lost.Browser.OnEstablish;
            attributed.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            Assert.Same(attributed.Record.LastAdmission.Reference, attributed.Protocol.AttributedCommand(5));

            var expired = new LineArrangement();
            expired.Browser.OnEstablish = request => LineInputs.Established(null, ImmutableArray<ProcessRef>.Empty, SessionStatus.Expired, null, 0, false);
            expired.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            ResultRequest failed = Assert.Single(expired.Record.Results);
            Assert.Equal(ObjectiveResultKind.Failed, failed.Result.Kind);
            Assert.Null(failed.AttemptId);
        }

        [Fact]
        public void EstablishSession_RecordsNothing_WhenItsIssuanceWasNotFresh()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), ImmutableArray<ProcessRef>.Empty, SessionStatus.NotStarted, IssueStatus.StaleAuthority, 0, false);

            LineAnswer answer = arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Empty(arrangement.Record.Lifecycles);
            Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Capture.Boundaries[1].Phase);
        }

        // [Constraint] an end line takes its session from its exact EndSessionRequest; only Ended clears it.
        [Fact]
        public void EndSession_TakesItsSessionFromTheRequest_AndOnlyEndedClearsIt()
        {
            var arrangement = new LineArrangement();
            arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            arrangement.Browser.OnEnd = request => LineInputs.Ended(SessionEndStatus.Failed, IssueStatus.FreshIssued);
            LineAnswer failed = arrangement.Run(LineInputs.Line("x-1", CommandIntent.EndSession, "", ""));
            arrangement.Browser.OnEnd = request => LineInputs.Ended(SessionEndStatus.Ended, IssueStatus.FreshIssued);
            LineAnswer ended = arrangement.Run(LineInputs.Line("x-2", CommandIntent.EndSession, "", ""));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));

            Assert.Equal(LineStatus.FailedStop, failed.Status);
            Assert.Equal(LineStatus.Passed, ended.Status);
            Assert.Equal("session-1", arrangement.Record.Admits[1].Meaning.SessionId);
            Assert.Equal("session-1", arrangement.Record.Admits[2].Meaning.SessionId);
            Assert.Equal("session-1", arrangement.Browser.Ends[1].Session.SessionId);
            ObservedSession recorded = arrangement.Record.Results[2].Result.Observations.Session;
            Assert.Equal("session-1", recorded.SessionId);
            Assert.Equal(1, recorded.Occurrence);
            Assert.Equal("", arrangement.Record.Admits[3].Meaning.SessionId);
            Assert.Null(arrangement.Browser.Performs[0].Session);
        }

        // [Constraint] a retried line asks for the same attempt, so the record's issuance gate (not a new attempt)
        //   decides; its non-fresh answer records nothing.
        [Fact]
        public void RetriedLine_AsksForTheSameAttempt_AndRecordsNothingForANonFreshIssuance()
        {
            var arrangement = new LineArrangement();
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", "");
            arrangement.Run(line);
            CommandAdmission first = arrangement.Record.LastAdmission;
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, first, RefusalExplanation.None);
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.NotStarted, null, IssueStatus.ExistingResult, 0, false, LineInputs.At(6000));

            LineAnswer retry = arrangement.Run(line);

            Assert.Equal(LineStatus.Refused, retry.Status);
            Assert.Equal(arrangement.Browser.Performs[0].Attempt.AttemptId, arrangement.Browser.Performs[1].Attempt.AttemptId);
            Assert.Same(first.Reference, arrangement.Browser.Performs[1].Attempt.Command);
            Assert.Single(arrangement.Record.Results);
        }

        // [Constraint] the answer follows the durable receipt: a receipt electing the terminal answers Terminal with
        //   it, Durable; a continued soft failure FailedContinue.
        [Fact]
        public void Run_AnswersFromTheDurableReceipt()
        {
            var terminal = new TerminalSnapshot("t-1", TerminalOutcome.Failed, 1, 101, LineInputs.At(7000), new TerminalBasis(BasisKind.Command, "adm-1"));
            var stopped = new LineArrangement();
            stopped.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            stopped.Record.OnResult = request => ScriptedRecord.Receipt(ContinuationKind.Stop, terminal);
            LineAnswer answer = stopped.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            Assert.Equal(LineStatus.Terminal, answer.Status);
            Assert.Same(terminal, answer.Terminal);
            Assert.Equal(TerminalPersistence.Durable, answer.Persistence);
            Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            Assert.Equal(TriggerClass.BlockingFailure, stopped.Capture.Boundaries[1].TriggerClass);

            var soft = new LineArrangement();
            soft.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
            LineAnswer continued = soft.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));
            Assert.Equal(LineStatus.FailedContinue, continued.Status);
            Assert.Equal(ContinuationKind.Continue, continued.Continuation);
            Assert.Null(continued.Terminal);
            Assert.Equal(TriggerClass.ContinuedFailure, soft.Capture.Boundaries[1].TriggerClass);

            var threshold = new LineArrangement();
            threshold.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
            threshold.Record.OnResult = request => ScriptedRecord.Receipt(ContinuationKind.Stop, terminal);
            threshold.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));
            Assert.Equal(TriggerClass.ContinuationThreshold, threshold.Capture.Boundaries[1].TriggerClass);
        }

        private static string[] Head(string[] calls, int count)
        {
            var head = new string[Math.Min(count, calls.Length)];
            Array.Copy(calls, head, head.Length);
            return head;
        }
    }
}
