// ◆ RecoveryGrantFrameRemoval over a scripted store: foreign, live and stale grants are refused exactly, and removal
//   outcomes pass through under a valid Recovery grant.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public sealed class RecoveryGrantFrameRemovalUnitTest
    {
        private readonly ScriptedTemporaryFrames _store = new ScriptedTemporaryFrames();
        private readonly RecoveryGrantFrameRemoval _removal;

        public RecoveryGrantFrameRemovalUnitTest()
        {
            _removal = new RecoveryGrantFrameRemoval(_store);
        }

        [Fact]
        public void RemoveExecutionFrames_AnotherExecutionsGrant_IsForeign_AndTouchesNothing()
        {
            FrameCleanupAnswer answer = Remove(Binding("exec-other"), Grant(Execution, GrantPurpose.Recovery));

            Assert.Equal(FrameCleanupStatus.Refused, answer.Status);
            Assert.Equal(FrameCleanupRefusal.Foreign, answer.Refusal);
            Assert.Empty(_store.Calls);
        }

        [Fact]
        public void RemoveExecutionFrames_TheSameExecutionIdUnderAnotherActivationOrRoot_IsForeign()
        {
            WriterGrant recovery = Grant(Execution, GrantPurpose.Recovery);

            FrameCleanupAnswer activation = Remove(new ExecutionBinding(new StorageRoot(StorageIdentity), Execution, "activation-2"), recovery);
            FrameCleanupAnswer root = Remove(new ExecutionBinding(new StorageRoot("storage-root-2"), Execution, "activation-1"), recovery);
            FrameCleanupAnswer upper = Remove(new ExecutionBinding(new StorageRoot(StorageIdentity), Execution.ToUpperInvariant(), "activation-1"), recovery);

            Assert.Equal(FrameCleanupRefusal.Foreign, activation.Refusal);
            Assert.Equal(FrameCleanupRefusal.Foreign, root.Refusal);
            Assert.Equal(FrameCleanupStatus.Removed, upper.Status);
            Assert.Equal(new[] { "Remove " + Execution }, _store.Calls);
        }

        [Fact]
        public void RemoveExecutionFrames_AValidLiveGrant_IsLiveGrant_AndNeverRemoves()
        {
            FrameCleanupAnswer answer = Remove(Binding(), Grant(Execution, GrantPurpose.Live));

            Assert.Equal(FrameCleanupStatus.Refused, answer.Status);
            Assert.Equal(FrameCleanupRefusal.LiveGrant, answer.Refusal);
            Assert.Equal(new[] { "Tenure Live" }, _store.Calls);
        }

        [Fact]
        public void RemoveExecutionFrames_AnUnadmittedLiveOrRecoveryGrant_IsStaleGrant()
        {
            _store.Tenure = TemporaryStatus.NotAdmitted;
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.NotAdmitted, 0, 0);

            FrameCleanupAnswer live = Remove(Binding(), Grant(Execution, GrantPurpose.Live));
            FrameCleanupAnswer recovery = Remove(Binding(), Grant(Execution, GrantPurpose.Recovery));

            Assert.Equal(FrameCleanupRefusal.StaleGrant, live.Refusal);
            Assert.Equal(FrameCleanupRefusal.StaleGrant, recovery.Refusal);
            Assert.Equal(FrameCleanupStatus.Refused, recovery.Status);
            Assert.Equal(new[] { "Tenure Live", "Remove " + Execution }, _store.Calls);
        }

        [Fact]
        public void RemoveExecutionFrames_UnderARecoveryGrant_ReportsEachRemovalOutcome()
        {
            Assert.Equal(FrameCleanupStatus.Removed, Outcome(DirectoryRemovalStatus.Removed, 0).Status);
            Assert.Equal(FrameCleanupStatus.AlreadyAbsent, Outcome(DirectoryRemovalStatus.AlreadyAbsent, 0).Status);
            FrameCleanupAnswer incomplete = Outcome(DirectoryRemovalStatus.Incomplete, 2);
            Assert.Equal(FrameCleanupStatus.Incomplete, incomplete.Status);
            Assert.Equal(2, incomplete.RemainingFiles);
            Assert.Equal(FrameCleanupStatus.Unfinished, Outcome(DirectoryRemovalStatus.Unfinished, 1).Status);
            Assert.Equal(FrameCleanupStatus.Unavailable, Outcome(DirectoryRemovalStatus.Unavailable, 0).Status);
            Assert.Equal(FrameCleanupStatus.Expired, Outcome(DirectoryRemovalStatus.Expired, 0).Status);
            Assert.Equal(FrameCleanupStatus.Cancelled, Outcome(DirectoryRemovalStatus.Cancelled, 0).Status);
            Assert.Equal(0, _store.Count("Tenure"));
        }

        private FrameCleanupAnswer Outcome(DirectoryRemovalStatus status, int remaining)
        {
            _store.Removal = new DirectoryRemoval(status, remaining, 0);
            FrameCleanupAnswer answer = Remove(Binding(), Grant(Execution, GrantPurpose.Recovery));
            Assert.Equal(FrameCleanupRefusal.None, answer.Refusal);
            return answer;
        }

        private FrameCleanupAnswer Remove(ExecutionBinding execution, WriterGrant grant)
        {
            return _removal.RemoveExecutionFrames(new RemoveFramesRequest(execution, grant, new MonotonicCut(0, System.TimeSpan.FromSeconds(30))), CancellationToken.None);
        }
    }
}
