// ◆ Cases for AuthoredLineProtocol (Run, SettleOwed, AttributedCommand) over scripted record, browser and capture
//   offers, controlled time and test-owned rendezvous: mapping, sessions, boundaries, owed facts and read-back.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class AuthoredLineProtocolUnitTest
    {
        [Fact]
        public void ExactReadBindingAndReference_FoldOnlyAscii_WithoutReplayingTheLine()
        {
            foreach (bool rowMismatch in new[] { false, true })
            foreach (bool ascii in new[] { true, false })
            {
                var a = new LineArrangement();
                string requested = ascii ? "exec-1" : "\u00c9xec-1";
                string returned = ascii ? "EXEC-1" : "\u00e9xec-1";
                var binding = new ExecutionBinding(LineInputs.Binding.Root, requested, LineInputs.Binding.ActivationId);
                var grant = new WriterGrant(binding, "holder-1", 3, "fence-1", GrantPurpose.Live);
                var settings = new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false);
                var context = new LineContext(binding, grant, LineInputs.Scope, settings, a.Time.GetTimestamp(), LineInputs.At(0));
                a.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, new CommandAdmission(new CommandReference(requested, "admission", 1),
                    request.Meaning, EffectiveClassification.Blocking, request.Started, 10), RefusalExplanation.None);
                a.Record.OnRead = read =>
                {
                    var pinOwner = new ExecutionBinding(binding.Root, rowMismatch ? requested : returned, binding.ActivationId);
                    var pin = new ExecutionHistoryPin(pinOwner, 11, 256, new string('a', 64));
                    if (read.Selection.Kind == ExecutionReadKind.Summary)
                    {
                        var activation = new ActivationSnapshot(binding, "invocation", null, settings, null, null, null, 1, "meaning", 3);
                        return new ReadExecutionResult(new ExecutionReadPage(pin, read.Selection, new ExecutionSummary(activation, null, null, 1, 1, 0, null, false)));
                    }
                    CommandAdmission admitted = a.Record.LastAdmission;
                    var stored = new CommandAdmission(new CommandReference(rowMismatch ? returned : requested, admitted.Reference.AdmissionId, admitted.Reference.Sequence),
                        admitted.Meaning, admitted.Classification, admitted.Started, admitted.Revision);
                    var fact = new CommandFact(stored, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.Succeeded, null), UncertaintyKind.None, null, ContinuationKind.Continue, 0, 11);
                    return new ReadExecutionResult(new ExecutionReadPage(pin, read.Selection, new CommandReadPage(ImmutableArray.Create(fact), ExecutionPageEnd.Complete, null)));
                };
                LineAnswer answer = a.Protocol.Run(context, LineInputs.SetTimeout("ascii-binding", TimeSpan.FromSeconds(5)), CancellationToken.None);
                Assert.Equal(ascii ? LineStatus.Passed : LineStatus.Unestablished, answer.Status);
                Assert.Empty(a.Browser.Performs);
                Assert.Empty(a.Record.Results);
            }
        }

        [Fact]
        public void ReadBack_ScanReachingItsOriginalCut_ReleasesStateAndAllowsAFreshLaterCaller()
        {
            var a = new LineArrangement();
            string attempt = null;
            a.Record.OnResult = request => request.AttemptId == null ? ScriptedRecord.Refused(RefusalExplanation.Foreign) : ScriptedRecord.Receipt(ContinuationKind.Stop, null);
            a.Browser.OnPerform = request =>
            {
                attempt = request.Attempt.AttemptId;
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            };
            var cursor = new ExecutionReadCursor("expired-scan");
            a.Record.OnRead = request =>
            {
                a.Time.Advance(request.Cut.Bound);
                return new ReadExecutionResult(ReadExecutionStatus.Scanning,
                    new ExecutionReadProgress(ScriptedRecord.Pin(a.Record.LastAdmission, null), 0, 80, cursor));
            };
            Assert.Equal(LineStatus.Unestablished, a.Run(LineInputs.Line("expiry", CommandIntent.EnterText, "#name", "x")).Status);
            Assert.Single(a.Record.Reads);
            Assert.Same(cursor, Assert.Single(a.Record.ReleasedReads));
            Assert.Single(a.Record.Results);
            a.Record.OnRead = request => ScriptedRecord.Holding(request, a.Record.LastAdmission, CommandStage.Issued, attempt);
            Assert.Equal(OwedLineFacts.None, a.Protocol.SettleOwed(a.LaterCut, CancellationToken.None));
            Assert.True(a.Record.Reads[1].Cut.EntryTimestamp > a.Record.Reads[0].Cut.EntryTimestamp);
            Assert.Equal(a.Record.Reads[0].Cut.Bound, a.Record.Reads[1].Cut.Bound);
            Assert.Single(a.Browser.Performs);
        }

        [Fact]
        public void RetriedRead_DoesNotUseASummaryFromADifferentPin()
        {
            var a = new LineArrangement();
            AuthoredLine line = LineInputs.Line("pin-mismatch", CommandIntent.ActivateTarget, "#go", "");
            a.Run(line);
            CommandAdmission admitted = a.Record.LastAdmission;
            ObjectiveResult result = a.Record.Results[0].Result;
            a.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, admitted, RefusalExplanation.None);
            a.Record.OnRead = request =>
            {
                ReadExecutionResult selected = ScriptedRecord.Committed(request, admitted, CommandStage.Completed, result,
                    UncertaintyKind.None, ContinuationKind.Continue, null);
                if (request.Selection.Kind != ExecutionReadKind.Summary) return selected;
                ExecutionHistoryPin pin = selected.Page.Pin;
                return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(pin.Binding, pin.Revision + 1,
                    pin.CommittedEndOffset, pin.TailDigest), request.Selection, selected.Page.Summary));
            };
            Assert.Equal(LineStatus.Unestablished, a.Run(line).Status);
            Assert.NotNull(a.Record.Reads[1].Expectation.ExactPin);
            Assert.Single(a.Browser.Performs);
            Assert.Single(a.Record.Results);
        }

        [Fact]
        public void ReadBack_NonadvancingScanReturnsOwedAndReleasesItsState()
        {
            var a = new LineArrangement();
            a.Record.OnResult = request => ScriptedRecord.Refused(RefusalExplanation.Foreign);
            a.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            var cursor = new ExecutionReadCursor("stalled-scan");
            a.Record.OnRead = request => new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ScriptedRecord.Pin(a.Record.LastAdmission, null), 0, 80, cursor));
            Assert.Equal(LineStatus.Unestablished, a.Run(LineInputs.Line("stalled", CommandIntent.EnterText, "#name", "x")).Status);
            Assert.Equal(2, a.Record.Reads.Count);
            Assert.Same(cursor, Assert.Single(a.Record.ReleasedReads));
            Assert.Single(a.Browser.Performs);
            Assert.Single(a.Record.Results);
        }

        [Fact]
        public void RetriedRead_ScansExactReference_ThenReadsTerminalAtTheSamePin()
        {
            var a = new LineArrangement();
            AuthoredLine line = LineInputs.Line("read-scan", CommandIntent.ActivateTarget, "#go", "");
            a.Run(line);
            CommandAdmission admitted = a.Record.LastAdmission;
            ObjectiveResult result = a.Record.Results[0].Result;
            a.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, admitted, RefusalExplanation.None);
            var cursor = new ExecutionReadCursor("command-scan");
            ExecutionHistoryPin pin = ScriptedRecord.Pin(admitted, null);
            int calls = 0;
            a.Record.OnRead = request =>
            {
                calls++;
                if (calls == 1) return new ReadExecutionResult(ReadExecutionStatus.Scanning,
                    new ExecutionReadProgress(pin, 0, 40, cursor));
                return ScriptedRecord.Committed(request, admitted, CommandStage.Completed, result,
                    UncertaintyKind.None, ContinuationKind.Continue, null);
            };
            LineContext context = a.Arrive();
            Assert.Equal(LineStatus.Passed, a.Protocol.Run(context, line, CancellationToken.None).Status);
            Assert.Equal(3, a.Record.Reads.Count);
            Assert.Equal(ExecutionReadKind.CommandReference, a.Record.Reads[0].Selection.Kind);
            Assert.Same(admitted.Reference, a.Record.Reads[0].Selection.Reference);
            Assert.Same(cursor, a.Record.Reads[1].Continuation);
            Assert.Equal(ExecutionReadKind.Summary, a.Record.Reads[2].Selection.Kind);
            Assert.Equal(pin.TailDigest, a.Record.Reads[2].Expectation.ExactPin.TailDigest);
            Assert.Equal(pin.Revision, a.Record.Reads[2].Expectation.ExactPin.Revision);
            foreach (ReadExecutionRequest read in a.Record.Reads)
            {
                Assert.Equal(context.ArrivalTimestamp, read.Cut.EntryTimestamp);
                Assert.Same(a.PageBudget, read.PageBudget);
                Assert.Same(a.WorkBudget, read.WorkBudget);
            }
            Assert.Same(cursor, Assert.Single(a.Record.ReleasedReads));
            Assert.Single(a.Browser.Performs);
        }

        [Fact]
        public void ReadBack_ReaderCapacityKeepsFactsOwed_AndLaterScanningProgressSettlesWithoutReplay()
        {
            var a = new LineArrangement();
            string attempt = null;
            a.Browser.OnPerform = request =>
            {
                attempt = request.Attempt.AttemptId;
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            };
            a.Record.OnResult = request => request.AttemptId == null ? ScriptedRecord.Refused(RefusalExplanation.Foreign) : ScriptedRecord.Receipt(ContinuationKind.Stop, null);
            a.Record.OnRead = request => new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
            Assert.Equal(LineStatus.Unestablished, a.Run(LineInputs.Line("capacity", CommandIntent.EnterText, "#name", "x")).Status);
            Assert.Single(a.Record.Results);
            var cursor = new ExecutionReadCursor("later-scan");
            int calls = 0;
            a.Record.OnRead = request => ++calls == 1 ? new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ScriptedRecord.Pin(a.Record.LastAdmission, null), 0, 80, cursor))
                : ScriptedRecord.Holding(request, a.Record.LastAdmission, CommandStage.Issued, attempt);
            Assert.Equal(OwedLineFacts.None, a.Protocol.SettleOwed(a.LaterCut, CancellationToken.None));
            Assert.Equal(attempt, a.Record.Results[1].AttemptId);
            Assert.Same(cursor, Assert.Single(a.Record.ReleasedReads));
            Assert.Single(a.Browser.Performs);
            Assert.Equal(a.LaterCut, a.Record.Reads[2].Cut);
        }

        [Fact]
        public void ReadBack_CancelledAfterScan_ReleasesItsCursorAndKeepsTheOriginalAttemptOwed()
        {
            var a = new LineArrangement();
            a.Record.OnResult = request => ScriptedRecord.Refused(RefusalExplanation.Foreign);
            a.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            using (var cancelled = new CancellationTokenSource())
            {
                var cursor = new ExecutionReadCursor("cancelled-scan");
                a.Record.OnRead = request =>
                {
                    cancelled.Cancel();
                    return new ReadExecutionResult(ReadExecutionStatus.Scanning,
                        new ExecutionReadProgress(ScriptedRecord.Pin(a.Record.LastAdmission, null), 0, 80, cursor));
                };
                Assert.Equal(LineStatus.Unestablished, a.Protocol.Run(a.Arrive(), LineInputs.Line("cancel", CommandIntent.EnterText, "#name", "x"), cancelled.Token).Status);
                Assert.Single(a.Record.Reads);
                Assert.Same(cursor, Assert.Single(a.Record.ReleasedReads));
                Assert.Single(a.Record.Results);
                Assert.Equal(OwedLineFacts.Owed, a.Protocol.SettleOwed(a.LaterCut, cancelled.Token));
                Assert.Single(a.Browser.Performs);
            }
        }

        // [Constraint] session protocol facts cross the same lossless line mapping as effects, including missing
        //   arrays, null entries/text, omission bytes and original time objects; success never manufactures coverage.
        [Fact]
        public void SessionDiagnosticMapping_PreservesActualFieldsAndEveryCollectionState()
        {
            foreach (DiagnosticsCollection collection in new[] { DiagnosticsCollection.NotCollected, DiagnosticsCollection.Interrupted, DiagnosticsCollection.Observed })
            foreach (ImmutableArray<DiagnosticEntry> entries in new[] { default(ImmutableArray<DiagnosticEntry>), ImmutableArray<DiagnosticEntry>.Empty,
                ImmutableArray.Create<DiagnosticEntry>(null, new DiagnosticEntry("mega.http.response.v1", "", 0, LineInputs.At(31)), new DiagnosticEntry(null, null, 19, null)) })
            {
                SessionAnswer original = LineInputs.Established(LineInputs.Session(2), ImmutableArray<ProcessRef>.Empty, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);
                var answer = new SessionAnswer(original.Status, original.Session, original.Members, original.Capture, original.ProviderCode, original.Started, original.DeliveryObserved, original.CompletionObserved, original.Observed, original.Refusal, original.Issuance, original.Issued, original.EndedByLoss, entries, collection);
                var end = new SessionEndAnswer(SessionEndStatus.Ended, "closed", original.Started, true, true, original.Observed, BrowserRefusal.None, IssueStatus.FreshIssued, null, 0, entries, collection);
                CommandObservations establish = LineOutcomeRules.OfEstablish(answer, LineInputs.At(1));
                CommandObservations ending = LineOutcomeRules.OfEnd(end, original.Session, LineInputs.At(1));
                foreach (CommandObservations mapped in new[] { establish, ending })
                {
                    Assert.Equal(collection, mapped.DiagnosticsCollection);
                    Assert.Equal(entries.IsDefault, mapped.Diagnostics.IsDefault);
                    if (entries.IsDefault) continue;
                    Assert.Equal(entries.Length, mapped.Diagnostics.Length);
                    for (int at = 0; at < entries.Length; at++)
                    {
                        if (entries[at] == null) { Assert.Null(mapped.Diagnostics[at]); continue; }
                        Assert.Equal(entries[at].Kind, mapped.Diagnostics[at].Kind);
                        Assert.Equal(entries[at].Message, mapped.Diagnostics[at].Message);
                        Assert.Equal(entries[at].OmittedBytes, mapped.Diagnostics[at].OmittedBytes);
                        Assert.Same(entries[at].Observed, mapped.Diagnostics[at].Observed);
                    }
                    Assert.Equal("session-2", mapped.Session.SessionId);
                    Assert.Equal(2, mapped.Session.Occurrence);
                    Assert.Same(original.Observed, mapped.Observed);
                    Assert.Same(original.Started, mapped.EffectStarted);
                }
            }
        }

        [Fact]
        public void ReadSelection_SurvivesAdmissionAndDispatch_WhenTheOperationExpiresWithZeroObservations()
        {
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextContent, BrowserReadKind.ControlValue })
            {
                var arrangement = new LineArrangement();
                var read = new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty);
                var line = new AuthoredLine("same-id", 1, "same command", CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, "#target", "same qualifier", ImmutableArray.Create("expected"), "g", "p", ImmutableArray.Create("same", "raw"), "", read);
                arrangement.Browser.OnPerform = request => new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Failed, false, false, "expired-before-observation",
                    ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty,
                    null, LineInputs.At(6000), BrowserRefusal.None, null, null, 0);
                Assert.Equal(LineStatus.FailedContinue, arrangement.Run(line).Status);
                Assert.Same(read, Assert.Single(arrangement.Record.Admits).Meaning.ReadSelection);
                Assert.Same(read, Assert.Single(arrangement.Browser.Performs).ReadSelection);
                ResultRequest result = Assert.Single(arrangement.Record.Results);
                Assert.Empty(result.Result.Observations.Polls);
                Assert.Empty(result.Result.Observations.Details);
                Assert.False(result.Result.Observations.CompletionObserved);
            }
        }
        [Fact]
        public void Run_RefusesAMalformedLine_BeforeAdmissionWithNoCall()
        {
            var arrangement = new LineArrangement();
            var malformed = new AuthoredLine("a-1", 1, "click", CommandIntent.ActivateTarget, WaitIntent.Neutral, null, "#go", "", ImmutableArray<string>.Empty, "", "", ImmutableArray.Create("click"), "", BrowserReadSelection.None);

            LineAnswer answer = arrangement.Run(malformed);

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Empty(arrangement.Log.Calls());
        }

        // [Constraint] a line's Target is non-null, and an empty one means the row has none: a line with a null Target
        //   is malformed and refused before admission with no call; the same line with an empty target is admitted.
        [Fact]
        public void Run_RefusesALineWithANullTarget_BeforeAdmissionWithNoCall()
        {
            var arrangement = new LineArrangement();

            LineAnswer endWithoutTarget = arrangement.Run(LineInputs.Line("x-1", CommandIntent.EndSession, null, ""));
            LineAnswer clickWithoutTarget = arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, null, ""));

            Assert.Equal(LineStatus.Refused, endWithoutTarget.Status);
            Assert.Equal(LineStatus.Refused, clickWithoutTarget.Status);
            Assert.Empty(arrangement.Log.Calls());
            arrangement.Run(LineInputs.Line("x-2", CommandIntent.EndSession, "", ""));
            Assert.Equal("", Assert.Single(arrangement.Browser.Ends).AuthoredTarget);
        }

        // [Constraint] two cuts, each named for what it covers: the arrival cut (the line's budget from the arrival
        //   timestamp, stamped once, never restarted) reaches admission, the Start boundary and the browser operation
        //   unchanged; the settlement cut (a private ten seconds stamped when the operation returned) reaches the
        //   result record and the closing boundary, so it starts after the operation's own time, not at arrival. A
        //   delay before Run spends the line's own budget, and the arrival observation is the admission's Started,
        //   unchanged.
        [Fact]
        public void Run_StampsTheOperationCutFromArrival_AndASettlementCutWhenTheOperationReturns()
        {
            var arrangement = new LineArrangement();
            LineContext context = arrangement.Arrive();
            arrangement.Time.Advance(TimeSpan.FromSeconds(3));
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "typed value");
            arrangement.Browser.OnPerform = request =>
            {
                arrangement.Time.Advance(TimeSpan.FromSeconds(2));
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            };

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
            Assert.Equal(TimeSpan.FromSeconds(10), result.Cut.Bound);
            Assert.Equal(arrangement.Time.GetTimestamp(), result.Cut.EntryTimestamp);
            Assert.NotEqual(admit.Cut.EntryTimestamp, result.Cut.EntryTimestamp);
            Assert.Same(admission.Reference, result.Command);
            Assert.Equal(perform.Attempt.AttemptId, result.AttemptId);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(admit.Cut, arrangement.Capture.Boundaries[0].Cut);
            Assert.Equal(result.Cut, arrangement.Capture.Boundaries[1].Cut);
            foreach (BoundaryRequest boundary in arrangement.Capture.Boundaries)
            {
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
            LineAnswer limit = arrangement.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Refused, limit.Status);
            Assert.Equal("admission Refused (CommandLimitReached)", limit.Message);
            Assert.Equal(ContinuationKind.Stop, limit.Continuation);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Unavailable, null, RefusalExplanation.None);
            LineAnswer unavailable = arrangement.Run(LineInputs.Line("a-3", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Refused, unavailable.Status);
            Assert.Equal("admission Unavailable", unavailable.Message);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Uncertain, null, RefusalExplanation.None);
            LineAnswer uncertain = arrangement.Run(LineInputs.Line("a-4", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Unestablished, uncertain.Status);
            Assert.Equal(ContinuationKind.Stop, uncertain.Continuation);
            Assert.Null(uncertain.Terminal);
            Assert.Equal(TerminalPersistence.NotApplicable, uncertain.Persistence);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Cancelled, null, RefusalExplanation.None);
            LineAnswer cancelled = arrangement.Run(LineInputs.Line("a-5", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Cancelled, cancelled.Status);
            Assert.Equal(ContinuationKind.Stop, cancelled.Continuation);
            arrangement.Record.OnAdmit = request => null;
            LineAnswer absent = arrangement.Run(LineInputs.Line("a-6", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Refused, absent.Status);
            Assert.Equal("the record gave no admission answer", absent.Message);
            Assert.Equal(ContinuationKind.Stop, absent.Continuation);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Accepted, null, RefusalExplanation.None);
            LineAnswer unnamed = arrangement.Run(LineInputs.Line("a-7", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Refused, unnamed.Status);
            Assert.Equal("the record's admission answer Accepted named no admission", unnamed.Message);
            Assert.Equal(ContinuationKind.Stop, unnamed.Continuation);

            Assert.Equal(Enumerable.Repeat("record:admit", 7), arrangement.Log.Calls());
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
        //   browser call and no issuance; the old setting and its source stay for later lines. Under the record's
        //   Blocking classification (scripted) its closing boundary names BlockingFailure.
        [Fact]
        public void SetOutsideTheRange_RecordsAFailure_WithoutBrowserCall_AndKeepsTheSetting()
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
        //   else DeliveryUnconfirmed; never a result. The line answers Unestablished: an uncertainty asserts neither
        //   success nor an observed failure.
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

            Assert.Equal(LineStatus.Unestablished, answer.Status);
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
        //   its own cut lapsing before provider work, records Failed. The lost line answers Unestablished.
        [Fact]
        public void EstablishSession_EndedByALoss_RecordsProviderLost_AndAnExpiryRecordsFailed()
        {
            var lost = new LineArrangement();
            lost.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), ImmutableArray<ProcessRef>.Empty, SessionStatus.Unknown, IssueStatus.FreshIssued, 5, false);
            LineAnswer answer = lost.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            lost.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            Assert.Equal(LineStatus.Unestablished, answer.Status);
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

        // [Constraint] a retried line (its admission answered Existing) asks no operation and opens no protection: it
        //   answers from the committed command read back exactly (binding, admission revision, its own cut), so no
        //   effect or observation repeats and no earlier issuance is adopted.
        [Fact]
        public void RetriedLine_AsksNoOperation_AndAnswersFromTheCommittedCommand()
        {
            var arrangement = new LineArrangement();
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", "");
            arrangement.Run(line);
            CommandAdmission first = arrangement.Record.LastAdmission;
            ObjectiveResult committed = arrangement.Record.Results[0].Result;
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, first, RefusalExplanation.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Committed(request, first, CommandStage.Completed, committed, UncertaintyKind.None, ContinuationKind.Continue, null);
            arrangement.Log.Clear();

            LineContext retryContext = arrangement.Arrive();
            LineAnswer retry = arrangement.Protocol.Run(retryContext, line, CancellationToken.None);

            Assert.Equal(LineStatus.Passed, retry.Status);
            Assert.Equal(ContinuationKind.Continue, retry.Continuation);
            Assert.All(arrangement.Log.Calls(), call => Assert.True(call == "record:admit" || call == "record:read"));
            ReadExecutionRequest read = Assert.Single(arrangement.Record.Reads.Where(request => request.Selection.Kind == ExecutionReadKind.CommandReference));
            ReadExecutionRequest summary = Assert.Single(arrangement.Record.Reads.Where(request => request.Selection.Kind == ExecutionReadKind.Summary));
            Assert.Same(first.Reference, read.Selection.Reference);
            Assert.Equal(ScriptedRecord.Pin(first, null).TailDigest, summary.Expectation.ExactPin.TailDigest);
            Assert.Equal(read.Cut, summary.Cut);
            Assert.Same(LineInputs.Binding, read.Binding);
            Assert.Equal(first.Revision, read.Expectation.MinimumRevision);
            Assert.Equal(retryContext.ArrivalTimestamp, read.Cut.EntryTimestamp);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Results);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
        }

        // [Constraint] a retried verification is not observed a second time, and a retried line whose command is
        //   Uncertain, still unfinished or unreadable answers Unestablished from that truth without recording
        //   anything, so no Failed of the retry's own is ever recorded under the earlier issuance.
        [Fact]
        public void RetriedLines_NeverOperateAgain_WhateverTheCommittedStage()
        {
            var verification = new LineArrangement();
            AuthoredLine verify = LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e");
            verification.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
            verification.Run(verify);
            CommandAdmission checkedOnce = verification.Record.LastAdmission;
            verification.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, checkedOnce, RefusalExplanation.None);
            verification.Record.OnRead = request => ScriptedRecord.Committed(request, checkedOnce, CommandStage.Completed, verification.Record.Results[0].Result, UncertaintyKind.None, ContinuationKind.Continue, null);
            Assert.Equal(LineStatus.FailedContinue, verification.Run(verify).Status);
            Assert.Single(verification.Browser.Performs);
            Assert.Single(verification.Record.Results);

            var uncertain = new LineArrangement();
            AuthoredLine action = LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x");
            uncertain.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 0, false, LineInputs.At(6000));
            uncertain.Run(action);
            CommandAdmission issued = uncertain.Record.LastAdmission;
            uncertain.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, issued, RefusalExplanation.None);
            uncertain.Record.OnRead = request => ScriptedRecord.Committed(request, issued, CommandStage.Uncertain, null, UncertaintyKind.DeliveryUnconfirmed, ContinuationKind.Continue, null);
            Assert.Equal(LineStatus.Unestablished, uncertain.Run(action).Status);
            uncertain.Record.OnRead = request => ScriptedRecord.Committed(request, issued, CommandStage.Issued, null, UncertaintyKind.None, ContinuationKind.Continue, null);
            Assert.Equal(LineStatus.Unestablished, uncertain.Run(action).Status);
            uncertain.Record.OnRead = request => ScriptedRecord.Read(ReadExecutionStatus.Changing);
            Assert.Equal(LineStatus.Unestablished, uncertain.Run(action).Status);
            Assert.Single(uncertain.Browser.Performs);
            Assert.Empty(uncertain.Record.Results);
            Assert.Single(uncertain.Record.Uncertainties);
            Assert.Equal(2, uncertain.Capture.Boundaries.Count);
        }

        // [Constraint] a conclusion other than Failed without FreshIssued, for a line that asked issuance, contradicts
        //   the answer's own contract: it records nothing (never sent to the pre-issuance route as a success).
        [Fact]
        public void UnissuedSuccess_RecordsNothing_AndClosesNotPerformed()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Empty(arrangement.Record.Results);
            Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Capture.Boundaries[1].Phase);
        }

        // [Constraint] the answer follows the durable receipt: a receipt electing the terminal answers Terminal with
        //   it, Durable (a terminal its receipt did not elect is not claimed: its own result answers); a continued soft
        //   failure FailedContinue; a durable result whose receipt is missing has no answer to freeze and answers
        //   Unestablished.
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

            var earlier = new LineArrangement();
            earlier.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            earlier.Record.OnResult = request => new ResultAnswer(ResultStatus.Accepted, new CommandReceipt(null, ContinuationKind.Stop, false, terminal, 100), RefusalExplanation.None);
            LineAnswer underEarlier = earlier.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            Assert.Equal(LineStatus.FailedStop, underEarlier.Status);
            Assert.Null(underEarlier.Terminal);

            var unreceipted = new LineArrangement();
            unreceipted.Record.OnResult = request => new ResultAnswer(ResultStatus.Accepted, null, RefusalExplanation.None);
            LineAnswer unfrozen = unreceipted.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            Assert.Equal(LineStatus.Unestablished, unfrozen.Status);
            Assert.Equal(ContinuationKind.Stop, unfrozen.Continuation);
        }

        // [Constraint] a record that honors the cut it is given (as the real history committer does: a lapsed cut is
        //   Expired), answering Accepted with a continuing receipt otherwise.
        private static void HonorTheCut(LineArrangement arrangement)
        {
            arrangement.Record.OnResult = request => request.Cut.Lapsed(arrangement.Time.GetElapsedTime(request.Cut.EntryTimestamp))
                ? ScriptedRecord.Status(ResultStatus.Expired)
                : ScriptedRecord.Receipt(ContinuationKind.Continue, null);
        }

        // [Constraint] REQ-021 and REQ-023 together: a verification that fails at its polling expiry has spent its
        //   whole operation cut, yet its already-obtained result is recorded under the separate settlement cut, so a
        //   record that honors the cut accepts it and the line answers FailedContinue (the run continues) with its
        //   frozen result recorded once, no operation repeated and the one ending sent under the same settlement cut.
        //   The line runs under a non-default 2 s budget while the settlement stays the fixed 10 s (its store call
        //   itself takes 3 s, which a settlement bounded by the line's budget would not survive). A healthy ordinary
        //   line under the same record is recorded and passes.
        [Fact]
        public void FailedVerification_SpendingItsWholeOperationBudget_IsRecordedUnderTheSettlementCut_AndContinues()
        {
            var neighbour = new LineArrangement();
            HonorTheCut(neighbour);
            Assert.Equal(LineStatus.Passed, neighbour.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x")).Status);

            var arrangement = new LineArrangement();
            HonorTheCut(arrangement);
            Func<ResultRequest, ResultAnswer> honoring = arrangement.Record.OnResult;
            arrangement.Record.OnResult = request =>
            {
                arrangement.Time.Advance(TimeSpan.FromSeconds(3));
                return honoring(request);
            };
            Assert.Equal(LineStatus.Passed, arrangement.Run(LineInputs.SetTimeout("s-1", TimeSpan.FromSeconds(2))).Status);
            int resultsBefore = arrangement.Record.Results.Count;
            int boundariesBefore = arrangement.Capture.Boundaries.Count;
            long returned = 0;
            arrangement.Browser.OnPerform = request =>
            {
                arrangement.Time.Advance(request.Cut.Bound);
                returned = arrangement.Time.GetTimestamp();
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
            };

            LineAnswer answer = arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));

            Assert.Equal(LineStatus.FailedContinue, answer.Status);
            Assert.Equal(ContinuationKind.Continue, answer.Continuation);
            PerformRequest perform = Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(TimeSpan.FromSeconds(2), perform.Cut.Bound);
            Assert.True(perform.Cut.Lapsed(arrangement.Time.GetElapsedTime(perform.Cut.EntryTimestamp)));
            Assert.Equal(resultsBefore + 1, arrangement.Record.Results.Count);
            ResultRequest result = arrangement.Record.Results[resultsBefore];
            Assert.Equal(ObjectiveResultKind.Failed, result.Result.Kind);
            Assert.Equal(TimeSpan.FromSeconds(10), result.Cut.Bound);
            Assert.Equal(returned, result.Cut.EntryTimestamp);
            Assert.Equal(boundariesBefore + 2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(perform.Cut, arrangement.Capture.Boundaries[boundariesBefore].Cut);
            Assert.Equal(result.Cut, arrangement.Capture.Boundaries[boundariesBefore + 1].Cut);
            Assert.Equal(TriggerClass.ContinuedFailure, arrangement.Capture.Boundaries[boundariesBefore + 1].TriggerClass);
            Assert.Empty(arrangement.Record.Reads);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None));
            Assert.Equal(resultsBefore + 1, arrangement.Record.Results.Count);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] a settlement the record could not make durable within its own cut (the record honors the cut
        //   and the ten seconds lapse inside the store call) keeps the obtained result owed in custody: the line
        //   answers Unestablished, never FailedContinue over an owed result, sends no closing boundary yet, repeats no
        //   operation and admits no further line; a later SettleOwed under its own cut resends the exact frozen
        //   result, then the one ending, and nothing more.
        [Fact]
        public void SettlementCutLapsing_KeepsTheObtainedResultOwed_WithoutReplay_UntilSettleOwedRecordsIt()
        {
            var arrangement = new LineArrangement();
            HonorTheCut(arrangement);
            Func<ResultRequest, ResultAnswer> honoring = arrangement.Record.OnResult;
            arrangement.Record.OnResult = request =>
            {
                arrangement.Time.Advance(TimeSpan.FromSeconds(11));
                return honoring(request);
            };
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));

            LineAnswer answer = arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Results);
            Assert.Single(arrangement.Capture.Boundaries);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Verify("v-2", CommandIntent.VerifyProperty, "e")).Status);
            Assert.Single(arrangement.Record.Admits);

            arrangement.Record.OnResult = honoring;
            var own = new MonotonicCut(arrangement.Time.GetTimestamp(), TimeSpan.FromSeconds(10));
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(own, CancellationToken.None);

            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(2, arrangement.Record.Results.Count);
            Assert.Same(arrangement.Record.Results[0].Result, arrangement.Record.Results[1].Result);
            Assert.Equal(own, arrangement.Record.Results[1].Cut);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(own, arrangement.Capture.Boundaries[1].Cut);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Empty(arrangement.Record.Reads);
        }

        // [Constraint] the caller's token is the withdrawal authority at settlement: a record that honors both the cut
        //   and the token answers Cancelled to a result written after the caller withdrew, so the obtained failed
        //   result stays owed, the line answers Unestablished and Stop (never FailedContinue, no continuation forced
        //   after the withdrawal won), no ending is sent yet, and nothing is repeated.
        [Fact]
        public void WithdrawalDuringTheOperation_ReachesTheSettlement_AndLeavesTheResultOwed()
        {
            var arrangement = new LineArrangement();
            HonorTheCut(arrangement);
            arrangement.Record.HonorsToken = true;
            using (var withdrawal = new CancellationTokenSource())
            {
                arrangement.Browser.OnPerform = request =>
                {
                    withdrawal.Cancel();
                    return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
                };

                LineAnswer answer = arrangement.Protocol.Run(arrangement.Arrive(), LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"), withdrawal.Token);

                Assert.Equal(LineStatus.Unestablished, answer.Status);
                Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            }
            Assert.Single(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Results);
            Assert.Single(arrangement.Capture.Boundaries);
            var own = new MonotonicCut(arrangement.Time.GetTimestamp(), TimeSpan.FromSeconds(10));
            Assert.Equal(OwedLineFacts.Owed, arrangement.Protocol.SettleOwed(own, new CancellationToken(true)));
            Assert.Equal(2, arrangement.Record.Results.Count);
            Assert.Single(arrangement.Capture.Boundaries);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(own, CancellationToken.None));
            Assert.Equal(3, arrangement.Record.Results.Count);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Single(arrangement.Browser.Performs);
        }

        private static string[] Head(string[] calls, int count)
        {
            var head = new string[Math.Min(count, calls.Length)];
            Array.Copy(calls, head, head.Length);
            return head;
        }




        [Fact]
        public void SettleOwed_AnswersNone_WithoutACall_WhenNothingIsHeld()
        {
            var arrangement = new LineArrangement();

            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            arrangement.Log.Clear();
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));

            Assert.Empty(arrangement.Log.Calls());
        }

        // [Constraint] a result the record could not make durable stays frozen: each SettleOwed resends the exact same
        //   values under its own cut, the closing boundary follows only once the result is durable, then None; the
        //   browser is never called again and no new line is admitted while the fact is owed. The line answers
        //   Unestablished: its answer cannot be frozen while its result is owed.
        [Fact]
        public void OwedResult_IsResentWithItsExactValues_UnderEachLaterCut_ThenSettles()
        {
            var arrangement = new LineArrangement();
            arrangement.Record.OnResult = request => ScriptedRecord.Status(ResultStatus.Unavailable);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            LineAnswer blocked = arrangement.Run(LineInputs.Line("a-2", CommandIntent.ActivateTarget, "#go", ""));
            OwedLineFacts stillOwed = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Record.OnResult = null;
            arrangement.Time.Advance(TimeSpan.FromSeconds(1));
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);
            arrangement.Log.Clear();
            OwedLineFacts after = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(LineStatus.Refused, blocked.Status);
            Assert.Equal(OwedLineFacts.Owed, stillOwed);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(OwedLineFacts.None, after);
            Assert.Empty(arrangement.Log.Calls());
            Assert.Single(arrangement.Record.Admits);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(3, arrangement.Record.Results.Count);
            ResultRequest first = arrangement.Record.Results[0];
            for (int at = 1; at < 3; at++)
            {
                ResultRequest resent = arrangement.Record.Results[at];
                Assert.Same(first.Result, resent.Result);
                Assert.Same(first.Command, resent.Command);
                Assert.Equal(first.AttemptId, resent.AttemptId);
                Assert.Same(first.Grant, resent.Grant);
            }
            Assert.Equal(arrangement.LaterCut, arrangement.Record.Results[1].Cut);
            Assert.Equal(arrangement.LastCut, arrangement.Record.Results[2].Cut);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            BoundaryRequest end = arrangement.Capture.Boundaries[1];
            Assert.Equal(BoundaryPhase.EndSucceeded, end.Phase);
            Assert.Equal(arrangement.LastCut, end.Cut);
            Assert.Equal(6000, end.Observed.ReceiptTick);
        }

        // [Constraint] Participants precede the result: an owed Participant stops the later values. A Participant the
        //   record refused for good does not: the result and boundary are still sent, and the answer is
        //   RefusedParticipantOnly (never None): the line stays held, no further line is admitted, and the next call
        //   resends only the refused fact, exactly; an exact retry the record then accepts settles it to None.
        [Fact]
        public void SettleOwed_StopsAtAnOwedParticipant_AndReportsAParticipantOnlyRefusal()
        {
            var arrangement = new LineArrangement();
            var members = ImmutableArray.Create(LineInputs.Member(41, 1), LineInputs.Member(42, 2));
            arrangement.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), members, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);
            arrangement.Record.OnLifecycle = request => new LifecycleAnswer(LifecycleStatus.Unavailable, null, null, 0, RefusalExplanation.None);

            arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            Assert.Single(arrangement.Record.Lifecycles);
            Assert.Empty(arrangement.Record.Results);

            arrangement.Record.OnLifecycle = request => request.Fact.Participant.Pid == 41
                ? new LifecycleAnswer(LifecycleStatus.Refused, null, null, 0, RefusalExplanation.Invalid)
                : new LifecycleAnswer(LifecycleStatus.Accepted, request.Fact, null, 51, RefusalExplanation.None);
            OwedLineFacts refused = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Log.Clear();
            OwedLineFacts again = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);
            LineAnswer held = arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));

            Assert.Equal(OwedLineFacts.RefusedParticipantOnly, refused);
            Assert.Equal(ObjectiveResultKind.Succeeded, Assert.Single(arrangement.Record.Results).Result.Kind);
            Assert.Equal(BoundaryPhase.EndSucceeded, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(OwedLineFacts.RefusedParticipantOnly, again);
            Assert.Equal(new[] { "record:lifecycle" }, arrangement.Log.Calls());
            Assert.Same(arrangement.Record.Lifecycles[0].Fact, arrangement.Record.Lifecycles[3].Fact);
            Assert.Equal(LineStatus.Refused, held.Status);
            Assert.Single(arrangement.Record.Admits);

            arrangement.Record.OnLifecycle = null;
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None));
            Assert.Same(arrangement.Record.Lifecycles[0].Fact, arrangement.Record.Lifecycles[4].Fact);
            Assert.Equal(LineStatus.Passed, arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", "")).Status);
        }

        // [Constraint] Refused(Foreign) to the null-attempt pre-issuance route is no issuance certificate: the one
        //   read-back is ReadExecution of the exact binding pinned at the admission's revision, under the line's cut;
        //   only a committed command holding this line's own attempt lets the same result be recorded under it.
        [Fact]
        public void ForeignPreIssuanceResult_IsReadBack_AndRecordedUnderTheOriginalAttemptOnlyWhenIssued()
        {
            var arrangement = new LineArrangement();
            arrangement.Record.OnResult = request => request.AttemptId == null ? ScriptedRecord.Refused(RefusalExplanation.Foreign) : ScriptedRecord.Receipt(ContinuationKind.Stop, null);
            string asked = null;
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, arrangement.Record.LastAdmission, CommandStage.Issued, asked);

            LineContext context = arrangement.Arrive();
            arrangement.Browser.OnPerform = request =>
            {
                asked = request.Attempt.AttemptId;
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            };
            LineAnswer answer = arrangement.Protocol.Run(context, LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"), CancellationToken.None);

            Assert.Equal(LineStatus.FailedStop, answer.Status);
            Assert.Equal(new[] { "record:admit", "capture:Start", "browser:perform", "record:result", "record:read", "record:result", "capture:EndFailed" }, arrangement.Log.Calls());
            ReadExecutionRequest read = Assert.Single(arrangement.Record.Reads);
            Assert.Same(LineInputs.Binding, read.Binding);
            Assert.Equal(arrangement.Record.LastAdmission.Revision, read.Expectation.MinimumRevision);
            Assert.Null(read.Expectation.TerminalIdentity);
            Assert.Equal(arrangement.Record.Admits[0].Cut, read.Cut);
            Assert.Null(arrangement.Record.Results[0].AttemptId);
            Assert.Equal(asked, arrangement.Record.Results[1].AttemptId);
            Assert.Same(arrangement.Record.Results[0].Result, arrangement.Record.Results[1].Result);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] a read-back showing another attempt, or no command with the full reference, keeps the real
        //   refusal: nothing is recorded under any attempt, the refusal is kept and reported, and each later call
        //   reads again rather than choosing an attempt; the line answers Unestablished.
        [Fact]
        public void ForeignReadBack_ShowingAnotherAttemptOrNoCommand_KeepsTheRefusal()
        {
            var other = ForeignReadBack((admission, request) => ScriptedRecord.Holding(request, admission, CommandStage.Issued, "another-attempt"));
            Assert.Equal(2, other.Record.Reads.Count);
            Assert.Null(Assert.Single(other.Record.Results).AttemptId);

            var foreignReference = ForeignReadBack((admission, request) => ScriptedRecord.Holding(request, new CommandAdmission(new CommandReference(LineInputs.ExecutionId, admission.Reference.AdmissionId, admission.Reference.Sequence + 1), admission.Meaning, admission.Classification, admission.Started, admission.Revision), CommandStage.Issued, "x"));
            foreach (ResultRequest result in foreignReference.Record.Results) Assert.Null(result.AttemptId);
        }

        private static LineArrangement ForeignReadBack(Func<CommandAdmission, ReadExecutionRequest, ReadExecutionResult> read)
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            arrangement.Record.OnResult = request => ScriptedRecord.Refused(RefusalExplanation.Foreign);
            arrangement.Record.OnRead = request => read(arrangement.Record.LastAdmission, request);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));
            OwedLineFacts later = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(OwedLineFacts.Refused, later);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            return arrangement;
        }

        // [Constraint] a Changing, unreadable or still-Admitted read-back, or one the line's own ended cut answered
        //   Expired, keeps the result owed; the later SettleOwed reads again under its own cut and, once the read shows
        //   this attempt issued, records the frozen result under it with no new attempt and no browser call; meanwhile
        //   the line answers Unestablished.
        [Fact]
        public void UnsettledReadBack_StaysOwed_AndSettlesUnderTheLaterCallsCut()
        {
            var arrangement = new LineArrangement();
            string asked = null;
            arrangement.Browser.OnPerform = request =>
            {
                asked = request.Attempt.AttemptId;
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, null, 0, false, LineInputs.At(6000));
            };
            arrangement.Record.OnResult = request => request.AttemptId == null ? ScriptedRecord.Refused(RefusalExplanation.Foreign) : ScriptedRecord.Receipt(ContinuationKind.Stop, null);
            arrangement.Record.OnRead = request => ScriptedRecord.Read(ReadExecutionStatus.Changing);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));
            arrangement.Record.OnRead = request => ScriptedRecord.Read(ReadExecutionStatus.Expired);
            OwedLineFacts expired = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, arrangement.Record.LastAdmission, CommandStage.Admitted, null);
            OwedLineFacts admitted = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, arrangement.Record.LastAdmission, CommandStage.Issued, asked);
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(OwedLineFacts.Owed, expired);
            Assert.Equal(OwedLineFacts.Owed, admitted);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(4, arrangement.Record.Reads.Count);
            Assert.Equal(arrangement.LastCut, arrangement.Record.Reads[3].Cut);
            Assert.Equal(2, arrangement.Record.Results.Count);
            ResultRequest underAttempt = arrangement.Record.Results[1];
            Assert.Equal(asked, underAttempt.AttemptId);
            Assert.Equal(arrangement.LastCut, underAttempt.Cut);
            Assert.Same(arrangement.Record.Results[0].Result, underAttempt.Result);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(arrangement.LastCut, arrangement.Capture.Boundaries[1].Cut);
        }

        // [Constraint] the attribution pair: null while the line is in progress, then the full reference its admission
        //   answered for the sequence its own answer's EndedByLoss named; a later line clears the earlier pair as it
        //   begins, so no loss is attributed to a line that is still running; null for another sequence and for 0.
        [Fact]
        public void AttributedCommand_IsNullWhileInProgress_ThenNamesTheReturnedLine()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 4, true, LineInputs.At(6000));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            CommandReference first = arrangement.Record.LastAdmission.Reference;
            Assert.Same(first, arrangement.Protocol.AttributedCommand(4));
            CommandReference duringOld, duringOwn;
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 6, true, LineInputs.At(6000));
            using (var hold = new Rendezvous())
            {
                arrangement.Browser.OperationHold = hold;
                using (var line = new BackgroundLine(() => arrangement.Run(LineInputs.Line("a-2", CommandIntent.ActivateTarget, "#go", ""))))
                {
                    hold.AwaitEntered();
                    duringOld = arrangement.Protocol.AttributedCommand(4);
                    duringOwn = arrangement.Protocol.AttributedCommand(6);
                    hold.Release();
                    line.Join();
                }
            }
            arrangement.Browser.OperationHold = null;

            Assert.Null(duringOld);
            Assert.Null(duringOwn);
            CommandReference second = arrangement.Record.LastAdmission.Reference;
            Assert.NotSame(first, second);
            Assert.Same(second, arrangement.Protocol.AttributedCommand(6));
            Assert.Null(arrangement.Protocol.AttributedCommand(4));
            Assert.Null(arrangement.Protocol.AttributedCommand(3));
            Assert.Null(arrangement.Protocol.AttributedCommand(0));
            Assert.Equal(UncertaintyKind.ProviderLost, arrangement.Record.Uncertainties[1].Kind);

            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            arrangement.Run(LineInputs.Line("a-3", CommandIntent.ActivateTarget, "#go", ""));
            Assert.Null(arrangement.Protocol.AttributedCommand(6));
        }

        // [Constraint] while the line's operation is still acting (the deadline course's position), no line fact is
        //   frozen yet: SettleOwed answers None and sends nothing, and the withdrawal reaching the operation is the
        //   caller's own token; the returned unknown is then recorded once under its attempt and the line answers
        //   Unestablished.
        [Fact]
        public void HeldOperation_LeavesNothingOwedYet_AndItsWithdrawalIsTheCallersToken()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 0, false, LineInputs.At(6000));
            using (var withdrawal = new CancellationTokenSource())
            using (var hold = new Rendezvous())
            {
                arrangement.Browser.OperationHold = hold;
                using (var line = new BackgroundLine(() => arrangement.Protocol.Run(arrangement.Arrive(), LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"), withdrawal.Token)))
                {
                    hold.AwaitEntered();
                    OwedLineFacts during = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
                    withdrawal.Cancel();
                    hold.Release();
                    LineAnswer answer = line.Join();

                    Assert.Equal(OwedLineFacts.None, during);
                    Assert.Equal(LineStatus.Unestablished, answer.Status);
                }
                Assert.True(Assert.Single(arrangement.Browser.Tokens).IsCancellationRequested);
            }
            UncertaintyRequest recorded = Assert.Single(arrangement.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, recorded.Kind);
            Assert.Equal(arrangement.Browser.Performs[0].Attempt.AttemptId, recorded.AttemptId);
            Assert.Empty(arrangement.Record.Lifecycles);
        }

        // [Constraint] while Run's own store call is still acting, its frozen facts belong to Run: a concurrent
        //   SettleOwed answers Owed and sends nothing (no duplicate or reordered write); once Run returns them
        //   durable, SettleOwed answers None.
        [Fact]
        public void ConcurrentSettleOwed_WhileRunHoldsItsFrozenFacts_SendsNothing()
        {
            var arrangement = new LineArrangement();
            OwedLineFacts during;
            LineAnswer answer;
            using (var hold = new Rendezvous())
            {
                arrangement.Record.ResultHold = hold;
                using (var line = new BackgroundLine(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""))))
                {
                    hold.AwaitEntered();
                    during = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
                    hold.Release();
                    answer = line.Join();
                }
            }
            arrangement.Record.ResultHold = null;

            Assert.Equal(OwedLineFacts.Owed, during);
            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Single(arrangement.Record.Results);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None));
            Assert.Single(arrangement.Record.Results);
        }

        // [Constraint] the caller obligation capture relies on (this unit is the only caller of RecordCommandBoundary):
        //   Run calls Start synchronously, so while that call has not returned, no operation and no ending of the
        //   command reaches capture, a concurrent SettleOwed finds nothing frozen (None) and sends nothing, and a
        //   concurrent line is refused without a call. The call's actual completion is the case's own release; the
        //   line's cut expiring meanwhile (the controlled clock passes its budget) completes nothing. After the release
        //   the line progresses healthily (Start, then the operation, then the one ending) and nothing stays owed,
        //   even under a record that honors its cut: the spent operation cut does not reach the settlement.
        [Fact]
        public void HeldStartBoundary_ReachesNoOperationOrEnding_AndConcurrentSettlementSendsNothing_UntilTheCallReturns()
        {
            var arrangement = new LineArrangement();
            HonorTheCut(arrangement);
            OwedLineFacts during;
            LineAnswer concurrent;
            string[] callsDuring, callsAfterExpiry;
            int boundariesDuring, boundariesAfterExpiry;
            LineAnswer answer;
            using (var hold = new Rendezvous())
            {
                arrangement.Capture.OnBoundary = request =>
                {
                    if (request.Phase == BoundaryPhase.Start) hold.Enter();
                    return new BoundaryAnswer(request.Phase == BoundaryPhase.Start ? BoundaryStatus.Protected : BoundaryStatus.Released, null, null);
                };
                using (var line = new BackgroundLine(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""))))
                {
                    hold.AwaitEntered();
                    during = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
                    concurrent = arrangement.Run(LineInputs.Line("a-2", CommandIntent.ActivateTarget, "#go", ""));
                    callsDuring = arrangement.Log.Calls();
                    boundariesDuring = arrangement.Capture.Boundaries.Count;
                    arrangement.Time.Advance(TimeSpan.FromHours(1));
                    callsAfterExpiry = arrangement.Log.Calls();
                    boundariesAfterExpiry = arrangement.Capture.Boundaries.Count;
                    hold.Release();
                    answer = line.Join();
                }
            }
            arrangement.Capture.OnBoundary = null;

            Assert.Equal(OwedLineFacts.None, during);
            Assert.Equal(LineStatus.Refused, concurrent.Status);
            Assert.Equal(new[] { "record:admit", "capture:Start" }, callsDuring);
            Assert.Equal(1, boundariesDuring);
            Assert.Equal(callsDuring, callsAfterExpiry);
            Assert.Equal(1, boundariesAfterExpiry);
            Assert.Equal(BoundaryPhase.Start, arrangement.Capture.Boundaries[0].Phase);
            Assert.Equal(new[] { "record:admit", "capture:Start", "browser:perform", "record:result", "capture:EndSucceeded" }, arrangement.Log.Calls());
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Same(arrangement.Capture.Boundaries[0].Command, arrangement.Capture.Boundaries[1].Command);
            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Single(arrangement.Record.Admits);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Reads);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None));
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(LineStatus.Passed, arrangement.Run(LineInputs.Line("a-3", CommandIntent.ActivateTarget, "#go", "")).Status);
        }

        // [Constraint] an uncertainty the record refused for good is kept and reported (Refused), and its closing
        //   boundary is still sent; the line answers Unestablished, since its answer cannot be frozen.
        [Fact]
        public void RefusedUncertainty_IsKeptAndReported_AndItsBoundaryStillCloses()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            arrangement.Record.OnUncertainty = request => new UncertaintyAnswer(ResultStatus.Refused, null, RefusalExplanation.Conflict);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(OwedLineFacts.Refused, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
            Assert.Equal(2, arrangement.Record.Uncertainties.Count);
            Assert.Same(arrangement.Record.Uncertainties[0].Observations, arrangement.Record.Uncertainties[1].Observations);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
        }

        // [Constraint] an exception from AdmitCommand reaches the caller and holds nothing (no admitted identity is
        //   known, no protection was asked); the next line runs normally (healthy neighbour).
        [Fact]
        public void AdmissionException_ReachesTheCaller_HoldsNothing_AndTheNextLineRuns()
        {
            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("record defect");
            arrangement.Record.OnAdmit = request => { throw failure; };

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"))));

            Assert.Single(arrangement.Record.Admits);
            Assert.Empty(arrangement.Capture.Boundaries);
            Assert.Empty(arrangement.Browser.Performs);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
            arrangement.Record.OnAdmit = null;
            Assert.Equal(LineStatus.Passed, arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x")).Status);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] before any provider call (the Start boundary throws): nothing was issued, so the held line
        //   records nothing and SettleOwed closes its protection NotPerformed with no read-back. The unit admits no
        //   further line, before or after that settlement, and the provider is never called; the healthy neighbour
        //   (the same line without the fault) passes.
        [Fact]
        public void StartBoundaryException_SettlesNotPerformed_WithNoRecordWriteOrProviderCall()
        {
            var neighbour = new LineArrangement();
            Assert.Equal(LineStatus.Passed, neighbour.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x")).Status);

            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("capture defect");
            arrangement.Capture.OnBoundary = request => { throw failure; };

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"))));
            arrangement.Capture.OnBoundary = null;
            LineAnswer held = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y"));
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            LineAnswer after = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y"));
            OwedLineFacts again = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.Refused, held.Status);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(LineStatus.Refused, after.Status);
            Assert.Equal(OwedLineFacts.None, again);
            Assert.Empty(arrangement.Record.Reads);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Empty(arrangement.Record.Results);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            BoundaryRequest closed = arrangement.Capture.Boundaries[1];
            Assert.Same(arrangement.Capture.Boundaries[0].Command, closed.Command);
            Assert.Equal(BoundaryPhase.NotPerformed, closed.Phase);
            Assert.Equal(arrangement.LaterCut, closed.Cut);
            Assert.Empty(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Admits);
        }

        // [Constraint] after the provider call was asked (it throws), issuance may have happened: the held line is
        //   settled only by the exact read-back. This attempt issued: Uncertain(DeliveryUnconfirmed) under the original
        //   attempt with no observations, then EndFailed with no class and no endpoint. A settled revision holding the
        //   command Admitted with no issuance: nothing recorded, NotPerformed. Changing: owed, read again later. The
        //   provider is never called again for the line and the unit admits no further line; the healthy neighbour
        //   (answered) needs no read-back.
        [Fact]
        public void ProviderException_IsSettledByTheExactReadBack_UnderTheOriginalAttempt()
        {
            var neighbour = new LineArrangement();
            Assert.Equal(LineStatus.Passed, neighbour.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x")).Status);
            Assert.Empty(neighbour.Record.Reads);

            var issued = ThrownLine(CommandStage.Issued, true);
            UncertaintyRequest unconfirmed = Assert.Single(issued.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, unconfirmed.Kind);
            Assert.Null(unconfirmed.Observations);
            Assert.Equal(issued.Browser.Performs[0].Attempt.AttemptId, unconfirmed.AttemptId);
            Assert.Equal(issued.LaterCut, unconfirmed.Cut);
            BoundaryRequest failedEnd = issued.Capture.Boundaries[1];
            Assert.Equal(BoundaryPhase.EndFailed, failedEnd.Phase);
            Assert.Null(failedEnd.TriggerClass);
            Assert.Null(failedEnd.Observed);

            var notIssued = ThrownLine(CommandStage.Admitted, false);
            Assert.Empty(notIssued.Record.Uncertainties);
            Assert.Equal(BoundaryPhase.NotPerformed, notIssued.Capture.Boundaries[1].Phase);
        }

        private static LineArrangement ThrownLine(CommandStage committed, bool issuedUnderAttempt)
        {
            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("provider defect");
            arrangement.Browser.OnPerform = request => { throw failure; };
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x");

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(line)));
            arrangement.Browser.OnPerform = null;
            string asked = arrangement.Browser.Performs[0].Attempt.AttemptId;
            CommandAdmission admission = arrangement.Record.LastAdmission;
            Assert.Null(arrangement.Protocol.AttributedCommand(1));
            arrangement.Record.OnRead = request => ScriptedRecord.Read(ReadExecutionStatus.Changing);
            Assert.Equal(OwedLineFacts.Owed, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
            Assert.Equal(LineStatus.Refused, arrangement.Run(line).Status);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, admission, committed, issuedUnderAttempt ? asked : null);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));

            Assert.Equal(2, arrangement.Record.Reads.Count);
            ReadExecutionRequest read = arrangement.Record.Reads[1];
            Assert.Same(LineInputs.Binding, read.Binding);
            Assert.Equal(admission.Revision, read.Expectation.MinimumRevision);
            Assert.Equal(arrangement.LaterCut, read.Cut);
            Assert.Empty(arrangement.Record.Results);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Single(arrangement.Record.Admits);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y")).Status);
            Assert.Single(arrangement.Browser.Performs);
            return arrangement;
        }

        // [Constraint] a read-only line whose provider call was asked and returned no response is not NotPerformed:
        //   nothing is read or recorded for it (no result, observations, issuance, CompletionUnobserved or
        //   ProviderLost), its command stays as committed, and SettleOwed closes its protection EndFailed with no class
        //   and no endpoint; the unit admits no further line. Its healthy neighbour (answered) records its result.
        [Fact]
        public void ReadOnlyProviderException_ClosesEndFailed_WithNothingRecordedOrFabricated()
        {
            var neighbour = new LineArrangement();
            neighbour.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"));
            Assert.Single(neighbour.Record.Results);

            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("provider defect");
            arrangement.Browser.OnPerform = request => { throw failure; };

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(LineInputs.Verify("v-1", CommandIntent.VerifyProperty, "e"))));
            arrangement.Browser.OnPerform = null;
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            LineAnswer held = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y"));

            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(LineStatus.Refused, held.Status);
            Assert.Empty(arrangement.Record.Reads);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            BoundaryRequest closed = arrangement.Capture.Boundaries[1];
            Assert.Equal(BoundaryPhase.EndFailed, closed.Phase);
            Assert.Null(closed.TriggerClass);
            Assert.Null(closed.Observed);
            Assert.True(closed.Verification);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] after known returned facts (a record or capture call throws while recording): the frozen facts
        //   stay owed and the exception reaches the caller; SettleOwed later resends exactly the values not yet
        //   established, under the original attempt, then the unit runs its next line. The browser is never called
        //   again for the line.
        [Fact]
        public void RecordingException_KeepsTheFrozenFactsOwed_AndSettleOwedResendsThem()
        {
            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("store defect");
            arrangement.Record.OnResult = request => { throw failure; };

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"))));
            LineAnswer blocked = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y"));
            arrangement.Record.OnResult = null;
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            LineAnswer next = arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y"));

            Assert.Equal(LineStatus.Refused, blocked.Status);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(LineStatus.Passed, next.Status);
            Assert.Equal(2, arrangement.Browser.Performs.Count);
            ResultRequest first = arrangement.Record.Results[0];
            ResultRequest resent = arrangement.Record.Results[1];
            Assert.Same(first.Result, resent.Result);
            Assert.Equal(arrangement.Browser.Performs[0].Attempt.AttemptId, resent.AttemptId);
            Assert.Equal(arrangement.LaterCut, resent.Cut);
            Assert.Equal(BoundaryPhase.EndSucceeded, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(arrangement.LaterCut, arrangement.Capture.Boundaries[1].Cut);

            var closing = new LineArrangement();
            closing.Capture.OnBoundary = request =>
            {
                if (request.Phase != BoundaryPhase.Start) throw failure;
                return new BoundaryAnswer(BoundaryStatus.Protected, null, null);
            };
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => closing.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"))));
            closing.Capture.OnBoundary = null;
            Assert.Equal(OwedLineFacts.None, closing.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None));
            Assert.Single(closing.Record.Results);
            Assert.Equal(3, closing.Capture.Boundaries.Count);
            Assert.Equal(BoundaryPhase.EndSucceeded, closing.Capture.Boundaries[2].Phase);
        }

        // [Constraint] a retry answers Terminal only for a terminal whose basis is this command; under a terminal
        //   another fact elected it answers from its own established result with the committed Stop.
        [Fact]
        public void RetriedLine_AnswersTerminal_OnlyForATerminalItsOwnCommandElected()
        {
            var arrangement = new LineArrangement();
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", "");
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            arrangement.Run(line);
            CommandAdmission first = arrangement.Record.LastAdmission;
            ObjectiveResult failed = arrangement.Record.Results[0].Result;
            var own = new TerminalSnapshot("t-1", TerminalOutcome.Failed, 1, 101, LineInputs.At(7000), new TerminalBasis(BasisKind.Command, first.Reference.AdmissionId));
            var other = new TerminalSnapshot("t-1", TerminalOutcome.Failed, 1, 101, LineInputs.At(7000), new TerminalBasis(BasisKind.Lifecycle, "deadline-1"));
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, first, RefusalExplanation.None);

            arrangement.Record.OnRead = request => ScriptedRecord.Committed(request, first, CommandStage.Completed, failed, UncertaintyKind.None, ContinuationKind.Stop, own);
            LineAnswer elected = arrangement.Run(line);
            arrangement.Record.OnRead = request => ScriptedRecord.Committed(request, first, CommandStage.Completed, failed, UncertaintyKind.None, ContinuationKind.Stop, other);
            LineAnswer notElected = arrangement.Run(line);

            Assert.Equal(LineStatus.Terminal, elected.Status);
            Assert.Same(own, elected.Terminal);
            Assert.Equal(TerminalPersistence.Durable, elected.Persistence);
            Assert.Equal(LineStatus.FailedStop, notElected.Status);
            Assert.Null(notElected.Terminal);
            Assert.Equal(TerminalPersistence.NotApplicable, notElected.Persistence);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] an admission answered Uncertain (it may have landed) answers Unestablished with no call; when
        //   its retry is admitted Existing and the command was never operated (still Admitted), the retry answers
        //   Unestablished too, and nothing is operated, recorded or protected.
        [Fact]
        public void UncertainAdmission_AndItsUnoperatedRetry_AnswerUnestablished()
        {
            var arrangement = new LineArrangement();
            AuthoredLine line = LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x");
            CommandAdmission landed = null;
            arrangement.Record.OnAdmit = request =>
            {
                landed = ScriptedRecord.Accepted(request, 1).Admission;
                return new AdmitResult(AdmitStatus.Uncertain, null, RefusalExplanation.None);
            };

            LineAnswer uncertain = arrangement.Run(line);
            arrangement.Record.OnAdmit = request => new AdmitResult(AdmitStatus.Existing, landed, RefusalExplanation.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, landed, CommandStage.Admitted, null);
            LineAnswer retry = arrangement.Run(line);

            Assert.Equal(LineStatus.Unestablished, uncertain.Status);
            Assert.Equal(LineStatus.Unestablished, retry.Status);
            Assert.Equal(ContinuationKind.Stop, retry.Continuation);
            Assert.Empty(arrangement.Browser.Performs);
            Assert.Empty(arrangement.Capture.Boundaries);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Equal(new[] { "record:admit", "record:admit", "record:read" }, arrangement.Log.Calls());
        }

        // [Constraint] an establish or end session call that throws after it was asked is held unanswered under its
        //   original attempt, like an operation: its exact read-back showing that attempt issued records
        //   Uncertain(DeliveryUnconfirmed) with no observations and closes EndFailed with no class; no session changes
        //   and the unit admits no further line.
        [Fact]
        public void SessionCallExceptions_AreSettledByTheExactReadBack_UnderTheOriginalAttempt()
        {
            var failure = new InvalidOperationException("provider defect");

            var establish = new LineArrangement();
            establish.Browser.OnEstablish = request => { throw failure; };
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => establish.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""))));
            string establishAttempt = establish.Browser.Establishes[0].Attempt.AttemptId;
            CommandAdmission establishAdmission = establish.Record.LastAdmission;
            establish.Record.OnRead = request => ScriptedRecord.Holding(request, establishAdmission, CommandStage.Issued, establishAttempt);
            Assert.Equal(OwedLineFacts.None, establish.Protocol.SettleOwed(establish.LaterCut, CancellationToken.None));
            UncertaintyRequest established = Assert.Single(establish.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, established.Kind);
            Assert.Null(established.Observations);
            Assert.Equal(establishAttempt, established.AttemptId);
            Assert.Equal(BoundaryPhase.EndFailed, establish.Capture.Boundaries[1].Phase);
            Assert.Null(establish.Capture.Boundaries[1].TriggerClass);
            Assert.Empty(establish.Record.Lifecycles);
            Assert.Equal(LineStatus.Refused, establish.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", "")).Status);
            Assert.Single(establish.Browser.Establishes);
            Assert.Empty(establish.Browser.Performs);

            var end = new LineArrangement();
            end.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            end.Browser.OnEnd = request => { throw failure; };
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => end.Run(LineInputs.Line("x-1", CommandIntent.EndSession, "", ""))));
            string endAttempt = end.Browser.Ends[0].Attempt.AttemptId;
            CommandAdmission endAdmission = end.Record.LastAdmission;
            end.Record.OnRead = request => ScriptedRecord.Holding(request, endAdmission, CommandStage.Issued, endAttempt);
            Assert.Equal(OwedLineFacts.None, end.Protocol.SettleOwed(end.LaterCut, CancellationToken.None));
            UncertaintyRequest ended = Assert.Single(end.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, ended.Kind);
            Assert.Equal(endAttempt, ended.AttemptId);
            Assert.Same(endAdmission.Reference, ended.Command);
            Assert.Equal(BoundaryPhase.EndFailed, end.Capture.Boundaries[3].Phase);
            Assert.Single(end.Browser.Ends);
            Assert.Equal(LineStatus.Refused, end.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", "")).Status);
        }

        // [Constraint] a throwing line whose exact read-back shows another attempt, or no command with its full
        //   reference, keeps the real refusal: nothing is recorded under any attempt, its protection closes EndFailed
        //   with no class, SettleOwed answers Refused and reads again on each later call; no provider call follows.
        [Fact]
        public void ProviderException_WithAForeignReadBack_KeepsTheRefusal()
        {
            var arrangement = new LineArrangement();
            var failure = new InvalidOperationException("provider defect");
            arrangement.Browser.OnPerform = request => { throw failure; };

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"))));
            CommandAdmission admission = arrangement.Record.LastAdmission;
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, admission, CommandStage.Issued, "another-attempt");
            OwedLineFacts refused = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            OwedLineFacts again = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(OwedLineFacts.Refused, refused);
            Assert.Equal(OwedLineFacts.Refused, again);
            Assert.Equal(2, arrangement.Record.Reads.Count);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Null(arrangement.Capture.Boundaries[1].TriggerClass);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y")).Status);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] an operation that returns no answer (null) is no answer: it is never NotPerformed or Refused.
        //   The line answers Unestablished, stays held Unanswered under its original attempt exactly as if the call had
        //   thrown, and is settled only by the exact read-back (this attempt issued: DeliveryUnconfirmed, no
        //   observations, EndFailed with no class); the unit admits no further line.
        [Fact]
        public void AbsentOperationAnswer_IsHeldUnanswered_AndSettledByTheExactReadBack()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => null;

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));
            string asked = arrangement.Browser.Performs[0].Attempt.AttemptId;
            CommandAdmission admission = arrangement.Record.LastAdmission;
            Assert.Equal(new[] { "record:admit", "capture:Start", "browser:perform" }, arrangement.Log.Calls());
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, admission, CommandStage.Issued, asked);
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            Assert.Null(answer.Terminal);
            Assert.Equal(OwedLineFacts.None, settled);
            UncertaintyRequest recorded = Assert.Single(arrangement.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, recorded.Kind);
            Assert.Null(recorded.Observations);
            Assert.Equal(asked, recorded.AttemptId);
            Assert.Empty(arrangement.Record.Results);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Null(arrangement.Capture.Boundaries[1].TriggerClass);
            Assert.Null(arrangement.Protocol.AttributedCommand(1));
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-2", CommandIntent.EnterText, "#name", "y")).Status);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] an establish call that returns no answer makes no session current and records no Participant;
        //   it answers Unestablished and is settled only by the exact read-back (a settled revision holding it
        //   Admitted with no issuance: nothing recorded, NotPerformed).
        [Fact]
        public void AbsentEstablishAnswer_IsHeldUnanswered_AndSettledByTheExactReadBack()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnEstablish = request => null;

            LineAnswer answer = arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            CommandAdmission admission = arrangement.Record.LastAdmission;
            arrangement.Record.OnRead = request => ScriptedRecord.Read(ReadExecutionStatus.Changing);
            OwedLineFacts owed = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, admission, CommandStage.Admitted, null);
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(OwedLineFacts.Owed, owed);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(2, arrangement.Record.Reads.Count);
            Assert.Empty(arrangement.Record.Lifecycles);
            Assert.Empty(arrangement.Record.Results);
            Assert.Empty(arrangement.Record.Uncertainties);
            Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(arrangement.LastCut, arrangement.Capture.Boundaries[1].Cut);
            Assert.Single(arrangement.Browser.Establishes);
        }

        // [Constraint] an end call that returns no answer clears no session; it answers Unestablished and is settled
        //   only by the exact read-back under its original attempt (issued: DeliveryUnconfirmed, EndFailed).
        [Fact]
        public void AbsentEndAnswer_IsHeldUnanswered_AndSettledByTheExactReadBack()
        {
            var arrangement = new LineArrangement();
            arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            arrangement.Browser.OnEnd = request => null;

            LineAnswer answer = arrangement.Run(LineInputs.Line("x-1", CommandIntent.EndSession, "", ""));
            string asked = arrangement.Browser.Ends[0].Attempt.AttemptId;
            CommandAdmission admission = arrangement.Record.LastAdmission;
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(request, admission, CommandStage.Issued, asked);
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);

            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(OwedLineFacts.None, settled);
            UncertaintyRequest recorded = Assert.Single(arrangement.Record.Uncertainties);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, recorded.Kind);
            Assert.Equal(asked, recorded.AttemptId);
            Assert.Single(arrangement.Record.Results);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[3].Phase);
            Assert.Single(arrangement.Browser.Ends);
            Assert.Equal(LineStatus.Refused, arrangement.Run(LineInputs.Line("a-2", CommandIntent.Navigate, "u", "")).Status);
        }

        // [Constraint] answer precedence: while any value is still owed SettleOwed answers Owed, even with a
        //   Participant refused for good; once nothing is owed it answers RefusedParticipantOnly (and Refused for a
        //   refused result, which precedes it).
        [Fact]
        public void SettleOwed_AnswersOwed_WhileAnyValueIsOwed_EvenWithARefusedParticipant()
        {
            var arrangement = new LineArrangement();
            var members = ImmutableArray.Create(LineInputs.Member(41, 1));
            arrangement.Browser.OnEstablish = request => LineInputs.Established(LineInputs.Session(1), members, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);
            arrangement.Record.OnLifecycle = request => new LifecycleAnswer(LifecycleStatus.Refused, null, null, 0, RefusalExplanation.Invalid);
            arrangement.Record.OnResult = request => ScriptedRecord.Status(ResultStatus.Unavailable);

            arrangement.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            OwedLineFacts owed = arrangement.Protocol.SettleOwed(arrangement.LaterCut, CancellationToken.None);
            arrangement.Record.OnResult = null;
            OwedLineFacts participantOnly = arrangement.Protocol.SettleOwed(arrangement.LastCut, CancellationToken.None);

            Assert.Equal(OwedLineFacts.Owed, owed);
            Assert.Equal(OwedLineFacts.RefusedParticipantOnly, participantOnly);
            Assert.Equal(3, arrangement.Record.Results.Count);
            Assert.Equal(BoundaryPhase.EndSucceeded, arrangement.Capture.Boundaries[1].Phase);
        }

        // [Constraint] a session line binds the inputs actually consumed: its admission digests the empty sequence
        //   even with a nonempty authored value, while the meaning keeps the exact original command, target and fields;
        //   the establish request carries that exact target as StartLocation and the end request as AuthoredTarget,
        //   with the current session as its only selector (Root B/Page ruling). A scripted issuance gate compares the
        //   received target and the empty-payload digest with the admitted meaning, as the record's exact binding
        //   comparison does: the exact inputs pass, and a changed end target is refused with nothing performed.
        [Fact]
        public void SessionLines_BindAnEmptyConsumedPayload_AndTheExactAuthoredTarget()
        {
            var arrangement = new LineArrangement();
            string empty = ValueDigest.Of(ImmutableArray<string>.Empty);
            arrangement.Browser.OnEstablish = request =>
            {
                ProtectedCommandMeaning admitted = arrangement.Record.LastAdmission.Meaning;
                bool bound = string.Equals(request.StartLocation, admitted.OriginalTarget) && admitted.ProtectedInputDigest == empty;
                return LineInputs.Established(LineInputs.Session(1), ImmutableArray<ProcessRef>.Empty, bound ? SessionStatus.Established : SessionStatus.NotStarted, bound ? IssueStatus.FreshIssued : IssueStatus.Refused, 0, bound);
            };
            arrangement.Browser.OnEnd = request =>
            {
                ProtectedCommandMeaning admitted = arrangement.Record.LastAdmission.Meaning;
                bool bound = string.Equals(request.AuthoredTarget, admitted.OriginalTarget) && admitted.ProtectedInputDigest == empty;
                return LineInputs.Ended(bound ? SessionEndStatus.Ended : SessionEndStatus.NotStarted, bound ? IssueStatus.FreshIssued : IssueStatus.Refused);
            };
            AuthoredLine establish = LineInputs.Line("e-1", CommandIntent.EstablishSession, " https://site/Login?x=1 ", "unused value");
            AuthoredLine end = LineInputs.Line("x-1", CommandIntent.EndSession, " #logout ", "unused too");

            LineAnswer opened = arrangement.Run(establish);
            LineAnswer closed = arrangement.Run(end);

            Assert.Equal(LineStatus.Passed, opened.Status);
            Assert.Equal(LineStatus.Passed, closed.Status);
            ProtectedCommandMeaning openedMeaning = arrangement.Record.Admits[0].Meaning;
            ProtectedCommandMeaning closedMeaning = arrangement.Record.Admits[1].Meaning;
            Assert.Equal(empty, openedMeaning.ProtectedInputDigest);
            Assert.Equal(empty, closedMeaning.ProtectedInputDigest);
            Assert.Equal(" https://site/Login?x=1 ", openedMeaning.OriginalTarget);
            Assert.Equal(" #logout ", closedMeaning.OriginalTarget);
            Assert.Same(establish.Command, openedMeaning.OriginalCommand);
            Assert.Equal(establish.OriginalFields, openedMeaning.OriginalFields);
            Assert.Equal(" https://site/Login?x=1 ", Assert.Single(arrangement.Browser.Establishes).StartLocation);
            EndSessionRequest ending = Assert.Single(arrangement.Browser.Ends);
            Assert.Equal(" #logout ", ending.AuthoredTarget);
            Assert.Equal("session-1", ending.Session.SessionId);

            var changed = new LineArrangement();
            changed.Run(LineInputs.Line("e-1", CommandIntent.EstablishSession, "u", ""));
            changed.Browser.OnEnd = request =>
            {
                ProtectedCommandMeaning admitted = changed.Record.LastAdmission.Meaning;
                bool bound = string.Equals(request.AuthoredTarget, admitted.OriginalTarget) && admitted.ProtectedInputDigest == empty;
                return LineInputs.Ended(bound ? SessionEndStatus.Ended : SessionEndStatus.NotStarted, bound ? IssueStatus.FreshIssued : IssueStatus.Refused);
            };
            changed.Record.OnAdmit = request => ScriptedRecord.Accepted(new AdmitRequest(request.Grant, new ProtectedCommandMeaning(request.Meaning.AuthoredId, request.Meaning.Row, request.Meaning.Intent, request.Meaning.OriginalCommand, " #other ", request.Meaning.Group, request.Meaning.SessionId, request.Meaning.ProtectedInputDigest, request.Meaning.WaitIntent, request.Meaning.Page, request.Meaning.OriginalFields, request.Meaning.CollectionRowKey, request.Meaning.EffectiveTimeout, request.Meaning.TimeoutSource, request.Meaning.ReadSelection), request.Started, request.Cut), 2);
            LineAnswer refused = changed.Run(end);
            Assert.Equal(LineStatus.Refused, refused.Status);
            Assert.Empty(changed.Record.Uncertainties);
            Assert.Single(changed.Record.Results);
        }
    }
}
