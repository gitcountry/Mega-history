//◆ Declares owed single-line custody and exact result settlement.
//◆ Best-known arts: state-transition testing; deterministic rendezvous.
//◇ Minimal sufficiency: One original unsettled line replaces replay and a deferred-work registry.
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class AuthoredLineSettlementTest
    {
        //◆ Established or uncertain issuance cannot authorize replay; healthy exact retry settles original
        //◆ facts.
        [Fact]
        public void Run_RetainsOneExactAttemptAfterLostIssuanceOrResultReply()
        { throw new System.NotImplementedException(); }

        //◆ Settlement retains original raw result and observations across unavailable/late append answers.
        //◆ Its OwedLineFacts result does not choose continuation, soft count or terminal policy.
        [Fact]
        public void SettleOwed_RetriesOriginalFactsWithoutNewProviderCalls()
        { throw new System.NotImplementedException(); }

        //◆ The line forwards one original observed cause through ILineFactRecording.
        //◆ Outcome policy and accepted summary remain at the lifecycle commit owner.
        [Fact]
        public void Run_ForwardsOriginalObservedCauseToLifecycleFactOwner()
        { throw new System.NotImplementedException(); }

        //◆ Only witnessed ownership is returned; a validated older-command probe cannot borrow the latest line.
        //◆ Unread/partial remains unavailable; close/loss diagnostics never attach to a guessed command.
        [Fact]
        public void AttributedCommand_ReportsActualLossOwnerAndLeavesUnassignedTailUnknown()
        { throw new System.NotImplementedException(); }

    }
}
