// ◆ A history read the record refuses as another execution's: the handoff and the seal answer Refused(Conflict).
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the IEvidenceFinalization Constraints refuse a source naming another terminal or activation as
    //   Conflict; the real ER answers a read of another binding's record Refused(Foreign) (HistoryCommitter head/frame).
    public sealed class InventoryForeignHistoryUnitTest
    {
        [Fact]
        public void AHistoryReadRefusedAsForeign_RefusesTheHandoffAndTheSealAsConflict_AndWritesNothing()
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = new UndeliveredTimerClock();
                var tail = new ScriptedWriteTail();
                var history = new ForeignHistory();
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "holder", 1, "fence", GrantPurpose.Live);
                var committer = new InventoryCommitter(history, null, null, null, null, null, new InventoryStore(root.Root, tail, clock), clock,
                    new SourceReadAdmissionLimits(4, 8L << 20, 64L << 20, 1L << 20, TimeSpan.FromSeconds(30)));
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));

                HandoffAnswer handoff = committer.BindHandoff(new HandoffRequest(grant, "terminal-1", true, cut), CancellationToken.None);
                SealAnswer seal = committer.SealEvidenceSource(new SealRequest(grant, cut), CancellationToken.None);

                Assert.Equal(HandoffStatus.Refused, handoff.Status); Assert.Equal(EvidenceRefusal.Conflict, handoff.Refusal);
                Assert.Null(handoff.Handoff);
                Assert.Equal(SealStatus.Refused, seal.Status); Assert.Equal(EvidenceRefusal.Conflict, seal.Refusal);
                Assert.Null(seal.Manifest);
                Assert.Equal(2, history.Calls);
                Assert.Equal(0, tail.Begun);
                Assert.False(File.Exists(Path.Combine(root.Path, binding.ExecutionId, "inventory", "log")));
            }
        }
    }
}
