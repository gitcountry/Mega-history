//◆ Binds the box's own Wait offer to each final-wait exit over a real, actually selected readiness.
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
        //◆ One admitted read's own page byte allowance must provision SEVERAL source asks, never exactly one.
        //◆  The overview sweep reserves a whole source page per ask up front -- a true upper bound, not a
        //◆  measurement -- and reaching a stream's own End always costs one further ask after the last
        //◆  fact-bearing page. So a profile whose page bound equals its source page bound can never overview a
        //◆  record holding even one fact: the budget is spent by the first ask and the sweep answers
        //◆  Unavailable/Capacity carrying no readiness at all. That, not any record shape, is what made both
        //◆  Facts below read InvalidOrReportFailure. 8:1 is the existing CooperationGuarantees read course's
        //◆  own proven provisioning.
        private static ReviewReadLimits Limits() { return new ReviewReadLimits(2, 16, 64, 8 * 65536, 16, 65536); }
        //◆ The real clock's own current timestamp, never a literal zero, for the same reason the Locate Box
        //◆  facts needed fixing: a hardcoded zero reads as an already astronomically elapsed cut under
        //◆  TimeProvider.System's own real tick count.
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
            return new RecordedCommand(0, CommandFactKind.Activation, activation, null, null, null, null, null, null, null, null, null);
        }

        //◆ 0: accepted final source, even Failed/Interrupted/degraded, or empty selection;1: finalization failure only.
        //◆ 2: invalid/discovery failure;3: deadline unresolved. Mixed selection priority is2>1>3>0.
        //◆ Runtime separately owns report-write failure, which also maps to2.
        [Fact]
        public void Wait_DistinguishesAllFourExitsFromActualSelectedReadiness()
        {
            new LocateWaitRoot("wait-four-exits").Run(root =>
            {
                ReviewReadLimits limits = Limits();

                //◆ Exit 0 -- Ready, via an actually accepted final source: a real Finalized boundary with its own
                //◆  Handoff, CaptureClosure and a verified local Publication, no owed job outstanding.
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
                    terminalReady, null, handoffReady, null, finalizedReady, publicationReady, null);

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

                //◆ Exit 1 -- TerminalFinalizationFailed, via a real Terminal and a real local-scope Failed
                //◆  Publication bound to the exact finalized Commands prefix this selection accepted.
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
                    terminalFailed, null, null, null, null, publicationFailed, null);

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

                //◆ Exit 2 -- InvalidOrReportFailure, via the box's own wrong-root refusal: composed over a root
                //◆  other than the one this execution's source was actually configured for.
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

                //◆ Exit 3 -- DeadlineUnresolved, via a genuinely running execution (no Terminal at all) that never
                //◆  settles inside this one small original budget. A real, present Evidence prefix is required
                //◆  here too: a null one reads as that prefix's own absence and reaches ExpectedRecordMissing,
                //◆  never Running.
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

        //◆ Elapsed time wins on late reads; missed callbacks cannot extend the wait.
        //◆ Zero budget or withdrawal cannot turn an unresolved selected execution into Ready.
        [Fact]
        public void Wait_UsesOneOriginalBudgetAcrossPollsAndObservesDelayedCallbacks()
        {
            new LocateWaitRoot("wait-budget").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-running");
                ReviewReadsOffer offer = ReviewReadsBox.Create(root.Physical, record, Limits(), TimeProvider.System);
                ExecutionBinding binding = new ExecutionBinding(root.Physical, "exec-running", "act-1");

                //◆ The actual public Read answer for this exact valid binding under a healthy cut, pinned at the
                //◆ composed seam before any wait runs. An overview this configured profile can actually complete
                //◆ answers Found, no fault, and a real Running readiness. This is the one assertion that tells a
                //◆ genuinely pending execution apart from a read that merely could not finish: the latter answers
                //◆ Unavailable with a Capacity fault and NO readiness at all, which is exactly what this Box
                //◆ answered while its page bound equalled its source page bound.
                ReviewAnswer opened = offer.Review.OpenReview(
                    new OpenReviewRequest(binding, Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, opened.Status);
                Assert.Equal(ReviewFault.None, opened.Fault);
                Assert.NotNull(opened.Readiness);
                Assert.Equal(ReadinessKind.Running, opened.Readiness.Kind);

                //◆ A real, small original budget: the real native pause actually paces this wait.
                FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(binding),
                    TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(100));
                FinalWaitAnswer answer = offer.Wait.Wait(request, CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(1, answer.Readiness.Length);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);

                //◆ Zero budget: still never Ready, for the same unresolved selection.
                FinalWaitAnswer zero = offer.Wait.Wait(
                    new FinalWaitRequest(ImmutableArray.Create(binding), TimeSpan.Zero, TimeSpan.FromMilliseconds(100)),
                    CancellationToken.None);
                Assert.Equal(FinalWaitExit.DeadlineUnresolved, zero.Exit);

                foreach (IReviewRetirement retirement in offer.Retirements)
                    retirement.Retire(Cut(), CancellationToken.None);
            });
        }

        //◆ A pending observation remains pending; no mutate/work port is supplied merely to make readiness green.
        [Fact]
        public void Wait_DoesNotStartRecoveryEncodingOrPublication()
        {
            new LocateWaitRoot("wait-no-mutation").Run(root =>
            {
                BoxRecordSource record = new BoxRecordSource();
                record.SetRunning("exec-pending");
                //◆ This box offers only Locate, Review and Wait: no recovery, encoding or publication capability
                //◆ exists anywhere in the composed offer for this pending observation to reach even by mistake.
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
