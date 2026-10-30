// ◆ The Pair setup must retain an expired acquisition's primary failure and retire its actual hidden ownership.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class PublicationAliasPairSetupTest
    {
        private readonly ITestOutputHelper _output;
        public PublicationAliasPairSetupTest(ITestOutputHelper output) { _output = output; }

        [Fact]
        public void Setup_LateInstalledAcquisitionPreservesExpiredFailure_AndReleasesForAFreshWriter()
        {
            var clock = new InstalledTenureExpiryClock();
            PublicationAliasPairSetup seen = null;
            ExecutionBinding binding = null;
            long installedEpoch = 0;
            TenureStanding beforeCleanup = TenureStanding.Unavailable;
            Exception verdict = null;
            SingleExecutionWriterOffer nextWriter = null;
            WriterGrant nextGrant = null;
            try
            {
                Exception failed = Record.Exception(() => PublicationAliasPairSetup.Run(s =>
                {
                    seen = s;
                    binding = s.Binding("exec-late-acquire");
                    clock.ObserveInstalled = () =>
                    {
                        var probe = new MonotonicCut(clock.RawTimestamp, TimeSpan.FromDays(1));
                        ReadAuthorityResult actual = s.Writer.Read.ReadAuthority(new ReadAuthorityRequest(binding, null, probe), CancellationToken.None);
                        if (actual.Status != AuthorityReadStatus.Found || actual.Standing != AuthorityStanding.Valid) return false;
                        installedEpoch = actual.Epoch;
                        beforeCleanup = s.Writer.Read.ReadTenure(new ReadTenureRequest(binding, installedEpoch, probe), CancellationToken.None).Standing;
                        return beforeCleanup == TenureStanding.Held;
                    };
                    s.Acquire(binding, "late-owned-holder", GrantPurpose.Live);
                }, clock));

                Assert.True(clock.Tripped);
                Assert.True(installedEpoch > 0);
                Assert.Equal(TenureStanding.Held, beforeCleanup);
                Assert.NotNull(failed);
                Assert.NotNull(seen.LastAcquisition);
                Assert.Equal(AcquireStatus.Expired, seen.LastAcquisition.Status);
                Assert.Null(seen.LastAcquisition.Grant);
                Assert.Contains("Actual authority acquire answered Expired", failed.ToString());
                TenureAnswer after = seen.Writer.Read.ReadTenure(new ReadTenureRequest(binding, installedEpoch, seen.Cut()), CancellationToken.None);
                _output.WriteLine("Retained case: " + seen.CaseRoot + "; first Expired/null; installed epoch " + installedEpoch + "; before cleanup " + beforeCleanup + "; after cleanup " + after.Standing);
                Assert.Equal(TenureStanding.Ended, after.Standing);
                AcquireResult reconciled = Assert.Single(seen.Reconciliations);
                Assert.Equal(AcquireStatus.Existing, reconciled.Status);
                Assert.NotNull(reconciled.Grant);
                Assert.Equal(installedEpoch, reconciled.Grant.Epoch);
                _output.WriteLine("Actual same-holder cleanup recovered " + reconciled.Status + ", original epoch " + reconciled.Grant.Epoch + "; original Expired/null remains failed.");

                nextWriter = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(seen.Root, clock));
                AcquireResult next = nextWriter.Authority.Acquire(new AcquireRequest(binding, "next-owned-holder", GrantPurpose.Recovery, seen.Cut()), CancellationToken.None);
                nextGrant = next.Grant;
                Assert.Equal(AcquireStatus.Acquired, next.Status);
                Assert.NotNull(nextGrant);
                Assert.True(nextGrant.Epoch > installedEpoch);
                _output.WriteLine("Fresh actual writer acquired epoch " + nextGrant.Epoch + "; original failed outcome remains retained.");
            }
            catch (Exception failure) { verdict = failure; }
            finally
            {
                clock.ObserveInstalled = null;
                if (nextGrant != null)
                {
                    try
                    {
                        AuthorityReleaseStatus released = nextWriter.Authority.Release(new ReleaseRequest(nextGrant, seen.Cut()), CancellationToken.None).Status;
                        if (released != AuthorityReleaseStatus.Released) throw new InvalidOperationException("Fresh writer cleanup owed: " + released);
                    }
                    catch (Exception cleanup) { verdict = Combine(verdict, cleanup); }
                }
                // [Constraint] Independent emergency owner for the deliberately broken-old-setup control: measure
                //   the verdict BEFORE this reconciliation. It cannot turn Held into a green assertion by cleanup.
                if (seen != null && binding != null)
                {
                    try
                    {
                        TenureAnswer standing = seen.Writer.Read.ReadTenure(new ReadTenureRequest(binding, installedEpoch, seen.Cut()), CancellationToken.None);
                        if (standing.Standing != TenureStanding.Ended)
                        {
                            AcquireResult retrieved = seen.Writer.Authority.Acquire(new AcquireRequest(binding, "late-owned-holder", GrantPurpose.Live, seen.Cut()), CancellationToken.None);
                            if ((retrieved.Status != AcquireStatus.Existing && retrieved.Status != AcquireStatus.Acquired) || retrieved.Grant == null)
                                throw new InvalidOperationException("Control emergency reconciliation owed: " + retrieved.Status);
                            AuthorityReleaseStatus released = seen.Writer.Authority.Release(new ReleaseRequest(retrieved.Grant, seen.Cut()), CancellationToken.None).Status;
                            if (released != AuthorityReleaseStatus.Released) throw new InvalidOperationException("Control emergency release owed: " + released);
                            _output.WriteLine("Independent emergency cleanup: " + retrieved.Status + ", epoch " + retrieved.Grant.Epoch + ", " + released + "; measured verdict unchanged.");
                        }
                    }
                    catch (Exception cleanup) { verdict = Combine(verdict, cleanup); }
                }
            }
            if (verdict != null) ExceptionDispatchInfo.Capture(verdict).Throw();
        }

        private static Exception Combine(Exception primary, Exception cleanup)
        {
            return primary == null ? cleanup : new AggregateException("Original control failure and independent cleanup failure", primary, cleanup);
        }
    }
}
