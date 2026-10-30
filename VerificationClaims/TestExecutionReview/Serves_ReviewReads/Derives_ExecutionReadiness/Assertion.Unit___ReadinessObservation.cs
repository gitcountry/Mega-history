// ◆ Original-cut qualification, pinned pending details, no-progress refusal and owner exits with healthy twins.
using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public sealed class ReadinessObservationUnitTest
    {
        private static readonly ReviewReadLimits Options = new ReviewReadLimits(2, 16000000, 1, 4000000,
            8000000, 7, 65536, 65536, 65536, 65536, 16000000);

        private static ReadinessOwners Owners()
        {
            return new ReadinessOwners
            {
                Publication = (request, token) => ReadAnswers.PublicationRead(PublicationReadStatus.Absent),
                History = (request, token) => ReadAnswers.HistoryRunning(),
                Evidence = (request, token) => ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent).Answer,
            };
        }

        private static ReadExecutionResult Running(ExecutionBinding binding)
        {
            ExecutionReadPage basis = ReadAnswers.HistoryRunning().Page;
            ActivationSnapshot old = basis.Summary.Activation;
            var activation = new ActivationSnapshot(binding, old.InvocationId, old.ExternalReferences, old.Settings,
                old.Policy, old.Deadline, old.Activated, old.Revision, old.MeaningDigest, old.LiveEpoch);
            return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(binding, basis.Pin.Revision,
                basis.Pin.CommittedEndOffset, basis.Pin.TailDigest), ExecutionReadSelection.ForSummary(),
                new ExecutionSummary(activation, null, null, 0, 0, 0, null, false)));
        }

        [Fact]
        public void ExactReadBinding_AllowsAsciiAliases_WithoutUnicodeCaseOrRootAndActivationWidening()
        {
            var root = new StorageRoot("root-exact");
            var key = new ExecutionBinding(root, "exec-k", "activation-exact");
            Assert.True(ReadinessBindings.Same(key, new ExecutionBinding(root, "ExEc-K", "activation-exact")));
            Assert.False(ReadinessBindings.Same(key, new ExecutionBinding(root, "exec-\u212A", "activation-exact")));
            Assert.False(ReadinessBindings.Same(key, new ExecutionBinding(new StorageRoot("ROOT-EXACT"),
                "exec-k", "activation-exact")));
            Assert.False(ReadinessBindings.Same(key, new ExecutionBinding(root, "exec-k", "ACTIVATION-EXACT")));
        }

        [Fact]
        public void Observe_FiniteConcurrentPressureLeavesAHealthyPeerAndReleasesAThrownCall()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            ExecutionBinding first = ReadAnswers.HistoryRunning().Page.Pin.Binding;
            var peer = new ExecutionBinding(first.Root, "exec-peer", "activation-peer");
            var healthy = new ExecutionBinding(first.Root, "exec-healthy", "activation-healthy");
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromMinutes(1));
            using (var firstEntered = new ManualResetEventSlim())
            using (var peerEntered = new ManualResetEventSlim())
            using (var releaseFirst = new ManualResetEventSlim())
            using (var releasePeer = new ManualResetEventSlim())
            {
                owners.History = (request, token) =>
                {
                    if (request.Binding.ExecutionId == first.ExecutionId)
                    {
                        firstEntered.Set(); releaseFirst.Wait();
                        throw new InvalidOperationException("held source read failed");
                    }
                    if (request.Binding.ExecutionId == peer.ExecutionId)
                    { peerEntered.Set(); releasePeer.Wait(); }
                    return Running(request.Binding);
                };
                var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
                Task<ReadinessObservation> held = Task.Run(() => subject.Observe(first, cut, CancellationToken.None));
                Task<ReadinessObservation> other = null;
                try
                {
                    Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(20)), "first reader entered");
                    other = Task.Run(() => subject.Observe(peer, cut, CancellationToken.None));
                    Assert.True(peerEntered.Wait(TimeSpan.FromSeconds(20)), "second reader entered");
                    int before = owners.Publications.Count;
                    Readiness pressure = subject.Observe(healthy, cut, CancellationToken.None).Readiness;
                    Assert.Equal(ReadinessKind.Unavailable, pressure.Kind);
                    Assert.Equal(before, owners.Publications.Count);
                    releasePeer.Set();
                    Assert.True(other.Wait(TimeSpan.FromSeconds(20)), "peer returned without the first reader");
                    Assert.Equal(ReadinessKind.Running, other.Result.Readiness.Kind);
                    Assert.Equal(ReadinessKind.Running, subject.Observe(healthy, cut, CancellationToken.None).Readiness.Kind);
                    releaseFirst.Set();
                    Assert.Same(held, Task.WhenAny(held, Task.Delay(TimeSpan.FromSeconds(20))).GetAwaiter().GetResult());
                    Assert.Throws<InvalidOperationException>(() => held.GetAwaiter().GetResult());
                    Assert.Equal(ReadinessKind.Running, subject.Observe(healthy, cut, CancellationToken.None).Readiness.Kind);
                }
                finally
                {
                    releaseFirst.Set(); releasePeer.Set();
                    try { held.GetAwaiter().GetResult(); } catch (InvalidOperationException) { }
                    if (other != null) other.GetAwaiter().GetResult();
                }
            }
        }

        [Fact]
        public void Observe_ReleasesAReadyPendingPageReturnedAfterTheCut_AndAFreshReadKeepsBothJobs()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            JobSummary first = ReadAnswers.Job("ready-first", 7, JobDisposition.Pending, PendingReason.CpuBusy);
            JobSummary second = ReadAnswers.Job("ready-second", 8, JobDisposition.Pending, PendingReason.DiskInsufficient);
            EvidenceAnswer summary = ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, first, second).Answer;
            owners.History = (request, token) => ReadAnswers.HistoryTerminal();
            bool late = true;
            owners.Evidence = (request, token) =>
            {
                if (request.Selection.Kind == EvidenceReadKind.Summary) return summary;
                // [Constraint] EI's read shape: a continued traversal keeps its original FromIndex (0) while the
                //   cursor carries the position; a changed FromIndex is Refused(Invalid); each page reports its start.
                if (request.FromIndex != 0) return new EvidenceAnswer(EvidenceReadStatus.Refused, null, null, null, SourceReadIssue.Invalid);
                bool held = late;
                if (late) { clock.Advance(TimeSpan.FromSeconds(2)); late = false; }
                bool more = request.Continuation == null;
                return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(summary.Page.Pin,
                    request.Selection, more ? 0 : 1, ImmutableArray.Create(more ? first : second),
                    more ? SourcePageEnd.More : SourcePageEnd.Complete,
                    more ? new EvidenceReadCursor(held ? "held-ready" : "healthy-ready") : null), null, null, SourceReadIssue.None);
            };
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            ReadinessObservation expired = subject.Observe(summary.Page.Pin.Binding,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ReadinessKind.Unavailable, expired.Readiness.Kind);
            Assert.True(expired.PendingJobs.IsDefault);
            Assert.Contains("held-ready", owners.ReleasedEvidence);
            ReadinessObservation healthy = subject.Observe(summary.Page.Pin.Binding,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ReadinessKind.TerminalPendingWork, healthy.Readiness.Kind);
            Assert.Equal(2, healthy.PendingJobs.Length);
            Assert.Same(first.Job, healthy.PendingJobs[0].Job);
            Assert.Same(second.Job, healthy.PendingJobs[1].Job);
            Assert.Contains("healthy-ready", owners.ReleasedEvidence);
        }

        [Fact]
        public void Observe_PendingBytePressureIsTemporary_AndASufficientDeclaredProfileKeepsTheSameJob()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            var job = ReadAnswers.Job("capacity", 7, JobDisposition.Pending, PendingReason.CpuBusy);
            EvidenceAnswer summary = ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, job).Answer;
            owners.History = (request, token) => ReadAnswers.HistoryTerminal();
            owners.Evidence = (request, token) => request.Selection.Kind == EvidenceReadKind.Summary ? summary :
                new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(summary.Page.Pin, request.Selection,
                    0, ImmutableArray.Create(job), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
            var small = new ReviewReadLimits(2, 4 * 65536 + 8192 + 80, 1, 4000000, 8000000, 7,
                65536, 65536, 65536, 65536, 16000000);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            var narrow = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, small);
            Assert.Equal(ReadinessKind.Unavailable, narrow.Observe(summary.Page.Pin.Binding, cut,
                CancellationToken.None).Readiness.Kind);
            var sufficient = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            Readiness found = sufficient.Observe(summary.Page.Pin.Binding, cut, CancellationToken.None).Readiness;
            Assert.Equal(ReadinessKind.TerminalPendingWork, found.Kind);
            Assert.Equal(job.Job, Assert.Single(found.PendingJobs).Job);
        }

        [Fact]
        public void Observe_MissingOwnerAnswerIsNotRunning_WhileATypedUnavailablePublicationKeepsKnownRunning()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            owners.Publication = (request, token) => null;
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            var binding = ReadAnswers.HistoryRunning().Page.Pin.Binding;
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            Assert.Equal(ReadinessKind.Unavailable, subject.Observe(binding, cut, CancellationToken.None).Readiness.Kind);
            owners.Publication = (request, token) => ReadAnswers.PublicationRead(PublicationReadStatus.Unavailable);
            Assert.Equal(ReadinessKind.Running, subject.Observe(binding, cut, CancellationToken.None).Readiness.Kind);
        }

        [Fact]
        public void Observe_QualifiesAcrossQuanta_WithTheOriginalCutAndEveryCursorReleased()
        {
            var clock = new UndeliveredTimerClock();
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            var owners = Owners();
            JobSummary job = ReadAnswers.Job("queued", 7, JobDisposition.Pending, PendingReason.CpuBusy);
            EvidenceAnswer summary = ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, job).Answer;
            owners.Publication = (request, token) => owners.Publications.Count == 1 ?
                new PublicationAnswer(PublicationReadStatus.Scanning, null, null,
                    new PublicationReadProgress(0, 19, new PublicationReadCursor("publication-progress")), PublicationReadIssue.None) :
                ReadAnswers.PublicationRead(PublicationReadStatus.Absent);
            owners.History = (request, token) => owners.Histories.Count == 1 ?
                new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(null, 0, 23,
                    new ExecutionReadCursor("history-progress"))) : ReadAnswers.HistoryTerminal();
            owners.Evidence = (request, token) =>
            {
                Assert.Equal(cut.EntryTimestamp, request.Cut.EntryTimestamp);
                Assert.Equal(cut.Bound, request.Cut.Bound);
                Assert.Equal(CancellationToken.None, token);
                if (request.Selection.Kind == EvidenceReadKind.Summary)
                    return request.Continuation == null ? new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                        new EvidenceReadProgress(0, 29, new EvidenceReadCursor("inventory-progress")), SourceReadIssue.None) : summary;
                Assert.Same(summary.Page.Pin, request.Expected.ExactPin);
                return request.Continuation == null ? new EvidenceAnswer(EvidenceReadStatus.Scanning, null, null,
                    new EvidenceReadProgress(0, 31, new EvidenceReadCursor("jobs-progress")), SourceReadIssue.None) :
                    new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(summary.Page.Pin,
                        request.Selection, 0, ImmutableArray.Create(job), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
            };
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            ReadinessObservation found = subject.Observe(summary.Page.Pin.Binding, cut, CancellationToken.None);
            Assert.Equal(ReadinessKind.TerminalPendingWork, found.Readiness.Kind);
            Assert.Equal("job-queued", Assert.Single(found.Readiness.PendingJobs).Job.JobId);
            Assert.Equal(PendingReason.CpuBusy, found.Readiness.PendingJobs[0].Reason);
            Assert.Equal(new[] { "publication-progress" }, owners.ReleasedPublication);
            Assert.Equal(new[] { "history-progress" }, owners.ReleasedHistory);
            Assert.Equal(new[] { "inventory-progress", "jobs-progress" }, owners.ReleasedEvidence);
            Assert.All(owners.Histories, request => Assert.Equal(cut.Bound, request.Cut.Bound));
            Assert.All(owners.Publications, request => Assert.Equal(cut.EntryTimestamp, request.Cut.EntryTimestamp));
        }

        [Fact]
        public void Observe_LapsedDuringScanning_ReleasesProgress_AndANewHealthyReadStillCompletes()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            owners.History = (request, token) =>
            {
                clock.Advance(TimeSpan.FromSeconds(2));
                return new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(null, 0, 17,
                    new ExecutionReadCursor("expired-progress")));
            };
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            var binding = ReadAnswers.HistoryRunning().Page.Pin.Binding;
            ReadinessObservation expired = subject.Observe(binding,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ReadinessKind.Unavailable, expired.Readiness.Kind);
            Assert.Equal(new[] { "expired-progress" }, owners.ReleasedHistory);
            Assert.Empty(owners.Inventories);
            owners.History = (request, token) => ReadAnswers.HistoryRunning();
            ReadinessObservation healthy = subject.Observe(binding,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ReadinessKind.Running, healthy.Readiness.Kind);
        }

        [Fact]
        public void Observe_NonadvancingProgressCannotSpinOrBecomeReadiness_AndItsCursorIsReleased()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            owners.History = (request, token) => new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(null, 0, 17, new ExecutionReadCursor("stalled-progress")));
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            ReadinessObservation result = subject.Observe(ReadAnswers.HistoryRunning().Page.Pin.Binding,
                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None);
            Assert.Equal(ReadinessKind.Unavailable, result.Readiness.Kind);
            Assert.Equal(2, owners.Histories.Count);
            Assert.Equal(new[] { "stalled-progress" }, owners.ReleasedHistory);
        }

        [Fact]
        public void Observe_PendingDetailsCannotBorrowANewerPin_WhileTheExactPinRemainsUsable()
        {
            var clock = new UndeliveredTimerClock();
            var owners = Owners();
            var job = ReadAnswers.Job("pin", 7, JobDisposition.Pending, PendingReason.DiskInsufficient);
            EvidenceAnswer summary = ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, job).Answer;
            owners.History = (request, token) => ReadAnswers.HistoryTerminal();
            bool replacement = true;
            owners.Evidence = (request, token) =>
            {
                if (request.Selection.Kind == EvidenceReadKind.Summary) return summary;
                Assert.Same(summary.Page.Pin, request.Expected.ExactPin);
                InventoryReadPin pin = replacement ? new InventoryReadPin(summary.Page.Pin.Binding,
                    summary.Page.Pin.Revision + 1, summary.Page.Pin.CommittedEndOffset, summary.Page.Pin.TailDigest) : summary.Page.Pin;
                return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(pin, request.Selection, 0,
                    ImmutableArray.Create(job), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
            };
            var subject = new ReadinessReader(owners, owners, owners, new ReadinessRules(), clock, Options);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            Assert.Equal(ReadinessKind.Unavailable, subject.Observe(summary.Page.Pin.Binding, cut, CancellationToken.None).Readiness.Kind);
            replacement = false;
            Readiness readiness = subject.Observe(summary.Page.Pin.Binding, cut, CancellationToken.None).Readiness;
            Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
            Assert.Equal(PendingReason.DiskInsufficient, Assert.Single(readiness.PendingJobs).Reason);
        }
    }
}
