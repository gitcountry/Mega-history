//◆ Declares owed single-line custody and exact result settlement.
//◆ Best-known arts: state-transition testing; deterministic rendezvous.
//◇ Minimal sufficiency: One original unsettled line replaces replay and a deferred-work registry.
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
    //◆ Composes this unit's real Protocol, State and pure rules over scripted received ports. The scripted
    //◆ lifecycle sink proves this line's own protocol and forwarding only: no real record write, browser effect,
    //◆ capture window, accepted summary or shipping join is established by any case here.
    public sealed class AuthoredLineSettlementTest
    {
        private const string ExecutionId = "exec-1";

        //◆ One case's own arrangement with its own mutable instances; nothing is shared between cases.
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

            //◆ A request carrying a later caller's own sink, for the retention lifetime: the frozen request's fact
            //◆ owner must not be replaced by it.
            internal LineAnswer Run(string requestId, AuthoredLine line, ILineFactRecording sink)
            {
                return Run(requestId, line, sink, System.Threading.CancellationToken.None);
            }

            //◆ A request whose caller carries its own withdrawable token, so a case can withdraw it mid-line.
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
            //◆ The capture port answers elapsed-first on this same clock, so a boundary ordered under an ended cut
            //◆ is answered Expired or Cancelled and promises nothing, exactly as the real owner answers it.
            world.Capture = new ScriptedCaptureControl(world.Clock);
            //◆ The fact sink answers elapsed-first on this same clock, so a submission under a lapsed cut is
            //◆ refused here exactly as the real append port would refuse it.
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

        //◆ The record's own issuance receipt, whose attempt id is deliberately NOT the id this owner derives for
        //◆ its request, so a settlement fact that echoes the request instead of the receipt is visible.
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

        //◆ Setup, with its own precondition check: the one active session every later authored line needs.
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

        //◆ A read-only verification or wait asks the record for no issuance at all, so its answer carries neither
        //◆ an issuance status nor a receipt, and no state-changing delivery is observed. Its actual read work and
        //◆ polls are still real and still reported.
        private static EffectFacts ConcludedRead(ObjectiveResultKind conclusion)
        {
            return new EffectFacts(EffectStatus.Concluded, conclusion, false, true, "chrome/verify",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(new PollRecord(1, false, At(45))),
                At(40), At(50), BrowserRefusal.None, null, null, 0);
        }

        //◆ One pure read's answer, exactly as the browser reports it: no issuance was asked for, one observation
        //◆ was taken, and its one cell is what the accepted fact then holds.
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

        //◆ A pure read's value comes from its own accepted fact's single observed cell and from nowhere else: the
        //◆ exact text, the empty string when that is what was there, or null for an attribute the element does not
        //◆ set. The row's own status still carries the outcome, so a value is present only on Passed.
        //◆ The mode and the attribute name reach the browser once, on the one request this frozen meaning issues,
        //◆ and that request carries no poll interval.
        //◇ Empty against absent is the one pair a value field can collapse, and it is exactly the difference
        //◇ between an observed empty attribute and one that is not set.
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

            //◆ A settled negative read is an ordinary continuation-permitted failure carrying no value at all.
            world.Effects.Script(ConcludedGetter(ObjectiveResultKind.Failed, Disposition.Absent, null,
                "data-testid"));
            LineAnswer failed = world.Run("r-get-4", Getter("5", "data-testid"));
            Assert.Equal(LineStatus.FailedContinue, failed.Status);
            Assert.Null(failed.ObservedValue);

            //◆ An unestablished read carries no value either, however its cells read.
            world.Effects.Script(new EffectFacts(EffectStatus.CompletionUnknown, null, false, false,
                "chrome/observe", ImmutableArray.Create(new CommandDetail("#cell", null, "observe",
                    Disposition.Observed, At(45), ImmutableArray.Create(new ComparisonCell(0, "data-testid", null,
                        Disposition.Observed, "late", null, false)))), ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray.Create(new PollRecord(0, false, At(45))), At(40),
                At(50), BrowserRefusal.None, null, null, 0));
            LineAnswer unknown = world.Run("r-get-5", Getter("6", "data-testid"));
            Assert.Equal(LineStatus.Unestablished, unknown.Status);
            Assert.Null(unknown.ObservedValue);

            //◆ Every other line answers no value, so this field never becomes a second outcome channel.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            Assert.Null(world.Run("r-act", Line(CommandIntent.ActivateTarget, authoredId: "7",
                command: "ActivateTarget")).ObservedValue);

            //◆ The same read under a new request id is a new command and reads again; an exact re-ask of one
            //◆ request id answers from that request's own settled fact without a second read. A repeated getter
            //◆ is therefore never a replay of an earlier one, and re-asking one is still idempotent.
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

        //◆ A verification input on an operation that does not accept one never reaches the browser. The row is
        //◆ admitted and answers a recorded local failure, so an act, a collection verification and a wait cannot
        //◆ be performed with the input quietly dropped, and no issuance is asked for or fabricated.
        //◆ On the operation that does accept them, the comparison and polarity reach the browser once, on the one
        //◆ request the frozen meaning issues, together with the single-observation rule and no poll interval.
        //◇ The scripted port's recorded requests are the discriminator: a leak shows as a request that should not
        //◇ exist, and a rule that never reached the request shows as the ordinary default on it.
        [Fact]
        public void Run_KeepsTheVerificationInputsOnAPropertyVerification_AndNeverDispatchesThemElsewhere()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);

            foreach (CommandIntent other in new[] { CommandIntent.ActivateTarget, CommandIntent.EnterText,
                CommandIntent.VerifyCollection, CommandIntent.WaitCondition })
            {
                LineAnswer refused = world.Run("r-leak-" + other, Line(other, authoredId: "2",
                    command: other.ToString(), target: "#t", match: MatchRule.Contains, negated: true));
                Assert.Equal(LineStatus.FailedContinue, refused.Status);
                Assert.Empty(world.Effects.Requests());
                //◆ A read-only refusal asks for no issuance, and a state-changing one is refused before it would.
                RecordedResult recorded = world.Facts.Results().Last();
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

        //◆ The verification point is this unit's own authored setting: its row answers a local success with no
        //◆ browser dispatch, it leaves the ambient budget and its winning source as they stand, and it freezes the
        //◆ single-observation rule onto the comparing verifications that follow it. A valid timeout set or a reset
        //◆ clears it, and the cleared verification polls again.
        //◇ The discriminating fact is the request the next verification issues, read from the scripted port: a
        //◇ point that never reached the frozen meaning, or one a later valid setting did not clear, shows there.
        [Fact]
        public void Run_SetsAndClearsTheVerificationPointAsASetting_WithoutTouchingTheOperationBudget()
        {
            World world = NewWorld();
            GiveSession(world, "session-1", 1);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "9", command: "VerifyProperty",
                target: "#status", protectedValue: "text", expectedValues: ImmutableArray.Create("ready"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));

            //◆ Before any point, the same verification polls on its own interval.
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v0", verify).Status);
            Assert.False(world.Effects.Requests().Last().SingleObservation);
            Assert.True(world.Effects.Requests().Last().PollInterval > TimeSpan.Zero);
            TimeSpan ambientBound = world.Effects.Requests().Last().Cut.Bound;

            LineAnswer point = world.Run("r-point",
                Line(CommandIntent.SetVerificationPoint, authoredId: "10", command: "SetVerificationPoint",
                    target: ""));
            Assert.Equal(LineStatus.Passed, point.Status);
            //◆ A setting calls no browser at all, so the port saw nothing new.
            Assert.Single(world.Effects.Requests());

            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v1", verify).Status);
            PerformRequest single = world.Effects.Requests().Last();
            Assert.True(single.SingleObservation);
            Assert.Equal(TimeSpan.Zero, single.PollInterval);
            //◆ The budget is the ambient one, unchanged by the point: it is a decision rule, not a timeout.
            Assert.Equal(ambientBound, single.Cut.Bound);

            //◆ A reset restores the product default and clears the point with it.
            Assert.Equal(LineStatus.Passed, world.Run("r-reset",
                Line(CommandIntent.ResetOperationTimeout, authoredId: "11",
                    command: "ResetOperationTimeout", target: "")).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v2", verify).Status);
            Assert.False(world.Effects.Requests().Last().SingleObservation);
            Assert.True(world.Effects.Requests().Last().PollInterval > TimeSpan.Zero);

            //◆ A valid timeout set clears it too, and that set's own number is the budget the next row runs under.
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

            //◆ A refused setting changes neither the budget nor the point, so the point it did not clear stands.
            Assert.Equal(LineStatus.Passed, world.Run("r-point-3",
                Line(CommandIntent.SetVerificationPoint, authoredId: "14", command: "SetVerificationPoint",
                    target: "")).Status);
            //◇ This arrangement's fact owner elects Continue for every accepted fact, so the refused setting's own
            //◇ failure presents as FailedContinue here; the outcome policy that elects Stop is not this unit's.
            Assert.Equal(LineStatus.FailedContinue, world.Run("r-refused",
                Line(CommandIntent.SetOperationTimeout, authoredId: "15", command: "SetOperationTimeout",
                    target: "", operationTimeout: TimeSpan.Zero)).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-v4", verify).Status);
            Assert.True(world.Effects.Requests().Last().SingleObservation);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);
        }

        //◆ A verification wait that states its own operation timeout runs on exactly that number, and only that
        //◆ line does: it is command-local, so it touches no ambient state and the ordinary line after it is still
        //◆ bounded by whatever the ambient setting was. A stated value outside the accepted range is refused
        //◆ before any browser call at all, under the same law an authored setting is judged by.
        //◆ The execution's own deadline still wins: an override longer than the execution has left is bounded by
        //◆ what remains, so no wait can outlive the original deadline by authoring a bigger number.
        //◇ The discriminating fact is the budget the scripted port actually received for each line, not the
        //◇ frozen meaning: an override that never reached the provider, one that leaked into ambient state, one
        //◇ admitted on a neutral wait, and one allowed past the range each show as a different Cut.Bound or a
        //◇ different request count here.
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

            //◆ The ambient setting, established by an authored set, is what an ordinary line runs on.
            Assert.Equal(LineStatus.Passed, world.Run("r-amb",
                Line(CommandIntent.SetOperationTimeout, authoredId: "20", command: "SetOperationTimeout",
                    target: "", operationTimeout: TimeSpan.FromSeconds(5))).Status);
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-before", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            //◆ The wait's own stated 60 seconds is the budget its own provider call receives.
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-wait",
                Overriding(waiting, TimeSpan.FromSeconds(60))).Status);
            Assert.Equal(TimeSpan.FromSeconds(60), world.Effects.Requests().Last().Cut.Bound);

            //◆ And the ordinary line after it is back on the ambient five: the override changed no ambient state.
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-after", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            //◆ A neutral wait keeps the ambient setting whatever it carries, so nothing existing changed meaning.
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-neutral",
                Overriding(Line(CommandIntent.WaitCondition, authoredId: "23", command: "WaitCondition",
                    wait: WaitIntent.Neutral, target: "#toolbar", protectedValue: "visible/v1",
                    expectedValues: ImmutableArray<string>.Empty,
                    readSelection: new BrowserReadSelection(BrowserReadKind.Visibility, null, null,
                        ImmutableArray<string>.Empty)), TimeSpan.FromSeconds(60))).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);

            //◆ Both ends of the accepted range cross, and a value just outside either end is refused with NO
            //◆ provider call made for it and the ambient setting left standing.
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
                //◇ As with a refused setting, this arrangement's fact owner elects Continue for every accepted
                //◇ fact, so the refusal presents as FailedContinue here; the policy that elects Stop is not this
                //◇ unit's.
                Assert.Equal(LineStatus.FailedContinue, world.Run("r-bad-" + rejected.Ticks,
                    Overriding(waiting, rejected)).Status);
                Assert.Equal(before, world.Effects.Requests().Length);
            }
            world.Effects.Script(ConcludedRead(ObjectiveResultKind.Succeeded));
            Assert.Equal(LineStatus.Passed, world.Run("r-still", verify).Status);
            Assert.Equal(TimeSpan.FromSeconds(5), world.Effects.Requests().Last().Cut.Bound);
        }

        //◆ The original execution deadline still bounds a stated override: an execution with less left than the
        //◆ wait asks for gives the wait what remains, never the bigger authored number.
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

        //◆ The same authored line with one stated operation timeout; nothing else about it moves.
        private static AuthoredLine Overriding(AuthoredLine line, TimeSpan stated)
        {
            return new AuthoredLine(line.AuthoredId, line.Row, line.Command, line.Intent, line.WaitIntent,
                stated, line.Target, line.ProtectedValue, line.ExpectedValues, line.Group, line.Page,
                line.OriginalFields, line.CollectionRowKey, line.ReadSelection,
                line.SingleObservationRequested, line.Match, line.Negated);
        }

        //◆ Established or uncertain issuance cannot authorize replay; healthy exact retry settles original
        //◆ facts.
        [Fact]
        public void Run_RetainsOneExactAttemptAfterLostIssuanceOrResultReply()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ A state-changing effect whose provider reply was lost after a fresh issuance: delivery was never
            //◆ confirmed, so the completion stays unknown and no second effect is ever dispatched.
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
            //◆ The fact names the record's own issuance receipt, never the id this owner put on its request.
            Assert.Equal("issued-act", retained.AttemptId);
            Assert.Equal("r-2", retained.Command.AdmissionId);
            Assert.Equal(2L, retained.Command.Sequence);
            //◇ The retained facts are the provider's own, so a replay would have to invent different ones.
            Assert.Equal("chrome/act", retained.Observations.ProviderCode);
            Assert.Equal(DiagnosticsCollection.Interrupted, retained.Observations.DiagnosticsCollection);
            Assert.False(retained.Observations.EffectObserved);
            Assert.False(retained.Observations.CompletionObserved);
            Assert.Equal("mega-clock-test", retained.Observations.EffectStarted.ClockDomain);
            Assert.Equal(30L, retained.Observations.EffectStarted.ReceiptTick);

            //◆ An exact re-ask of the same binding, request id and complete authored value reuses that very answer:
            //◆ no new proposal, no new issuance request and no second provider dispatch.
            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Same(lost, again);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Uncertainties());

            //◆ The same request id with a changed authored value conflicts before any proposal or effect.
            LineAnswer conflicting = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "changed"));
            Assert.Equal(LineStatus.Refused, conflicting.Status);
            Assert.Equal(ContinuationKind.Stop, conflicting.Continuation);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());

            //◆ A lost issuance reply is the same promise from the other side: nothing was performed, an existing or
            //◆ uncertain issuance never permits another state-changing effect, and the line stays unestablished.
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
            //◆ Nothing was issued, so the fact names no attempt at all rather than the requested id.
            Assert.Null(world.Facts.Uncertainties()[1].AttemptId);

            //◆ The healthy successor still progresses and is settled on its own accepted result, so an
            //◆ always-refusing or permanently unestablished implementation cannot pass this case.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "4", row: 4,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(ContinuationKind.Continue, healthy.Continuation);
            Assert.Equal(3, world.Effects.Requests().Length);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[1].Result.Kind);
            //◇ An ordinary line never rescans history: the read-back port stayed untouched throughout.
            Assert.Equal(0, world.Read.ActivationReads);
            Assert.Equal(0, world.Read.OpenedCommandReaders);
        }

        //◆ Settlement retains original raw result and observations across unavailable/late append answers.
        //◆ Its OwedLineFacts result does not choose continuation, soft count or terminal policy.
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

            //◆ The append answer is unavailable, so the line's own facts stay owed with nothing recomputed.
            world.Facts.ScriptCommandFact(FactWriteStatus.Unavailable);
            AuthoredLine verify = Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("expected"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty));
            LineAnswer owed = world.Run("r-2", verify);
            Assert.Equal(LineStatus.Unestablished, owed.Status);
            //◇ Index 0 is the session establishment this arrangement needed; index 1 is this line's own result.
            Assert.Equal(2, world.Facts.Results().Length);

            //◆ A late uncertain append answer keeps it owed; the resubmission is the original payload under a new
            //◆ wait cut, and no provider is called again.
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
                //◆ The exact same command, absent attempt, raw conclusion and observed values every time.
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
            //◆ Only the storage wait cut moves between resubmissions; the observed data does not. The immediate
            //◆ submission runs on the received execution budget, never on this line's own provider budget.
            Assert.Equal(TimeSpan.FromMinutes(20), submitted[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(7), submitted[2].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(11), submitted[3].Cut.Bound);
            Assert.NotEqual(submitted[2].Cut.EntryTimestamp, submitted[3].Cut.EntryTimestamp);
            //◆ Settlement elects nothing: no participant, admission or terminal proposal came from this owner.
            Assert.Empty(world.Facts.Participants());
            Assert.Empty(world.Facts.Uncertainties());

            //◆ A healthy successor is admitted once the owed facts are settled, and the fact owner's own drain of
            //◆ known attributed losses from inside Admit finds nothing left owed.
            world.Facts.DrainOnAdmit = world.Subject;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer successor = world.Run("r-3", Line(CommandIntent.EnterText, authoredId: "3", row: 3,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Equal(LineStatus.Passed, successor.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(OwedLineFacts.None, world.Facts.Admissions()[2].Drained);

            //◆ A refused command fact is a different standing from an owed one and stays retained.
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
            //◆ A refused line fact admits no further authored line.
            refusing.Facts.ScriptCommandFact(FactWriteStatus.Refused);
            LineAnswer blocked = refusing.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://blocked.example"));
            Assert.Equal(LineStatus.Unestablished, blocked.Status);
            Assert.Equal(2, refusing.Facts.Admissions().Length);
        }

        //◆ The line forwards one original observed cause through ILineFactRecording.
        //◆ Outcome policy and accepted summary remain at the lifecycle commit owner.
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
            //◆ The fact owner alone elects this continuation and terminal; the line only presents them.
            world.Facts.Continuation = ContinuationKind.Continue;
            world.Facts.Terminal = accepted;

            world.Effects.Script(Unknown(true, 7, IssueStatus.FreshIssued));
            LineAnswer answer = world.Run("r-2", Line(CommandIntent.ActivateTarget, authoredId: "2", row: 2,
                command: "ActivateTarget", target: "#go"));

            //◆ Exactly the loss this command's own answer named is read, after that sequence's predecessor.
            Assert.Single(world.Sessions.Readings());
            Assert.Equal(6L, world.Sessions.Readings()[0].AfterSequence);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Sessions.Readings()[0].Cut.Bound);

            //◆ One forwarded observed cause, submitted before the command's own fact.
            Assert.Single(world.Facts.Participants());
            RecordedParticipant forwarded = world.Facts.Participants()[0];
            Assert.Single(world.Facts.Uncertainties());
            Assert.True(forwarded.Order < world.Facts.Uncertainties()[0].Order);

            LifecycleFact fact = forwarded.Fact;
            Assert.Equal(LifecycleFactKind.BoundaryObservation, fact.Kind);
            //◆ A control-connection loss is a browser-control boundary, not a page-lifecycle one, and its
            //◆ observation stays a disconnection: PRODUCT642 says it establishes no process exit.
            Assert.Equal(BoundaryKind.Chrome, fact.Boundary);
            Assert.Equal(BoundaryObservationKind.Disconnected, fact.Observation);
            Assert.Equal(ObservedEffect.None, fact.Effect);
            Assert.Equal(TerminalDeliveryStanding.None, fact.Delivery);
            Assert.Equal(0L, fact.Revision);
            Assert.NotNull(fact.Identity);
            //◆ The command it ended, not a guessed one.
            Assert.Equal("r-2", fact.Command.AdmissionId);
            Assert.Equal(2L, fact.Command.Sequence);
            //◆ Received and source times stay separate and exactly as reported.
            Assert.Same(cause.Received, fact.Observed);
            Assert.Same(cause.SourceTime, fact.Source);
            Assert.Same(cause.ClosureBegan, fact.OwnClosureBegan);
            Assert.Equal(OwnClosureScope.Session, fact.ClosureScope);
            Assert.Equal("S1", fact.ClosureTarget.SessionId);
            Assert.Equal("S1", fact.Session.SessionId);
            Assert.Equal(1, fact.Session.Occurrence);
            //◆ The established process identity is preserved, and no participant token is invented.
            Assert.Equal(4321, fact.Participant.Pid);
            Assert.Equal(member.StartTime, fact.Participant.StartTime);
            Assert.Null(fact.ParticipantId);
            //◆ Only the named cause is forwarded; the earlier loss belongs to no command of this line.
            Assert.Null(world.Subject.AttributedCommand(5));

            //◆ The raw uncertainty is forwarded, and the fact owner's accepted terminal makes the returned control
            //◆ Stop even though its own cached payload said Continue.
            Assert.Equal(UncertaintyKind.ProviderLost, world.Facts.Uncertainties()[0].Uncertainty);
            Assert.Equal(LineStatus.Unestablished, answer.Status);
            Assert.Equal(ContinuationKind.Stop, answer.Continuation);
            Assert.Same(accepted, answer.Terminal);
            Assert.Equal(TerminalPersistence.Durable, answer.Persistence);

            //◆ An unavailable boundary reading forwards no observation at all rather than inventing one.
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

        //◆ REQ-047: a capture boundary that throws before this line's one provider operation neither holds that
        //◆ operation back nor replaces the line's own settled answer, and the defect reaches exactly the fact owner
        //◆ that received the request rather than a later caller's sink.
        //◇ A degraded capture answer cannot discriminate this: ICaptureControl answering Unavailable already
        //◇ elects nothing, while a thrown boundary unwound the whole admitted line.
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

            //◆ The admitted command still received its one provider operation and settles on its own result.
            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Equal(ContinuationKind.Continue, answer.Continuation);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[1].Result.Kind);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);
            Assert.Empty(world.Facts.Uncertainties());

            //◆ One fault, naming the step it happened at, carrying the original error unwrapped and observed
            //◆ before this line's own settling fact. Without it a silent catch would pass every claim above.
            Assert.Single(world.Facts.Faults());
            RecordedFault notified = world.Facts.Faults()[0];
            Assert.Same(defect, notified.Error);
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, notified.Step);
            Assert.True(notified.Order < world.Facts.Results()[1].Order);
            //◆ The end boundary was still ordered after the thrown start one, and neither was repeated.
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[2].Phase);
            Assert.Equal(BoundaryPhase.EndSucceeded, boundaries[3].Phase);

            //◆ An exact re-ask presents that same answer: no second effect, proposal, boundary or fault.
            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));
            Assert.Same(answer, again);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Faults());
            Assert.Equal(4, world.Capture.Boundaries().Length);

            //◆ A healthy port admits and settles the successor line normally, so a permanently refusing owner
            //◆ cannot pass this case.
            world.Capture.Fault = null;
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Single(world.Facts.Faults());
            Assert.Equal(6, world.Capture.Boundaries().Length);

            //◆ The sink that received the request keeps the fault even when the operation is performed on a
            //◆ re-drive a later caller made with its own sink: that sink never becomes this request's fact owner.
            World frozen = NewWorld();
            GiveSession(frozen, "S1", 1);
            frozen.Capture.Fault = new InvalidOperationException("the capture boundary failed");
            frozen.Capture.FaultingPhase = BoundaryPhase.Start;
            //◆ The admission lands while its acknowledgement is lost, so nothing is performed until the re-drive.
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
            //◇ The later sink did receive the re-driven proposal, so it had the opportunity to observe this
            //◇ request's fault and settling fact; neither reached it.
            Assert.Single(later.Admissions());
            Assert.Empty(later.Faults());
            Assert.Empty(later.Results());
            Assert.Single(frozen.Facts.Faults());
            Assert.Equal(LifecycleFaultStep.CaptureBoundary, frozen.Facts.Faults()[0].Step);
            Assert.Equal(2, frozen.Facts.Results().Length);
        }

        //◆ REQ-047: a capture boundary that throws after this line's one provider operation neither replays that
        //◆ operation nor discards what it established: the line's own result or uncertainty, its loss attribution
        //◆ and its observed cause are still retained and settled, with the defect visible as one fault.
        //◇ The start-boundary case cannot discriminate this: the end boundary is ordered before every retention
        //◇ step, so an unguarded throw there loses already performed work instead of only delaying it.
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

            //◆ The already performed operation is not dispatched again and its own result still settles the line.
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

            //◆ An uncertain line keeps the same promise: the attribution its own provider answer established and
            //◆ the one observed cause are retained and submitted, and the raw uncertainty still settles.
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

        //◆ The contained channel stops exactly at a failure this owner cannot contain: an exhausted-memory
        //◆ boundary failure propagates, with no fault notified and no answer of any status invented, while a
        //◆ cancelling capture port stays an ordinary contained fault because an admitted command must still be
        //◆ answered. Nothing here claims a fatal CLR failure is observable at all.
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
            //◆ It was admitted and reached its start boundary, and the failure unwound from there: no fault was
            //◆ notified, no provider operation ran and no line fact of its own was submitted.
            Assert.Equal(2, exhausted.Facts.Admissions().Length);
            Assert.Equal(3, exhausted.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.Start, exhausted.Capture.Boundaries()[2].Phase);
            Assert.Empty(exhausted.Facts.Faults());
            Assert.Empty(exhausted.Effects.Requests());
            Assert.Single(exhausted.Facts.Results());
            Assert.Empty(exhausted.Facts.Uncertainties());
        }

        //◆ Only witnessed ownership is returned; a validated older-command probe cannot borrow the latest line.
        //◆ Unread/partial remains unavailable; close/loss diagnostics never attach to a guessed command.
        [Fact]
        public void AttributedCommand_ReportsActualLossOwnerAndLeavesUnassignedTailUnknown()
        {
            World world = NewWorld();
            //◆ Before any line answered, no sequence has an owner.
            Assert.Null(world.Subject.AttributedCommand(0));
            Assert.Null(world.Subject.AttributedCommand(3));

            GiveSession(world, "S1", 1);
            //◆ A loss present in the boundary stream that no command's own answer named stays unattributed.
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
            //◆ Neighbouring and absent sequences, and the "no loss" sequence, remain unknown.
            Assert.Null(world.Subject.AttributedCommand(2));
            Assert.Null(world.Subject.AttributedCommand(4));
            Assert.Null(world.Subject.AttributedCommand(0));
            //◆ A loss only present in the stream is never attached to the admitted command.
            Assert.Null(world.Subject.AttributedCommand(9));
            //◇ The named sequence was not in the scripted stream, so no observation was forwarded, yet the
            //◇ attribution the answer itself established is still reported.
            Assert.Empty(world.Facts.Participants());

            //◆ A healthy successor whose own answer named no loss neither claims one nor erases the established
            //◆ pair.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal("r-2", world.Subject.AttributedCommand(3).AdmissionId);
            Assert.Null(world.Subject.AttributedCommand(1));

            //◆ One established pair is retained by design: a later command's own named loss replaces it, and the
            //◆ earlier sequence then answers unknown instead of borrowing the latest line.
            world.Effects.Script(Unknown(true, 11, IssueStatus.FreshIssued));
            world.Run("r-4", Line(CommandIntent.ActivateTarget, authoredId: "4", row: 4,
                command: "ActivateTarget", target: "#go"));
            Assert.Equal("r-4", world.Subject.AttributedCommand(11).AdmissionId);
            Assert.Equal(4L, world.Subject.AttributedCommand(11).Sequence);
            Assert.Null(world.Subject.AttributedCommand(3));
        }

        //◆ A representable authored timeout outside the accepted bounds is admitted and recorded as a local
        //◆ failure: no browser dispatch, no fabricated issuance or observation, and no ambient setting update.
        //◇ The existing pure preparation cases prove Invalid for the prepared request only; this case proves the
        //◇ admitted-and-recorded outcome the root ruling requires of this owner.
        [Fact]
        public void Run_AdmitsAndRecordsAnOutOfRangeAuthoredTimeoutWithoutDispatchOrAmbientChange()
        {
            World world = NewWorld();
            world.Facts.Continuation = ContinuationKind.Stop;

            LineAnswer refused = world.Run("r-1", Line(CommandIntent.SetOperationTimeout, authoredId: "1", row: 1,
                command: "SetOperationTimeout", target: "",
                operationTimeout: TimeSpan.FromMilliseconds(90001)));

            //◆ The authored command is admitted with its original typed meaning, including the requested number.
            Assert.Single(world.Facts.Admissions());
            CommandAdmission admitted = world.Facts.Admissions()[0].Command;
            Assert.Equal(CommandIntent.SetOperationTimeout, admitted.Meaning.Intent);
            Assert.Equal(TimeSpan.FromMilliseconds(90001), admitted.Meaning.EffectiveTimeout);
            Assert.Equal("1", admitted.Meaning.TimeoutSource);
            Assert.Equal(EffectiveClassification.Blocking, admitted.Classification);
            Assert.Equal("r-1", admitted.Reference.AdmissionId);
            Assert.Equal(1L, admitted.Reference.Sequence);
            Assert.Equal(0L, admitted.Revision);

            //◆ One recorded local failure, with no effect issuance named and no provider observation invented.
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

            //◆ No browser operation of any kind was asked for.
            Assert.Empty(world.Sessions.Establishments());
            Assert.Empty(world.Sessions.Ends());
            Assert.Empty(world.Sessions.Readings());
            Assert.Empty(world.Effects.Requests());
            //◆ Its boundary is recorded as not performed, with the blocking class its own classification gives.
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(2, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[0].Phase);
            Assert.Null(boundaries[0].TriggerClass);
            Assert.Equal(BoundaryPhase.NotPerformed, boundaries[1].Phase);
            Assert.Equal(TriggerClass.BlockingFailure, boundaries[1].TriggerClass);
            Assert.False(boundaries[1].Verification);
            //◆ The refused number stays in the frozen meaning but is never this line's operational budget: the
            //◆ valid ambient setting is what the capture window is told.
            Assert.Equal(TimeSpan.FromSeconds(10), boundaries[1].LineTimeout);

            //◆ The invalid setting never became the ambient one: the next authored line keeps the frozen default
            //◆ and its known product-default provenance.
            world.Facts.Continuation = ContinuationKind.Continue;
            world.Run("r-2", Line(CommandIntent.Navigate, authoredId: "2", row: 2, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Equal(TimeSpan.FromSeconds(10),
                world.Facts.Admissions()[1].Command.Meaning.EffectiveTimeout);
            Assert.Equal("product-default", world.Facts.Admissions()[1].Command.Meaning.TimeoutSource);
            //◇ Without a session this ordinary line is a definite pre-dispatch failure, which is why it also
            //◇ reaches the record without any browser call.
            Assert.Empty(world.Effects.Requests());
            Assert.Equal(ObjectiveResultKind.Failed, world.Facts.Results()[1].Result.Kind);
            Assert.Null(world.Facts.Results()[1].AttemptId);

            //◆ An accepted set does win the ambient setting for later authored lines, with its own winning source.
            world.Run("r-3", Line(CommandIntent.SetOperationTimeout, authoredId: "7", row: 3,
                command: "SetOperationTimeout", target: "", operationTimeout: TimeSpan.FromSeconds(5)));
            Assert.Equal(ObjectiveResultKind.Succeeded, world.Facts.Results()[2].Result.Kind);
            world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "8", row: 4, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(TimeSpan.FromSeconds(5),
                world.Facts.Admissions()[3].Command.Meaning.EffectiveTimeout);
            Assert.Equal("7", world.Facts.Admissions()[3].Command.Meaning.TimeoutSource);

            //◆ A reset restores exactly the frozen default and names the reset line as its winning source.
            world.Run("r-5", Line(CommandIntent.ResetOperationTimeout, authoredId: "9", row: 5,
                command: "ResetOperationTimeout", target: ""));
            world.Run("r-6", Line(CommandIntent.Navigate, authoredId: "10", row: 6, command: "Navigate",
                target: "https://next.example"));
            Assert.Equal(TimeSpan.FromSeconds(10),
                world.Facts.Admissions()[5].Command.Meaning.EffectiveTimeout);
            Assert.Equal("9", world.Facts.Admissions()[5].Command.Meaning.TimeoutSource);
        }

        //◆ A read-only verification or wait asks for no issuance while still performing the provider's actual
        //◆ reads and polls, and its recorded result names no attempt without erasing that activity.
        //◇ The lost-reply and settlement cases do not discriminate this: they carry a state-changing attempt.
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
            //◆ Read-only provider work with no issuance asked and no delivery: the record must keep it all.
            EffectFacts observed = new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, false,
                true, "chrome/verify", details, diagnostics, DiagnosticsCollection.Observed, polls, At(200),
                At(205), BrowserRefusal.None, null, null, 0);
            world.Effects.Script(observed);

            //◇ One second of this execution's budget is spent before the line arrives, so its own cut is stamped
            //◇ from that arrival and can only be the shorter remaining bound.
            world.Clock.Advance(TimeSpan.FromSeconds(1));
            LineAnswer answer = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text", expectedValues: expected,
                readSelection: selection));

            //◆ The dispatched request carries no attempt and a positive polling interval, exactly as the real
            //◆ read-only contract requires, on this line's own cut and the exact established session.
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
            //◆ The cut is stamped from this line's own arrival and bounded by the original execution cut's
            //◆ remainder, never restarted at the authored budget or extended beyond the deadline.
            Assert.Equal(TimeSpan.FromSeconds(2), dispatched.Cut.Bound);
            Assert.Equal(world.Clock.TimestampFrequency,
                dispatched.Cut.EntryTimestamp - world.ExecutionCut.EntryTimestamp);

            //◆ One recorded result, with no attempt named and the provider's actual read-only work preserved.
            //◇ Index 0 is the session establishment this arrangement needed; index 1 is this line's own result.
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
            //◆ No state-changing delivery is claimed, and the provider's settled completion is not erased.
            Assert.False(kept.EffectObserved);
            Assert.True(kept.CompletionObserved);
            Assert.Equal(205L, kept.Observed.ReceiptTick);
            Assert.Equal("S1", kept.Session.SessionId);
            Assert.Equal(LineStatus.Passed, answer.Status);
            //◇ No read-back of history happens for an answered provider operation.
            Assert.Equal(0, world.Read.ActivationReads);

            //◆ Its capture boundary is a verification window; a succeeded verification requests no footage.
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.Equal(BoundaryPhase.Start, boundaries[2].Phase);
            Assert.True(boundaries[2].Verification);
            Assert.Equal(TimeSpan.FromSeconds(10), boundaries[2].LineTimeout);
            Assert.Equal(BoundaryPhase.EndSucceeded, boundaries[3].Phase);
            Assert.Null(boundaries[3].TriggerClass);

            //◆ A pure standalone wait that expires is neutral: it elects nothing and requests no footage, which a
            //◆ verification-only wait's own soft failure does not share.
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

        //◆ A record reader whose own Close answers Owed stays this owner's custody: it is retained exactly, the
        //◆ standing stays Owed, SettleOwed re-drives that same reader, and only its own Retired answer releases it
        //◆ and lets authored lines continue. No second reader is opened and no provider effect is replayed.
        //◆ Composition limit: the scripted reader honours the real ICommandFactReader port's own offered Owed and
        //◆ Retired answers. This is controlled evidence of this owner's custody protocol, never an observed native
        //◆ file handle, OS stall or real record retirement.
        [Fact]
        public void SettleOwed_KeepsUnretiredReaderCustodyUntilItsOwnRetiredAnswer()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ The provider answers nothing at all, which is the one case that reaches the bounded read-back.
            //◇ No EffectFacts is scripted, so the effect port returns null exactly as an unanswered provider does.
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Owed);
            world.Read.ScriptClose(ReaderCloseStatus.Retired);
            world.Facts.ScriptCommandFact(FactWriteStatus.Unavailable);

            LineAnswer owed = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));

            //◆ Positive reach: the probe actually ran and its close was actually requested and answered Owed, so
            //◆ the fault was established rather than merely configured.
            Assert.Equal(LineStatus.Unestablished, owed.Status);
            Assert.Equal(1, world.Read.ActivationReads);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            Assert.Equal(1, world.Read.ReaderCloses);
            //◆ The prefix itself was complete and authenticated, so what it established is NOT made unknown by the
            //◆ still-owed close: no stored issuance exists, so the fact names no attempt at all.
            Assert.Single(world.Facts.Uncertainties());
            RecordedUncertainty first = world.Facts.Uncertainties()[0];
            Assert.Equal(UncertaintyKind.DeliveryUnconfirmed, first.Uncertainty);
            Assert.Null(first.AttemptId);
            Assert.Equal("r-2", first.Command.AdmissionId);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(2, world.Facts.Admissions().Length);

            //◆ Reader-close debt is orthogonal to authored work: the next line is admitted and dispatched normally
            //◆ while that exact reader stays owed, and no second reader is opened over it. The earlier line's own
            //◆ pending facts are resubmitted unchanged on the way.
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

            //◆ Cleanup still remains this owner's own duty and is reported as exactly that, distinctly from any
            //◆ unsettled fact, until that reader's own Retired answer releases it.
            Assert.Equal(OwedLineFacts.ReaderOwed, world.Subject.SettleOwed(
                new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(13)),
                System.Threading.CancellationToken.None));
            Assert.Equal(OwedLineFacts.None, world.Subject.SettleOwed(
                new MonotonicCut(world.Clock.GetTimestamp(), TimeSpan.FromSeconds(13)),
                System.Threading.CancellationToken.None));
            Assert.Equal(5, world.Read.ReaderCloses);
            Assert.Equal(2, world.Facts.Uncertainties().Length);
            //◇ An answered provider needs no probe, so no further reader was opened.
            Assert.Equal(1, world.Read.OpenedCommandReaders);
        }

        //◆ An admission that actually landed while its acknowledgement was lost leaves the one current request
        //◆ frozen: a matching re-ask resubmits that identical admission under the caller's new storage cut, then
        //◆ performs the provider operation once within the ORIGINAL line cut. No second sequence, start, meaning
        //◆ or dispatch follows, a changed authored value under that pending id conflicts before any proposal, and a
        //◆ later distinct request still progresses.
        //◇ The scripted sink converges an identical resubmission on Existing and conflicts a changed canonical
        //◇ admission, so a second proposal cannot pass here. It is not the real Record join.
        [Fact]
        public void Run_ReDrivesTheSameAdmissionAfterItsLostAcknowledgementWithoutASecondProposal()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);
            long frozenEntry = world.Clock.GetTimestamp();

            //◆ The admission lands; only its acknowledgement is lost.
            world.Facts.ScriptAdmit(FactWriteStatus.Uncertain);
            AuthoredLine typed = Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText",
                target: "#field", protectedValue: "hunter2");
            LineAnswer lost = world.Run("r-2", typed);

            Assert.Equal(LineStatus.Unestablished, lost.Status);
            Assert.Equal(2, world.Facts.Admissions().Length);
            //◆ Nothing was dispatched, because no admission was acknowledged.
            Assert.Empty(world.Effects.Requests());
            //◇ The one result so far is the session establishment this arrangement needed.
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            CommandAdmission frozen = world.Facts.Admissions()[1].Command;
            Assert.Equal("r-2", frozen.Reference.AdmissionId);
            Assert.Equal(2L, frozen.Reference.Sequence);
            Assert.Equal(0L, frozen.Revision);

            //◆ A changed authored value under that pending id conflicts before any proposal or effect.
            world.Clock.Advance(TimeSpan.FromSeconds(2));
            LineAnswer conflicting = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "changed"));
            Assert.Equal(LineStatus.Refused, conflicting.Status);
            Assert.Equal(ContinuationKind.Stop, conflicting.Continuation);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());

            //◆ The exact re-ask re-drives that very admission and then performs the operation exactly once.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer redriven = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "hunter2"));

            Assert.Equal(3, world.Facts.Admissions().Length);
            //◆ The identical frozen proposal, not a rebuilt one: same object, same sequence, same observed start.
            Assert.Same(frozen, world.Facts.Admissions()[2].Command);
            Assert.Equal(2L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Same(frozen.Started, world.Facts.Admissions()[2].Command.Started);
            Assert.Same(frozen.Meaning, world.Facts.Admissions()[2].Command.Meaning);
            //◆ One provider dispatch, inside the ORIGINAL line cut: the retry gained no fresh provider budget even
            //◆ though two seconds of the execution budget passed between the attempts.
            Assert.Single(world.Effects.Requests());
            Assert.Equal(frozenEntry, world.Effects.Requests()[0].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            Assert.Equal("r-2-attempt1", world.Effects.Requests()[0].Attempt.AttemptId);
            Assert.Equal(2L, world.Effects.Requests()[0].Attempt.Command.Sequence);
            //◆ Both submissions ran on the received execution budget, never on this line's provider budget, while
            //◆ the frozen proposal itself did not change.
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Admissions()[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Admissions()[2].Cut.Bound);
            Assert.Equal(LineStatus.Passed, redriven.Status);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal("issued-act", world.Facts.Results()[1].AttemptId);

            //◆ The completed answer is stable, and a later distinct request still progresses.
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

        //◆ A result that actually landed while its acknowledgement was lost keeps the same frozen request: a
        //◆ matching re-ask resubmits those original facts and then presents their actual acknowledged answer, so a
        //◆ previously unestablished response becomes that fact rather than a fresh attempt. No second admission,
        //◆ sequence or dispatch follows, and a changed authored value under that pending id conflicts.
        [Fact]
        public void Run_PresentsTheAcknowledgedFactAfterItsLostResultAcknowledgement()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ The provider concludes a continuation-permitted failure and the fact owner elects Continue; only the
            //◆ append acknowledgement is lost.
            world.Facts.Continuation = ContinuationKind.Continue;
            //◆ A read-only verification: real provider read work, and no issuance asked for or granted.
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

            //◆ A changed authored value under that pending id conflicts, with no resubmission of any kind.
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

            //◆ The exact re-ask resubmits the original facts and presents their actual acknowledged answer.
            LineAnswer acknowledged = world.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            //◆ No second admission and no second dispatch; only the same facts again.
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Equal(3, world.Facts.Results().Length);
            Assert.Same(original, world.Facts.Results()[2].Result);
            Assert.Equal("r-2", world.Facts.Results()[2].Command.AdmissionId);
            Assert.Equal(2L, world.Facts.Results()[2].Command.Sequence);
            //◆ No issuance was asked for or granted, so no attempt is named; the provider's actual read work is
            //◆ still carried, because an absent issuance never erases real read-only activity.
            Assert.Null(world.Facts.Results()[2].AttemptId);
            Assert.Single(world.Facts.Results()[2].Result.Observations.Polls);
            Assert.Equal("chrome/verify", world.Facts.Results()[2].Result.Observations.ProviderCode);
            //◆ Both submissions ran on the received execution budget; the recorded facts did not change, and the
            //◆ provider ran on this line's own 10 s budget.
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[2].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            //◆ The previously unestablished response is now the actual elected fact, not a fresh attempt.
            Assert.Equal(LineStatus.FailedContinue, acknowledged.Status);
            Assert.Equal(ContinuationKind.Continue, acknowledged.Continuation);

            //◆ That completed answer is stable, and a later distinct request still progresses.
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

        //◆ A settlement fact names an attempt only where the record's own issuance receipt establishes one, and an
        //◆ ending without an objective conclusion stays an uncertainty rather than a result an outcome owner would
        //◆ count as an authored failure. A lapse before issuance and a caller withdrawal are both such endings.
        [Fact]
        public void Run_NamesNoAttemptAndInventsNoResultWithoutAnEstablishedIssuanceOrConclusion()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ The operation's own cut lapsed before issuance: the provider concludes Failed, which the browser
            //◆ port declares a normal outcome, and grants no issuance at all.
            world.Effects.Script(new EffectFacts(EffectStatus.Concluded, ObjectiveResultKind.Failed, false, false,
                "chrome/act", ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, At(60),
                BrowserRefusal.None, null, null, 0));
            LineAnswer lapsed = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));

            //◆ A conclusion is an objective result, but with no granted issuance the fact names no attempt, so a
            //◆ record that requires a stored issuance for a named attempt cannot refuse this own settlement.
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(ObjectiveResultKind.Failed, world.Facts.Results()[1].Result.Kind);
            Assert.Null(world.Facts.Results()[1].AttemptId);
            Assert.Equal(LineStatus.FailedContinue, lapsed.Status);
            Assert.Empty(world.Facts.Uncertainties());

            //◆ A withdrawal before any provider work establishes nothing objective: no Unobservable or Failed
            //◆ result is invented for it, and no attempt is named.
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

            //◆ Where an issuance IS established the fact names that exact receipt, never the id this owner put on
            //◆ its own request, and the healthy line still progresses.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true, Issued("issued-9")));
            LineAnswer healthy = world.Run("r-4", Line(CommandIntent.Navigate, authoredId: "4", row: 4,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Results().Length);
            Assert.Equal("issued-9", world.Facts.Results()[2].AttemptId);
            Assert.Equal("r-4-attempt1", world.Effects.Requests()[2].Attempt.AttemptId);
        }

        //◆ A line that legitimately ends by its own expiry must still be recorded: persistence runs on the received
        //◆ execution budget, never on the provider budget the operation just consumed. A verification expiry is
        //◆ also the failure its classification describes, so its capture window requests footage; only a standalone
        //◆ neutral wait is neutral.
        //◆ The requested failure footage is part of that recording duty, not a separate courtesy: the ending is
        //◆ notified on the same received execution budget, so the evidence owner can still act on it.
        //◇ The sink and the capture port both answer elapsed-first on the supplied cut, so submitting or notifying
        //◇ under the lapsed line cut would be refused Expired: the row would degrade to Unestablished and the
        //◇ ending would reach no window at all. An ending carried on the consumed provider cut passed every
        //◇ assertion of this case before the window promise below was asserted.
        [Fact]
        public void Run_SettlesAnExpiredVerificationOnTheExecutionBudgetAndCapturesItsFailure()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ The provider genuinely consumes this line's whole 10 s budget before answering its expiry.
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

            //◆ The provider ran on its own original 10 s budget and the fact was appended on the execution budget,
            //◆ so the row reports its actual soft failure instead of degrading to unestablished.
            Assert.Equal(TimeSpan.FromSeconds(10), world.Effects.Requests()[0].Cut.Bound);
            Assert.Equal(2, world.Facts.Results().Length);
            Assert.Equal(TimeSpan.FromMinutes(20), world.Facts.Results()[1].Cut.Bound);
            Assert.Equal(ObjectiveResultKind.WaitExpired, world.Facts.Results()[1].Result.Kind);
            Assert.Equal(LineStatus.FailedContinue, expired.Status);
            //◆ Its capture window is a failure window with the class its own classification gives.
            RecordedBoundary[] boundaries = world.Capture.Boundaries();
            Assert.Equal(4, boundaries.Length);
            Assert.True(boundaries[2].Verification);
            Assert.Equal(BoundaryPhase.EndFailed, boundaries[3].Phase);
            Assert.Equal(TriggerClass.ContinuedFailure, boundaries[3].TriggerClass);
            //◆ And that window was actually obtained, which is the whole point of the ending: the evidence owner
            //◆ was reached on the received execution cut, unrestamped, while the provider cut it had just
            //◆ consumed is lapsed. Its own protection still stands on that frozen provider cut.
            Assert.Equal(world.ExecutionCut.EntryTimestamp, boundaries[3].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromMinutes(20), boundaries[3].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(10), boundaries[2].Cut.Bound);
            Assert.Equal(TimeSpan.FromSeconds(10), boundaries[3].LineTimeout);
            Assert.Single(world.Capture.PromisedFailureWindows());
            Assert.Same(boundaries[3], world.Capture.PromisedFailureWindows()[0]);
            Assert.Equal("r-2", world.Capture.PromisedFailureWindows()[0].Command.AdmissionId);

            //◆ A standalone neutral wait's expiry is the one neutral case: it elects nothing and asks for no
            //◆ footage, even though the very same result kind was a failure above.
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
            //◇ A live persistence cut is therefore not what obtains footage on its own: this ending rides the same
            //◇ one and asks for none, so the promise above came from the requested class, not from the cut.
            Assert.Empty(neutral.Capture.PromisedFailureWindows());

            //◆ Healthy following work once the expiry's own fact is acknowledged.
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

        //◆ A verification poll can settle while the original execution cut still owns the line's expiry.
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


        //◆ The received execution cut is a persistence budget, never a fresh one: when that original cut has itself
        //◆ lapsed, or its caller has withdrawn, the ending reaches the evidence owner on exactly that ended value
        //◆ and obtains no footage, and nothing is restamped, extended or dispatched a second time.
        //◇ The expiry case cannot discriminate this: it establishes only that a LIVE persistence cut reaches the
        //◇ ending, and would pass just as well for an owner that stamped a fresh cut from this ending's own clock
        //◇ reading or dropped the caller's withdrawal to obtain footage anyway.
        [Fact]
        public void Run_NeverExtendsOrUnwithdrawsTheEndingBeyondTheReceivedExecutionCut()
        {
            //◆ A 20 s execution budget this line's own provider work outlives, so BOTH cuts are ended at the
            //◆ ending: its lapse is the execution's own, so the line is owed rather than recorded.
            World lapsed = NewWorld(TimeSpan.FromSeconds(20));
            GiveSession(lapsed, "S1", 1);
            lapsed.Effects.ElapseOnPerform(lapsed.Clock, TimeSpan.FromSeconds(25));
            lapsed.Effects.Script(ConcludedRead(ObjectiveResultKind.Failed));
            LineAnswer unrecorded = lapsed.Run("r-2", Line(CommandIntent.VerifyProperty, authoredId: "2", row: 2,
                command: "VerifyProperty", target: "#name", protectedValue: "text",
                expectedValues: ImmutableArray.Create("Ada"),
                readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty)));

            //◆ The ending was ordered, with the failure class it really had, on the original execution cut itself:
            //◆ the same entry timestamp and the same bound this caller supplied, so no later reading replaced it.
            RecordedBoundary[] ended = lapsed.Capture.Boundaries();
            Assert.Equal(4, ended.Length);
            Assert.Equal(BoundaryPhase.EndFailed, ended[3].Phase);
            Assert.Equal(TriggerClass.ContinuedFailure, ended[3].TriggerClass);
            Assert.Equal(lapsed.ExecutionCut.EntryTimestamp, ended[3].Cut.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(20), ended[3].Cut.Bound);
            //◆ That cut was already ended, so this expired execution bought no footage and no further work.
            Assert.Empty(lapsed.Capture.PromisedFailureWindows());
            Assert.Single(lapsed.Effects.Requests());
            Assert.Equal(TimeSpan.FromSeconds(10), lapsed.Effects.Requests()[0].Cut.Bound);
            //◆ Its own fact was submitted on that same ended budget and refused, so the line stays honestly owed
            //◆ instead of reporting a failure the record never accepted.
            Assert.Equal(LineStatus.Unestablished, unrecorded.Status);
            Assert.Equal(2, lapsed.Facts.Results().Length);
            Assert.Equal(TimeSpan.FromSeconds(20), lapsed.Facts.Results()[1].Cut.Bound);
            Assert.Equal(OwedLineFacts.Owed, lapsed.Subject.SettleOwed(lapsed.ExecutionCut,
                System.Threading.CancellationToken.None));

            //◆ A caller that withdrew mid-line stays withdrawn: the ending reaches the owner on the original cut,
            //◆ which is still live, carrying that withdrawal, so the requested class alone obtains nothing.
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
            //◇ This cut is NOT lapsed and the class IS requested, so an empty promise here can only come from the
            //◇ caller's own withdrawal reaching the owner: substituting an unwithdrawn token would promise a window.
            Assert.Empty(withdrawn.Capture.PromisedFailureWindows());
            Assert.Single(withdrawn.Effects.Requests());
        }

        //◆ A provably unaccepted admission must not wedge the execution: a definitive refusal is this request's own
        //◆ stable answer for an exact re-ask, with no provider work, and a distinct request still proceeds on the
        //◆ ordinal the refused proposal never consumed.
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

            //◆ The exact re-ask reports that same answer; nothing is proposed, performed or written again.
            LineAnswer again = world.Run("r-2", Line(CommandIntent.EnterText, authoredId: "2", row: 2,
                command: "EnterText", target: "#field", protectedValue: "value"));
            Assert.Same(refused, again);
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Empty(world.Effects.Requests());

            //◆ A distinct healthy request is admitted and reuses the ordinal the refused proposal only reserved.
            world.Effects.Script(Concluded(ObjectiveResultKind.Succeeded, true));
            LineAnswer healthy = world.Run("r-3", Line(CommandIntent.Navigate, authoredId: "3", row: 3,
                command: "Navigate", target: "https://next.example"));
            Assert.Equal(LineStatus.Passed, healthy.Status);
            Assert.Equal(3, world.Facts.Admissions().Length);
            Assert.Equal(2L, world.Facts.Admissions()[2].Command.Reference.Sequence);
            Assert.Single(world.Effects.Requests());
        }

        //◆ The admission the record already holds for this exact authored line, as a reopened prefix decodes it.
        private static CommandAdmission StoredAdmission()
        {
            return new CommandAdmission(new CommandReference(ExecutionId, "r-2", 2),
                new ProtectedCommandMeaning("2", 2, CommandIntent.EnterText, "EnterText", "#field", "group-1",
                    "S1", "digest", WaitIntent.NotAWait, "page-1", ImmutableArray<string>.Empty, null,
                    TimeSpan.FromSeconds(10), "product-default", BrowserReadSelection.None),
                EffectiveClassification.Blocking, At(500), 0);
        }

        //◆ The record's own answer that this exact command already has a result, so the browser performs nothing.
        private static EffectFacts ExistingStoredResult()
        {
            return new EffectFacts(EffectStatus.NotStarted, null, false, false, null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, IssueStatus.ExistingResult, null, 0);
        }

        private static AuthoredLine StoredLine()
        {
            return Line(CommandIntent.EnterText, authoredId: "2", row: 2, command: "EnterText", target: "#field",
                protectedValue: "value");
        }

        //◆ An existing stored result never permits replay and is not reported as unestablished: its actual stored
        //◆ conclusion and accepted terminal are presented from the one bounded probe, with nothing written over it.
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

            //◆ The stored conclusion and its accepted terminal are this row's answer.
            Assert.Equal(LineStatus.FailedStop, presented.Status);
            Assert.Same(latched, presented.Terminal);
            Assert.Equal(TerminalPersistence.Durable, presented.Persistence);
            //◆ Nothing of this owner's was written over it, and nothing was dispatched twice.
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Single(world.Effects.Requests());
            Assert.Equal(1, world.Read.OpenedCommandReaders);

            //◆ That presented answer is stable, and a distinct healthy request still progresses.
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

        //◆ The presentation standing belongs to the frozen request, not to one call's local work: when the first
        //◆ bounded read of the stored command cannot establish it, an equal re-ask reads that same command again
        //◆ and presents it once it is actually readable. No second provider call, admission, ordinal, fact append
        //◆ or capture emission follows, and a distinct healthy request then proceeds.
        [Fact]
        public void Run_ReReadsTheStoredConclusionOnAnEqualRequestAfterAnUnavailablePrefix()
        {
            World world = NewWorld();
            GiveSession(world, "S1", 1);

            //◆ The record says this exact command already has a result, but its prefix cannot be read yet.
            world.Read.ActivationStatus = RecordReadStatus.Incomplete;
            world.Effects.Script(ExistingStoredResult());
            LineAnswer unreadable = world.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.Unestablished, unreadable.Status);
            Assert.Equal(1, world.Read.ActivationReads);
            Assert.Equal(0, world.Read.OpenedCommandReaders);
            //◆ Nothing of this owner's was proposed again or written, and nothing was replayed.
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            //◆ This call performed nothing, so its own window closes as not performed and asks for no footage.
            Assert.Equal(4, world.Capture.Boundaries().Length);
            Assert.Equal(BoundaryPhase.NotPerformed, world.Capture.Boundaries()[3].Phase);
            Assert.Null(world.Capture.Boundaries()[3].TriggerClass);

            //◆ The stored row becomes readable; the equal re-ask reads that same exact command and presents it.
            world.Read.ActivationStatus = RecordReadStatus.Read;
            world.Read.ScriptStoredResult(StoredAdmission(), ObjectiveResultKind.Succeeded,
                ContinuationKind.Continue, null);
            LineAnswer presented = world.Run("r-2", StoredLine());

            Assert.Equal(LineStatus.Passed, presented.Status);
            Assert.Equal(ContinuationKind.Continue, presented.Continuation);
            Assert.Equal(2, world.Read.ActivationReads);
            Assert.Equal(1, world.Read.OpenedCommandReaders);
            //◆ Still no second effect call, admission, ordinal, append or capture emission for the replay.
            Assert.Equal(2, world.Facts.Admissions().Length);
            Assert.Single(world.Effects.Requests());
            Assert.Single(world.Facts.Results());
            Assert.Empty(world.Facts.Uncertainties());
            Assert.Equal(4, world.Capture.Boundaries().Length);

            //◆ That answer is stable without another read, and a distinct healthy request proceeds on the next
            //◆ ordinal, which this request consumed exactly once when its own admission was acknowledged.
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

        //◆ Presenting a stored conclusion requests no failure footage, whatever that stored row concluded: this
        //◆ call performed no provider work, and the command's own boundaries belong to the execution that did.
        //◆ The row's own status still comes from the stored fact, and a latched terminal still forces Stop.
        [Fact]
        public void Run_RequestsNoFailureFootageWhenPresentingAStoredConclusion()
        {
            //◆ A stored success: no footage, and no failure boundary invented from the absent local answer.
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

            //◆ A stored blocking failure with its own latched terminal: the row reports that terminal and stops,
            //◆ yet this presentation still asks for no footage of its own.
            World failed = NewWorld();
            GiveSession(failed, "S1", 1);
            TerminalSnapshot latched = new TerminalSnapshot("t-stored", TerminalOutcome.Failed, 2, 4, At(510),
                new TerminalBasis(BasisKind.Command, "r-2"));
            failed.Read.ScriptStoredResult(StoredAdmission(), ObjectiveResultKind.Failed, ContinuationKind.Stop,
                latched);
            //◆ Reader cleanup stays orthogonal: this probe's close is owed, which must not stop the presentation.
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

            //◆ The established answer stands while the close stays owed, reported as exactly that custody, and a
            //◆ healthy next request still proceeds once it is retired.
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
    }
}
