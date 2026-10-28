// ◆ Full-fold controls and exact selective answers over the same emitted, pinned history bytes.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class HistorySelectionUnitTest
    {
        // [Constraint] Established against the original full Fold before its decoder is refactored: sparse sequences,
        //   lowered high water, replacement of a Completed command by Uncertain, and repeated lifecycle identities.
        [Fact]
        public void OriginalFold_RetainsLatestCommandAndEveryRepeatedFact()
        {
            var sample = new HistoryQuerySpecimen();
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, sample.Log, sample.Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistoryFieldView.Of(sample.Expected), HistoryFieldView.Of(fold.Record));
            Assert.Equal(sample.Head.Revision, fold.Revision);
            Assert.Equal(sample.Head.TailDigest, fold.TailDigest);
            Assert.Equal(2, fold.Record.Commands.Length);
            Assert.Equal(2, fold.Record.Events.Length);
            Assert.Equal(9000, fold.Record.CommandHighWater);
        }

        [Fact]
        public void OriginalFold_RejectsDamageBeforeAndAfterKnownMatches()
        {
            var sample = new HistoryQuerySpecimen();
            foreach (int index in new[] { 0, sample.Log.Length - 1 })
            {
                byte[] changed = (byte[])sample.Log.Clone();
                changed[index] ^= 1;
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, changed, sample.Binding);
                Assert.Equal(HistoryFrameStatus.Corrupt, fold.Status);
                Assert.Null(fold.Record);
            }
        }
    }
}
