//◆ Scope: Checks original line custody, dispatch and exact result settlement through scripted ports.
using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ Scope:
    //◆   Covers:     Real authored-line forwarding and settlement over scripted ports.
    //◆   Excludes:   Real record writes, browser effects, capture windows, accepted summaries and shipping joins.
    public sealed class AuthoredLineSettlementTest
    {
        private const string ExecutionId = "exec-1";

        private sealed class World
        {
            internal ScriptedRecordRead Read;
            internal ScriptedBrowserSessions Sessions;
            internal ScriptedBrowserEffects Effects;
            internal ScriptedCaptureControl Capture;
            internal ScriptedLineFactRecording Facts;
            internal UndeliveredTimerClock Clock;
            internal AuthoredLineExecution Subject;
            internal ExecutionBinding Binding;
            internal MonotonicCut ExecutionCut;

            internal LineAnswer Run(string requestId, AuthoredLine line) { return Run(requestId, line, Facts); }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Give a later caller its own sink.
            //◇   Because:    The case can detect replacement of the original request's retained fact owner.
            internal LineAnswer Run(string requestId, AuthoredLine line, ILineFactRecording sink)
            {
                return Run(requestId, line, sink, System.Threading.CancellationToken.None);
            }

            internal LineAnswer Run(string requestId, AuthoredLine line, ILineFactRecording sink,
                System.Threading.CancellationToken cancellation)
            {
                long timestamp = Clock.GetTimestamp();
                return Subject.Run(Binding, requestId, line, new ClockReading(timestamp, At(timestamp)),
                    ExecutionCut, sink, cancellation);
            }
        }

        private static World NewWorld(TimeSpan executionBudget)
        {
            World world = new World();
            world.Read = new ScriptedRecordRead();
            world.Sessions = new ScriptedBrowserSessions();
            world.Effects = new ScriptedBrowserEffects();
            world.Clock = new UndeliveredTimerClock();
            world.Clock.SetUtcNow(new DateTimeOffset(2026, 10, 31, 18, 0, 0, TimeSpan.Zero));
            //◆ Invariant:    The capture fake reads the original cut elapsed-first and promises no window on an ended
            //◆               cut.
            world.Capture = new ScriptedCaptureControl(world.Clock);
            //◆ Invariant:    The fact fake reads the same clock and refuses submission on a lapsed cut.
            world.Facts = new ScriptedLineFactRecording(world.Clock);
            world.Subject = new AuthoredLineExecution(world.Read, world.Sessions, world.Effects, world.Capture,
                world.Clock);
            world.Binding = new ExecutionBinding(new StorageRoot("root-1"), ExecutionId, "act-1");
            world.ExecutionCut = new MonotonicCut(world.Clock.GetTimestamp(), executionBudget);
            return world;
        }

        private static World NewWorld() { return NewWorld(TimeSpan.FromMinutes(20)); }

        private static ObservationTime At(long tick)
        {
            DateTimeOffset bracket = new DateTimeOffset(2026, 10, 31, 18, 0, 0, TimeSpan.Zero);
            return new ObservationTime("mega-clock-test", false, 0, tick, Disposition.Observed, bracket, bracket,
                TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        private static AuthoredLine Line(
            CommandIntent intent,
            string authoredId = "1",
            int row = 1,
            string command = "Command",
            WaitIntent wait = WaitIntent.NotAWait,
            TimeSpan? operationTimeout = null,
            string target = "target-1",
            string protectedValue = "",
            ImmutableArray<string>? expectedValues = null,
            string group = "group-1",
            string page = "page-1",
            string collectionRowKey = null,
            BrowserReadSelection readSelection = null,
            bool singleObservationRequested = false,
            MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false,
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        {
            return new AuthoredLine(authoredId, row, command, intent, wait, operationTimeout, target,
                protectedValue, expectedValues ?? ImmutableArray<string>.Empty, group, page,
                ImmutableArray<string>.Empty, collectionRowKey, readSelection ?? BrowserReadSelection.None,
                singleObservationRequested, match, negated, expectedPatternFlags);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the issuance receipt an attempt ID different from the requested one.
        //◇   Because:    Echoing the request cannot pass as observed issuance.
        private static EffectIssuance Issued(string attemptId)
        {
            return new EffectIssuance(attemptId, EffectReason.First, "scripted issuance", 1);
        }

        private static SessionAnswer EstablishedSession(string sessionId, int occurrence)
        {
            return new SessionAnswer(SessionStatus.Established, new SessionRef(ExecutionId, sessionId, occurrence),
                ImmutableArray<ProcessRef>.Empty, "chrome/establish", At(10), true,
                true, At(20), BrowserRefusal.None, IssueStatus.FreshIssued, Issued("issued-establish"), 0);
        }

        private static void GiveSession(World world, string sessionId, int occurrence)
        {
            world.Sessions.ScriptEstablish(EstablishedSession(sessionId, occurrence));
            LineAnswer answer = world.Run("r-establish",
                Line(CommandIntent.EstablishSession, authoredId: "1", command: "EstablishSession",
                    target: "https://start.example"));
            Assert.Equal(LineStatus.Passed, answer.Status);
        }

        private static EffectFacts Unknown(bool deliveryObserved, long endedByLoss, IssueStatus? issue)
        {
            return Unknown(deliveryObserved, endedByLoss, issue, Issued("issued-act"));
        }

        private static EffectFacts Unknown(bool deliveryObserved, long endedByLoss, IssueStatus? issue,
            EffectIssuance issued)
        {
            return new EffectFacts(EffectStatus.CompletionUnknown, null, deliveryObserved, false, "chrome/act",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Interrupted, ImmutableArray<PollRecord>.Empty, At(30), null,
                BrowserRefusal.None, issue, issued, endedByLoss);
        }

        private static EffectFacts Concluded(ObjectiveResultKind conclusion, bool deliveryObserved)
        {
            return Concluded(conclusion, deliveryObserved, Issued("issued-act"));
        }

        private static EffectFacts Concluded(ObjectiveResultKind conclusion, bool deliveryObserved,
            EffectIssuance issued)
        {
            return new EffectFacts(EffectStatus.Concluded, conclusion, deliveryObserved, true, "chrome/act",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<PollRecord>.Empty, At(40), At(50),
                BrowserRefusal.None, IssueStatus.FreshIssued, issued, 0);
        }

        private static EffectFacts ConcludedRead(ObjectiveResultKind conclusion)
        {
            return new EffectFacts(EffectStatus.Concluded, conclusion, false, true, "chrome/verify",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(new PollRecord(1, false, At(45))),
                At(40), At(50), BrowserRefusal.None, null, null, 0);
        }

        [Fact]
        public void PresentAcknowledgedLine_PreviewsTheRecordedChildCountMismatch()
        {
            LineAnswer answer = RenderFailedRead(CommandIntent.VerifyProperty,
                new BrowserReadSelection(BrowserReadKind.ChildElementCount, null, null, ImmutableArray<string>.Empty),
                Compared(new ComparisonCell(0, "childElementCount", "3", Disposition.Observed, "0",
                    "ordinal-equals", false)));

            Assert.Equal(LineStatus.FailedContinue, answer.Status);
            Assert.Equal("verification did not match: expected \"3\", observed \"0\"", answer.Message);
        }

        [Fact]
        public void PresentAcknowledgedLine_PreviewsTheRecordedCheckedStateMismatch()
        {
            LineAnswer answer = RenderFailedRead(CommandIntent.VerifyProperty,
                new BrowserReadSelection(BrowserReadKind.CheckedState, null, null, ImmutableArray<string>.Empty),
                Compared(new ComparisonCell(0, "checkedState", "true", Disposition.Observed, "false",
                    "ordinal-equals", false)));

            Assert.Equal(LineStatus.FailedContinue, answer.Status);
            Assert.Equal("verification did not match: expected \"true\", observed \"false\"", answer.Message);
        }

        [Fact]
        public void PresentAcknowledgedLine_PreviewsTheFirstMismatchedTableCell()
        {
            LineAnswer answer = RenderFailedRead(CommandIntent.VerifyCollection,
                new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "K", ImmutableArray.Create("Name", "Score")),
                Compared(
                    new ComparisonCell(0, "Name", "Ada", Disposition.Observed, "Ada", "ordinal-equals", true),
                    new ComparisonCell(0, "Score", "3", Disposition.Observed, "0", "ordinal-equals", false)));

            Assert.Equal("verification did not match: expected \"3\", observed \"0\"", answer.Message);
        }

        [Fact]
        public void PresentAcknowledgedLine_OmitsTheUnsafeSideOfATextMismatch()
        {
            const string markup = "<strong>\"local text\"</strong>";
            LineAnswer answer = RenderFailedRead(CommandIntent.VerifyProperty,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                Compared(new ComparisonCell(0, "text", markup, Disposition.Observed, "plain text",
                    "ordinal-equals", false)));

            Assert.Equal("verification did not match: expected (see recorded row), observed \"plain text\"", answer.Message);
            Assert.DoesNotContain(markup, answer.Message);
        }

        [Fact]
        public void PresentAcknowledgedLine_LeavesMultipleDetailGroupsForReview()
        {
            LineAnswer answer = RenderFailedRead(CommandIntent.VerifyProperty,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new CommandDetail("network", null, "Completed", Disposition.Observed, At(50),
                    ImmutableArray.Create(
                        new ComparisonCell(0, "httpStatus", "200", Disposition.Observed, "404", "ordinal-equals", false))),
                Compared(new ComparisonCell(0, "text", "ready", Disposition.Observed, "waiting", "ordinal-equals", false)));

            Assert.Equal("verification failed; see the recorded row for details", answer.Message);
        }

        [Fact]
        public void PresentAcknowledgedLine_ExplainsOnlyBoundHttpFailureFacts()
        {
            string fallback = "the operation failed; see the recorded row for details";
            (bool Watching, string Stage, Disposition Disposition, string Observed, bool SameOperation, string Message)[] cases =
            {
                (true, "status-differs", Disposition.Observed, "500", true,
                    "expected HTTP status 201, observed 500"),
                (true, "not-observed", Disposition.Absent, null, true,
                    "no matching request was observed before the window closed"),
                (true, "not-attributable", Disposition.Unavailable, null, true,
                    "more than one request matched before the window closed"),
                (true, "no-response", Disposition.Unavailable, null, true,
                    "the matching request had no response before the window closed"),
                (true, "not-closed", Disposition.Unavailable, null, true,
                    "the request observation window was not confirmed closed"),
                (false, "no-status", Disposition.Unavailable, null, true,
                    "the GET did not establish an HTTP status"),
                (true, "status-differs", Disposition.Observed, "private-header=500", true, fallback),
                (true, "status-differs", Disposition.Observed, "500", false, fallback)
            };
            foreach (var scenario in cases)
            {
                LineAnswer reply = RenderHttpFailure(scenario.Watching, scenario.Stage,
                    scenario.Disposition, scenario.Observed, scenario.SameOperation);
                Assert.Equal(scenario.Disposition == Disposition.Unavailable
                    ? LineStatus.Unestablished : LineStatus.FailedStop, reply.Status);
                Assert.Equal(scenario.Message, reply.Message);
            }
        }

        private static LineAnswer RenderHttpFailure(bool watching, string stage, Disposition disposition,
            string observed, bool sameOperation)
        {
            const string Origin = "https://local.example";
            const string Path = "/private-path";
            var declaration = watching ? new ExpectedRequest("POST", Origin, Path, 201, TimeSpan.FromSeconds(1)) : null;
            CommandIntent intent = watching ? CommandIntent.ActivateTarget : CommandIntent.CheckHttpStatus;
            var meaning = new ProtectedCommandMeaning("1", 1, intent, intent.ToString(), watching ? "#save" : Path,
                "group", "S1", "digest", WaitIntent.NotAWait, "page",
                ImmutableArray.Create(intent.ToString(), Path, "201"), null, TimeSpan.FromSeconds(10),
                "product-default", null, expectedRequest: declaration);
            var admission = new CommandAdmission(new CommandReference(ExecutionId, "r-1", 1), meaning,
                watching ? EffectiveClassification.Blocking : EffectiveClassification.ContinuationPermitted, At(40), 0);
            string identity = (watching ? "observed-request:POST " + Origin : "api-request:GET ")
                + (sameOperation ? Path : "/other-path");
            var cell = new ComparisonCell(0, "httpStatus", "201", disposition, observed, "ordinal-equals", false);
            var detail = new CommandDetail(identity, null, stage, disposition, null, ImmutableArray.Create(cell));
            var observations = new CommandObservations(null, ImmutableArray.Create(detail),
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, null, At(40), false, true, TimeSpan.Zero, At(50));
            bool unknown = disposition == Disposition.Unavailable;
            var fact = new CommandFact(admission, CommandStage.Completed, null,
                new ObjectiveResult(unknown ? ObjectiveResultKind.Unobservable : ObjectiveResultKind.Failed, observations),
                UncertaintyKind.None, observations, watching ? ContinuationKind.Stop : ContinuationKind.Continue, 1, 0);
            return NewWorld().Subject.PresentAcknowledgedLine(
                new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null), fact, null));
        }
        private static CommandDetail Compared(params ComparisonCell[] cells)
        {
            return new CommandDetail("read", null, "Completed", Disposition.Observed, At(50),
                ImmutableArray.Create(cells));
        }

        private static LineAnswer RenderFailedRead(CommandIntent intent, BrowserReadSelection selection,
            params CommandDetail[] details)
        {
            var meaning = new ProtectedCommandMeaning("1", 1, intent, intent.ToString(), "#target", "group", "S1",
                "digest", WaitIntent.NotAWait, "page", ImmutableArray<string>.Empty, selection.RowKey,
                TimeSpan.FromSeconds(10), "product-default", selection);
            var admission = new CommandAdmission(new CommandReference(ExecutionId, "r-1", 1), meaning,
                EffectiveClassification.ContinuationPermitted, At(40), 0);
            var observations = new CommandObservations("read:observed", ImmutableArray.Create(details),
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, null, At(40), false, true, TimeSpan.Zero, At(50));
            var fact = new CommandFact(admission, CommandStage.Completed, null,
                new ObjectiveResult(ObjectiveResultKind.Failed, observations), UncertaintyKind.None,
                observations, ContinuationKind.Continue, 1, 0);
            return NewWorld().Subject.PresentAcknowledgedLine(
                new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null), fact, null));
        }

        private static EffectFacts ConcludedGetter(ObjectiveResultKind conclusion, Disposition observation,
            string observed, string column)
        {
            var cell = new ComparisonCell(0, column, null, observation, observed, null, false);
            var detail = new CommandDetail("#cell", null, "observe", observation, At(45),
                ImmutableArray.Create(cell));
            return new EffectFacts(EffectStatus.Concluded, conclusion, false, true, "chrome/observe",
                ImmutableArray.Create(detail), ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(new PollRecord(0, true, At(45))),
                At(40), At(50), BrowserRefusal.None, null, null, 0);
        }

        private static AuthoredLine Getter(string authoredId, string attributeName)
        {
            return Line(CommandIntent.ObserveValue, authoredId: authoredId, command: "ObserveValue",
                target: "#cell", protectedValue: attributeName,
                readSelection: new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                    ImmutableArray<string>.Empty, attributeName));
        }

        //◆ BoundInference:
        //◆   From:       Pure-read cases for exact text, empty text, absent attributes, failure and uncertainty.
        //◆   Warrants:   The requested attribute is read without polling. The reply preserves the observed value or
        //◆               returns null; status alone supplies no value.
        [Fact]
        public void Run_ReturnsThePureReadsOwnObservedValueFromItsAcceptedFact_KeepingEmptyAndAbsentApart()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);

            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Succeeded, Disposition.Observed, "x y",
                "data-testid"));
            LineAnswer observed = world.Run("r-get-1", Getter("2", "data-testid"));
            Assert.Equal(LineStatus.Passed, observed.Status);
            Assert.Equal("x y", observed.ObservedValue);
            PerformRequest issued = world.Effects.Requests().Last();
            Assert.Equal(CommandIntent.ObserveValue, issued.Intent);
            Assert.True(issued.SingleObservation);
            Assert.Equal(TimeSpan.Zero, issued.PollInterval);
            Assert.Null(issued.Attempt);
            Assert.Empty(issued.ExpectedValues);
            Assert.Equal(BrowserReadKind.Attribute, issued.ReadSelection.Kind);
            Assert.Equal("data-testid", issued.ReadSelection.AttributeName);

            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Succeeded, Disposition.Observed, "",
                "data-testid"));
            Assert.Equal("", world.Run("r-get-2", Getter("3", "data-testid")).ObservedValue);

            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Succeeded, Disposition.Absent, null, "role"));
            LineAnswer absent = world.Run("r-get-3", Getter("4", "role"));
            Assert.Equal(LineStatus.Passed, absent.Status);
            Assert.Null(absent.ObservedValue);

            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Failed, Disposition.Absent, null,
                "data-testid"));
            LineAnswer failed = world.Run("r-get-4", Getter("5", "data-testid"));
            Assert.Equal(LineStatus.FailedContinue, failed.Status);
            Assert.Null(failed.ObservedValue);

            world.Effects.Script(new EffectFacts(EffectStatus.CompletionUnknown, null, false, false,
                "chrome/observe", ImmutableArray.Create(new CommandDetail("#cell", null, "observe",
                    Disposition.Observed, At(45), ImmutableArray.Create(new ComparisonCell(0, "data-testid", null,
                        Disposition.Observed, "late", null, false)))), ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(new PollRecord(0, false, At(45))), At(40),
                At(50), BrowserRefusal.None, null, null, 0));
            LineAnswer unknown = world.Run("r-get-5", Getter("6", "data-testid"));
            Assert.Equal(LineStatus.Unestablished, unknown.Status);
            Assert.Null(unknown.ObservedValue);

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            Assert.Null(world.Run("r-act", Line(CommandIntent.ActivateTarget, authoredId: "7",
                command: "ActivateTarget")).ObservedValue);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Compare a repeated getter under a new ID and an exact re-ask.
            //◇   Because:    A distinct request must read again while the exact re-ask may reuse its own settled
            //◇               answer.
            AuthoredLine repeated = Getter("8", "data-testid");
            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Succeeded, Disposition.Observed, "first",
                "data-testid"));
            int before = world.Effects.Requests().Length;
            Assert.Equal("first", world.Run("r-again-1", repeated).ObservedValue);
            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Succeeded, Disposition.Observed, "second",
                "data-testid"));
            Assert.Equal("second", world.Run("r-again-2", repeated).ObservedValue);
            Assert.Equal(before + 2, world.Effects.Requests().Length);
            Assert.Equal("second", world.Run("r-again-2", repeated).ObservedValue);
            Assert.Equal(before + 2, world.Effects.Requests().Length);
        }

        //◆ BoundInference:
        //◆   From:       Recorded requests for property verification and refused twins.
        //◆   Warrants:   Accepted single-observation, comparison and polarity reach the property request. Misplaced
        //◆               input is recorded as a local refusal with no dispatch or issuance.
        [Fact]
        public void Run_KeepsTheVerificationInputsOnAPropertyVerification_AndNeverDispatchesThemElsewhere()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);

            foreach (CommandIntent other in new[] { CommandIntent.ActivateTarget, CommandIntent.EnterText,
                CommandIntent.VerifyCollection, CommandIntent.WaitCondition })
            {
                int resultsBefore = world.Facts.Results().Length;
                LineAnswer refused = world.Run("r-leak-" + other, Line(other, authoredId: "2",
                    command: other.ToString(), target: "#t", match: MatchRule.Contains, negated: true));
                Assert.Equal(LineStatus.FailedContinue, refused.Status);
                Assert.Empty(world.Effects.Requests());
                RecordedResult[] results = world.Facts.Results();
                Assert.Equal(resultsBefore + 1, results.Length);
                RecordedResult recorded = results.Last();
                Assert.Null(recorded.AttemptId);
                Assert.Equal(ObjectiveResultKind.Failed, recorded.Result.Kind);
                Assert.Empty(recorded.Result.Observations.Details);
            }

            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-verify", Line(CommandIntent.VerifyProperty,
                authoredId: "9", command: "VerifyProperty", target: "#status", protectedValue: "textContent",
                expectedValues: ImmutableArray.Create("Payroll.QuickEntry"), readSelection: text,
                singleObservationRequested: true, match: MatchRule.Contains, negated: true)).Status);
            PerformRequest issued = Assert.Single(world.Effects.Requests());
            Assert.Equal(CommandIntent.VerifyProperty, issued.Intent);
            Assert.Equal(MatchRule.Contains, issued.Match);
            Assert.True(issued.Negated);
            Assert.True(issued.SingleObservation);
            Assert.Equal(TimeSpan.Zero, issued.PollInterval);
            Assert.Null(issued.Attempt);
            Assert.Equal("Payroll.QuickEntry", Assert.Single(issued.ExpectedValues));
        }

        //◆ BoundInference:
        //◆   From:       Following verification requests before and after point, timeout set and reset.
        //◆   Warrants:   The point enables one observation without changing timeout. Valid set and reset clear it, and
        //◆               refused settings preserve it.
        [Fact]
        public void Run_SetsAndClearsTheVerificationPointAsASetting_WithoutTouchingTheOperationBudget()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "9", command: "VerifyProperty",
                target: "#status", protectedValue: "text", expectedValues: ImmutableArray.Create("ready"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));

            LineAnswer invalidPoint = world.Run("r-invalid-point",
                Line(CommandIntent.SetVerificationPoint, authoredId: "8", command: "SetVerificationPoint",
                    target: "", singleObservationRequested: true));
            Assert.Equal(LineStatus.FailedContinue, invalidPoint.Status);
            RecordedResult refusedPoint = world.Facts.Results().Last();
            Assert.Equal(ObjectiveResultKind.Failed, refusedPoint.Result.Kind);
            Assert.Null(refusedPoint.AttemptId);
            Assert.Empty(world.Effects.Requests());

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v0", verify).Status);
            Assert.False(world.Effects.Requests().Last().SingleObservation);
            Assert.True(world.Effects.Requests().Last().PollInterval > TimeSpan.Zero);
            TimeSpan ambientBound = world.Effects.Requests().Last().Cut.Bound;

            LineAnswer point = world.Run("r-point",
                Line(CommandIntent.SetVerificationPoint, authoredId: "10", command: "SetVerificationPoint",
                    target: ""));
            Assert.Equal(LineStatus.Passed, point.Status);
            Assert.Single(world.Effects.Requests());

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v1", verify).Status);
            PerformRequest single = world.Effects.Requests().Last();
            Assert.True(single.SingleObservation);
            Assert.Equal(TimeSpan.Zero, single.PollInterval);
            Assert.Equal(ambientBound, single.Cut.Bound);

            Assert.Equal(LineStatus.Passed, world.Run("r-reset",
                Line(CommandIntent.ResetOperationTimeout, authoredId: "11",
                    command: "ResetOperationTimeout", target: "")).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v2", verify).Status);
            Assert.False(world.Effects.Requests().Last().SingleObservation);
            Assert.True(world.Effects.Requests().Last().PollInterval > TimeSpan.Zero);

            Assert.Equal(LineStatus.Passed, world.Run("r-point-2",
                Line(CommandIntent.SetVerificationPoint, authoredId: "12", command: "SetVerificationPoint",
                    target: "")).Status);
            Assert.Equal(LineStatus.Passed, world.Run("r-set",
                Line(CommandIntent.SetOperationTimeout, authoredId: "13", command: "SetOperationTimeout",
                    target: "", operationTimeout: TimeSpan.FromSeconds(5))).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v3", verify).Status);
            Assert.False(world.Effects.Requests().Last().SingleObservation);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            Assert.Equal(LineStatus.Passed, world.Run("r-point-3",
                Line(CommandIntent.SetVerificationPoint, authoredId: "14", command: "SetVerificationPoint",
                    target: "")).Status);
            //◆ BoundInference:
            //◆   From:       The fake's literal Continue.
            //◆   Warrants:   The refused setting presents FailedContinue in this unit.
            //◆   LeavesOpen: The real policy's classification or Stop election.
            Assert.Equal(LineStatus.FailedContinue, world.Run("r-refused",
                Line(CommandIntent.SetOperationTimeout, authoredId: "15", command: "SetOperationTimeout",
                    target: "", operationTimeout: TimeSpan.Zero)).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v4", verify).Status);
            Assert.True(world.Effects.Requests().Last().SingleObservation);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);
        }

        //◆ BoundInference:
        //◆   From:       Actual cuts and request counts received by the provider fake.
        //◆   Warrants:   The verification timeout is line-local. The next line and neutral visibility use ambient
        //◆               budget, and invalid overrides never dispatch.
        [Fact]
        public void Run_GivesAVerificationWaitItsOwnStatedBudget_WithoutDisturbingTheAmbientOneOrTheDeadline()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "21", command: "VerifyProperty",
                target: "#status", protectedValue: "text", expectedValues: ImmutableArray.Create("ready"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));
            AuthoredLine waiting = Line(CommandIntent.WaitCondition, authoredId: "22", command: "WaitCondition",
                wait: WaitIntent.Verification, target: "#toolbar", protectedValue: "visible/v1",
                expectedValues: ImmutableArray<string>.Empty,
                readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                    ImmutableArray<string>.Empty));

            Assert.Equal(LineStatus.Passed, world.Run("r-amb",
                Line(CommandIntent.SetOperationTimeout, authoredId: "20", command: "SetOperationTimeout",
                    target: "", operationTimeout: TimeSpan.FromSeconds(5))).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-before", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-wait",
                Overriding(waiting, TimeSpan.FromSeconds(60))).Status);
            Assert.Equal(TimeSpan.FromSeconds(60), world.Effects.Requests().Last().Cut.Bound);

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-after", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-neutral",
                Overriding(Line(CommandIntent.WaitCondition, authoredId: "23", command: "WaitCondition",
                    wait: WaitIntent.Neutral, target: "#toolbar", protectedValue: "visible/v1",
                    expectedValues: ImmutableArray<string>.Empty,
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)), TimeSpan.FromSeconds(60))).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            foreach (TimeSpan accepted in new[] { TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(90) })
            {
                world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
                Assert.Equal(LineStatus.Passed, world.Run("r-edge-" + accepted.Ticks,
                    Overriding(waiting, accepted)).Status);
                Assert.Equal(accepted, world.Effects.Requests().Last().Cut.Bound);
            }
            foreach (TimeSpan rejected in new[] { TimeSpan.FromMilliseconds(99), TimeSpan.FromSeconds(91),
                TimeSpan.Zero })
            {
                int before = world.Effects.Requests().Length;
                //◆ BoundInference:
                //◆   From:       The fake's Continue decision for an accepted refusal fact.
                //◆   Warrants:   The observed FailedContinue status.
                //◆   LeavesOpen: A real outcome rule decision.
                Assert.Equal(LineStatus.FailedContinue, world.Run("r-bad-" + rejected.Ticks,
                    Overriding(waiting, rejected)).Status);
                Assert.Equal(before, world.Effects.Requests().Length);
            }
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-still", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);
        }

        //◆ BoundInference:
        //◆   From:       A stated wait timeout longer than the remaining execution cut.
        //◆   Warrants:   The provider receives only that remainder.
        [Fact]
        public void Run_BoundsAStatedWaitBudgetByTheOriginalExecutionDeadline_NeverByTheAuthoredNumber()
        {
            World world = NewWorld(TimeSpan.FromSeconds(8));
            GiveSession(world, "session-1", 1);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-capped",
                Overriding(Line(CommandIntent.WaitCondition, authoredId: "24", command: "WaitCondition",
                    wait: WaitIntent.Verification, target: "#toolbar", protectedValue: "visible/v1",
                    expectedValues: ImmutableArray<string>.Empty,
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)), TimeSpan.FromSeconds(60))).Status);
            Assert.Equal(TimeSpan.FromSeconds(8), world.Effects.Requests().Last().Cut.Bound);
        }

        [Fact]
        public void Run_ExecutionExpiryDuringAnExplicitLongWaitDoesNotBecomeAWaitFailure()
        {
            World world = NewWorld(TimeSpan.FromSeconds(20));
            GiveSession(world, "S1", 1);
            world.Clock.Advance(TimeSpan.FromSeconds(12));
            world.Effects.ElapseOnPerform(world.Clock, TimeSpan.FromSeconds(8));
            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, false,
                true, "wait-until:elapsed", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(new PollRecord(1, false, At(410))), At(409), At(411), BrowserRefusal.None,
                null, null, 0, budgetExpired: true));
            var wait = new AuthoredLine("2", 2, "WaitUntil", CommandIntent.WaitUntil, WaitIntent.Verification,
                null, "#ready", null, ImmutableArray<string>.Empty, "g", "p", ImmutableArray<string>.Empty, null,
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                waitUntil: new WaitUntilOptions(TimeSpan.FromSeconds(105), null, null));

            Assert.Equal(LineStatus.Unestablished, world.Run("r-long-wait", wait).Status);
            Assert.Equal(TimeSpan.FromSeconds(8), Assert.Single(world.Effects.Requests()).Cut.Bound);
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Capture.PromisedFailureWindows());
        }

        private static AuthoredLine Overriding(AuthoredLine line, TimeSpan stated)
        {
            return new AuthoredLine(line.AuthoredId, line.Row, line.Command, line.Intent, line.WaitIntent,
                stated, line.Target, line.ProtectedValue, line.ExpectedValues, line.Group, line.Page,
                line.OriginalFields, line.CollectionRowKey, line.ReadSelection,
                line.SingleObservationRequested, line.Match, line.Negated);
        }

        //◆ BoundInference:
        //◆   From:       Scripted lost provider or issuance replies and exact re-ask.
        //◆   Warrants:   One attempt, no repeated provider call and healthy progress by a distinct successor.
        //◆   LeavesOpen: Native issuance or effect execution.
        [Fact]
        public void Run_RetainsOneExactAttemptAfterLostIssuanceOrResultReply()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            AuthoredLine typed = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");
            world.Effects.Script(Unknown(false, 0, IssueStatus.FreshIssued));
            LineAnswer lost = world.Run("r-2", typed);

            Assert.Equal(LineStatus.Unestablished, lost.Status);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Uncertainties());
            RecordedUncertainty retained = world.Facts.Uncertainties()[0];
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, retained.Uncertainty);
            Assert.Equal("issued-act", retained.AttemptId);
            Assert.Equal("r-2", retained.Command.AdmissionId);
            Assert.Equal(2L, retained.Command.Sequence);
            Assert.Equal("chrome/act", retained.Observations.ProviderCode);
            Assert.Equal(DiagnosticsCollection.Interrupted, retained.Observations.DiagnosticsCollection);
            Assert.False(retained.Observations.EffectObserved);
            Assert.False(retained.Observations.CompletionObserved);
            Assert.Equal("mega-clock-test", retained.Observations.EffectStarted.ClockDomain);
            Assert.Equal(30L, retained.Observations.EffectStarted.ReceiptTick);

            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Same(lost, again);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Uncertainties());

            LineAnswer conflicting = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "changed"));
            Assert.Equal(LineStatus.Refused, conflicting.Status);
            Assert.Equal(ContinuationKind.Stop, conflicting.Continuation);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());

            world.Effects.Script(new EffectFacts(EffectStatus.NotStarted, null, false, false, null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, IssueStatus.Uncertain, null, 0));
            LineAnswer unissued = world.Run("r-3", Line(CommandIntent.ActivateTarget, authoredId: "3", row: 3,
                command: "ActivateTarget", target: "#go"));
            Assert.Equal(LineStatus.Unestablished, unissued.Status);
            Assert.Equal(2, world.Effects.Requests().Length);
            Assert.Equal(2, world.Facts.Uncertainties().Length);
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, world.Facts.Uncertainties()[1].Uncertainty);
            Assert.Null(world.Facts.Uncertainties()[1].AttemptId);

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "4", row: 4,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(ContinuationKind.Continue, healthy.Continuation);
            Assert.Equal(3, world.Effects.Requests().Length);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[1].Result.Kind);
            //◆ BoundInference:
            //◆   From:       Untouched record-read fake.
            //◆   Warrants:   The answered ordinary paths did not rescan history.
            Assert.Equal(0, world.Read.ActivationReads);
            Assert.Equal(0, world.Read.OpenedCommandReaders);
        }

        //◆ BoundInference:
        //◆   From:       Unavailable, uncertain and refused append replies.
        //◆   Warrants:   This unit retains original facts for retry without repeating provider work.
        //◆   LeavesOpen: Continuation, soft count or terminal election.
        [Fact]
        public void SettleOwed_RetriesOriginalFactsWithoutNewProviderCalls()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            ImmutableArray<PollRecord> polls = ImmutableArray.Create(
                new PollRecord(1, false, At(61)), new PollRecord(2, false, At(62)));
            ImmutableArray<CommandDetail> details = ImmutableArray.Create(
                new CommandDetail("d-1", "r-2", "Completed", Disposition.Observed, At(63),
                    ImmutableArray.Create(new ComparisonCell(1, "Name", "expected", Disposition.Observed,
                        "observed", "equals/v1", false))));
            EffectFacts failed = new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Failed, false, true,
                "chrome/verify", details, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                polls, At(60), At(64), BrowserRefusal.None, null, null, 0);
            world.Effects.Script(failed);

            world.Facts.ScriptCommandFact(FactWriteStatus.Unavailable);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("expected"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));
            LineAnswer owed = world.Run("r-2", verify);
            Assert.Equal(LineStatus.Unestablished, owed.Status);
            Assert.Equal(2, world.Facts.Results().Length);

            world.Facts.ScriptCommandFact(FactWriteStatus.Uncertain);
            MonotonicCut firstWait = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(7));
            Assert.Equal(OwedLineFacts.Owed,
                world.Subject.SettleOwed(firstWait, System.Threading.CancellationToken.None));

            world.Clock.Advance(TimeSpan.FromSeconds(3));
            MonotonicCut secondWait = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(11));
            Assert.Equal(OwedLineFacts.None,
                world.Subject.SettleOwed(secondWait, System.Threading.CancellationToken.None));

            RecordedResult[] submitted = world.Facts.Results();
            Assert.Equal(4, submitted.Length);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Admissions().Length);
            for (int at = 1; at < submitted.Length; at++)
            {
                Assert.Equal("r-2", submitted[at].Command.AdmissionId);
                Assert.Null(submitted[at].AttemptId);
                Assert.Same(submitted[1].Result, submitted[at].Result);
                Assert.Equal(ObjectiveResultKind.Failed, submitted[at].Result.Kind);
                Assert.Equal(2, submitted[at].Result.Observations.Polls.Length);
                Assert.Equal(1, submitted[at].Result.Observations.Polls[0].Index);
                Assert.False(submitted[at].Result.Observations.Polls[0].Satisfied);
                Assert.Same(failed.Polls[0].Observed, submitted[at].Result.Observations.Polls[0].Observed);
                Assert.Same(details[0], submitted[at].Result.Observations.Details[0]);
                Assert.Same(failed.Ended, submitted[at].Result.Observations.Observed);
                Assert.Equal(64L, submitted[at].Result.Observations.Observed.ReceiptTick);
            }
            //◆ Invariant:    The provider uses its own line cut. First settlement uses the original execution cut.
            //◆               Later SettleOwed receives a separate wait cut without changing observations.
            Assert.Equal(TimeSpan.FromMinutes(20), submitted[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(7), submitted[2].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(11), submitted[3].Cut.Bound);
            Assert.NotEqual(submitted[2].Cut.EntryTimestamp, submitted[3].Cut.EntryTimestamp);
            Assert.Empty(world.Facts.Participants());
            Assert.Empty(world.Facts.Uncertainties());

            world.Facts.DrainOnAdmit = world.Subject;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer successor = world.Run("r-3", Line(CommandIntent.EnterText, authoredId: "3", row: 3,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Equal(LineStatus.Passed, successor.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(OwedLineFacts.None, world.Facts.Admissions()[2].Drained);

            World refusing = NewWorld();
            GiveSession(refusing, "S1", 1);
            refusing.Effects.Script(Concluded(ObjectiveResultKind.Failed, true));
            refusing.Facts.ScriptCommandFact(FactWriteStatus.Refused);
            refusing.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "value"));
            refusing.Facts.ScriptCommandFact(FactWriteStatus.Refused);
            Assert.Equal(OwedLineFacts.Refused, refusing.Subject.SettleOwed(
                new MonotonicCut(refusing.Clock.GetTimestamp(), TimeSpan.FromSeconds(5)),
                System.Threading.CancellationToken.None));
            refusing.Facts.ScriptCommandFact(FactWriteStatus.Refused);
            LineAnswer blocked = refusing.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://blocked.example"));
            Assert.Equal(LineStatus.Unestablished, blocked.Status);
            Assert.Equal(2, refusing.Facts.Admissions().Length);
        }

        //◆ BoundInference:
        //◆   From:       The exact cause and raw uncertainty submitted to the sink.
        //◆   Warrants:   The line preserves the provider's original observed cause before its command fact.
        //◆   LeavesOpen: Lifecycle outcome policy or summary.
        [Fact]
        public void Run_ForwardsOriginalObservedCauseToLifecycleFactOwner()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            SessionRef lost = new SessionRef(ExecutionId, "S1", 1);
            ProcessRef member = new ProcessRef(4321,
                new DateTimeOffset(2026, 10, 31, 17, 59, 30, TimeSpan.Zero),
                new OwnedScope(ExecutionId, OwnedScopeKind.Execution));
            BrowserLoss earlier = ScriptedBrowserSessions.Loss(5, BrowserLossKind.MemberExited, lost, member,
                At(70), At(69), ClosureScope.None, null, null);
            BrowserLoss cause = ScriptedBrowserSessions.Loss(7, BrowserLossKind.ControlDisconnected, lost, member,
                At(80), At(79), ClosureScope.Session, lost, At(78));
            world.Sessions.ScriptLosses(ImmutableArray.Create(earlier, cause));

            TerminalSnapshot accepted = new TerminalSnapshot("t-1", TerminalOutcome.Interrupted, 2, 9, At(90),
                new TerminalBasis(BasisKind.Command, "r-2"));
            world.Facts.Continuation = ContinuationKind.Continue;
            world.Facts.Terminal = accepted;

            world.Effects.Script(Unknown(true, 7, IssueStatus.FreshIssued));
            LineAnswer answer = world.Run("r-2", Line(CommandIntent.ActivateTarget, authoredId: "2", row: 2,
                command: "ActivateTarget", target: "#go"));

            Assert.Single(world.Sessions.Readings());
            Assert.Equal(6L, world.Sessions.Readings()[0].AfterSequence);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Sessions.Readings()[0].Cut.Bound);

            Assert.Single(world.Facts.Participants());
            RecordedParticipant forwarded = world.Facts.Participants()[0];
            Assert.Single(world.Facts.Uncertainties());
            Assert.True(forwarded.Order < world.Facts.Uncertainties()[0].Order);

            LifecycleFact fact = forwarded.Fact;
            Assert.Equal(LifecycleFactKind.BoundaryObservation, fact.Kind);
            //◆ Invariant:    Control disconnection remains a browser-control observation, with no process exit
            //◆               inferred.
            Assert.Equal(BoundaryKind.Chrome, fact.Boundary);
            Assert.Equal(BoundaryObservationKind.Disconnected, fact.Observation);
            Assert.Equal(ObservedEffect.None, fact.Effect);
            Assert.Equal(TerminalDeliveryStanding.None, fact.Delivery);
            Assert.Equal(0L, fact.Revision);
            Assert.NotNull(fact.Identity);
            Assert.Equal("r-2", fact.Command.AdmissionId);
            Assert.Equal(2L, fact.Command.Sequence);
            Assert.Same(cause.Received, fact.Observed);
            Assert.Same(cause.SourceTime, fact.Source);
            Assert.Same(cause.ClosureBegan, fact.OwnClosureBegan);
            Assert.Equal(OwnClosureScope.Session, fact.ClosureScope);
            Assert.Equal("S1", fact.ClosureTarget.SessionId);
            Assert.Equal("S1", fact.Session.SessionId);
            Assert.Equal(1, fact.Session.Occurrence);
            Assert.Equal(4321, fact.Participant.Pid);
            Assert.Equal(member.StartTime, fact.Participant.StartTime);
            Assert.Null(fact.ParticipantId);
            Assert.Null(world.Subject.AttributedCommand(5));

            Assert.Equal(UncertaintyKind.ProviderLost, world.Facts.Uncertainties()[0].Uncertainty);
            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            Assert.Same(accepted, answer.Terminal);
            Assert.Equal(TerminalPersistence.Durable, answer.Persistence);

            World unread = NewWorld();
            GiveSession(unread, "S1", 1);
            unread.Sessions.BoundaryStatus = BoundaryReadingStatus.Unavailable;
            unread.Effects.Script(Unknown(true, 11, IssueStatus.FreshIssued));
            unread.Run("r-2", Line(CommandIntent.ActivateTarget, authoredId: "2", row: 2,
                command: "ActivateTarget", target: "#go"));
            Assert.Single(unread.Sessions.Readings());
            Assert.Empty(unread.Facts.Participants());
            Assert.Equal(UncertaintyKind.ProviderLost, unread.Facts.Uncertainties()[0].Uncertainty);
        }

        //◆ BoundInference:
        //◆   From:       A scripted throw on the reached start boundary.
        //◆   Warrants:   The admitted operation still runs once and settles, and the original sink receives the defect.
        //◆               An ordinary Unavailable reply would not discriminate the throwing path.
        [Fact]
        public void Run_PerformsAndSettlesTheAdmittedLineWhenItsStartBoundaryThrows()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            InvalidOperationException defect = new InvalidOperationException("the capture boundary failed");
            world.Capture.Fault = defect;
            world.Capture.FaultingPhase = BoundaryPhase.Start;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            AuthoredLine typed = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");
            LineAnswer answer = world.Run("r-2", typed);

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal(ContinuationKind.Continue, answer.Continuation);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[1].Result.Kind);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);
            Assert.Empty(world.Facts.Uncertainties());

            //◆ BoundInference:
            //◆   From:       A single ordered fault submission before settlement.
            //◆   Warrants:   The reached error, original object and exact step, rather than a silent catch.
            Assert.Single(world.Facts.Faults());
            RecordedFault notified = world.Facts.Faults()[0];
            Assert.Same(defect, notified.Error);
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, notified.Step);
            Assert.True(notified.Order < world.Facts.Results()[1].Order);
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[2].Phase);
            Assert.Equal(BoundaryPhase.EndSucceeded, boundaries[3].Phase);

            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Same(answer, again);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Faults());
            Assert.Equal(4, world.Capture.Boundaries().Length);

            world.Capture.Fault = null;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Single(world.Facts.Faults());
            Assert.Equal(6, world.Capture.Boundaries().Length);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Give a later re-drive a distinct sink.
            //◇   Because:    The original sink must retain the fault and facts.
            World frozen = NewWorld();
            GiveSession(frozen, "S1", 1);
            frozen.Capture.Fault = new InvalidOperationException("the capture boundary failed");
            frozen.Capture.FaultingPhase = BoundaryPhase.Start;
            frozen.Facts.ScriptAdmit(FactWriteStatus.Uncertain);
            AuthoredLine pending = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");
            Assert.Equal(LineStatus.Unestablished, frozen.Run("r-2", pending).Status);
            Assert.Empty(frozen.Facts.Faults());
            Assert.Equal(2, frozen.Capture.Boundaries().Length);

            ScriptedLineFactRecording later = new ScriptedLineFactRecording(frozen.Clock);
            frozen.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer redriven = frozen.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"), later);
            Assert.Equal(LineStatus.Passed, redriven.Status);
            Assert.Equal(4, frozen.Capture.Boundaries().Length);
            //◆ BoundInference:
            //◆   From:       The later sink received the repeated proposal but no fault or result.
            //◆   Warrants:   It had an opportunity to be called and did not replace the original owner.
            Assert.Single(later.Admissions());
            Assert.Empty(later.Faults());
            Assert.Empty(later.Results());
            Assert.Single(frozen.Facts.Faults());
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, frozen.Facts.Faults()[0].Step);
            Assert.Equal(2, frozen.Facts.Results().Length);
        }

        //◆ BoundInference:
        //◆   From:       A scripted throw after provider work under REQ-047.
        //◆   Warrants:   The already performed result or uncertainty, attribution and cause still settle without
        //◆               repeating the provider. A start-boundary case cannot establish this order.
        [Fact]
        public void Run_RetainsThePerformedResultAndAttributionWhenItsEndBoundaryThrows()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            InvalidOperationException defect = new InvalidOperationException("the capture boundary failed");
            world.Capture.Fault = defect;
            world.Capture.FaultingPhase = BoundaryPhase.EndSucceeded;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer answer = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));

            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[1].Result.Kind);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);
            Assert.Single(world.Facts.Faults());
            Assert.Same(defect, world.Facts.Faults()[0].Error);
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, world.Facts.Faults()[0].Step);
            Assert.True(world.Facts.Faults()[0].Order < world.Facts.Results()[1].Order);
            Assert.Equal(4, world.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.EndSucceeded, world.Capture.Boundaries()[3].Phase);

            World lost = NewWorld();
            GiveSession(lost, "S1", 1);
            SessionRef session = new SessionRef(ExecutionId, "S1", 1);
            ProcessRef member = new ProcessRef(4321,
                new DateTimeOffset(2026, 10, 31, 17, 59, 30, TimeSpan.Zero),
                new OwnedScope(ExecutionId, OwnedScopeKind.Execution));
            BrowserLoss cause = ScriptedBrowserSessions.Loss(7, BrowserLossKind.ControlDisconnected, session,
                member, At(80), At(79), ClosureScope.Session, session, At(78));
            lost.Sessions.ScriptLosses(ImmutableArray.Create(cause));
            lost.Capture.Fault = new InvalidOperationException("the capture boundary failed");
            lost.Capture.FaultingPhase = BoundaryPhase.EndFailed;
            lost.Effects.Script(Unknown(true, 7, IssueStatus.FreshIssued));

            LineAnswer uncertain = lost.Run("r-2", Line(CommandIntent.ActivateTarget, authoredId: "2", row: 2,
                command: "ActivateTarget", target: "#go"));
            Assert.Equal(LineStatus.Unestablished, uncertain.Status);
            Assert.Single(lost.Effects.Requests());
            Assert.Single(lost.Facts.Uncertainties());
            Assert.Equal(UncertaintyKind.ProviderLost, lost.Facts.Uncertainties()[0].Uncertainty);
            Assert.Single(lost.Facts.Participants());
            Assert.Equal("r-2", lost.Facts.Participants()[0].Fact.Command.AdmissionId);
            Assert.Same(cause.Received, lost.Facts.Participants()[0].Fact.Observed);
            Assert.Equal("r-2", lost.Subject.AttributedCommand(7).AdmissionId);
            Assert.Single(lost.Facts.Faults());
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, lost.Facts.Faults()[0].Step);
            Assert.Equal(BoundaryPhase.EndFailed, lost.Capture.Boundaries()[3].Phase);
        }

        //◆ BoundInference:
        //◆   From:       Scripted OperationCanceledException and OutOfMemoryException from capture.
        //◆   Warrants:   Cancellation stays local. The out-of-memory exception propagates without a fabricated result
        //◆               or notification.
        //◆   LeavesOpen: Fatal runtime failure behavior.
        [Fact]
        public void Run_ContainsACancellingCaptureBoundaryAndPropagatesAnExhaustedMemoryOne()
        {
            World cancelling = NewWorld();
            GiveSession(cancelling, "S1", 1);
            OperationCanceledException withdrawn = new OperationCanceledException("the capture boundary withdrew");
            cancelling.Capture.Fault = withdrawn;
            cancelling.Capture.FaultingPhase = BoundaryPhase.Start;
            cancelling.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));

            LineAnswer answered = cancelling.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Equal(LineStatus.Passed, answered.Status);
            Assert.Single(cancelling.Effects.Requests());
            Assert.Equal(2, cancelling.Facts.Results().Length);
            Assert.Single(cancelling.Facts.Faults());
            Assert.Same(withdrawn, cancelling.Facts.Faults()[0].Error);
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, cancelling.Facts.Faults()[0].Step);

            World exhausted = NewWorld();
            GiveSession(exhausted, "S1", 1);
            exhausted.Capture.Fault = new OutOfMemoryException("the capture boundary exhausted memory");
            exhausted.Capture.FaultingPhase = BoundaryPhase.Start;
            exhausted.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            AuthoredLine typed = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");

            Assert.Throws<OutOfMemoryException>(() => { exhausted.Run("r-2", typed); });
            Assert.Equal(2, exhausted.Facts.Admissions().Length);
            Assert.Equal(3, exhausted.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.Start, exhausted.Capture.Boundaries()[2].Phase);
            Assert.Empty(exhausted.Facts.Faults());
            Assert.Empty(exhausted.Effects.Requests());
            Assert.Single(exhausted.Facts.Results());
            Assert.Empty(exhausted.Facts.Uncertainties());
        }

        //◆ BoundInference:
        //◆   From:       The provider's named loss compared with unmatched sequences.
        //◆   Warrants:   Only positive exact associations are retained. A later named association displaces the earlier
        //◆               pair.
        [Fact]
        public void AttributedCommand_ReportsActualLossOwnerAndLeavesUnassignedTailUnknown()
        {
            World world = NewWorld();
            Assert.Null(world.Subject.AttributedCommand(0));
            Assert.Null(world.Subject.AttributedCommand(3));

            GiveSession(world, "S1", 1);
            SessionRef session = new SessionRef(ExecutionId, "S1", 1);
            world.Sessions.ScriptLosses(ImmutableArray.Create(
                ScriptedBrowserSessions.Loss(9, BrowserLossKind.PageClosed, session, null, At(100), At(99),
                    ClosureScope.None, null, null)));

            world.Effects.Script(Unknown(true, 3, IssueStatus.FreshIssued));
            LineAnswer named = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Equal(LineStatus.Unestablished, named.Status);

            CommandReference owner = world.Subject.AttributedCommand(3);
            Assert.NotNull(owner);
            Assert.Equal(ExecutionId, owner.ExecutionId);
            Assert.Equal("r-2", owner.AdmissionId);
            Assert.Equal(2L, owner.Sequence);
            Assert.Null(world.Subject.AttributedCommand(2));
            Assert.Null(world.Subject.AttributedCommand(4));
            Assert.Null(world.Subject.AttributedCommand(0));
            Assert.Null(world.Subject.AttributedCommand(9));
            //◆ BoundInference:
            //◆   From:       Named sequence absent from the scripted stream.
            //◆   Warrants:   No forwarded loss detail, while the provider's exact association remains known.
            Assert.Empty(world.Facts.Participants());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal("r-2", world.Subject.AttributedCommand(3).AdmissionId);
            Assert.Null(world.Subject.AttributedCommand(1));

            world.Effects.Script(Unknown(true, 11, IssueStatus.FreshIssued));
            world.Run("r-4", Line(CommandIntent.ActivateTarget, authoredId: "4", row: 4,
                command: "ActivateTarget", target: "#go"));
            Assert.Equal("r-4", world.Subject.AttributedCommand(11).AdmissionId);
            Assert.Equal(4L, world.Subject.AttributedCommand(11).Sequence);
            Assert.Null(world.Subject.AttributedCommand(3));
        }

        //◆ BoundInference:
        //◆   From:       The scripted line settlement of a representable out-of-range setting.
        //◆   Warrants:   An admitted recorded local failure without dispatch, fabricated issuance or ambient change.
        //◆               Pure preparation alone would only establish refusal.
        [Fact]
        public void Run_AdmitsAndRecordsAnOutOfRangeAuthoredTimeoutWithoutDispatchOrAmbientChange()
        {
            World world = NewWorld();
            world.Facts.Continuation = ContinuationKind.Stop;

            LineAnswer refused = world.Run("r-1", Line(CommandIntent.SetOperationTimeout, authoredId: "1", row: 1,
                command: "SetOperationTimeout", target: "",
                operationTimeout: TimeSpan.FromMilliseconds(90001)));

            Assert.Single(world.Facts.Admissions());
            CommandAdmission admitted = world.Facts.Admissions()[0].Command;
            Assert.Equal(CommandIntent.SetOperationTimeout, admitted.Meaning.Intent);
            Assert.Equal(TimeSpan.FromMilliseconds(90001), admitted.Meaning.EffectiveTimeout);
            Assert.Equal("1", admitted.Meaning.TimeoutSource);
            Assert.Equal(EffectiveClassification.Blocking, admitted.Classification);
            Assert.Equal("r-1", admitted.Reference.AdmissionId);
            Assert.Equal(1L, admitted.Reference.Sequence);
            Assert.Equal(0L, admitted.Revision);

            Assert.Single(world.Facts.Results());
            RecordedResult recorded = world.Facts.Results()[0];
            Assert.Null(recorded.AttemptId);
            Assert.Equal(ObjectiveResultKind.Failed, recorded.Result.Kind);
            Assert.Null(recorded.Result.Observations.ProviderCode);
            Assert.Empty(recorded.Result.Observations.Details);
            Assert.False(recorded.Result.Observations.Details.IsDefault);
            Assert.Empty(recorded.Result.Observations.Diagnostics);
            Assert.Empty(recorded.Result.Observations.Polls);
            Assert.Equal(DiagnosticsCollection.NotApplicable, recorded.Result.Observations.DiagnosticsCollection);
            Assert.Null(recorded.Result.Observations.EffectStarted);
            Assert.False(recorded.Result.Observations.EffectObserved);
            Assert.False(recorded.Result.Observations.CompletionObserved);
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Equal(LineStatus.FailedStop, refused.Status);
            Assert.Equal(ContinuationKind.Stop, refused.Continuation);

            Assert.Empty(world.Sessions.Establishments());
            Assert.Empty(world.Sessions.Ends());
            Assert.Empty(world.Sessions.Readings());
            Assert.Empty(world.Effects.Requests());
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(2, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[0].Phase);
            Assert.Null(boundaries[0].TriggerClass);
            Assert.Equal(BoundaryPhase.NotPerformed, boundaries[1].Phase);
            Assert.Equal(TriggerClass.BlockingFailure, boundaries[1].TriggerClass);
            Assert.False(boundaries[1].Verification);

            world.Facts.Continuation = ContinuationKind.Continue;
            world.Run("r-2", Line(CommandIntent.Navigate, authoredId: "2", row: 2, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Equal(TimeSpan.FromSeconds(10),
                world.Facts.Admissions()[1].Command.Meaning.EffectiveTimeout);
            Assert.Equal("product-default", world.Facts.Admissions()[1].Command.Meaning.TimeoutSource);
            Assert.Empty(world.Effects.Requests());
            Assert.Equal(ObjectiveResultKind.Failed, world.Facts.Results()[1].Result.Kind);
            Assert.Null(world.Facts.Results()[1].AttemptId);

            world.Run("r-3", Line(CommandIntent.SetOperationTimeout, authoredId: "7", row: 3,
                command: "SetOperationTimeout", target: "", operationTimeout: TimeSpan.FromSeconds(5)));
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[2].Result.Kind);
            world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "8", row: 4, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(TimeSpan.FromSeconds(5),
                world.Facts.Admissions()[3].Command.Meaning.EffectiveTimeout);
            Assert.Equal("7", world.Facts.Admissions()[3].Command.Meaning.TimeoutSource);

            world.Run("r-5", Line(CommandIntent.ResetOperationTimeout, authoredId: "9", row: 5,
                command: "ResetOperationTimeout", target: ""));
            world.Run("r-6", Line(CommandIntent.Navigate, authoredId: "10", row: 6, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(TimeSpan.FromSeconds(10),
                world.Facts.Admissions()[5].Command.Meaning.EffectiveTimeout);
            Assert.Equal("9", world.Facts.Admissions()[5].Command.Meaning.TimeoutSource);
        }

        //◆ BoundInference:
        //◆   From:       The request and settlement for a read-only verification.
        //◆   Warrants:   A null attempt with read and poll observations still carried. The scripted case distinguishes
        //◆               this from a state-changing issuance path.
        [Fact]
        public void Run_PerformsReadOnlyVerificationWithoutIssuanceAndKeepsItsProviderWork()
        {
            World world = NewWorld(TimeSpan.FromSeconds(3));
            GiveSession(world, "S1", 1);

            ImmutableArray<string> expected = ImmutableArray.Create("Ada");
            BrowserReadSelection selection = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);
            ImmutableArray<PollRecord> polls = ImmutableArray.Create(
                new PollRecord(1, false, At(201)), new PollRecord(2, true, At(202)));
            ImmutableArray<CommandDetail> details = ImmutableArray.Create(
                new CommandDetail("d-1", "r-2", "Completed", Disposition.Observed, At(203),
                    ImmutableArray.Create(new ComparisonCell(1, "Name", "Ada", Disposition.Observed, "Ada",
                        "equals/v1", true))));
            ImmutableArray<DiagnosticEntry> diagnostics = ImmutableArray.Create(
                new DiagnosticEntry("mega.http.response.v1", "{}", 0, At(204)));
            EffectFacts observed = new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, false,
                true, "chrome/verify", details, diagnostics, DiagnosticsCollection.Observed, polls, At(200),
                At(205), BrowserRefusal.None, null, null, 0);
            world.Effects.Script(observed);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Spend part of the execution budget before line arrival.
            //◇   Because:    The test can detect a line cut formed without using the execution remainder.
            world.Clock.Advance(TimeSpan.FromSeconds(1));
            LineAnswer answer = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text", expectedValues: expected,
                readSelection: selection));

            Assert.Single(world.Effects.Requests());
            PerformRequest dispatched = world.Effects.Requests()[0];
            Assert.Null(dispatched.Attempt);
            Assert.True(dispatched.PollInterval > TimeSpan.Zero);
            Assert.Equal(CommandIntent.VerifyProperty, dispatched.Intent);
            Assert.Equal("#name", dispatched.AuthoredTarget);
            Assert.Equal("text", dispatched.Value);
            Assert.True(expected.SequenceEqual(dispatched.ExpectedValues));
            Assert.Same(selection, dispatched.ReadSelection);
            Assert.Equal(ExecutionId, dispatched.Session.ExecutionId);
            Assert.Equal("S1", dispatched.Session.SessionId);
            Assert.Equal(1, dispatched.Session.Occurrence);
            Assert.Equal(TimeSpan.FromSeconds(2), dispatched.Cut.Bound);
            Assert.Equal(world.Clock.TimestampFrequency,
                dispatched.Cut.EntryTimestamp - world.ExecutionCut.EntryTimestamp);

            Assert.Equal(2, world.Facts.Results().Length);
            RecordedResult recorded = world.Facts.Results()[1];
            Assert.Null(recorded.AttemptId);
            Assert.Equal(ObjectiveResultKind.Succeeded, recorded.Result.Kind);
            CommandObservations kept = recorded.Result.Observations;
            Assert.Equal("chrome/verify", kept.ProviderCode);
            Assert.Equal(2, kept.Polls.Length);
            Assert.Equal(1, kept.Polls[0].Index);
            Assert.False(kept.Polls[0].Satisfied);
            Assert.True(kept.Polls[1].Satisfied);
            Assert.Same(polls[1].Observed, kept.Polls[1].Observed);
            Assert.Same(details[0], kept.Details[0]);
            Assert.Equal("mega.http.response.v1", kept.Diagnostics[0].Kind);
            Assert.Equal(DiagnosticsCollection.Observed, kept.DiagnosticsCollection);
            Assert.Same(observed.Started, kept.EffectStarted);
            Assert.Same(observed.Ended, kept.Observed);
            Assert.Equal(200L, kept.EffectStarted.ReceiptTick);
            Assert.False(kept.EffectObserved);
            Assert.True(kept.CompletionObserved);
            Assert.Equal(205L, kept.Observed.ReceiptTick);
            Assert.Equal("S1", kept.Session.SessionId);
            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal(0, world.Read.ActivationReads);

            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[2].Phase);
            Assert.True(boundaries[2].Verification);
            Assert.Equal(BoundaryPhase.EndSucceeded, boundaries[3].Phase);
            Assert.Null(boundaries[3].TriggerClass);

            World waiting = NewWorld();
            GiveSession(waiting, "S1", 1);
            waiting.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, false,
                true, "chrome/wait", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(new PollRecord(1, false, At(301))), At(300), At(302), BrowserRefusal.None,
                null, null, 0));
            LineAnswer neutral = waiting.Run("r-2", Line(CommandIntent.WaitCondition, authoredId: "2", row: 2,
                command: "WaitCondition", wait: WaitIntent.Neutral, target: "#spinner",
                protectedValue: "visible/v1",
                readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                    ImmutableArray<string>.Empty)));
            Assert.Null(waiting.Effects.Requests()[0].Attempt);
            Assert.Equal(EffectiveClassification.Neutral,
                waiting.Facts.Admissions()[1].Command.Classification);
            Assert.Equal(LineStatus.Neutral, neutral.Status);
            Assert.Null(waiting.Facts.Results()[1].AttemptId);
            Assert.Equal(ObjectiveResultKind.WaitExpired, waiting.Facts.Results()[1].Result.Kind);
            Assert.False(waiting.Capture.Boundaries()[3].Verification);
            Assert.Equal(BoundaryPhase.EndSucceeded, waiting.Capture.Boundaries()[3].Phase);
            Assert.Null(waiting.Capture.Boundaries()[3].TriggerClass);
        }

        //◆ BoundInference:
        //◆   From:       Scripted Owed and Retired reader answers.
        //◆   Warrants:   The exact reader remains in custody until its own Retired. Authored work can continue while
        //◆               only close is owed, with no new reader over it.
        //◆   LeavesOpen: An observed native handle, OS stall or real record retirement.
        [Fact]
        public void SettleOwed_KeepsUnretiredReaderCustodyUntilItsOwnRetiredAnswer()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Retired);
            world.Facts.ScriptCommandFact(FactWriteStatus.Unavailable);

            LineAnswer owed = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));

            Assert.Equal(LineStatus.Unestablished, owed.Status);
            Assert.Equal(1, world.Read.ActivationReads);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            Assert.Equal(1, world.Read.ReaderCloses);
            //◆ BoundInference:
            //◆   From:       A complete prefix whose reader remains owed.
            //◆   Warrants:   The read still establishes absence of stored issuance.
            Assert.Single(world.Facts.Uncertainties());
            RecordedUncertainty first = world.Facts.Uncertainties()[0];
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, first.Uncertainty);
            Assert.Null(first.AttemptId);
            Assert.Equal("r-2", first.Command.AdmissionId);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Admissions().Length);

            //◆ BoundInference:
            //◆   From:       A healthy successor while the first reader remains held.
            //◆   Warrants:   Reader cleanup alone does not gate the next dispatch.
            world.Clock.Advance(TimeSpan.FromSeconds(1));
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(ContinuationKind.Continue, healthy.Continuation);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(2, world.Effects.Requests().Length);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            Assert.Equal(2, world.Facts.Uncertainties().Length);
            RecordedUncertainty resubmitted = world.Facts.Uncertainties()[1];
            Assert.Equal(first.Command.AdmissionId, resubmitted.Command.AdmissionId);
            Assert.Null(resubmitted.AttemptId);
            Assert.Equal(first.Uncertainty, resubmitted.Uncertainty);
            Assert.Same(first.Observations, resubmitted.Observations);

            Assert.Equal(OwedLineFacts.ReaderOwed, world.Subject.SettleOwed(
                new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(13)),
                System.Threading.CancellationToken.None));
            Assert.Equal(OwedLineFacts.None, world.Subject.SettleOwed(
                new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(13)),
                System.Threading.CancellationToken.None));
            Assert.Equal(5, world.Read.ReaderCloses);
            Assert.Equal(2, world.Facts.Uncertainties().Length);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
        }

        //◆ BoundInference:
        //◆   From:       The scripted sink's accepted admission with a lost acknowledgement.
        //◆   Warrants:   The equal re-ask resubmits the exact frozen admission and dispatches once under the original
        //◆               line cut. A changed request conflicts and a later request progresses.
        //◆   LeavesOpen: The real Record join.
        [Fact]
        public void Run_ReDrivesTheSameAdmissionAfterItsLostAcknowledgementWithoutASecondProposal()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);
            long frozenEntry = world.Clock.GetTimestamp();

            world.Facts.ScriptAdmit(FactWriteStatus.Uncertain);
            AuthoredLine typed = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");
            LineAnswer lost = world.Run("r-2", typed);

            Assert.Equal(LineStatus.Unestablished, lost.Status);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            CommandAdmission frozen = world.Facts.Admissions()[1].Command;
            Assert.Equal("r-2", frozen.Reference.AdmissionId);
            Assert.Equal(2L, frozen.Reference.Sequence);
            Assert.Equal(0L, frozen.Revision);

            world.Clock.Advance(TimeSpan.FromSeconds(2));
            LineAnswer conflicting = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "changed"));
            Assert.Equal(LineStatus.Refused, conflicting.Status);
            Assert.Equal(ContinuationKind.Stop, conflicting.Continuation);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer redriven = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));

            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Same(frozen, world.Facts.Admissions()[2].Command);
            Assert.Equal(2L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Same(frozen.Started, world.Facts.Admissions()[2].Command.Started);
            Assert.Same(frozen.Meaning, world.Facts.Admissions()[2].Command.Meaning);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(frozenEntry, world.Effects.Requests()[0].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            Assert.Equal("r-2-attempt1", world.Effects.Requests()[0].Attempt.AttemptId);
            Assert.Equal(2L, world.Effects.Requests()[0].Attempt.Command.Sequence);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Admissions()[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Admissions()[2].Cut.Bound);
            Assert.Equal(LineStatus.Passed, redriven.Status);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);

            LineAnswer stable = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Same(redriven, stable);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer successor = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, successor.Status);
            Assert.Equal(4, world.Facts.Admissions().Length);
            Assert.Equal(3L, world.Facts.Admissions()[3].Command.Reference.Sequence);
            Assert.Equal(2, world.Effects.Requests().Length);
        }

        //◆ BoundInference:
        //◆   From:       An accepted result with scripted lost acknowledgement.
        //◆   Warrants:   An equal re-ask presents the later acknowledged original fact. A changed request cannot retry
        //◆               it, and nothing dispatches again.
        [Fact]
        public void Run_PresentsTheAcknowledgedFactAfterItsLostResultAcknowledgement()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Facts.Continuation = ContinuationKind.Continue;
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Failed));
            world.Facts.ScriptCommandFact(FactWriteStatus.Uncertain);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));
            LineAnswer lost = world.Run("r-2", verify);

            Assert.Equal(LineStatus.Unestablished, lost.Status);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Results().Length);
            ObjectiveResult original = world.Facts.Results()[1].Result;

            world.Clock.Advance(TimeSpan.FromSeconds(2));
            LineAnswer conflicting = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Grace"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));
            Assert.Equal(LineStatus.Refused, conflicting.Status);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Single(world.Effects.Requests());

            LineAnswer acknowledged = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(3, world.Facts.Results().Length);
            Assert.Same(original, world.Facts.Results()[2].Result);
            Assert.Equal("r-2", world.Facts.Results()[2].Command.AdmissionId);
            Assert.Equal(2L, world.Facts.Results()[2].Command.Sequence);
            Assert.Null(world.Facts.Results()[2].AttemptId);
            Assert.Single(world.Facts.Results()[2].Result.Observations.Polls);
            Assert.Equal("chrome/verify", world.Facts.Results()[2].Result.Observations.ProviderCode);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[2].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            Assert.Equal(LineStatus.FailedContinue, acknowledged.Status);
            Assert.Equal(ContinuationKind.Continue, acknowledged.Continuation);

            LineAnswer stable = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));
            Assert.Same(acknowledged, stable);
            Assert.Equal(3, world.Facts.Results().Length);

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer successor = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, successor.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(3L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Equal(2, world.Effects.Requests().Length);
        }

        //◆ BoundInference:
        //◆   From:       A definite pre-issuance conclusion compared with withdrawal before any work.
        //◆   Warrants:   A real objective conclusion can be recorded without an issuance. Where no objective conclusion
        //◆               was established, the line records uncertainty.
        [Fact]
        public void Run_NamesNoAttemptAndInventsNoResultWithoutAnEstablishedIssuanceOrConclusion()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Failed, false, false,
                "chrome/act", ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, At(60),
                BrowserRefusal.None, null, null, 0));
            LineAnswer lapsed = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));

            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(ObjectiveResultKind.Failed, world.Facts.Results()[1].Result.Kind);
            Assert.Null(world.Facts.Results()[1].AttemptId);
            Assert.Equal(LineStatus.FailedContinue, lapsed.Status);
            Assert.Empty(world.Facts.Uncertainties());

            world.Effects.Script(new EffectFacts(EffectStatus.Cancelled, null, false, false, null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, null, null, 0));
            LineAnswer withdrawn = world.Run("r-3", Line(CommandIntent.ActivateTarget, authoredId: "3", row: 3,
                command: "ActivateTarget", target: "#go"));
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Single(world.Facts.Uncertainties());
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, world.Facts.Uncertainties()[0].Uncertainty);
            Assert.Null(world.Facts.Uncertainties()[0].AttemptId);
            Assert.Equal(LineStatus.Unestablished, withdrawn.Status);

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true, Issued("issued-9")));
            LineAnswer healthy = world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "4", row: 4,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Results().Length);
            Assert.Equal("issued-9", world.Facts.Results()[2].AttemptId);
            Assert.Equal("r-4-attempt1", world.Effects.Requests()[2].Attempt.AttemptId);
        }

        [Fact]
        public void Run_VerificationKeepsItsOutcomeAndReportsEachImageFailureAsAnEvidenceGap()
        {
            var outcomes = new[]
            {
                (VerificationImageStanding.Expired, GapKind.Missing),
                (VerificationImageStanding.Unavailable, GapKind.Unavailable),
                (VerificationImageStanding.Unknown, GapKind.Unknown),
            };
            foreach (var outcome in outcomes)
                CheckVerificationImageFailure(() => new VerificationImageAnswer(outcome.Item1), outcome.Item2);
            CheckVerificationImageFailure(() => throw new InvalidOperationException("image request fault"),
                GapKind.Unknown);
        }

        private static void CheckVerificationImageFailure(Func<VerificationImageAnswer> image, GapKind expectedGap)
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);
            world.Capture.AskForVerificationImage = true;
            world.Effects.AnswerVerificationImage = image;
            world.Effects.ElapseOnPerform(world.Clock, TimeSpan.FromSeconds(11));
            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, false,
                true, "chrome/wait", ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<PollRecord>.Empty, At(400), At(402),
                BrowserRefusal.None, null, null, 0, budgetExpired: true));

            LineAnswer answer = world.Run("r-2", Line(CommandIntent.WaitCondition, authoredId: "2", row: 2,
                command: "WaitCondition", wait: WaitIntent.Verification, target: "#row",
                protectedValue: "text_equals/v1", expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            Assert.Equal(LineStatus.FailedContinue, answer.Status);
            Assert.Equal(ObjectiveResultKind.WaitExpired, world.Facts.Results()[1].Result.Kind);
            Assert.Equal(1, world.Effects.ImageCalls);
            Assert.Equal(expectedGap, world.Capture.CompletedImage.Absence);
        }

        //◆ BoundInference:
        //◆   From:       Verification and neutral wait after line expiry with the execution cut still live.
        //◆   Warrants:   The execution cut bounds settlement and both end boundaries. Only verification carries
        //◆               a failure trigger and earns a scripted window promise.
        //◆   LeavesOpen: Actual retained footage.
        [Fact]
        public void Run_SettlesAnExpiredVerificationOnTheExecutionBudgetAndCapturesItsFailure()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Effects.ElapseOnPerform(world.Clock, TimeSpan.FromSeconds(11));
            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, false,
                true, "chrome/wait", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(new PollRecord(1, false, At(401))), At(400), At(402), BrowserRefusal.None,
                null, null, 0, budgetExpired: true));
            LineAnswer expired = world.Run("r-2", Line(CommandIntent.WaitCondition, authoredId: "2", row: 2,
                command: "WaitCondition", wait: WaitIntent.Verification, target: "#row",
                protectedValue: "text_equals/v1", expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[1].Cut.Bound);
            Assert.Equal(ObjectiveResultKind.WaitExpired, world.Facts.Results()[1].Result.Kind);
            Assert.Equal(LineStatus.FailedContinue, expired.Status);
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.True(boundaries[2].Verification);
            Assert.Equal(BoundaryPhase.EndFailed, boundaries[3].Phase);
            Assert.Equal(TriggerClass.ContinuedFailure, boundaries[3].TriggerClass);
            Assert.Equal(world.ExecutionCut.EntryTimestamp, boundaries[3].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromMinutes(20), boundaries[3].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(10), boundaries[2].Cut.Bound);
            Assert.Single(world.Capture.PromisedFailureWindows());
            Assert.Same(boundaries[3], world.Capture.PromisedFailureWindows()[0]);
            Assert.Equal("r-2", world.Capture.PromisedFailureWindows()[0].Command.AdmissionId);

            World neutral = NewWorld();
            GiveSession(neutral, "S1", 1);
            neutral.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.WaitExpired, false,
                true, "chrome/wait", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(new PollRecord(1, false, At(411))), At(410), At(412), BrowserRefusal.None,
                null, null, 0));
            LineAnswer standalone = neutral.Run("r-2", Line(CommandIntent.WaitCondition, authoredId: "2", row: 2,
                command: "WaitCondition", wait: WaitIntent.Neutral, target: "#spinner",
                protectedValue: "visible/v1",
                readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                    ImmutableArray<string>.Empty)));
            Assert.Equal(LineStatus.Neutral, standalone.Status);
            Assert.Equal(BoundaryPhase.EndSucceeded, neutral.Capture.Boundaries()[3].Phase);
            Assert.Null(neutral.Capture.Boundaries()[3].TriggerClass);
            Assert.Empty(neutral.Capture.PromisedFailureWindows());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
        }

        [Fact]
        public void Run_RecordsOnlyAStandaloneUndecidedWaitAsNeutral_WhenItsOwnBudgetExpires()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);
            var poll = new PollRecord(1, false, At(401));
            var expiry = new EffectFacts(EffectStatus.CompletionUnknown, null, false, true,
                "chrome/wait", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(poll), At(400), At(402), BrowserRefusal.None,
                null, null, 0, budgetExpired: true);
            var read = new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                ImmutableArray<string>.Empty);

            world.Effects.ElapseOnPerform(world.Clock, TimeSpan.FromSeconds(10));
            world.Effects.Script(expiry);
            AuthoredLine neutralLine = Line(CommandIntent.WaitCondition, authoredId: "2", row: 2,
                command: "WaitCondition", wait: WaitIntent.Neutral, target: "#name",
                protectedValue: "text_equals/v1", expectedValues: ImmutableArray.Create("^Ada$"),
                readSelection: read, expectedPatternFlags: ImmutableArray.Create(true));
            LineAnswer standalone = world.Run("r-2", neutralLine);

            Assert.Equal(LineStatus.Neutral, standalone.Status);
            Assert.Equal(TimeSpan.FromSeconds(10), Assert.Single(world.Effects.Requests()).Cut.Bound);
            RecordedResult result = world.Facts.Results()[1];
            Assert.Equal(ObjectiveResultKind.WaitExpired, result.Result.Kind);
            Assert.Same(poll.Observed, Assert.Single(result.Result.Observations.Polls).Observed);
            Assert.True(result.Result.Observations.CompletionObserved);
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Equal(BoundaryPhase.EndSucceeded, world.Capture.Boundaries()[3].Phase);
            Assert.Null(world.Capture.Boundaries()[3].TriggerClass);
            Assert.Empty(world.Capture.PromisedFailureWindows());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);

            world.Effects.Script(expiry);
            LineAnswer verification = world.Run("r-4", Line(CommandIntent.WaitCondition, authoredId: "4", row: 4,
                command: "WaitCondition", wait: WaitIntent.Verification, target: "#name",
                protectedValue: "text_equals/v1", expectedValues: ImmutableArray.Create("^Ada$"),
                readSelection: read, expectedPatternFlags: ImmutableArray.Create(true)));

            Assert.Equal(LineStatus.Unestablished, verification.Status);
            Assert.Equal(3, world.Facts.Results().Length);
            RecordedUncertainty unknown = Assert.Single(world.Facts.Uncertainties());
            Assert.Equal(UncertaintyKind.CompletionUnobserved, unknown.Uncertainty);
            Assert.Same(poll.Observed, Assert.Single(unknown.Observations.Polls).Observed);
            Assert.Equal(TriggerClass.ContinuedFailure, world.Capture.Boundaries()[7].TriggerClass);

            World deadline = NewWorld(TimeSpan.FromSeconds(8));
            GiveSession(deadline, "S1", 1);
            deadline.Effects.ElapseOnPerform(deadline.Clock, TimeSpan.FromSeconds(8));
            deadline.Effects.Script(expiry);
            Assert.Equal(LineStatus.Unestablished, deadline.Run("r-2", neutralLine).Status);
            var finishingCut = new MonotonicCut(deadline.Clock.GetTimestamp(), TimeSpan.FromSeconds(5));
            Assert.Equal(OwedLineFacts.None,
                deadline.Subject.SettleOwed(finishingCut, System.Threading.CancellationToken.None));
            Assert.Single(deadline.Facts.Results());
            Assert.All(deadline.Facts.Uncertainties(), fact =>
                Assert.Equal(UncertaintyKind.CompletionUnobserved, fact.Uncertainty));
            Assert.NotEmpty(deadline.Facts.Uncertainties());

            World lost = NewWorld();
            GiveSession(lost, "S1", 1);
            lost.Sessions.BoundaryStatus = BoundaryReadingStatus.Unavailable;
            lost.Effects.ElapseOnPerform(lost.Clock, TimeSpan.FromSeconds(10));
            lost.Effects.Script(new EffectFacts(EffectStatus.CompletionUnknown, null, false, false,
                expiry.ProviderCode, expiry.Details, expiry.Diagnostics, DiagnosticsCollection.Interrupted,
                expiry.Polls, expiry.Started, expiry.Ended, BrowserRefusal.None, null, null, 11,
                budgetExpired: true));
            Assert.Equal(LineStatus.Unestablished, lost.Run("r-2", neutralLine).Status);
            Assert.Single(lost.Facts.Results());
            Assert.Equal(UncertaintyKind.ProviderLost, Assert.Single(lost.Facts.Uncertainties()).Uncertainty);
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, lost.Capture.Boundaries()[3].TriggerClass);
        }

        [Fact]
        public void Run_DoesNotOfferAComparisonAnswer_WhenTheCountCheckHasNoSessionOrTheProviderRefuses()
        {
            var countCheck = Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#target", expectedValues: ImmutableArray.Create("0"),
                readSelection: new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                    ImmutableArray<string>.Empty), singleObservationRequested: true);

            World unstarted = NewWorld();
            LineAnswer noSession = unstarted.Run("r-2", countCheck);
            Assert.Equal(LineStatus.Unestablished, noSession.Status);
            Assert.Equal(ObjectiveResultKind.Unobservable, Assert.Single(unstarted.Facts.Results()).Result.Kind);
            Assert.Empty(unstarted.Effects.Requests());

            World refused = NewWorld();
            GiveSession(refused, "S1", 1);
            refused.Effects.Script(new EffectFacts(EffectStatus.Refused, null, false, false, "chrome/refused",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.SessionClosed, null, null, 0));
            LineAnswer closed = refused.Run("r-2", countCheck);
            Assert.Equal(LineStatus.Unestablished, closed.Status);
            Assert.Equal(ObjectiveResultKind.Unobservable, refused.Facts.Results()[1].Result.Kind);
            Assert.Empty(refused.Facts.Uncertainties());
            Assert.Single(refused.Effects.Requests());
        }

        //◆ BoundInference:
        //◆   From:       A settled poll at the original execution expiry.
        //◆   Warrants:   No failure window is requested from that execution lapse.
        [Fact]
        public void Run_RetainsTheSettledPollWithoutAFailureWindow_WhenTheExecutionCutExpires()
        {
            World world = NewWorld(TimeSpan.FromSeconds(20));
            GiveSession(world, "S1", 1);
            world.Clock.Advance(TimeSpan.FromSeconds(12));
            world.Effects.ElapseOnPerform(world.Clock, TimeSpan.FromSeconds(8));
            var poll = new PollRecord(1, false, At(410));
            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Failed, false,
                true, "chrome/verify", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray.Create(poll), At(409), At(411), BrowserRefusal.None,
                null, null, 0, budgetExpired: true));

            LineAnswer ended = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            Assert.Equal(LineStatus.Unestablished, ended.Status);
            Assert.Equal(TimeSpan.FromSeconds(8), Assert.Single(world.Effects.Requests()).Cut.Bound);
            Assert.Single(world.Facts.Results());
            Assert.Null(world.Capture.Boundaries()[3].TriggerClass);
            Assert.Empty(world.Capture.PromisedFailureWindows());

            var endingCut = new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(5));
            Assert.Equal(OwedLineFacts.None,
                world.Subject.SettleOwed(endingCut, System.Threading.CancellationToken.None));
            RecordedUncertainty[] submitted = world.Facts.Uncertainties();
            Assert.Equal(2, submitted.Length);
            Assert.Same(submitted[0].Observations, submitted[1].Observations);
            Assert.Equal("r-2", submitted[1].Command.AdmissionId);
            Assert.Equal(UncertaintyKind.CompletionUnobserved, submitted[1].Uncertainty);
            Assert.Null(submitted[1].AttemptId);
            Assert.True(submitted[1].Observations.CompletionObserved);
            Assert.False(Assert.Single(submitted[1].Observations.Polls).Satisfied);
            Assert.Single(world.Effects.Requests());
        }


        //◆ BoundInference:
        //◆   From:       An already elapsed execution cut and a distinct still-live withdrawn caller.
        //◆   Warrants:   The exact original cut and withdrawal reach the end boundary. Neither can obtain a window,
        //◆               extend budget or dispatch again.
        [Fact]
        public void Run_NeverExtendsOrUnwithdrawsTheEndingBeyondTheReceivedExecutionCut()
        {
            World lapsed = NewWorld(TimeSpan.FromSeconds(20));
            GiveSession(lapsed, "S1", 1);
            lapsed.Effects.ElapseOnPerform(lapsed.Clock, TimeSpan.FromSeconds(25));
            lapsed.Effects.Script(ConcludedRead(ObjectiveResultKind.Failed));
            LineAnswer unrecorded = lapsed.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            RecordedBoundary[] ended = lapsed.Capture.Boundaries();
            Assert.Equal(4, ended.Length);
            Assert.Equal(BoundaryPhase.EndFailed, ended[3].Phase);
            Assert.Equal(TriggerClass.ContinuedFailure, ended[3].TriggerClass);
            Assert.Equal(lapsed.ExecutionCut.EntryTimestamp, ended[3].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(20), ended[3].Cut.Bound);
            Assert.Empty(lapsed.Capture.PromisedFailureWindows());
            Assert.Single(lapsed.Effects.Requests());
            Assert.Equal(TimeSpan.FromSeconds(10), lapsed.Effects.Requests()[0].Cut.Bound);
            Assert.Equal(LineStatus.Unestablished, unrecorded.Status);
            Assert.Equal(2, lapsed.Facts.Results().Length);
            Assert.Equal(TimeSpan.FromSeconds(20), lapsed.Facts.Results()[1].Cut.Bound);
            Assert.Equal(OwedLineFacts.Owed, lapsed.Subject.SettleOwed(lapsed.ExecutionCut,
                System.Threading.CancellationToken.None));

            World withdrawn = NewWorld();
            GiveSession(withdrawn, "S1", 1);
            System.Threading.CancellationTokenSource caller = new System.Threading.CancellationTokenSource();
            withdrawn.Effects.CancelOnPerform(caller);
            withdrawn.Effects.Script(ConcludedRead(ObjectiveResultKind.Failed));
            withdrawn.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)), withdrawn.Facts, caller.Token);

            RecordedBoundary[] cancelled = withdrawn.Capture.Boundaries();
            Assert.Equal(4, cancelled.Length);
            Assert.Equal(BoundaryPhase.EndFailed, cancelled[3].Phase);
            Assert.Equal(TriggerClass.ContinuedFailure, cancelled[3].TriggerClass);
            Assert.Equal(withdrawn.ExecutionCut.EntryTimestamp, cancelled[3].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromMinutes(20), cancelled[3].Cut.Bound);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a live cut with a requested class for withdrawal.
            //◇   Because:    A dropped withdrawal token could otherwise pass by failing to request eligible footage.
            Assert.Empty(withdrawn.Capture.PromisedFailureWindows());
            Assert.Single(withdrawn.Effects.Requests());
        }

        //◆ BoundInference:
        //◆   From:       Definitively refused admission and a distinct successor.
        //◆   Warrants:   The refused request is stable on exact re-ask, permits no provider work and does not consume
        //◆               the next ordinal.
        [Fact]
        public void Run_AnswersADefinitivelyRefusedAdmissionStablyAndAdmitsTheNextRequest()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Facts.ScriptAdmit(FactWriteStatus.Refused);
            LineAnswer refused = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Equal(LineStatus.Refused, refused.Status);
            Assert.Equal(ContinuationKind.Stop, refused.Continuation);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());

            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Same(refused, again);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());

            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(2L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Single(world.Effects.Requests());
        }

        private static CommandAdmission StoredAdmission()
        {
            return new CommandAdmission(new CommandReference(ExecutionId, "r-2", 2),
                new ProtectedCommandMeaning("2", 2, CommandIntent.EnterText, "EnterText", "#field", "group-1",
                    "S1", "digest", WaitIntent.NotAWait, "page-1", ImmutableArray<string>.Empty, null,
                    TimeSpan.FromSeconds(10), "product-default", BrowserReadSelection.None),
                EffectiveClassification.Blocking, At(500), 0);
        }

        private static EffectFacts ExistingStoredResult()
        {
            return new EffectFacts(EffectStatus.NotStarted, null, false, false, null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, IssueStatus.ExistingResult, null, 0);
        }

        private static AuthoredLine ServerSend(string json)
        {
            return new AuthoredLine("2", 2, "SendRequest", CommandIntent.SendRequest, WaitIntent.NotAWait, null,
                "/orders", json, ImmutableArray<string>.Empty, "group-1", "page-1",
                ImmutableArray.Create("SendRequest", "POST", "/orders", json), null, BrowserReadSelection.None,
                serverMethod: ServerRequestMethod.Post);
        }

        [Fact]
        public void Run_ReplaysPendingAndAnsweredServerSendWithoutPerformingItAgain()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            world.Facts.ScriptCommandFact(FactWriteStatus.Unavailable);

            const string requestId = "r-2";
            const string body = "{\"value\":1}";
            Assert.Equal(LineStatus.Unestablished, world.Run(requestId, ServerSend(body)).Status);
            Assert.Equal(LineStatus.Refused, world.Run(requestId, ServerSend("{\"value\":2}")).Status);
            LineAnswer accepted = world.Run(requestId, ServerSend(body));
            Assert.Equal(LineStatus.Passed, accepted.Status);
            Assert.Same(accepted, world.Run(requestId, ServerSend(body)));
            Assert.Equal(LineStatus.Refused, world.Run(requestId, ServerSend("{\"value\":2}")).Status);

            PerformRequest sent = Assert.Single(world.Effects.Requests());
            Assert.Equal(ServerRequestMethod.Post, sent.ServerMethod);
            Assert.Equal(body, sent.Value);
            Assert.Equal(requestId, sent.Attempt.Command.AdmissionId);
            Assert.Single(world.Facts.Admissions().Where(admission => admission.Command.Reference.AdmissionId == requestId));
            RecordedResult[] writes = world.Facts.Results().Where(result => result.Command.AdmissionId == requestId).ToArray();
            Assert.Equal(2, writes.Length);
            Assert.Same(writes[0].Result, writes[1].Result);
        }

        private static AuthoredLine StoredLine()
        {
            return Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText", target: "#field",
                protectedValue: "value");
        }

        //◆ BoundInference:
        //◆   From:       The scripted existing result.
        //◆   Warrants:   Present its exact stored conclusion and accepted terminal without writing or repeating the
        //◆               provider.
        [Fact]
        public void Run_PresentsTheStoredConclusionForAnExistingResultWithoutWritingOrReplaying()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            CommandAdmission stored = StoredAdmission();
            TerminalSnapshot latched = new TerminalSnapshot("t-stored", TerminalOutcome.Failed, 2, 4, At(510),
                new TerminalBasis(BasisKind.Command, "r-2"));
            world.Read.ScriptStoredResult(stored, ObjectiveResultKind.Failed, ContinuationKind.Stop, latched);
            world.Effects.Script(ExistingStoredResult());
            LineAnswer presented = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));

            Assert.Equal(LineStatus.FailedStop, presented.Status);
            Assert.Same(latched, presented.Terminal);
            Assert.Equal(TerminalPersistence.Durable, presented.Persistence);
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Single(world.Effects.Requests());
            Assert.Equal(1, world.Read.OpenedCommandReaders);

            LineAnswer stable = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Same(presented, stable);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
        }

        //◆ BoundInference:
        //◆   From:       Unavailable prefix followed by a readable exact stored command.
        //◆   Warrants:   An equal re-ask reads again and presents the result without new admission, append, dispatch or
        //◆               capture emission.
        [Fact]
        public void Run_ReReadsTheStoredConclusionOnAnEqualRequestAfterAnUnavailablePrefix()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            world.Read.ActivationStatus = RecordReadStatus.Incomplete;
            world.Effects.Script(ExistingStoredResult());
            LineAnswer unreadable = world.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.Unestablished, unreadable.Status);
            Assert.Equal(1, world.Read.ActivationReads);
            Assert.Equal(0, world.Read.OpenedCommandReaders);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Equal(4, world.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.NotPerformed, world.Capture.Boundaries()[3].Phase);
            Assert.Null(world.Capture.Boundaries()[3].TriggerClass);

            world.Read.ActivationStatus = RecordReadStatus.Read;
            world.Read.ScriptStoredResult(StoredAdmission(), ObjectiveResultKind.Succeeded,
                ContinuationKind.Continue, null);
            LineAnswer presented = world.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.Passed, presented.Status);
            Assert.Equal(ContinuationKind.Continue, presented.Continuation);
            Assert.Equal(2, world.Read.ActivationReads);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Equal(4, world.Capture.Boundaries().Length);

            Assert.Same(presented, world.Run("r-2", StoredLine()));
            Assert.Equal(2, world.Read.ActivationReads);
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(3L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Equal(2, world.Effects.Requests().Length);
        }

        //◆ BoundInference:
        //◆   From:       Stored success and failure with owed reader close.
        //◆   Warrants:   No failure footage is requested for presentation. The stored status remains available and an
        //◆               accepted terminal forces Stop.
        [Fact]
        public void Run_RequestsNoFailureFootageWhenPresentingAStoredConclusion()
        {
            World succeeded = NewWorld();
            GiveSession(succeeded, "S1", 1);
            succeeded.Read.ScriptStoredResult(StoredAdmission(), ObjectiveResultKind.Succeeded,
                ContinuationKind.Continue, null);
            succeeded.Effects.Script(ExistingStoredResult());
            LineAnswer passed = succeeded.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.Passed, passed.Status);
            Assert.Equal(4, succeeded.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.Start, succeeded.Capture.Boundaries()[2].Phase);
            Assert.Equal(BoundaryPhase.NotPerformed, succeeded.Capture.Boundaries()[3].Phase);
            Assert.Null(succeeded.Capture.Boundaries()[3].TriggerClass);
            Assert.Single(succeeded.Facts.Results());
            Assert.Empty(succeeded.Facts.Uncertainties());

            World failed = NewWorld();
            GiveSession(failed, "S1", 1);
            TerminalSnapshot latched = new TerminalSnapshot("t-stored", TerminalOutcome.Failed, 2, 4, At(510),
                new TerminalBasis(BasisKind.Command, "r-2"));
            failed.Read.ScriptStoredResult(StoredAdmission(), ObjectiveResultKind.Failed, ContinuationKind.Stop,
                latched);
            failed.Read.ScriptClose(ReaderCloseStatus.Owed);
            failed.Read.ScriptClose(ReaderCloseStatus.Owed);
            failed.Read.ScriptClose(ReaderCloseStatus.Retired);
            failed.Effects.Script(ExistingStoredResult());
            LineAnswer stopped = failed.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.FailedStop, stopped.Status);
            Assert.Equal(ContinuationKind.Stop, stopped.Continuation);
            Assert.Same(latched, stopped.Terminal);
            Assert.Equal(TerminalPersistence.Durable, stopped.Persistence);
            Assert.Null(failed.Capture.Boundaries()[3].TriggerClass);
            Assert.Equal(BoundaryPhase.NotPerformed, failed.Capture.Boundaries()[3].Phase);

            Assert.Equal(OwedLineFacts.ReaderOwed, failed.Subject.SettleOwed(
                new MonotonicCut(failed.Clock.GetTimestamp(), TimeSpan.FromSeconds(9)),
                System.Threading.CancellationToken.None));
            Assert.Equal(OwedLineFacts.None, failed.Subject.SettleOwed(
                new MonotonicCut(failed.Clock.GetTimestamp(), TimeSpan.FromSeconds(9)),
                System.Threading.CancellationToken.None));
            failed.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = failed.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, failed.Facts.Admissions().Length);
        }

        private const string ProtectedMarker = "synthetic-protected-marker";

        private static AuthoredLine TypedActivation(ExpectedRequest declared, ImmutableArray<string> values,
            params string[] fields)
        {
            return new AuthoredLine("2", 2, "ActivateTarget", CommandIntent.ActivateTarget, WaitIntent.NotAWait, null,
                "#save", "", values, "group-1", "page-1", ImmutableArray.Create(fields), null,
                BrowserReadSelection.None, expectedRequest: declared);
        }

        //◆ BoundInference:
        //◆   From:       Typed activations, each refused by its body declaration, whose body cell carries one marker:
        //◆               a well-formed path with one value too many, a malformed path holding the marker, the same
        //◆               declaration under own cells shortened by Close or shifted by one, and no declaration with
        //◆               its marked tail with or without a separate value; then the healthy activation rows.
        //◆   Warrants:   The admitted public cells are the declaration's own, with only a validated path as its
        //◆               withheld cell, whatever the typed cells say; a malformed path and an undeclared tail leave no
        //◆               trace of the marker. A refused form never asks the browser; the healthy row keeps its cells.
        [Fact]
        public void Run_RefusesATypedBodyDeclaration_WithoutItsMarkerInTheAdmittedMeaningOrAnyBrowserCall()
        {
            string[] declaration = { "ActivateTarget", "#save", "expectRequest", "POST", "http://127.0.0.1:4100/api/save",
                "201", "1500" };
            string cell = "filters.status=\"" + ProtectedMarker + "\"";
            ExpectedRequest Declared(string path)
            {
                return new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                    TimeSpan.FromMilliseconds(1500), ImmutableArray.Create(path));
            }
            var cases = new[]
            {
                new { Line = TypedActivation(Declared("filters.status"), ImmutableArray.Create("\"a\"", "\"b\""),
                        declaration.Concat(new[] { cell }).ToArray()),
                    Fields = declaration.Concat(new[] { "filters.status=" + ExpectedRequest.WithheldValue }).ToArray(),
                    Paths = new[] { "filters.status" } },
                new { Line = TypedActivation(Declared(cell), ImmutableArray.Create("\"a\""),
                        declaration.Concat(new[] { cell }).ToArray()),
                    Fields = declaration.Concat(new[] { "[body path refused]" }).ToArray(),
                    Paths = new[] { "[body path refused]" } },
                new { Line = TypedActivation(Declared("filters.status"), ImmutableArray.Create("\"a\"", "\"b\""),
                        declaration.Take(6).Concat(new[] { cell }).ToArray()),
                    Fields = declaration.Concat(new[] { "filters.status=" + ExpectedRequest.WithheldValue }).ToArray(),
                    Paths = new[] { "filters.status" } },
                new { Line = TypedActivation(Declared("filters.status"), ImmutableArray.Create("\"a\"", "\"b\""),
                        declaration.Take(5).Concat(new[] { cell, "1500", "filters.status=" + ExpectedRequest.WithheldValue })
                            .ToArray()),
                    Fields = declaration.Concat(new[] { "filters.status=" + ExpectedRequest.WithheldValue }).ToArray(),
                    Paths = new[] { "filters.status" } },
                new { Line = TypedActivation(null, ImmutableArray.Create("\"" + ProtectedMarker + "\""),
                        "ActivateTarget", "#save", cell),
                    Fields = new[] { "ActivateTarget", "#save" },
                    Paths = (string[])null },
                new { Line = TypedActivation(null, ImmutableArray<string>.Empty, declaration.Concat(new[] { cell }).ToArray()),
                    Fields = new[] { "ActivateTarget", "#save" },
                    Paths = (string[])null },
            };
            for (int at = 0; at < cases.Length; at++)
            {
                World world = NewWorld();
                GiveSession(world, "S1", 1);
                LineAnswer refused = world.Run("r-2", cases[at].Line);
                string label = "case " + at;
                Assert.True(LineStatus.Passed != refused.Status, label);
                ProtectedCommandMeaning admitted = world.Facts.Admissions().Last().Command.Meaning;
                Assert.Equal(cases[at].Fields, admitted.OriginalFields.ToArray());
                Assert.Equal(cases[at].Paths, admitted.ExpectedRequest?.BodyFields.ToArray());
                Assert.DoesNotContain(admitted.OriginalFields, f => f.Contains(ProtectedMarker));
                Assert.True(admitted.ExpectedRequest == null
                    || admitted.ExpectedRequest.BodyFields.All(p => !p.Contains(ProtectedMarker)), label);
                Assert.Empty(world.Effects.Requests());
            }
            World healthy = NewWorld();
            GiveSession(healthy, "S1", 1);
            string[] authored = declaration.Concat(new[] { "filters.status=" + ExpectedRequest.WithheldValue }).ToArray();
            healthy.Run("r-2", TypedActivation(Declared("filters.status"), ImmutableArray.Create("\"a\""), authored));
            Assert.Equal(authored, healthy.Facts.Admissions().Last().Command.Meaning.OriginalFields.ToArray());
            Assert.Single(healthy.Effects.Requests());

            World plain = NewWorld();
            GiveSession(plain, "S1", 1);
            string[] plainCells = { "ActivateTarget", "#save" };
            plain.Run("r-2", TypedActivation(null, ImmutableArray<string>.Empty, plainCells));
            Assert.Equal(plainCells, plain.Facts.Admissions().Last().Command.Meaning.OriginalFields.ToArray());
            Assert.Single(plain.Effects.Requests());
        }
    }
}
