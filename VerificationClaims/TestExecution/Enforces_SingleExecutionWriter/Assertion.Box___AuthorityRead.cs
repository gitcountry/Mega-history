// ◆ Box cases for IAuthorityRead through SingleExecutionWriterBox.Create over a real owned root (G8): standings and
//   tenure read from the real epoch record and the real exclusion of another composition.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter
{
    public sealed class AuthorityReadBoxTest : IDisposable
    {
        private readonly EnforcesSingleExecutionWriterSetup _setup = new EnforcesSingleExecutionWriterSetup();

        public void Dispose()
        {
            _setup.Dispose();
        }

        [Fact]
        public void ReadAuthority_ReportsValidStaleReleasedAndAbsent_FromTheRealRecord()
        {
            SingleExecutionWriterOffer holder = _setup.Compose();
            SingleExecutionWriterOffer reader = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-read");
            WriterGrant grant = _setup.Acquire(holder, binding, "live-host", GrantPurpose.Live).Grant;
            var forged = new WriterGrant(binding, grant.Holder, grant.Epoch, grant.Fence + "x", grant.Purpose);

            AssertRead(Read(holder, binding, grant), AuthorityStanding.Valid, 1);
            AssertRead(Read(holder, binding, forged), AuthorityStanding.Stale, 1);
            AssertRead(Read(reader, binding, grant), AuthorityStanding.Stale, 1);
            AssertRead(Read(reader, _setup.Binding("exec-unknown"), null), AuthorityStanding.Absent, 0);
            ReadAuthorityResult foreign = Read(holder, _setup.Binding("exec-other"), grant);
            Assert.Equal(AuthorityReadStatus.Refused, foreign.Status);
            Assert.Equal(AuthorityRefusal.Foreign, foreign.Refusal);

            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(holder, grant).Status);
            AssertRead(Read(holder, binding, grant), AuthorityStanding.Released, 1);
            WriterGrant later = _setup.Acquire(reader, binding, "recovery", GrantPurpose.Recovery).Grant;
            AssertRead(Read(holder, binding, grant), AuthorityStanding.Released, 2);
            AssertRead(Read(reader, binding, later), AuthorityStanding.Valid, 2);
        }

        [Fact]
        public void ReadTenure_IsHeldWhileAnotherCompositionHoldsIt_AndEndedAfterReleaseOrAdvance()
        {
            SingleExecutionWriterOffer first = _setup.Compose();
            SingleExecutionWriterOffer second = _setup.Compose();
            ExecutionBinding binding = _setup.Binding("exec-tenure");
            WriterGrant one = _setup.Acquire(first, binding, "live-host", GrantPurpose.Live).Grant;

            AssertTenure(Tenure(second, binding, 1), TenureStanding.Held, 1);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(first, one).Status);
            AssertTenure(Tenure(second, binding, 1), TenureStanding.Ended, 1);

            WriterGrant two = _setup.Acquire(second, binding, "recovery", GrantPurpose.Recovery).Grant;
            AssertTenure(Tenure(first, binding, 1), TenureStanding.Ended, 2);
            AssertTenure(Tenure(first, binding, 2), TenureStanding.Held, 2);
            AssertTenure(Tenure(second, binding, 2), TenureStanding.Held, 2);
            Assert.Equal(AuthorityReleaseStatus.Released, _setup.Release(second, two).Status);
            AssertTenure(Tenure(first, binding, 2), TenureStanding.Ended, 2);
        }

        private ReadAuthorityResult Read(SingleExecutionWriterOffer box, ExecutionBinding binding, WriterGrant grant)
        {
            return box.Read.ReadAuthority(new ReadAuthorityRequest(binding, grant, _setup.Cut()), CancellationToken.None);
        }

        private TenureAnswer Tenure(SingleExecutionWriterOffer box, ExecutionBinding binding, long epoch)
        {
            return box.Read.ReadTenure(new ReadTenureRequest(binding, epoch, _setup.Cut()), CancellationToken.None);
        }

        private static void AssertRead(ReadAuthorityResult read, AuthorityStanding standing, long epoch)
        {
            Assert.Equal(AuthorityReadStatus.Found, read.Status);
            Assert.Equal(standing, read.Standing);
            Assert.Equal(epoch, read.Epoch);
        }

        private static void AssertTenure(TenureAnswer answer, TenureStanding standing, long epoch)
        {
            Assert.Equal(standing, answer.Standing);
            Assert.Equal(epoch, answer.CurrentEpoch);
        }
    }
}
