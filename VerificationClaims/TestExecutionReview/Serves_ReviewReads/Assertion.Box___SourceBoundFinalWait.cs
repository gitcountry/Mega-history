//◆ Scope: Binds the box's own Wait offer to each final-wait exit over a real, actually selected readiness.
//◆ Best-known arts: controlled logical time; state-transition testing.
//◇ Minimal sufficiency: One original budget needs no recovery dispatch or monitor service.
using System;
using System.Threading;
using System.Collections.Immutable;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class SourceBoundFinalWaitTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the overview budget room for several source asks.
        //◇   Because:    The fold reserves a page allowance for each ask and needs another ask to witness End.
        private static ReviewReadLimits Limits() { return new ReviewReadLimits(2, 16, 64, 8 * 65536, 16, 65536); }
        //◆ Precondition: Use the composed system clock's current timestamp to begin the cut.
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private static ObservationTime Observed(long tick)
        {
            return new ObservationTime("host-monotonic", true, tick, tick + 1, Disposition.Absent,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
        private static RecordedCommand ActivationRow(ExecutionBinding binding)
        {
            ActivationSnapshot activation = new ActivationSnapshot(binding, "invocation-01", null,
                new LifecycleSettings(TimeSpan.FromMinutes(5), false, 3, false), null, null, null, null,
                Observed(0), 0, "meaning-01");
            return new RecordedCommand(0, CommandFactKind.Activation, activation, null, null, null, null, null, null, null, null);
        }

        //◆ Scope:
        //◆   Covers:     Exercise Ready, terminal finalization failure, wrong-source refusal and running deadline
        //◆               through the composed wait.
        //◆   Excludes:   Runtime report writes and mixed selection precedence.
        [Fact]
        public void Wait_DistinguishesAllFourExitsFromActualSelectedReadiness()
        {
            new LocateWaitRoot("wait-four-exits").Run(root =>
            {
                ReviewReadLimits limits = Limits();

                ExecutionBinding bindingReady = new ExecutionBinding(root.Physical, "exec-wait-ready", "act-01");
                RecordPrefix commandsReady = new RecordPrefix(bindingReady, RecordStream.Commands, "wr-commands-01", 4096, 1, "chain-wr-c");
                RecordPrefix finalizedCommandsReady = new RecordPrefix(bindingReady, RecordStream.Commands, "wr-commands-final-01", 2048, 1, "chain-wr-c-final");
                RecordPrefix finalizedEvidenceReady = new RecordPrefix(bindingReady, RecordStream.Evidence, "wr-evidence-final-01", 0, 0, "chain-wr-e-final");
                TerminalBasis basisReady = new TerminalBasis(BasisKind.Command, "adm-ready");
                TerminalSnapshot terminalReady = new TerminalSnapshot("term-ready", TerminalOutcome.Succeeded, 1, 1, Observed(2), basisReady);
                CaptureClosure captureReady = new CaptureClosure("capture-ready", 1, Observed(2), CaptureClosureReason.Ended,
                    default(ImmutableArray<string>), default(ImmutableArray<string>), default(ImmutableArray<string>));
                HandoffFact handoffReady = new HandoffFact("handoff-ready", basisReady, ObservedEffect.Observed,
                    TerminalDeliveryStanding.Delivered, captureReady, null, RecordFault.None, null, Observed(3));
                FinalizedFact finalizedReady = new FinalizedFact("final-ready", basisReady, finalizedEvidenceReady,
                    EvidenceCompleteness.Complete, ObservedEffect.Observed, Observed(4));
                PublicationFact publicationReady = new PublicationFact("pub-ready", finalizedCommandsReady, finalizedEvidenceReady,
                    PublicationScope.Local, "local-destination", PublicationStanding.Verified, null, Observed(5));
                RecordedCommand summaryReady = new RecordedCommand(1, CommandFactKind.Finalized, null, null, null,
                    terminalReady, null, handoffReady, finalizedReady, publicationReady, null);

                BoxRecordSource recordReady = new BoxRecordSource();
                recordReady.SetSource(bindingReady.ExecutionId, root.Physical, commandsReady, null,
                    RecordReadStatus.Read, RecordFault.None, finalizedReady, finalizedCommandsReady);
                recordReady.SetCommandRows(commandsReady, ActivationRow(bindingReady), summaryReady);
                recordReady.SetEvidenceRows(finalizedEvidenceReady);
                ReviewReadsOffer offerReady = ReviewReadsBox.Create(root.Physical, recordReady, limits, TimeProvider.System);
                root.RegisterRetirements(offerReady.Retirements);
                ReviewAnswer openedReady = offerReady.Review.OpenReview(
                    new OpenReviewRequest(bindingReady, Cut()), CancellationToken.None);
                Assert.NotNull(openedReady.Overview);
                Assert.Same(finalizedCommandsReady, openedReady.Overview.Source.Commands);

                FinalWaitAnswer ready = offerReady.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(bindingReady),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.Ready, ready.Exit);
                Assert.Equal(1, ready.Readiness.Length);
                Assert.Equal(ReadinessKind.Published, ready.Readiness[0].Kind);

                ExecutionBinding bindingFailed = new ExecutionBinding(root.Physical, "exec-wait-failed", "act-01");
                RecordPrefix commandsFailed = new RecordPrefix(bindingFailed, RecordStream.Commands, "wf-commands-01", 4096, 1, "chain-wf-c");
                RecordPrefix finalizedCommandsFailed = new RecordPrefix(bindingFailed, RecordStream.Commands, "wf-commands-final-01", 2048, 1, "chain-wf-c-final");
                RecordPrefix finalizedEvidenceFailed = new RecordPrefix(bindingFailed, RecordStream.Evidence, "wf-evidence-final-01", 0, 0, "chain-wf-e-final");
                TerminalBasis basisFailed = new TerminalBasis(BasisKind.Command, "adm-failed");
                TerminalSnapshot terminalFailed = new TerminalSnapshot("term-failed", TerminalOutcome.Failed, 1, 1, Observed(2), basisFailed);
                FinalizedFact finalizedFailed = new FinalizedFact("final-failed", basisFailed, finalizedEvidenceFailed,
                    EvidenceCompleteness.Owed, ObservedEffect.Observed, Observed(4));
                PublicationFact publicationFailed = new PublicationFact("pub-failed", finalizedCommandsFailed, finalizedEvidenceFailed,
                    PublicationScope.Local, "local-destination", PublicationStanding.Failed, "publication write failed", Observed(3));
                RecordedCommand summaryFailed = new RecordedCommand(1, CommandFactKind.Finalized, null, null, null,
                    terminalFailed, null, null, null, publicationFailed, null);

                BoxRecordSource recordFailed = new BoxRecordSource();
                recordFailed.SetSource(bindingFailed.ExecutionId, root.Physical, commandsFailed, null,
                    RecordReadStatus.Read, RecordFault.None, finalizedFailed, finalizedCommandsFailed);
                recordFailed.SetCommandRows(commandsFailed, ActivationRow(bindingFailed), summaryFailed);
                recordFailed.SetEvidenceRows(finalizedEvidenceFailed);
                ReviewReadsOffer offerFailed = ReviewReadsBox.Create(root.Physical, recordFailed, limits, TimeProvider.System);
                root.RegisterRetirements(offerFailed.Retirements);
                ReviewAnswer openedFailed = offerFailed.Review.OpenReview(
                    new OpenReviewRequest(bindingFailed, Cut()), CancellationToken.None);
                Assert.NotNull(openedFailed.Overview);
                Assert.Same(finalizedCommandsFailed, openedFailed.Overview.Source.Commands);

                FinalWaitAnswer failed = offerFailed.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(bindingFailed),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.TerminalFinalizationFailed, failed.Exit);
                Assert.Equal(1, failed.Readiness.Length);
                Assert.Equal(ReadinessKind.FinalizationFailed, failed.Readiness[0].Kind);

                //◆ Scope:        Reach the substitute's wrong-physical-root refusal through the composed review.
                ExecutionBinding bindingInvalid = new ExecutionBinding(root.Physical, "exec-wait-invalid", "act-01");
                RecordPrefix commandsInvalid = new RecordPrefix(bindingInvalid, RecordStream.Commands, "wi-commands-01", 1024, 0, "chain-wi-c");
                RecordPrefix evidenceInvalid = new RecordPrefix(bindingInvalid, RecordStream.Evidence, "wi-evidence-01", 0, 0, "chain-wi-e");
                BoxRecordSource recordInvalid = new BoxRecordSource();
                recordInvalid.SetSource(bindingInvalid.ExecutionId, root.Physical, commandsInvalid, evidenceInvalid);
                recordInvalid.SetCommandRows(commandsInvalid, ActivationRow(bindingInvalid));
                recordInvalid.SetEvidenceRows(evidenceInvalid);
                StorageRoot wrongRoot = new StorageRoot("origin-unavailable-wait");
                ReviewReadsOffer offerInvalid = ReviewReadsBox.Create(wrongRoot, recordInvalid, limits, TimeProvider.System);
                root.RegisterRetirements(offerInvalid.Retirements);

                FinalWaitAnswer invalid = offerInvalid.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(bindingInvalid),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.InvalidOrReportFailure, invalid.Exit);
                Assert.Equal(1, invalid.Readiness.Length);
                Assert.Equal(ReadinessKind.Unavailable, invalid.Readiness[0].Kind);

                //◆ Precondition: A running source needs a real, present Evidence prefix, even when it has no facts.
                //◆               Missing Evidence is a different standing.
                ExecutionBinding bindingRunning = new ExecutionBinding(root.Physical, "exec-wait-running", "act-01");
                RecordPrefix commandsRunning = new RecordPrefix(bindingRunning, RecordStream.Commands, "wp-commands-01", 1024, 0, "chain-wp-c");
                RecordPrefix evidenceRunning = new RecordPrefix(bindingRunning, RecordStream.Evidence, "wp-evidence-01", 0, 0, "chain-wp-e");
                BoxRecordSource recordRunning = new BoxRecordSource();
                recordRunning.SetSource(bindingRunning.ExecutionId, root.Physical, commandsRunning, evidenceRunning);
                recordRunning.SetCommandRows(commandsRunning, ActivationRow(bindingRunning));
                recordRunning.SetEvidenceRows(evidenceRunning);
                ReviewReadsOffer offerRunning = ReviewReadsBox.Create(root.Physical, recordRunning, limits, TimeProvider.System);
                root.RegisterRetirements(offerRunning.Retirements);

                FinalWaitAnswer running = offerRunning.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(bindingRunning),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, running.Exit);
                Assert.Equal(1, running.Readiness.Length);
                Assert.Equal(ReadinessKind.Running, running.Readiness[0].Kind);
            });
        }

        //◆ Scope:
        //◆   Covers:     Exercise a pending and a zero-budget selection through the ordinary system-clock wait.
        //◆   Excludes:   Injected delayed callbacks, withdrawal or timing guarantees.
        [Fact]
        public void Wait_UsesOneOriginalBudgetAcrossPollsAndObservesDelayedCallbacks()
        {
            new LocateWaitRoot("wait-budget").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-running");
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-running", "act-1");

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Establish Running through the public review before waiting.
                //◇   Because:    A pending source must be distinguished from an overview that spent its allowance
                //◇               without establishing readiness.
                ReviewAnswer opened = offer.Review.OpenReview(
                    new OpenReviewRequest(binding, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, opened.Status);
                Assert.Equal(ReviewFault.None, opened.Fault);
                Assert.NotNull(opened.Readiness);
                Assert.Equal(ReadinessKind.Running, opened.Readiness.Kind);

                FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(binding),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(100));
                FinalWaitAnswer answer = offer.Wait.Wait(request, CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(1, answer.Readiness.Length);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);

                FinalWaitAnswer zero = offer.Wait.Wait(
                    new FinalWaitRequest(ImmutableArray.Create(binding), TimeSpan.Zero, TimeSpan.FromMilliseconds(100)),
                    CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, zero.Exit);

                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ Scope:
        //◆   Covers:     Observe a pending read through the composed Locate, Review and Wait capabilities.
        //◆   Excludes:   An exercised recovery, encoder or publication port.
        [Fact]
        public void Wait_DoesNotStartRecoveryEncodingOrPublication()
        {
            new LocateWaitRoot("wait-no-mutation").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-pending");
                //◆ Invariant:    The composed offer provides no recovery, encoding or publication capability.
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-pending", "act-1");

                FinalWaitAnswer answer = offer.Wait.Wait(new FinalWaitRequest(ImmutableArray.Create(binding),
                    TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(50)), CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);

                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }
    }
}
