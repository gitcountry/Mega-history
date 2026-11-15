//◆ Scope: Checks the priority bracket's next native step and what stays owed after each native result.
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:
    //◆   Covers:     Every branch of the bracket's decision: a refused entry, a failed raise, a failed lowering with
    //◆               a working and a failed undo, a failed class restore and a failed thread return.
    //◆   Excludes:   The native calls themselves, which the encoder makes and the priority Box cases observe.
    public sealed class PriorityBracketUnitTest
    {
        [Fact]
        public void Enter_RaisesThenLowers_OnlyFromANormalClassWithANormalThread_AndSettlesClassBeforeThread()
        {
            var bracket = new PriorityBracket();
            Assert.Equal(PriorityStep.None, bracket.Enter(false, true));
            Assert.Equal(PriorityStep.None, bracket.Enter(true, false));
            Assert.False(bracket.Owed);

            Assert.Equal(PriorityStep.RaiseThread, bracket.Enter(true, true));
            Assert.Equal(PriorityStep.LowerClass, bracket.Raised(true));
            Assert.Equal(PriorityStep.None, bracket.Lowered(true));
            Assert.True(bracket.Owed);
            Assert.Equal(PriorityStep.None, bracket.Enter(true, true));

            Assert.Equal(PriorityStep.RestoreClass, bracket.Settle());
            Assert.Equal(PriorityStep.ReturnThread, bracket.Restored(true));
            Assert.Equal(PriorityStep.None, bracket.Returned(true));
            Assert.False(bracket.Owed);
            Assert.Equal(PriorityStep.None, bracket.Settle());
        }

        //◆ BoundInference:
        //◆   From:       A raise that failed.
        //◆   Warrants:   The class is not lowered for that body and nothing is owed.
        [Fact]
        public void Raised_LowersNothing_WhenTheRaiseFails()
        {
            var bracket = new PriorityBracket();
            Assert.Equal(PriorityStep.RaiseThread, bracket.Enter(true, true));
            Assert.Equal(PriorityStep.None, bracket.Raised(false));
            Assert.False(bracket.Owed);
            Assert.Equal(PriorityStep.None, bracket.Settle());
        }

        //◆ BoundInference:
        //◆   From:       A lowering that failed, then an undo that worked.
        //◆   Warrants:   The raise is undone at once, before the body, and nothing stays owed.
        [Fact]
        public void Lowered_UndoesTheRaiseAtOnce_WhenTheLoweringFails()
        {
            var bracket = new PriorityBracket();
            bracket.Enter(true, true);
            bracket.Raised(true);
            Assert.Equal(PriorityStep.ReturnThread, bracket.Lowered(false));
            Assert.Equal(PriorityStep.None, bracket.Returned(true));
            Assert.False(bracket.Owed);
            Assert.Equal(PriorityStep.None, bracket.Settle());
        }

        //◆ BoundInference:
        //◆   From:       A lowering that failed and an undo that failed too.
        //◆   Warrants:   The undo stays owed and is the step asked before the next body; no class restore is asked,
        //◆               since the class was never lowered, and no new raise is entered while it is owed.
        [Fact]
        public void Settle_AsksTheUndoAgain_WhenTheUndoOfAFailedLoweringFails()
        {
            var bracket = new PriorityBracket();
            bracket.Enter(true, true);
            bracket.Raised(true);
            Assert.Equal(PriorityStep.ReturnThread, bracket.Lowered(false));
            Assert.Equal(PriorityStep.None, bracket.Returned(false));
            Assert.True(bracket.Owed);
            Assert.Equal(PriorityStep.ReturnThread, bracket.Settle());
            Assert.Equal(PriorityStep.None, bracket.Enter(true, true));
            Assert.Equal(PriorityStep.None, bracket.Returned(true));
            Assert.False(bracket.Owed);
        }

        //◆ BoundInference:
        //◆   From:       A class restore that failed.
        //◆   Warrants:   The thread stays raised while the class stays lowered: the restore, not the thread's return,
        //◆               is asked again, and the thread is returned only after a restore works.
        [Fact]
        public void Restored_KeepsTheThreadRaised_WhileTheClassRestoreFails()
        {
            var bracket = new PriorityBracket();
            bracket.Enter(true, true);
            bracket.Raised(true);
            bracket.Lowered(true);
            Assert.Equal(PriorityStep.RestoreClass, bracket.Settle());
            Assert.Equal(PriorityStep.None, bracket.Restored(false));
            Assert.True(bracket.Owed);
            Assert.Equal(PriorityStep.RestoreClass, bracket.Settle());
            Assert.Equal(PriorityStep.None, bracket.Restored(false));
            Assert.Equal(PriorityStep.RestoreClass, bracket.Settle());
            Assert.Equal(PriorityStep.ReturnThread, bracket.Restored(true));
            Assert.Equal(PriorityStep.None, bracket.Returned(true));
            Assert.False(bracket.Owed);
        }

        //◆ BoundInference:
        //◆   From:       A restored class and a thread return that failed.
        //◆   Warrants:   Only the thread's return stays owed and is asked again.
        [Fact]
        public void Returned_KeepsTheReturnOwed_WhenItFailsAfterTheClassIsRestored()
        {
            var bracket = new PriorityBracket();
            bracket.Enter(true, true);
            bracket.Raised(true);
            bracket.Lowered(true);
            Assert.Equal(PriorityStep.ReturnThread, bracket.Restored(true));
            Assert.Equal(PriorityStep.None, bracket.Returned(false));
            Assert.True(bracket.Owed);
            Assert.Equal(PriorityStep.ReturnThread, bracket.Settle());
            Assert.Equal(PriorityStep.None, bracket.Returned(true));
            Assert.False(bracket.Owed);
        }
    }
}
