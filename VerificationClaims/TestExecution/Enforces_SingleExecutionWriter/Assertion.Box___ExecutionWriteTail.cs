// ◆ Box cases for IExecutionWriteTail through SingleExecutionWriterBox.Create over a real owned root (G8): admission
//   of the exact current grant, and release that waits for admitted native work.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter
{
    public sealed class ExecutionWriteTailBoxTest : IDisposable
    {
        private readonly EnforcesSingleExecutionWriterSetup _setup = new EnforcesSingleExecutionWriterSetup();

        public void Dispose()
        {
            _setup.Dispose();
        }

        [Fact]
        public void BeginTail_AdmitsOnlyTheCurrentGrant_AndReleaseWaitsForTheAdmittedTail()
        {
            SingleExecutionWriterOffer box = _setup.Compose();
            SingleExecutionWriterOffer other = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-tail");
            WriterGrant grant = _setup.Acquire(box, binding, "live-host", GrantPurpose.Live).Grant;
            IWriteTail tail, refused;

            Assert.Equal(BeginTailStatus.Admitted, box.WriteTail.BeginTail(new BeginTailRequest(grant), out tail));
            Assert.NotNull(tail);
            Assert.Equal(BeginTailStatus.Stale, box.WriteTail.BeginTail(new BeginTailRequest(new WriterGrant(binding, grant.Holder, grant.Epoch, grant.Fence, GrantPurpose.Recovery)), out refused));
            Assert.Null(refused);
            Assert.Equal(BeginTailStatus.Stale, other.WriteTail.BeginTail(new BeginTailRequest(grant), out refused));
            Assert.Null(refused);

            ReleaseResult owed = _setup.Release(box, grant);
            Assert.Equal(AuthorityReleaseStatus.Owed, owed.Status);
            Assert.Equal(1, owed.Acting);
            Assert.Equal(BeginTailStatus.Closed, box.WriteTail.BeginTail(new BeginTailRequest(grant), out refused));
            Assert.Null(refused);
            Assert.Equal(AcquireStatus.Busy, _setup.Acquire(other, binding, "recovery", GrantPurpose.Recovery).Status);

            tail.Dispose();
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(box, grant).Status);
            Assert.Equal(BeginTailStatus.Closed, box.WriteTail.BeginTail(new BeginTailRequest(grant), out refused));
            Assert.Null(refused);
            Assert.Equal(AcquireStatus.Acquired, _setup.Acquire(other, binding, "recovery", GrantPurpose.Recovery).Status);
        }

        [Fact]
        public void BeginTail_AfterALaterGrant_ServesOnlyThatGrantAtItsOwnComposition()
        {
            SingleExecutionWriterOffer ended = _setup.Compose();
            SingleExecutionWriterOffer current = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-later");
            WriterGrant old = _setup.Acquire(ended, binding, "live-host", GrantPurpose.Live).Grant;
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(ended, old).Status);
            WriterGrant later = _setup.Acquire(current, binding, "recovery", GrantPurpose.Recovery).Grant;
            IWriteTail tail;

            Assert.Equal(BeginTailStatus.Stale, current.WriteTail.BeginTail(new BeginTailRequest(old), out tail));
            Assert.Null(tail);
            Assert.Equal(BeginTailStatus.Closed, ended.WriteTail.BeginTail(new BeginTailRequest(old), out tail));
            Assert.Null(tail);
            Assert.Equal(BeginTailStatus.Stale, ended.WriteTail.BeginTail(new BeginTailRequest(later), out tail));
            Assert.Null(tail);
            Assert.Equal(BeginTailStatus.Admitted, current.WriteTail.BeginTail(new BeginTailRequest(later), out tail));
            tail.Dispose();
        }
    }
}
