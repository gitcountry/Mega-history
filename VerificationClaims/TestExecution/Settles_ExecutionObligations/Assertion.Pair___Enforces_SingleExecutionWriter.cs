// ◆ Pair cases for the SO reconciliation's use of the real single-writer authority: an attempt whose cut lapsed still
//   releases its grant, so a second writer can acquire the execution.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] composition: the real authority box (SingleExecutionWriterBox over an owned temporary root) and the
    //   real obligations box (ExecutionObligationsBox) share one logical clock; the history read is a consumer-local
    //   substitute that lets the attempt's cut lapse, and every neighbour the attempt never reaches is absent (a null
    //   port in its offer), so reaching one would fail the case. Nothing here answers for the authority: the second
    //   writer's Acquire on the real box is the observation.
    public sealed class Enforces_SingleExecutionWriterPairTest : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "so-pair-" + Guid.NewGuid().ToString("N"));
        private readonly FakeTimeProvider _clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero));

        public Enforces_SingleExecutionWriterPairTest() { Directory.CreateDirectory(_root); }

        public void Dispose()
        {
            for (int attempt = 0; attempt < 40 && Directory.Exists(_root); attempt++)
            {
                try { Directory.Delete(_root, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
        }

        // [Constraint] the first writer's reconciliation acquires through the real authority, its cut lapses during the
        //   history read, and its owned release (under its own cut) frees the exclusion: a second, independently
        //   composed authority then acquires the same execution, and releases it.
        [Fact]
        public void ReconcileExecution_ReleasesThroughTheRealAuthority_SoASecondWriterAcquiresAfterALapsedAttempt()
        {
            var root = new StorageRoot(_root);
            var binding = new ExecutionBinding(root, "execution-1", "activation-1");
            SingleExecutionWriterOffer first = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, _clock));
            var history = new LapsingHistory(_clock);
            var record = new ExecutionRecordOffer(null, null, null, null, null, history);
            var options = new ExecutionObligationsOptions(new WorkerLaunchTerms(System.Collections.Immutable.ImmutableArray<string>.Empty, TimeSpan.FromSeconds(5)), Path.Combine(_root, "dispatch"), _clock);
            ExecutionObligationsOffer obligations = ExecutionObligationsBox.Create(options, record, first, new EvidenceInventoryOffer(null, null, null, null), null, new SealedReviewBundlesOffer(null, null), null, null, null, null);

            ReconcileAnswer answer = obligations.Recovery.ReconcileExecution(new ReconcileRequest(binding, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.True(answer.Status == ReconcileStatus.Expired && answer.Pending.IsEmpty, answer.Status + ": " + string.Join(",", answer.Pending));
            Assert.Equal(1, history.Reads);

            SingleExecutionWriterOffer second = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, _clock));
            AcquireResult acquired = second.Authority.Acquire(new AcquireRequest(binding, "second-writer", GrantPurpose.Recovery, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.True(acquired.Status == AcquireStatus.Acquired && acquired.Grant != null, "the second writer could not acquire: " + acquired.Status);
            ReleaseResult released = second.Authority.Release(new ReleaseRequest(acquired.Grant, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(AuthorityReleaseStatus.Released, released.Status);
        }
    }
}
