// ◆ Bounded read selection, whole-prefix validation, honest capacity and owned continuation progress.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class BoundedHistoryReadUnitTest
    {
        // [Constraint] an authentic exact genesis pin is an as-of-prefix answer, never current nonacceptance and
        //   never a source of activation/effect facts. Stronger expectations and unsupported pins stay unavailable.
        [Fact]
        public void ExactGenesis_AnswersOnlyForTheQualifiedEmptyPrefix_AndCarriesNoFactsOrProgress()
        {
            using (var test = new BoundedReadCase())
            {
                var genesis = new ExecutionHistoryPin(test.Binding, 0, 0, HistoryFormat.GenesisDigest);
                var expected = new ExecutionReadExpectation(genesis, 0, "");
                Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, test.Read(ExecutionReadSelection.ForSummary(), expectation: expected).Unavailable);
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "already-accepted"));
                ReadExecutionResult empty = test.Read(ExecutionReadSelection.ForSummary(), expectation: expected);
                Assert.Equal(ReadExecutionStatus.ExecutionAbsent, empty.Status);
                Assert.Null(empty.Page); Assert.Null(empty.Progress); Assert.Null(empty.Conclusion);
                Assert.Equal(ReadExecutionStatus.Ready, test.Finish(ExecutionReadSelection.ForSummary()).Status);
                Assert.Equal(RefusalExplanation.DigestMismatch, test.Read(ExecutionReadSelection.ForSummary(), expectation:
                    new ExecutionReadExpectation(new ExecutionHistoryPin(test.Binding, 0, 0, new string('f', 64)), 0, "")).Refusal);
                Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, test.Read(ExecutionReadSelection.ForSummary(), expectation: new ExecutionReadExpectation(genesis, 1, "")).Unavailable);
                Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, test.Read(ExecutionReadSelection.ForSummary(), expectation: new ExecutionReadExpectation(genesis, 0, "terminal")).Unavailable);
                test.Store.Replace(test.Binding, new HistoryHead(0, 0, HistoryFormat.GenesisDigest), new byte[0]);
                Assert.Equal(ReadExecutionStatus.ExecutionAbsent, test.Read(ExecutionReadSelection.ForSummary(), expectation: expected).Status);
            }
        }

        [Fact]
        public void ExactSelection_UsesLatestWholeFact_ValidatesAfterTheMatch_AndKeepsCountDistinctFromHighWater()
        {
            using (var test = new BoundedReadCase())
            {
                CommandFact first = ReadHistoryValues.Command(test.Binding, 7, "line-a", 2);
                CommandFact other = ReadHistoryValues.Command(test.Binding, 900, "line-b", 3);
                CommandFact latest = ReadHistoryValues.Command(test.Binding, 7, "line-a", 4, "new\uD800\0target", ImmutableArray.Create("a", (string)null, ""), ObjectiveResultKind.Failed);
                LifecycleFact high = ReadHistoryValues.Fact("same", 100, ObservedEffect.Failed);
                LifecycleFact last = ReadHistoryValues.Fact("same", 5, ObservedEffect.Unknown);
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "selection"), new HistoryDelta(null, first, 7, null, null, null),
                    new HistoryDelta(null, other, 900, null, null, null), new HistoryDelta(null, latest, 0, high, null, null), new HistoryDelta(null, null, 0, last, null, null));
                HistoryFold old = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, test.Log, test.Binding);
                ReadExecutionResult exact = test.Finish(ExecutionReadSelection.ForCommandSequence(7));
                Assert.Equal(ReadExecutionStatus.Ready, exact.Status);
                Assert.Equal(HistoryFieldView.Of(old.Record), HistoryFieldView.Of(new HistoryRecord(test.Binding, old.Revision, old.Record.Activation,
                    ImmutableArray.Create(exact.Page.Commands.Items[0], old.Record.Commands[1]), old.Record.CommandHighWater, old.Record.Events, old.Record.Terminal, old.Record.RecordingClosure)));
                ReadExecutionResult summary = test.Finish(ExecutionReadSelection.ForSummary());
                Assert.Equal(2, summary.Page.Summary.DistinctCommandCount);
                Assert.Equal(900, summary.Page.Summary.CommandHighWater);
                Assert.Equal(2, summary.Page.Summary.LifecycleCount);
                Assert.Equal(ObservedEffect.Failed, summary.Page.Summary.LatestCleanupEffect);
                ReadExecutionResult fact = test.Finish(ExecutionReadSelection.ForLifecycleIdentity("same"));
                Assert.Equal(ObservedEffect.Unknown, fact.Page.Lifecycle.Items[0].Effect);
                Assert.Equal(ReadExecutionStatus.SelectionAbsent, test.Finish(ExecutionReadSelection.ForCommandSequence(8)).Status);
                Assert.Equal(ReadExecutionStatus.SelectionAbsent, test.Finish(ExecutionReadSelection.ForCommandReference(new CommandReference(test.Binding.ExecutionId, "wrong-admission", 7))).Status);
                byte[] damaged = (byte[])test.Log.Clone(); damaged[damaged.Length - 1] ^= 1;
                test.Store.Replace(test.Binding, test.Head, damaged);
                Assert.Equal(RefusalExplanation.Corrupt, test.Finish(ExecutionReadSelection.ForCommandSequence(7)).Refusal);
                Assert.Equal(RefusalExplanation.Corrupt, test.Finish(ExecutionReadSelection.ForCommandSequence(8)).Refusal);
            }
        }

        [Fact]
        public void SmallWorkQuanta_AdvanceAcrossOneLargeRow_AndReleasedOrExpiredLeasesDoNotGateSuccessors()
        {
            using (var test = new BoundedReadCase(scans: 1, lease: TimeSpan.FromSeconds(30)))
            {
                CommandFact row = ReadHistoryValues.Command(test.Binding, 1, "large", 2, new string('x', 400000));
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "quantum"), new HistoryDelta(null, row, 1, null, null, null));
                var work = new ExecutionReadWorkBudget(HistoryFormat.ChunkPayloadMax + HistoryFormat.ChunkHeaderBytes, 1);
                ReadExecutionResult first = test.Read(ExecutionReadSelection.ForCommandSequence(1), work: work);
                Assert.Equal(ReadExecutionStatus.Scanning, first.Status);
                Assert.Null(first.Page);
                Assert.Equal(ReadExecutionStatus.Unavailable, test.Read(ExecutionReadSelection.ForSummary(), work: work).Status);
                ExecutionReadCursor cursor = first.Progress.Continuation;
                long offset = first.Progress.NextOffset, passes = first.Progress.CompletedPasses;
                ReadExecutionResult answer = null;
                for (int step = 0; step < 64; step++)
                {
                    answer = test.Read(ExecutionReadSelection.ForCommandSequence(1), cursor, work: work);
                    if (answer.Status != ReadExecutionStatus.Scanning) break;
                    Assert.True(answer.Progress.CompletedPasses > passes || answer.Progress.CompletedPasses == passes && answer.Progress.NextOffset > offset);
                    offset = answer.Progress.NextOffset; passes = answer.Progress.CompletedPasses; cursor = answer.Progress.Continuation;
                }
                Assert.Equal(ReadExecutionStatus.Ready, answer.Status);
                Assert.Equal(row.Admission.Meaning.OriginalTarget, answer.Page.Commands.Items[0].Admission.Meaning.OriginalTarget);
                Assert.Equal(ReadExecutionStatus.StaleContinuation, test.Read(ExecutionReadSelection.ForCommandSequence(1), cursor, work: work).Status);
                ReadExecutionResult abandoned = test.Read(ExecutionReadSelection.ForCommandSequence(1), work: work);
                test.Clock.Advance(TimeSpan.FromSeconds(31));
                Assert.Equal(ReadExecutionStatus.Ready, test.Finish(ExecutionReadSelection.ForSummary()).Status);
                Assert.Equal(ReadExecutionStatus.StaleContinuation, test.Read(ExecutionReadSelection.ForCommandSequence(1), abandoned.Progress.Continuation, work: work).Status);
                ReadExecutionResult released = test.Read(ExecutionReadSelection.ForCommandSequence(1), work: work);
                test.Reader.ReleaseRead(released.Progress.Continuation); test.Reader.ReleaseRead(released.Progress.Continuation);
                Assert.Equal(ReadExecutionStatus.Ready, test.Finish(ExecutionReadSelection.ForSummary()).Status);
            }
        }

        [Fact]
        public void Pages_PreserveReplacementOrderAndFilters_AndBindEveryContinuationField()
        {
            using (var test = new BoundedReadCase())
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "pages"),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 9, "a", 2), 9, ReadHistoryValues.Fact("one", 2, ObservedEffect.Unknown), null, null),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 2, "b", 3), 9, ReadHistoryValues.Fact("two", 3, ObservedEffect.Failed), null, null),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 9, "a", 4, "latest"), 9, ReadHistoryValues.Fact("three", 4, ObservedEffect.Observed), null, null));
                var one = new ExecutionReadPageBudget(1, 4096);
                ReadExecutionResult a = test.Finish(ExecutionReadSelection.ForCommands(), page: one);
                Assert.Equal(9, a.Page.Commands.Items[0].Admission.Reference.Sequence);
                Assert.Equal("latest", a.Page.Commands.Items[0].Admission.Meaning.OriginalTarget);
                Assert.Equal(ExecutionPageEnd.More, a.Page.Commands.End);
                ExecutionReadCursor cursor = a.Page.Commands.Continuation;
                Assert.Equal(RefusalExplanation.Invalid, test.Read(ExecutionReadSelection.ForSummary(), cursor, page: one).Refusal);
                Assert.Equal(RefusalExplanation.Invalid, test.Read(ExecutionReadSelection.ForCommands(), cursor, page: new ExecutionReadPageBudget(2, 4096)).Refusal);
                ReadExecutionResult b = test.Finish(ExecutionReadSelection.ForCommands(), cursor, page: one);
                Assert.Equal(2, b.Page.Commands.Items[0].Admission.Reference.Sequence);
                Assert.Equal(ExecutionPageEnd.Complete, b.Page.Commands.End);
                var ids = new List<string>();
                cursor = null;
                for (int step = 0; step < 16; step++)
                {
                    ReadExecutionResult page = test.Finish(ExecutionReadSelection.ForLifecycle(new LifecycleReadFilter(LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None)), cursor, one);
                    Assert.Equal(ReadExecutionStatus.Ready, page.Status);
                    foreach (LifecycleFact item in page.Page.Lifecycle.Items) ids.Add(item.Identity);
                    cursor = page.Page.Lifecycle.Continuation;
                    if (cursor == null) break;
                }
                Assert.Null(cursor);
                Assert.Equal(new[] { "one", "two", "three" }, ids);
            }
        }

        // [Constraint] a metadata window is not a history cap: a supported three-command prefix with only two
        //   metadata slots must complete through bounded extra passes, with exact count and first-encounter order.
        [Fact]
        public void MetadataCapacity_IsAWindow_AndLargerSupportedHistoryStillCompletes()
        {
            using (var test = new BoundedReadCase(commandCapacity: 2))
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "window"),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 90, "a", 2), 90, null, null, null),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 3, "b", 3), 90, null, null, null),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 40, "c", 4), 90, null, null, null),
                    new HistoryDelta(null, ReadHistoryValues.Command(test.Binding, 90, "a", 5, "replacement"), 90, null, null, null));
                ReadExecutionResult summary = test.Finish(ExecutionReadSelection.ForSummary());
                Assert.Equal(ReadExecutionStatus.Ready, summary.Status);
                Assert.Equal(3, summary.Page.Summary.DistinctCommandCount);
                ReadExecutionResult page = test.Finish(ExecutionReadSelection.ForCommands());
                Assert.Equal(ReadExecutionStatus.Ready, page.Status);
                Assert.Equal(new long[] { 90, 3, 40 }, new[] { page.Page.Commands.Items[0].Admission.Reference.Sequence, page.Page.Commands.Items[1].Admission.Reference.Sequence, page.Page.Commands.Items[2].Admission.Reference.Sequence });
                Assert.Equal("replacement", page.Page.Commands.Items[0].Admission.Meaning.OriginalTarget);
                Assert.Equal(ReadExecutionStatus.Ready, test.Finish(ExecutionReadSelection.ForAuthoredCommand("c")).Status);
            }
        }

        // [Constraint] one read retains its decision state and its held page together. Expected from the decoder's
        //   32 + 2n text charge: the decision base is about 2.14 MB (4096 + 512 * 64 + 2 MiB encoded revision + a few
        //   KB of request and probe), and a 250000-char fact or terminal identity retains about 0.5 MB. 2900000 covers
        //   the base with either one (about 2.64 MB) but not both (about 3.14 MB); 3600000 covers both.
        [Fact]
        public void LifecyclePage_ChargesItsHeldFactWithTheLaterTerminal_InEitherOrder_WhileSummaryAndACoveringBoundRead()
        {
            var fact = new HistoryDelta(null, null, 0, ReadHistoryValues.Fact(new string('f', 250000), 2, ObservedEffect.Observed), null, null);
            var terminal = new HistoryDelta(null, null, 0, null, new TerminalSnapshot(new string('t', 250000), TerminalOutcome.Failed, 0, 3,
                HistorySpecimen.Time(4), new TerminalBasis(BasisKind.Lifecycle, "held-fact")), null);
            ExecutionReadSelection page = ExecutionReadSelection.ForLifecycle(null);
            using (var test = new BoundedReadCase(retainedPerScan: 2900000))
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "held"), fact);
                ReadExecutionResult alone = test.Finish(page);
                Assert.Equal(ReadExecutionStatus.Ready, alone.Status);
                Assert.Equal(250000, alone.Page.Lifecycle.Items[0].Identity.Length);
            }
            using (var test = new BoundedReadCase(retainedPerScan: 2900000))
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "held"), fact, terminal);
                ReadExecutionResult held = test.Finish(page);
                Assert.Equal(ReadExecutionStatus.Unavailable, held.Status);
                Assert.Equal(ReadUnavailableReason.ReaderCapacity, held.Unavailable);
                Assert.Null(held.Page);
                ReadExecutionResult summary = test.Finish(ExecutionReadSelection.ForSummary());
                Assert.Equal(ReadExecutionStatus.Ready, summary.Status);
                Assert.Equal(250000, summary.Page.Summary.Terminal.Identity.Length);
                Assert.Equal(1, summary.Page.Summary.LifecycleCount);
            }
            using (var test = new BoundedReadCase(retainedPerScan: 2900000))
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "held"), terminal, fact);
                ReadExecutionResult held = test.Finish(page);
                Assert.Equal(ReadExecutionStatus.Unavailable, held.Status);
                Assert.Equal(ReadUnavailableReason.ReaderCapacity, held.Unavailable);
            }
            using (var test = new BoundedReadCase(retainedPerScan: 3600000))
            {
                test.Seed(HistorySpecimen.ActivationDelta(test.Binding, "held"), fact, terminal);
                ReadExecutionResult covered = test.Finish(page);
                Assert.Equal(ReadExecutionStatus.Ready, covered.Status);
                Assert.Single(covered.Page.Lifecycle.Items);
                Assert.Equal(new string('f', 250000), covered.Page.Lifecycle.Items[0].Identity);
                Assert.Equal(ExecutionPageEnd.Complete, covered.Page.Lifecycle.End);
            }
        }
    }
}
