// ◆ Cases for the line's owed facts, the Foreign read-back, AttributedCommand and held-call interleavings, over
//   scripted record, browser and capture offers with test-owned rendezvous.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class OwedLineSettlementUnitTest
    {
        private static readonly MonotonicCut LaterCut = new MonotonicCut(424242, TimeSpan.FromSeconds(10));
        private static readonly MonotonicCut LastCut = new MonotonicCut(434343, TimeSpan.FromSeconds(10));

        [Fact]
        public void SettleOwed_AnswersNone_WithoutACall_WhenNothingIsHeld()
        {
            var arrangement = new LineArrangement();

            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None));
            arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));
            arrangement.Log.Clear();
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None));

            Assert.Empty(arrangement.Log.Calls());
        }

        // [Constraint] a result the record could not make durable stays frozen: each SettleOwed resends the exact same
        //   values under its own cut, the closing boundary follows only once the result is durable, then None; the
        //   browser is never called again and no new line is admitted while the fact is owed.
        [Fact]
        public void OwedResult_IsResentWithItsExactValues_UnderEachLaterCut_ThenSettles()
        {
            var arrangement = new LineArrangement();
            arrangement.Record.OnResult = request => ScriptedRecord.Status(ResultStatus.Unavailable);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.ActivateTarget, "#go", ""));
            LineAnswer blocked = arrangement.Run(LineInputs.Line("a-2", CommandIntent.ActivateTarget, "#go", ""));
            OwedLineFacts stillOwed = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
            arrangement.Record.OnResult = null;
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(LastCut, CancellationToken.None);
            arrangement.Log.Clear();
            OwedLineFacts after = arrangement.Protocol.SettleOwed(LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.FailedStop, answer.Status);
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
            Assert.Equal(LaterCut, arrangement.Record.Results[1].Cut);
            Assert.Equal(LastCut, arrangement.Record.Results[2].Cut);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            BoundaryRequest end = arrangement.Capture.Boundaries[1];
            Assert.Equal(BoundaryPhase.EndSucceeded, end.Phase);
            Assert.Equal(LastCut, end.Cut);
            Assert.Equal(6000, end.Observed.ReceiptTick);
        }

        // [Constraint] Participants precede the result: an owed Participant stops the later values; a refused one is
        //   kept and reported while the values after it are still sent, and the next call resends only what is not
        //   durable.
        [Fact]
        public void SettleOwed_StopsAtAnOwedParticipant_ButSendsPastARefusedOne()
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
            OwedLineFacts refused = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
            arrangement.Log.Clear();
            OwedLineFacts again = arrangement.Protocol.SettleOwed(LastCut, CancellationToken.None);
            LineAnswer next = arrangement.Run(LineInputs.Line("a-1", CommandIntent.Navigate, "u", ""));

            Assert.Equal(OwedLineFacts.Refused, refused);
            Assert.Single(arrangement.Record.Results);
            Assert.Equal(BoundaryPhase.EndSucceeded, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(OwedLineFacts.Refused, again);
            Assert.Equal(new[] { "record:lifecycle" }, arrangement.Log.Calls());
            Assert.Same(arrangement.Record.Lifecycles[0].Fact, arrangement.Record.Lifecycles[3].Fact);
            Assert.Equal(LineStatus.Refused, next.Status);
            Assert.Single(arrangement.Record.Admits);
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
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(arrangement.Record.LastAdmission, CommandStage.Issued, asked);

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
            Assert.Equal(arrangement.Record.LastAdmission.Revision, read.ExpectedRevision);
            Assert.Equal("", read.ExpectedTerminalIdentity);
            Assert.Equal(arrangement.Record.Admits[0].Cut, read.Cut);
            Assert.Null(arrangement.Record.Results[0].AttemptId);
            Assert.Equal(asked, arrangement.Record.Results[1].AttemptId);
            Assert.Same(arrangement.Record.Results[0].Result, arrangement.Record.Results[1].Result);
            Assert.Single(arrangement.Browser.Performs);
        }

        // [Constraint] a read-back showing another attempt, or no command with the full reference, keeps the real
        //   refusal: nothing is recorded under any attempt, the refusal is kept and reported, and each later call
        //   reads again rather than choosing an attempt.
        [Fact]
        public void ForeignReadBack_ShowingAnotherAttemptOrNoCommand_KeepsTheRefusal()
        {
            var other = ForeignReadBack(admission => ScriptedRecord.Holding(admission, CommandStage.Issued, "another-attempt"));
            Assert.Equal(2, other.Record.Reads.Count);
            Assert.Null(Assert.Single(other.Record.Results).AttemptId);

            var foreignReference = ForeignReadBack(admission => ScriptedRecord.Holding(new CommandAdmission(new CommandReference(LineInputs.ExecutionId, admission.Reference.AdmissionId, admission.Reference.Sequence + 1), admission.Meaning, admission.Classification, admission.Started, admission.Revision), CommandStage.Issued, "x"));
            foreach (ResultRequest result in foreignReference.Record.Results) Assert.Null(result.AttemptId);
        }

        private static LineArrangement ForeignReadBack(Func<CommandAdmission, ReadExecutionResult> read)
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Failed, IssueStatus.Uncertain, 0, false, LineInputs.At(6000));
            arrangement.Record.OnResult = request => ScriptedRecord.Refused(RefusalExplanation.Foreign);
            arrangement.Record.OnRead = request => read(arrangement.Record.LastAdmission);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));
            OwedLineFacts later = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Equal(OwedLineFacts.Refused, later);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            return arrangement;
        }

        // [Constraint] a Changing, unreadable or still-Admitted read-back, or one the line's own ended cut answered
        //   Expired, keeps the result owed; the later SettleOwed reads again under its own cut and, once the read shows
        //   this attempt issued, records the frozen result under it with no new attempt and no browser call.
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
            OwedLineFacts expired = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(arrangement.Record.LastAdmission, CommandStage.Admitted, null);
            OwedLineFacts admitted = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
            arrangement.Record.OnRead = request => ScriptedRecord.Holding(arrangement.Record.LastAdmission, CommandStage.Issued, asked);
            OwedLineFacts settled = arrangement.Protocol.SettleOwed(LastCut, CancellationToken.None);

            Assert.Equal(LineStatus.FailedStop, answer.Status);
            Assert.Equal(OwedLineFacts.Owed, expired);
            Assert.Equal(OwedLineFacts.Owed, admitted);
            Assert.Equal(OwedLineFacts.None, settled);
            Assert.Equal(4, arrangement.Record.Reads.Count);
            Assert.Equal(LastCut, arrangement.Record.Reads[3].Cut);
            Assert.Equal(2, arrangement.Record.Results.Count);
            ResultRequest underAttempt = arrangement.Record.Results[1];
            Assert.Equal(asked, underAttempt.AttemptId);
            Assert.Equal(LastCut, underAttempt.Cut);
            Assert.Same(arrangement.Record.Results[0].Result, underAttempt.Result);
            Assert.Single(arrangement.Browser.Performs);
            Assert.Equal(LastCut, arrangement.Capture.Boundaries[1].Cut);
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
        //   caller's own token; the returned unknown is then recorded once under its attempt.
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
                    OwedLineFacts during = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
                    withdrawal.Cancel();
                    hold.Release();
                    LineAnswer answer = line.Join();

                    Assert.Equal(OwedLineFacts.None, during);
                    Assert.Equal(LineStatus.FailedStop, answer.Status);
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
                    during = arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None);
                    hold.Release();
                    answer = line.Join();
                }
            }
            arrangement.Record.ResultHold = null;

            Assert.Equal(OwedLineFacts.Owed, during);
            Assert.Equal(LineStatus.Passed, answer.Status);
            Assert.Single(arrangement.Record.Results);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
            Assert.Equal(OwedLineFacts.None, arrangement.Protocol.SettleOwed(LastCut, CancellationToken.None));
            Assert.Single(arrangement.Record.Results);
        }

        // [Constraint] an uncertainty the record refused for good is kept and reported (Refused), and its closing
        //   boundary is still sent; the line answers Refused.
        [Fact]
        public void RefusedUncertainty_IsKeptAndReported_AndItsBoundaryStillCloses()
        {
            var arrangement = new LineArrangement();
            arrangement.Browser.OnPerform = request => LineInputs.Effect(EffectStatus.CompletionUnknown, null, IssueStatus.FreshIssued, 0, true, LineInputs.At(6000));
            arrangement.Record.OnUncertainty = request => new UncertaintyAnswer(ResultStatus.Refused, null, RefusalExplanation.Conflict);

            LineAnswer answer = arrangement.Run(LineInputs.Line("a-1", CommandIntent.EnterText, "#name", "x"));

            Assert.Equal(LineStatus.Refused, answer.Status);
            Assert.Equal(BoundaryPhase.EndFailed, arrangement.Capture.Boundaries[1].Phase);
            Assert.Equal(OwedLineFacts.Refused, arrangement.Protocol.SettleOwed(LaterCut, CancellationToken.None));
            Assert.Equal(2, arrangement.Record.Uncertainties.Count);
            Assert.Same(arrangement.Record.Uncertainties[0].Observations, arrangement.Record.Uncertainties[1].Observations);
            Assert.Equal(2, arrangement.Capture.Boundaries.Count);
        }
    }
}
