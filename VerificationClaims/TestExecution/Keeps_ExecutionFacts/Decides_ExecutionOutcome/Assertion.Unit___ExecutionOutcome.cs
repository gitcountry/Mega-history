//◆ Declares owed pure outcome precedence shared by live and recovered execution.
//◆ Best-known arts: decision-table testing; independent expected values.
//◇ Minimal sufficiency: One policy owner replaces duplicated live/recovery outcome classifiers.
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    public sealed class ExecutionOutcomeTest
    {
        //◆ Expected precedence comes from PRODUCT and literal input facts, never the rule under test.
        [Fact]
        public void Propose_PreservesAcceptedTerminalAcrossLaterNormalEndAndFailure()
        { throw new System.NotImplementedException(); }

        //◆ NormalEnd distinguishes clean success, unresolved-command failure and required provider-loss interruption.
        //◆ Evidence status is not a pure input.
        [Fact]
        public void Propose_DistinguishesCleanIncompleteAndProviderLostNormalEnd()
        { throw new System.NotImplementedException(); }

        //◆ Assert continuation/count/terminal at zero/below/at/above the maximum, including uncertain facts.
        //◆ Neutral WaitExpired adds no soft failure; verification expiry follows its effective classification.
        [Fact]
        public void Propose_ReturnsContinuationSoftCountAndTerminalAtSoftMaximumBoundaries()
        { throw new System.NotImplementedException(); }

        //◆ ProviderLost and generic completion uncertainty differ; an auxiliary member loss is not provider loss.
        [Fact]
        public void HasSupportedFailure_DistinguishesProviderLostFromUnobservedOrAuxiliaryLoss()
        { throw new System.NotImplementedException(); }

        //◆ LiveOwnershipEnded fails with a supported failure, otherwise interrupts; it never implies NormalEnd.
        [Fact]
        public void Propose_UsesSupportedFailureOrInterruptedAtLiveOwnershipEnded()
        { throw new System.NotImplementedException(); }

        //◆ The same supported command failure remains Failed through normal-end and recovery boundary causes.
        [Fact]
        public void Propose_KeepsSupportedFailureAcrossLiveAndRecoveryCauses()
        { throw new System.NotImplementedException(); }

        //◆ Pending cause is not accepted history yet; its decision must already include that same command.
        [Fact]
        public void Propose_AccountsForPendingCommandBeforeItsAtomicAppend()
        { throw new System.NotImplementedException(); }

        //◆ A pending cause is included before append; Deadline is Failed even with otherwise healthy facts.
        //◆ An already accepted terminal still wins.
        [Fact]
        public void Propose_AccountsForPendingLifecycleBeforeItsAtomicAppend()
        { throw new System.NotImplementedException(); }

        //◆ Fold real accepted transitions; an unchanged accepted state must not increment soft/failed totals again.
        [Fact]
        public void ObserveAccepted_DoesNotRecountUnchangedAcceptedState()
        { throw new System.NotImplementedException(); }

        //◆ A forward recovery fold produces the same constant summary without retaining command history payloads.
        [Fact]
        public void ObserveAccepted_FoldsRecoveryForwardIntoConstantSummary()
        { throw new System.NotImplementedException(); }

    }
}
