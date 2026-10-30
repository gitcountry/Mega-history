// ◆ Box cases for IExecutionAuthority through SingleExecutionWriterBox.Create over a real owned root (G8): the real
//   lock-file exclusion and durable epoch, with no private unit access.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter
{
    public sealed class ExecutionAuthorityBoxTest : IDisposable
    {
        private readonly EnforcesSingleExecutionWriterSetup _setup = new EnforcesSingleExecutionWriterSetup();

        public void Dispose()
        {
            _setup.Dispose();
        }

        [Fact]
        public void Acquire_ExcludesAnotherComposition_UntilRelease_ThenGrantsItALaterEpoch()
        {
            SingleExecutionWriterOffer live = _setup.Compose();
            SingleExecutionWriterOffer later = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-box");

            AcquireResult first = _setup.Acquire(live, binding, "live-host", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, first.Status);
            Assert.Equal(1, first.Grant.Epoch);
            Assert.Equal(AcquireStatus.Busy, _setup.Acquire(later, binding, "recovery", GrantPurpose.Recovery).Status);
            AcquireResult retry = _setup.Acquire(live, binding, "live-host", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Existing, retry.Status);
            Assert.Equal(first.Grant.Epoch, retry.Grant.Epoch);
            Assert.Equal(first.Grant.Fence, retry.Grant.Fence);

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(live, first.Grant).Status);
            AcquireResult recovery = _setup.Acquire(later, binding, "recovery", GrantPurpose.Recovery);

            Assert.Equal(AcquireStatus.Acquired, recovery.Status);
            Assert.Equal(2, recovery.Grant.Epoch);
            Assert.Equal(GrantPurpose.Recovery, recovery.Grant.Purpose);
            Assert.NotEqual(first.Grant.Fence, recovery.Grant.Fence);
            Assert.Equal(AcquireStatus.Busy, _setup.Acquire(live, binding, "live-host", GrantPurpose.Live).Status);
        }

        [Fact]
        public void Acquire_AfterRestart_ContinuesFromTheDurableEpoch()
        {
            ExecutionBinding binding = _setup.Binding("exec-restart");
            for (long expected = 1; expected <= 3; expected++)
            {
                SingleExecutionWriterOffer restarted = _setup.Compose();
                AcquireResult acquired = _setup.Acquire(restarted, binding, "live-host", GrantPurpose.Live);
                Assert.Equal(AcquireStatus.Acquired, acquired.Status);
                Assert.Equal(expected, acquired.Grant.Epoch);
                Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(restarted, acquired.Grant).Status);
            }
        }

        [Fact]
        public void Acquire_MalformedForeignLapsedOrCancelled_GrantsNothingAndCreatesNothing()
        {
            SingleExecutionWriterOffer box = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-refused");

            AcquireResult unnamed = _setup.Acquire(box, binding, "", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Refused, unnamed.Status);
            Assert.Equal(AuthorityRefusal.Invalid, unnamed.Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, _setup.Acquire(box, _setup.Binding(@"..\escape"), "live-host", GrantPurpose.Live).Refusal);
            AcquireResult foreign = _setup.Acquire(box, new ExecutionBinding(new StorageRoot(Path.Combine(_setup.Path, "elsewhere")), "exec-refused", "activation-1"), "live-host", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Refused, foreign.Status);
            Assert.Equal(AuthorityRefusal.Foreign, foreign.Refusal);
            var lapsed = new MonotonicCut(_setup.Clock.GetTimestamp(), TimeSpan.Zero);
            Assert.Equal(AcquireStatus.Expired, box.Authority.Acquire(new AcquireRequest(binding, "live-host", GrantPurpose.Live, lapsed), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(AcquireStatus.Cancelled, box.Authority.Acquire(new AcquireRequest(binding, "live-host", GrantPurpose.Live, _setup.Cut()), withdrawn.Token).Status);
            }

            Assert.Empty(Directory.EnumerateFileSystemEntries(_setup.Path));
            AcquireResult healthy = _setup.Acquire(box, binding, "live-host", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, healthy.Status);
            Assert.Equal(1, healthy.Grant.Epoch);
        }

        [Fact]
        public void Release_ForgedOrSupersededGrant_IsStaleAuthority_AndTheLiveGrantStillReleases()
        {
            SingleExecutionWriterOffer box = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-forged");
            WriterGrant grant = _setup.Acquire(box, binding, "live-host", GrantPurpose.Live).Grant;
            var forged = new WriterGrant(binding, grant.Holder, grant.Epoch, grant.Fence + "x", grant.Purpose);
            var relabelled = new WriterGrant(binding, grant.Holder, grant.Epoch, grant.Fence, GrantPurpose.Recovery);

            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, _setup.Release(box, forged).Status);
            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, _setup.Release(box, relabelled).Status);
            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, _setup.Release(_setup.Compose(), grant).Status);
            Assert.Equal(AcquireStatus.Busy, _setup.Acquire(_setup.Compose(), binding, "recovery", GrantPurpose.Recovery).Status);

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(box, grant).Status);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(box, grant).Status);
            Assert.Equal(AcquireStatus.Acquired, _setup.Acquire(_setup.Compose(), binding, "recovery", GrantPurpose.Recovery).Status);
        }
    }
}
