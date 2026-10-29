// ◆ Real owned files through the fixed staged workflow and bounded qualified reads; no aggregate store shim.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class PublicationStoreUnitTest
    {
        [Fact]
        public void Construct_CreatesNoRootAndBeginsNoTail_WhenTheRootDoesNotExist()
        { using (var s = new SourceCopy()) { string missing = Path.Combine(s.Root.Path, "missing"); Assert.NotNull(s.NewStore(missing)); Assert.False(Directory.Exists(missing)); Assert.Empty(s.Tail.Begun); } }

        [Fact]
        public void StageVerifyRename_PublishesTheWholeNamespace_UnderOneTail_AndReadFindsItWithTheFoundation()
        {
            using (var s = new SourceCopy(true))
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status); Assert.Equal(4, result.Publication.FileCount);
                Assert.Single(s.Tail.Begun); Assert.Equal(1, s.Tail.Disposed); Assert.Equal(0, s.Tail.Open);
                Assert.Empty(Directory.GetDirectories(s.Root.Path, ".staging-*"));
                Assert.Equal(PublicationReadStatus.Found, s.Read().Status); Assert.Equal(PublicationReadStatus.Found, s.Header().Status);
            }
        }

        [Fact]
        public void RenameCrossingTheCut_AnswersUncertainWithTheKnownPublication_AndAHealthyRetryFindsIt()
        {
            using (var s = new SourceCopy())
            {
                bool landed = false;
                s.Clock.OnRead = n =>
                {
                    if (!landed && Directory.Exists(s.Root.Namespace(SealedSourceValues.ExecutionId)))
                    { landed = true; s.Clock.LapseAtRead = n; }
                };
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.True(landed); Assert.Equal(PublicationStatus.Uncertain, result.Status);
                Assert.NotNull(result.Publication); Assert.Null(result.Failure);
                Assert.Equal(s.Manifest.Reference.ManifestDigest, result.Publication.ManifestDigest);
                Assert.Equal(0, s.Tail.Open); Assert.Equal(1, s.Tail.Disposed);
                Assert.Empty(Directory.GetDirectories(s.Root.Path, ".staging-*"));
                s.Clock.OnRead = null; s.Clock.LapseAtRead = 0;
                Assert.Equal(PublicationReadStatus.Found, s.Read().Status);
                PublicationResult retry = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Existing, retry.Status);
                Assert.Equal(result.Publication.ManifestDigest, retry.Publication.ManifestDigest);
                Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void FailureRenameCrossingTheCut_AnswersUncertainWithoutClaimingFailed_AndAHealthyRetryReadsTheRecord()
        {
            using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Missing,
                    default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
                bool landed = false;
                s.Clock.OnRead = n =>
                {
                    if (!landed && Directory.Exists(s.Root.Namespace(SealedSourceValues.ExecutionId)))
                    { landed = true; s.Clock.LapseAtRead = n; }
                };
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.True(landed); Assert.Equal(PublicationStatus.Uncertain, result.Status);
                Assert.Null(result.Publication); Assert.Null(result.Failure);
                Assert.Equal(0, s.Tail.Open); Assert.Equal(1, s.Tail.Disposed);
                Assert.Equal(new[] { "exec-1", "exec-1/.failure-record" }, s.Root.Entries());
                s.Clock.OnRead = null; s.Clock.LapseAtRead = 0;
                Assert.Equal(PublicationReadStatus.Failed, s.Read().Status);
                PublicationResult retry = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Failed, retry.Status);
                Assert.Equal(s.Manifest.Reference.ManifestDigest, retry.Failure.ManifestDigest);
                Assert.Equal(PublicationFailureReason.SourcePayloadLost, retry.Failure.Reason);
                Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void ExpiryOnlyAtTheFinalAnswerAfterSuccessfulClose_KeepsTheCutAnswer_AndThePublicationRemainsReadable()
        {
            using (var s = new SourceCopy())
            {
                bool closed = false; bool lapsed = false;
                s.Tail.OnDisposing = () => closed = true;
                s.Clock.OnRead = n => { if (closed) { lapsed = true; s.Clock.LapseAtRead = n; } };
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.True(lapsed); Assert.Equal(PublicationStatus.Expired, result.Status);
                Assert.Null(result.Publication); Assert.Null(result.Failure);
                Assert.Equal(0, s.Tail.Open); Assert.Equal(1, s.Tail.Disposed);
                s.Tail.OnDisposing = null; s.Clock.OnRead = null; s.Clock.LapseAtRead = 0;
                Assert.Equal(PublicationReadStatus.Found, s.Read().Status);
                Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersExpiredAndLeavesNothing_WhenTheCutLapsesAtAnyCheck()
        {
            using (var s = new SourceCopy())
            {
                s.Clock.OnRead = n => { if (s.Tail.Open == 1) s.Clock.LapseAtRead = n; };
                Assert.Equal(PublicationStatus.Expired, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Clock.OnRead = null; s.Clock.LapseAtRead = 0;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersUnavailableAndLeavesNothing_WhenWithdrawnWhileStaging()
        {
            using (var s = new SourceCopy()) using (var cancel = new CancellationTokenSource())
            {
                s.Clock.OnRead = n => { if (s.Tail.Open == 1) cancel.Cancel(); };
                Assert.Equal(PublicationStatus.Cancelled, s.Copy.PublishReview(s.Request(), cancel.Token).Status);
                Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Clock.OnRead = null;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersAlreadyPublishedForAnEqualRetry_AndVerifyFailedForOtherFiles()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult first = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, first.Status);
                Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                PublishRequest request = s.Request();
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(new PublishRequest(request.Grant, "other-seal", request.Cut), CancellationToken.None).Status);
                Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void StageVerifyRename_SettlesANamespaceThatAppearedBeforeItsRename()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult competitor = null;
                s.Store.BeforeAdmit = () => competitor = s.NewCopy(s.NewStore(s.Root.Path)).PublishReview(s.Request(), CancellationToken.None);
                PublicationResult answer = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.NotNull(competitor); Assert.Equal(PublicationStatus.Completed, competitor.Status);
                Assert.Equal(PublicationStatus.Existing, answer.Status); Assert.Equal(0, s.Tail.Open);
                Assert.Empty(Directory.GetDirectories(s.Root.Path, ".staging-*"));
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersEndedUnestablished_WhenItsStagingVanishesBeforeTheRename()
        {
            using (var s = new SourceCopy())
            {
                bool removed = false;
                s.Clock.OnRead = n =>
                {
                    if (removed) return;
                    foreach (string stage in Directory.GetDirectories(s.Root.Path, ".staging-*"))
                        if (File.Exists(Path.Combine(stage, ".bundle-index")))
                        {
                            try { using (File.Open(Path.Combine(stage, ".bundle-index"), FileMode.Open, FileAccess.Read, FileShare.None)) { } }
                            catch (IOException) { continue; }
                            Directory.Delete(stage, true); removed = true; break;
                        }
                };
                PublicationResult answer = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.True(removed); Assert.True(answer.Status == PublicationStatus.Unavailable || answer.Status == PublicationStatus.Uncertain);
                Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Clock.OnRead = null;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StageVerifyRename_RefusesUnusableRequestsBeforeAnyNativeCall_AndAdmitsExactlyPermittedOnes()
        {
            using (var s = new SourceCopy())
            {
                IPublicationStage stage;
                Assert.Equal(PublicationStageAdmission.Unavailable, s.RealStore.Admit(null, 1024, 2, 81920, s.Cut(), CancellationToken.None, out stage));
                Assert.Null(stage); Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries());
                Assert.Equal(PublicationStageAdmission.Admitted, s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out stage));
                try { Assert.NotNull(stage); Assert.Empty(s.Tail.Begun); } finally { stage.Close(); }
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersTheAuthoritysRefusal_AndSubmitsNothing()
        {
            using (var s = new SourceCopy())
            {
                s.Tail.Answer = BeginTailStatus.Stale;
                Assert.Equal(PublicationStatus.StaleAuthority, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Tail.Answer = BeginTailStatus.Admitted;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Operations_AnswerUnavailable_AndCreateNothing_WhenTheRootIsMissing()
        {
            using (var s = new SourceCopy())
            {
                Directory.Delete(s.Root.Path);
                Assert.Equal(PublicationReadStatus.Unavailable, s.Read().Status);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.False(Directory.Exists(s.Root.Path)); Assert.Empty(s.Tail.Begun);
                Directory.CreateDirectory(s.Root.Path);
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Read_AnswersIncomplete_WhenAPublishedFileChangesOrDisappears()
        {
            foreach (bool remove in new[] { false, true }) using (var s = new SourceCopy())
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                string file = Path.Combine(s.Root.Namespace("exec-1"), result.Publication.FoundationFile.RelativePath);
                if (remove) File.Delete(file); else File.AppendAllText(file, "suffix");
                Assert.Equal(PublicationReadStatus.Incomplete, s.Read().Status);
                Assert.Equal(PublicationStatus.Incomplete, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void Read_AnswersAbsentOnlyBeneathAPresentRoot_AndExpiredWhenItsCutLapsesWhileVerifying()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationReadStatus.Absent, s.Read().Status);
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                s.Clock.LapseAtRead = s.Clock.Reads + 2;
                PublicationAnswer answer = s.RealStore.ReadPublication(s.ReadRequest(), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Expired, answer.Status); Assert.Null(answer.Publication);
                s.Clock.LapseAtRead = 0; Assert.Equal(PublicationReadStatus.Found, s.Read().Status);
            }
        }

        [Fact]
        public void RawReceivedPayloadHashMismatch_PublishesOnlyTheNamedFailure_WhileMatchingBytesComplete()
        {
            using (var source = new SourceCopy())
            {
                PublicationResult result = RawPayloadStage.Complete(source, true);
                Assert.Equal(PublicationStatus.Failed, result.Status); Assert.Null(result.Publication);
                Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, result.Failure.Reason); Assert.Equal(1L, result.Failure.ItemCount);
                Assert.Empty(source.Evidence.Calls); Assert.Equal(0, source.Tail.Open);
                Assert.Equal(new[] { "exec-1", "exec-1/.failure-record" }, source.Root.Entries());
                PublicationAnswer read = source.Read(); Assert.Equal(PublicationReadStatus.Failed, read.Status);
                PublicationPageAnswer items = source.RealStore.ReadPublicationPage(new ReadPublicationPageRequest(source.Binding, read.Failure, 0,
                    new PublicationReadPageBudget(2, 8192), new PublicationReadWorkBudget(32768), null, source.Cut()), CancellationToken.None);
                try
                {
                    Assert.Equal(PublicationPageStatus.Page, items.Status); Assert.Equal(PublicationPageEnd.Complete, items.Page.End);
                    Assert.Equal<string>(ReviewFieldView.Of(source.A), ReviewFieldView.Of(Assert.Single(items.Page.FailureItems)));
                }
                finally { source.RealStore.ReleasePublicationRead(items.Progress == null ? items.Page?.Continuation : items.Progress.Continuation); }
                Assert.Equal(PublicationStatus.Failed, source.Copy.PublishReview(source.Request(), CancellationToken.None).Status);
                Assert.Single(source.Tail.Begun);
            }
            using (var healthy = new SourceCopy())
            {
                PublicationResult result = RawPayloadStage.Complete(healthy, false);
                Assert.Equal(PublicationStatus.Completed, result.Status); Assert.Equal(0, healthy.Tail.Open);
                Assert.Equal(PublicationReadStatus.Found, healthy.Read().Status);
                PayloadAnswer payload = healthy.RealStore.ReadPublishedPayload(new PayloadRequest(healthy.Binding, healthy.A, 0, SourceCopy.PayloadA.Length, healthy.Cut()), CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, payload.Status); Assert.Equal<byte>(SourceCopy.PayloadA, payload.Bytes);
                Assert.Empty(healthy.Evidence.Calls);
            }
        }

        [Fact]
        public void RecordFailure_RecordsOnce_ReadsBackExactly_AndNeverMixesWithABundle()
        {
            using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Failed, result.Status); Assert.Equal(PublicationFailureReason.SourcePayloadLost, result.Failure.Reason);
                Assert.Equal(1, result.Failure.ItemCount); Assert.Equal(PublicationReadStatus.Failed, s.Read().Status);
                Assert.Equal(new[] { "exec-1", "exec-1/.failure-record" }, s.Root.Entries());
                Assert.Equal(PublicationStatus.Failed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void RecordFailure_AnswersExpiredAndLeavesNothing_WhenTheCutLapsesWhileStaging()
        {
            using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Missing, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
                s.Clock.OnRead = n => { foreach (string stage in Directory.GetDirectories(s.Root.Path, ".staging-*")) if (File.Exists(Path.Combine(stage, ".failure-record"))) s.Clock.LapseAtRead = n; };
                Assert.Equal(PublicationStatus.Expired, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Clock.OnRead = null; s.Clock.LapseAtRead = 0;
                Assert.Equal(PublicationStatus.Failed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Settle_AnswersAlreadyPublishedOnlyForAWholeBundle()
        {
            using (var s = new SourceCopy())
            {
                Directory.CreateDirectory(s.Root.Namespace("exec-1")); File.WriteAllText(Path.Combine(s.Root.Namespace("exec-1"), ".bundle-index"), "mega-bundle-index/1\n");
                Assert.Equal(PublicationReadStatus.Incomplete, s.Read().Status);
                Assert.Equal(PublicationStatus.Incomplete, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Tail.Begun);
            }
        }

        [Fact]
        public void Settle_AnswersExpired_WhenTheCutLapsesAtAnyCheckOfItsVerification()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                int begins = s.Tail.Begun.Count; s.Clock.LapseAtRead = s.Clock.Reads + 3;
                Assert.Equal(PublicationStatus.Expired, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Equal(begins, s.Tail.Begun.Count);
                s.Clock.LapseAtRead = 0; Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void StageVerifyRename_WritesAFileOfSeveralChunksExactly()
        {
            using (var s = new SourceCopy())
            {
                var bytes = new byte[200003]; for (int at = 0; at < bytes.Length; at++) bytes[at] = (byte)(at * 31);
                EvidenceReference item = SealedSourceValues.Item("a", bytes); IndexEntry old = s.Index[0];
                s.Index = s.Index.SetItem(0, new IndexEntry(item, old.Producer, old.Occurrence, new ItemUseSummary(item, ItemUseSetStanding.Present, 3, true, false), old.Payload, old.ReviewCopy));
                s.Bytes["a"] = bytes; s.PayloadPage = 81920;
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(item)))); Assert.Equal(0, s.Tail.Open);
            }
        }

        [Fact]
        public void Writes_WhoseDirectoryExceedsTheLimit_AreRefusedEvenWhenTheFileFits()
        {
            using (var s = new SourceCopy())
            {
                string deep = Path.Combine(s.Root.Path, new string('d', 150)); Directory.CreateDirectory(deep);
                Assert.Equal(PublicationStatus.Unavailable, s.NewCopy(s.NewStore(deep)).PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(Directory.GetFileSystemEntries(deep)); Assert.Empty(s.Tail.Begun);
            }
        }

        [Fact]
        public void PrivateLayout_HonoursTheAdvertisedPublicationRootBudget()
        { Assert.Equal(PublicationRootBudget.MaxLength, PublicationStore.MaxFilePath - PublicationStore.StagingOverhead - PublicationStore.MaxKeyLength - ReviewBundleFormat.LongestPath); }

        [Fact]
        public void Writes_BeyondTheDeclaredPathBudget_AreRefusedBeforeAnyNativeCall_AndTheExactLimitPublishes()
        {
            foreach (int length in new[] { PublicationRootBudget.MaxLength + 1, PublicationRootBudget.MaxLength })
            using (var s = new SourceCopy(rootLength: length))
            {
                s.Selector = new ExecutionBinding(s.Binding.Root, "k" + new string('x', PublicationStore.MaxKeyLength - 1), s.Binding.ActivationId);
                var item = new EvidenceReference(s.Binding.ExecutionId, "a", 11, "generation", SourceCopy.PayloadA.Length, SealedSourceValues.Sha(SourceCopy.PayloadA));
                s.Index = ImmutableArray.Create(new IndexEntry(item, null, null, new ItemUseSummary(item, ItemUseSetStanding.Present, 0, false, false), SealedPayload.Present, true));
                s.ItemUses = ImmutableArray<ItemUse>.Empty; s.Commands = ImmutableArray<CommandFact>.Empty; s.Lifecycle = ImmutableArray<LifecycleFact>.Empty;
                s.Jobs = ImmutableArray<SealedJob>.Empty; s.Triggers = ImmutableArray<TriggerFact>.Empty; s.Gaps = ImmutableArray<EvidenceGap>.Empty;
                s.Manifest = new SourceManifest(new SealedSourceReference(s.Binding, "manifest", 3, 6), new SealedSourceCounts(0, 0, 1, 0, 0, 0), s.Manifest.Policy, null, s.Manifest.Completeness,
                    new SealedExecution(new LegacySealedExecutionHeader(1, null, new TerminalSnapshot("end", TerminalOutcome.Interrupted, 0, 1, null, null))));
                Assert.Equal(length, s.Root.Path.Length);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(length == PublicationRootBudget.MaxLength ? PublicationStatus.Completed : PublicationStatus.Unavailable, result.Status);
                if (length > PublicationRootBudget.MaxLength) { Assert.Empty(s.Tail.Begun); Assert.Empty(s.Root.Entries()); }
                else { Assert.Single(s.Tail.Begun); Assert.Equal(SourceCopy.PayloadA, File.ReadAllBytes(Path.Combine(s.Root.Namespace(s.Binding.ExecutionId), ReviewBundleFormat.PayloadPath(item)))); }
            }
        }

        [Fact]
        public void FailedPostOpenAdmission_ClosesTheAcquiredFileBeforeCleanupAndAllowsHealthyRetry()
        {
            using (var s = new SourceCopy())
            {
                bool injected = false;
                s.Clock.OnRead = n =>
                {
                    if (injected) return;
                    foreach (string stage in Directory.GetDirectories(s.Root.Path, ".staging-*"))
                    {
                        string file = Path.Combine(stage, ".bundle-index");
                        if (!File.Exists(file)) continue;
                        try { using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) { } }
                        catch (IOException) { injected = true; throw new IOException("The post-open admission observation failed."); }
                    }
                };
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.True(injected); Assert.Empty(s.Root.Entries()); Assert.Equal(0, s.Tail.Open);
                s.Clock.OnRead = null;
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void FailedTailDisposal_DowngradesPublicationAndRetainsCapacity_UntilTheActualLaterJoin()
        {
            using (var s = new SourceCopy())
            {
                IPublicationStage next = null;
                try
                {
                    s.Tail.DisposalFailures = 2;
                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    Assert.Equal(PublicationStatus.Uncertain, result.Status); Assert.NotNull(result.Publication);
                    Assert.Equal(1, s.Tail.Open); Assert.Equal(1, s.Tail.Disposed);
                    Assert.Equal(PublicationStageAdmission.Unavailable, s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out next));
                    Assert.Null(next); Assert.Equal(1, s.Tail.Open); Assert.Equal(2, s.Tail.Disposed);
                    Assert.Equal(PublicationReadStatus.Found, s.Read().Status);
                    Assert.Equal(PublicationStageAdmission.Admitted, s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out next));
                    Assert.NotNull(next); Assert.Equal(0, s.Tail.Open); Assert.Equal(3, s.Tail.Disposed);
                    Assert.True(next.Close()); next = null;
                    Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                    Assert.Single(s.Tail.Begun);
                }
                finally
                {
                    s.Tail.DisposalFailures = 0; s.Tail.OnDisposing = null;
                    if (next != null) next.Close();
                    IPublicationStage cleanup;
                    if (s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out cleanup) == PublicationStageAdmission.Admitted)
                        cleanup.Close();
                }
            }
        }

        [Fact]
        public void ExpiryAfterFailedTailDisposal_KeepsTheOriginalCutAnswerAndTheUnjoinedCapacityCharged()
        {
            using (var s = new SourceCopy())
            {
                IPublicationStage next = null;
                try
                {
                    s.Tail.DisposalFailures = 2;
                    s.Tail.OnDisposing = () => s.Clock.LapseAtRead = s.Clock.Reads + 1;
                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    Assert.Equal(PublicationStatus.Expired, result.Status); Assert.Null(result.Publication);
                    Assert.Equal(1, s.Tail.Open); Assert.Equal(1, s.Tail.Disposed);
                    s.Tail.OnDisposing = null; s.Clock.LapseAtRead = 0;
                    Assert.Equal(PublicationStageAdmission.Unavailable, s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out next));
                    Assert.Null(next); Assert.Equal(1, s.Tail.Open);
                    Assert.Equal(PublicationStageAdmission.Admitted, s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out next));
                    Assert.Equal(0, s.Tail.Open); Assert.True(next.Close()); next = null;
                    Assert.Equal(PublicationStatus.Existing, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                }
                finally
                {
                    s.Tail.DisposalFailures = 0; s.Tail.OnDisposing = null; s.Clock.LapseAtRead = 0;
                    if (next != null) next.Close();
                    IPublicationStage cleanup;
                    if (s.RealStore.Admit(s.Request().Grant, 1024, 2, 81920, s.Cut(), CancellationToken.None, out cleanup) == PublicationStageAdmission.Admitted)
                        cleanup.Close();
                }
            }
        }

        [Fact]
        public void ARootAboveTheWriterBudget_ReadsAnExistingBundle_AndRefusesOnlyNewWrites()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                string deep = Path.Combine(s.Root.Path, new string('d', 70)); Directory.CreateDirectory(deep);
                Directory.Move(s.Root.Namespace("exec-1"), Path.Combine(deep, "exec-1")); PublicationStore reader = s.NewStore(deep);
                PublicationAnswer answer = reader.ReadPublication(s.ReadRequest(), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Found, answer.Status); Assert.Single(s.Tail.Begun);
            }
        }

        [Fact]
        public void ReadFile_ReadsBoundedPagesOfAPublishedFile_AndNothingElse()
        {
            using (var s = new SourceCopy())
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                PayloadAnswer answer = s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 2, 3, s.Cut()), CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, answer.Status); Assert.Equal(new byte[] { 2, 3, 4 }, answer.Bytes); Assert.Equal(10, answer.TotalLength);
                Assert.Equal(PayloadStatus.Retired, s.RealStore.ReadPublishedPayload(new PayloadRequest(s.Binding, s.B, 0, 3, s.Cut()), CancellationToken.None).Status);
            }
        }
    }
}
