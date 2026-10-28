// ◆ Box cases for IFinalWait through the composed Serves_ReviewReads box: the box's own readiness rules classify the
//   exit over scripted record owners, on a stepping clock.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    public sealed class FinalWaitBoxTest
    {
        private readonly RecordOwners _owners = new RecordOwners();
        private readonly SteppingClock _clock = new SteppingClock();

        private FinalWaitAnswer Wait(TimeSpan budget, params ExecutionBinding[] selection)
        {
            IFinalWait wait = ServesReviewReadsSetup.Compose(_owners, _owners, _owners, _owners, _clock).FinalWait;
            return wait.WaitForFinalization(new FinalWaitRequest(ImmutableArray.Create(selection), budget, TimeSpan.FromSeconds(1)), CancellationToken.None);
        }

        [Fact]
        public void WaitForFinalization_AnswersReady_WhenTheSelectionIsPublished_EvenWithItsSourceGone()
        {
            ExecutionBinding a = OwnerStates.Binding("exec-a");
            _owners.Add(a, OwnerStates.Published(a));

            FinalWaitAnswer answer = Wait(TimeSpan.FromSeconds(60), a);

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[0].Kind);
            Assert.Empty(_clock.Armed);
        }

        [Fact]
        public void WaitForFinalization_AnswersTerminalFailed_WhenOneFinalizationFailedAndTheOtherPublished()
        {
            ExecutionBinding a = OwnerStates.Binding("exec-a");
            ExecutionBinding b = OwnerStates.Binding("exec-b");
            _owners.Add(a, OwnerStates.Published(a));
            _owners.Add(b, OwnerStates.FinalizationFailed(b));

            FinalWaitAnswer answer = Wait(TimeSpan.FromSeconds(60), a, b);

            Assert.Equal(FinalWaitExit.TerminalFailedOrIncomplete, answer.Exit);
            Assert.Equal(ReadinessKind.FinalizationFailed, answer.Readiness[1].Kind);
            Assert.Equal(Mega.TestExecutionReview.Publishes_SealedReviewBundles.PublicationFailureReason.SourcePayloadLost, answer.Readiness[1].Failure.Reason);
        }

        // [Constraint] owed work still pending at the budget: 3 at exactly the budget, with the pending reasons the
        //   box's readiness rules derive, unchanged.
        [Fact]
        public void WaitForFinalization_AnswersDeadlineUnresolved_AtTheBudget_WithTheDerivedPendingWork()
        {
            ExecutionBinding a = OwnerStates.Binding("exec-a");
            _owners.Add(a, OwnerStates.PendingWork(a));

            FinalWaitAnswer answer = Wait(TimeSpan.FromSeconds(3), a);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            Assert.Equal(ReadinessKind.TerminalPendingWork, answer.Readiness[0].Kind);
            Assert.Equal(new[] { PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, answer.Readiness[0].Pending);
            Assert.Equal(TimeSpan.FromSeconds(3), _clock.Elapsed);
        }

        // [Constraint] a binding the catalog lists under another activation is NotIndexed (2); a listed binding whose
        //   history is Absent is ActivationAbsent, unresolved.
        [Fact]
        public void WaitForFinalization_DistinguishesNotIndexedFromAnIndexedBindingWithNoActivation()
        {
            ExecutionBinding a = OwnerStates.Binding("exec-a");
            _owners.Add(a, OwnerStates.NeverActivated(a));

            FinalWaitAnswer unlisted = Wait(TimeSpan.FromSeconds(60), new ExecutionBinding(OwnerStates.Root, "exec-a", "act-other"));
            FinalWaitAnswer absent = Wait(TimeSpan.FromSeconds(2), a);

            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, unlisted.Exit);
            Assert.Equal(ReadinessKind.NotIndexed, unlisted.Readiness[0].Kind);
            Assert.Equal(FinalWaitExit.DeadlineUnresolved, absent.Exit);
            Assert.Equal(ReadinessKind.ActivationAbsent, absent.Readiness[0].Kind);
        }
    }
}
