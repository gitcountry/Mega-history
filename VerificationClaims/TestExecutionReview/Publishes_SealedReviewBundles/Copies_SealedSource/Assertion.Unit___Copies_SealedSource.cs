// ◆ Cases for Copies_SealedSource through VerifiedSourceCopy over a real store in a scratch root and a scripted
//   sealed source: publication, its retry, definitive and transient read failures, and reads after the source is gone.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class Copies_SealedSourceUnitTest
    {
        [Fact]
        public void Construct_CallsNoCollaborator()
        {
            var evidence = new ScriptedEvidenceRead();
            var projection = new ScriptedProjectionRules();
            var store = new ScriptedPublicationStore(null);

            var copy = new VerifiedSourceCopy(evidence, projection, store);

            Assert.NotNull(copy);
            Assert.Empty(evidence.Calls);
            Assert.Empty(projection.Derived);
            Assert.Empty(store.Calls);
        }

        // [Constraint] UnitFactory.Create is the path every runtime root takes: one copy offered as both publication
        //   and read, built over a store that has not touched its root or the write authority.
        [Fact]
        public void Create_OffersOneCopyAsPublishAndRead_WithoutTouchingRootOrCollaborators()
        {
            string root = Path.Combine(Path.GetTempPath(), "ssc-factory-" + Guid.NewGuid().ToString("N"));
            var evidence = new ScriptedEvidenceRead();
            var projection = new ScriptedProjectionRules();
            var tail = new ScriptedExecutionWriteTail();

            UnitFactory.Create(evidence, projection, root, tail, TimeProvider.System, out IReviewPublication publish, out IPublicationRead read);

            Assert.IsType<VerifiedSourceCopy>(publish);
            Assert.Same(publish, read);
            Assert.False(Directory.Exists(root));
            Assert.Empty(evidence.Calls);
            Assert.Empty(projection.Derived);
            Assert.Empty(tail.Begun);
        }

        // [Constraint] Exactly the copied payloads are read, page by page from offset 0, and the series with the
        //   sealed reference as Expected; the bundle holds the derived foundation, the series and those payloads, and
        //   nothing else.
        [Fact]
        public void PublishReview_CopiesExactlyTheSealedReviewSource_AndCompletes()
        {
            using (var s = new SourceCopy(true))
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Null(result.Failure);
                PublicationRef published = result.Publication;
                Assert.Equal(SealedSourceValues.ExecutionId, published.ExecutionId);
                Assert.Equal(SealedSourceValues.ManifestDigest, published.ManifestDigest);
                Assert.Equal(new[] { "foundation", "series", ReviewBundleFormat.PayloadPath(s.A), ReviewBundleFormat.PayloadPath(s.E) }, Paths(published.Files));
                Assert.Equal(published.Files[0].Sha256, published.FoundationDigest);
                Assert.Equal(s.A.Sha256, published.Files[2].Sha256);
                Assert.Equal(s.E.Length, published.Files[3].Length);

                Assert.Equal(new[] { "OpenSource", "ReadPayload", "ReadPayload", "ReadPayload", "ReadPayload", "ReadPayload", "ReadPayload", "ReadPayload", "ReadSeries", "ReadSeries", "ReadSeries" }, s.Evidence.Calls.ToArray());
                Assert.Equal(SealedSourceValues.ManifestDigest, s.Evidence.Opened[0].ManifestDigest);
                Assert.Equal(new long[] { 0, 3, 6, 9, 0, 3, 6 }, Offsets(s));
                Assert.Same(s.Manifest, Assert.Single(s.Projection.Derived));
                Assert.Equal(new long[] { 0, 2, 4 }, new[] { s.Evidence.SeriesPages[0].FromIndex, s.Evidence.SeriesPages[1].FromIndex, s.Evidence.SeriesPages[2].FromIndex });

                string space = s.Root.Namespace(SealedSourceValues.ExecutionId);
                Assert.Equal(SourceCopy.PayloadA, File.ReadAllBytes(Path.Combine(space, "payloads", ReviewBundleFormat.PayloadPath(s.A).Substring(9))));
                ReviewBundleFormatUnitTest.SameFoundation(SourceCopy.Derive(s.Manifest), ReviewBundleFormat.DecodeFoundation(File.ReadAllBytes(Path.Combine(space, "foundation"))));
                Assert.Equal(1, s.Tail.Disposed);
            }
        }

        // [Constraint] With the sealed source gone (every source read throws), the published bundle alone answers:
        //   its standing, its foundation (closure scope and target of the sealed timeline included), series pages,
        //   payload pages, and the sealed standing of entries not copied.
        [Fact]
        public void Reads_AnswerFromThePublishedBundleAlone_AfterTheSourceIsGone()
        {
            using (var s = new SourceCopy(true))
            {
                PublicationRef published = s.Copy.PublishReview(s.Request(), CancellationToken.None).Publication;
                s.Evidence.OnOpenSource = null;
                s.Evidence.OnReadPayload = null;
                s.Evidence.OnReadSeries = null;
                int sourceCalls = s.Evidence.Calls.Count;

                PublicationAnswer standing = s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None);
                FoundationAnswer foundation = s.Copy.ReadFoundation(s.ReadRequest(), CancellationToken.None);
                SeriesAnswer first = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 0, 3, s.Cut()), CancellationToken.None);
                SeriesAnswer last = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 3, 3, s.Cut()), CancellationToken.None);
                SeriesAnswer beyond = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 9, 1, s.Cut()), CancellationToken.None);
                PayloadAnswer page = s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 4, 5, s.Cut()), CancellationToken.None);
                PayloadAnswer tail = s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 8, 100, s.Cut()), CancellationToken.None);

                Assert.Equal(PublicationReadStatus.Found, standing.Status);
                Assert.Equal(published.FoundationDigest, standing.Publication.FoundationDigest);
                Assert.Equal(SealedSourceValues.ManifestDigest, standing.Publication.ManifestDigest);
                Assert.Equal(Paths(published.Files), Paths(standing.Publication.Files));
                Assert.Equal(PublicationReadStatus.Found, foundation.Status);
                ReviewBundleFormatUnitTest.SameFoundation(SourceCopy.Derive(s.Manifest), foundation.Foundation);
                Assert.Equal(Mega.TestExecution.Maintains_ExecutionRecord.OwnClosureScope.Execution, foundation.Foundation.Timeline[1].Lifecycle.ClosureScope);
                Assert.Equal("session-1", foundation.Foundation.Timeline[1].Lifecycle.ClosureTarget.SessionId);
                Assert.Null(foundation.Foundation.Timeline[1].Lifecycle.OwnClosureBegan);

                Assert.Equal(SeriesReadStatus.Read, first.Status);
                Assert.Equal(5, first.Total);
                Assert.False(first.Exhausted);
                Assert.Equal(3, first.Samples.Length);
                for (int i = 0; i < 3; i++) ReviewBundleFormatUnitTest.SameSample(s.Samples[i], first.Samples[i]);
                Assert.True(last.Exhausted);
                Assert.Equal(2, last.Samples.Length);
                ReviewBundleFormatUnitTest.SameSample(s.Samples[4], last.Samples[1]);
                Assert.Equal(SeriesReadStatus.Read, beyond.Status);
                Assert.Empty(beyond.Samples);
                Assert.True(beyond.Exhausted);

                Assert.Equal(PayloadStatus.Bytes, page.Status);
                Assert.Equal<byte>(new byte[] { 4, 5, 6, 7, 8 }, page.Bytes);
                Assert.Equal(10, page.TotalLength);
                Assert.Equal(s.A.Sha256, page.Sha256);
                Assert.Equal<byte>(new byte[] { 8, 9 }, tail.Bytes);

                Assert.Equal(PayloadStatus.Retired, Payload(s, s.B).Status);
                Assert.Equal(PayloadStatus.Retired, Payload(s, s.C).Status);
                PayloadAnswer sealedUnavailable = Payload(s, s.D);
                Assert.Equal(PayloadStatus.Unavailable, sealedUnavailable.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, sealedUnavailable.Unavailable);
                Assert.Equal(PayloadStatus.Missing, Payload(s, SealedSourceValues.Item("z", new byte[] { 9 })).Status);
                Assert.Equal(sourceCalls, s.Evidence.Calls.Count);
            }
        }

        // [Constraint] A retry finds the namespace holding this seal's bundle and answers Existing without reading
        //   the source again.
        [Fact]
        public void PublishReview_AnswersExistingOnRetry_WithoutReadingTheSource()
        {
            using (var s = new SourceCopy(true))
            {
                PublicationRef first = s.Copy.PublishReview(s.Request(), CancellationToken.None).Publication;
                int sourceCalls = s.Evidence.Calls.Count;

                PublicationResult retry = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Existing, retry.Status);
                Assert.Equal(first.FoundationDigest, retry.Publication.FoundationDigest);
                Assert.Equal(Paths(first.Files), Paths(retry.Publication.Files));
                Assert.Equal(sourceCalls, s.Evidence.Calls.Count);
            }
        }

        // [Constraint] Transient Storage uncertainty is Unavailable with nothing recorded; once the source answers,
        //   the same seal publishes Completed, never Failed.
        [Fact]
        public void PublishReview_RecoversFromStorageUncertainty_WithoutRecordingAFailure()
        {
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts["e"] = request => new PayloadAnswer(PayloadStatus.Unavailable, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.Storage);

                PublicationResult uncertain = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                PublicationAnswer between = s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None);
                s.PayloadScripts.Clear();
                PublicationResult recovered = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Unavailable, uncertain.Status);
                Assert.Null(uncertain.Failure);
                Assert.Equal(PublicationReadStatus.Absent, between.Status);
                Assert.DoesNotContain("RecordFailure", s.Store.Calls);
                Assert.Equal(PublicationStatus.Completed, recovered.Status);
            }
        }

        // [Constraint] Each non-definitive source answer (Storage, Changing, Missing series, Refused) is Unavailable
        //   with nothing written; the caller's own Expired and Cancelled stay theirs.
        [Fact]
        public void PublishReview_RecordsNothing_ForAnyNonDefinitiveSourceAnswer()
        {
            var seriesAnswers = new[] { SeriesReadStatus.Changing, SeriesReadStatus.Missing, SeriesReadStatus.Refused };
            foreach (SeriesReadStatus status in seriesAnswers)
            {
                using (var s = new SourceCopy(true))
                {
                    s.SeriesScript = request => new SeriesAnswer(status, ImmutableArray<MachineSample>.Empty, 0, false, RetainedDataUnavailableReason.None);

                    Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                    Assert.Empty(s.Root.Entries());
                }
            }
            var payloadAnswers = new[] { PayloadStatus.Expired, PayloadStatus.Cancelled, PayloadStatus.Refused };
            var expected = new[] { PublicationStatus.Expired, PublicationStatus.Cancelled, PublicationStatus.Unavailable };
            for (int i = 0; i < payloadAnswers.Length; i++)
            {
                using (var s = new SourceCopy(true))
                {
                    PayloadStatus status = payloadAnswers[i];
                    s.PayloadScripts["a"] = request => new PayloadAnswer(status, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None);

                    Assert.Equal(expected[i], s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                    Assert.Empty(s.Root.Entries());
                }
            }
        }

        // [Constraint] A payload Missing by a successful read, or sealed-missing, is SourcePayloadLost; a mismatch the
        //   source reports, or bytes whose digest this copy finds other than sealed, is SourcePayloadMismatch. The
        //   failure is recorded durably, read back as Failed, answered again on retry without reading the source,
        //   and its reason survives the published payload read.
        [Fact]
        public void PublishReview_RecordsADefinitivePayloadLoss_AndItsReasonSurvivesPublishedReads()
        {
            var cases = new Func<SourceCopy, Func<PayloadRequest, PayloadAnswer>>[]
            {
                s => request => new PayloadAnswer(PayloadStatus.Missing, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None),
                s => request => new PayloadAnswer(PayloadStatus.Unavailable, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.ExpectedDataMissing),
                s => request => new PayloadAnswer(PayloadStatus.Unavailable, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.DigestMismatch),
                s => request => new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(new byte[request.MaxBytes]), request.Item.Length, request.Item.Sha256, RetainedDataUnavailableReason.None),
            };
            var reasons = new[] { PublicationFailureReason.SourcePayloadLost, PublicationFailureReason.SourcePayloadLost, PublicationFailureReason.SourcePayloadMismatch, PublicationFailureReason.SourcePayloadMismatch };
            var survives = new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.DigestMismatch, RetainedDataUnavailableReason.DigestMismatch };
            for (int i = 0; i < cases.Length; i++)
            {
                using (var s = new SourceCopy(true))
                {
                    s.PayloadScripts["a"] = cases[i](s);

                    PublicationResult failed = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    int sourceCalls = s.Evidence.Calls.Count;
                    PublicationResult retry = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    PublicationAnswer standing = s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None);
                    PayloadAnswer read = Payload(s, s.A);
                    PayloadAnswer other = Payload(s, s.E);

                    Assert.Equal(PublicationStatus.Failed, failed.Status);
                    Assert.Null(failed.Publication);
                    Assert.Equal(reasons[i], failed.Failure.Reason);
                    Assert.Equal(SealedSourceValues.ManifestDigest, failed.Failure.ManifestDigest);
                    ReviewBundleFormatUnitTest.SameReference(s.A, Assert.Single(failed.Failure.Items));
                    Assert.Equal(PublicationStatus.Failed, retry.Status);
                    Assert.Equal(reasons[i], retry.Failure.Reason);
                    Assert.Equal(sourceCalls, s.Evidence.Calls.Count);
                    Assert.Equal(PublicationReadStatus.Failed, standing.Status);
                    Assert.Equal(reasons[i], standing.Failure.Reason);
                    Assert.Equal(PayloadStatus.Unavailable, read.Status);
                    Assert.Equal(survives[i], read.Unavailable);
                    Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, other.Unavailable);
                    Assert.Equal(new[] { SealedSourceValues.ExecutionId, SealedSourceValues.ExecutionId + "/.failure-record" }, s.Root.Entries());
                }
            }
        }

        // [Constraint] A definitive loss is recorded even when another read stays uncertain; the uncertain item is
        //   not named as lost.
        [Fact]
        public void PublishReview_RecordsTheDefinitiveLoss_WhenAnotherReadIsOnlyUncertain()
        {
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts["a"] = request => new PayloadAnswer(PayloadStatus.Missing, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None);
                s.PayloadScripts["e"] = request => new PayloadAnswer(PayloadStatus.Unavailable, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.Storage);

                PublicationResult failed = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Failed, failed.Status);
                ReviewBundleFormatUnitTest.SameReference(s.A, Assert.Single(failed.Failure.Items));
            }
        }

        // [Constraint] A pinned series confirmed missing or mismatched is SeriesUnreadable, with no payload named; the
        //   published series read keeps it ExpectedDataMissing, while a Storage answer records nothing.
        [Fact]
        public void PublishReview_RecordsAnUnreadablePinnedSeries_AndItsReasonSurvivesPublishedReads()
        {
            foreach (RetainedDataUnavailableReason reason in new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.DigestMismatch, RetainedDataUnavailableReason.Storage })
            {
                using (var s = new SourceCopy(true))
                {
                    s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Unavailable, ImmutableArray<MachineSample>.Empty, 0, false, reason);

                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    SeriesAnswer read = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);

                    if (reason == RetainedDataUnavailableReason.Storage)
                    {
                        Assert.Equal(PublicationStatus.Unavailable, result.Status);
                        Assert.Equal(SeriesReadStatus.Missing, read.Status);
                        continue;
                    }
                    Assert.Equal(PublicationStatus.Failed, result.Status);
                    Assert.Equal(PublicationFailureReason.SeriesUnreadable, result.Failure.Reason);
                    Assert.Empty(result.Failure.Items);
                    Assert.Equal(SeriesReadStatus.Unavailable, read.Status);
                    Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, read.Unavailable);
                    Assert.Empty(read.Samples);
                }
            }
        }

        // [Constraint] A source page whose total is not the sealed count establishes nothing: Unavailable, no failure.
        [Fact]
        public void PublishReview_TreatsASeriesOfAnotherTotalAsUncertain()
        {
            using (var s = new SourceCopy(true))
            {
                s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(s.Samples[0]), 4, false, RetainedDataUnavailableReason.None);

                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Root.Entries());
            }
        }

        [Fact]
        public void PublishReview_PublishesWithoutASeriesFile_WhenTheSealedSourceNamesNone_AndReadsAnswerMissing()
        {
            using (var s = new SourceCopy(false))
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                SeriesAnswer none = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);
                SeriesAnswer expected = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, new SampleSeriesReference(5, new string('5', 64), 31), 0, 1, s.Cut()), CancellationToken.None);

                Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.DoesNotContain("series", Paths(result.Publication.Files));
                Assert.DoesNotContain("ReadSeries", s.Evidence.Calls);
                Assert.Equal(SeriesReadStatus.Missing, none.Status);
                Assert.Equal(SeriesReadStatus.Unavailable, expected.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, expected.Unavailable);
            }
        }

        // [Constraint] The source must be the requested seal: not Opened, another digest or execution, or a manifest
        //   the projection refuses publishes nothing.
        [Fact]
        public void PublishReview_PublishesNothing_UnlessTheRequestedSealOpens()
        {
            var scripts = new Action<SourceCopy>[]
            {
                s => s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.NotSealed, null),
                s => s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Unavailable, null),
                s => s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, new SourceManifest(SealedSourceValues.ExecutionId, "other", 1, s.Manifest.Entries, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null)),
                s => s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, new SourceManifest("exec-2", SealedSourceValues.ManifestDigest, 1, s.Manifest.Entries, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null)),
                s => s.Projection.OnDerive = manifest => { throw new ArgumentException("not a sealed whole"); },
            };
            foreach (Action<SourceCopy> script in scripts)
            {
                using (var s = new SourceCopy(true))
                {
                    script(s);

                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                    Assert.Equal(PublicationStatus.Unavailable, result.Status);
                    Assert.Empty(s.Root.Entries());
                    Assert.DoesNotContain("ReadPayload", s.Evidence.Calls);
                }
            }
            using (var s = new SourceCopy(true))
            {
                s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Expired, null);
                Assert.Equal(PublicationStatus.Expired, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
            using (var s = new SourceCopy(true))
            {
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(null, CancellationToken.None).Status);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(new PublishRequest(s.Request().Grant, "", s.Cut()), CancellationToken.None).Status);
                Assert.Empty(s.Evidence.Calls);
            }
        }

        // [Constraint] The store's answers keep their meaning: an unobserved rename is Uncertain, a refused authority
        //   StaleAuthority, an unobserved failure write Uncertain, a withdrawn call Cancelled.
        [Fact]
        public void PublishReview_MapsTheStoresUnsettledAnswers()
        {
            using (var s = new SourceCopy(true))
            {
                s.Store.OnStage = files => new PublishOutcome(PublishOutcomeStatus.EndedUnestablished, ImmutableArray<PublishedFile>.Empty);
                Assert.Equal(PublicationStatus.Uncertain, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
            using (var s = new SourceCopy(true))
            {
                s.Tail.Answer = Mega.TestExecution.Enforces_SingleExecutionWriter.BeginTailStatus.Stale;
                Assert.Equal(PublicationStatus.StaleAuthority, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Empty(s.Root.Entries());
            }
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts["a"] = request => new PayloadAnswer(PayloadStatus.Missing, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None);
                s.Store.OnRecordFailure = record => new PublishOutcome(PublishOutcomeStatus.EndedUnestablished, ImmutableArray<PublishedFile>.Empty);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                Assert.Equal(PublicationStatus.Uncertain, result.Status);
                Assert.Null(result.Failure);
            }
            using (var s = new SourceCopy(true))
            using (var withdraw = new CancellationTokenSource())
            {
                s.PayloadScripts["a"] = request => { withdraw.Cancel(); return new PayloadAnswer(PayloadStatus.Cancelled, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None); };
                Assert.Equal(PublicationStatus.Cancelled, s.Copy.PublishReview(s.Request(), withdraw.Token).Status);
                Assert.Empty(s.Root.Entries());
            }
        }

        // [Constraint] A published copy changed or removed later is never served or restaged: the payload read is
        //   DigestMismatch, a removed series ExpectedDataMissing, and the standing and a retry Incomplete.
        [Fact]
        public void Reads_RefuseAChangedOrRemovedPublishedFile_AndARetryNeverRestagesOverIt()
        {
            using (var s = new SourceCopy(true))
            {
                s.Copy.PublishReview(s.Request(), CancellationToken.None);
                string space = s.Root.Namespace(SealedSourceValues.ExecutionId);
                File.WriteAllBytes(Path.Combine(space, "payloads", ReviewBundleFormat.PayloadPath(s.A).Substring(9)), new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 8 });

                PayloadAnswer changed = Payload(s, s.A);
                Assert.Equal(PayloadStatus.Unavailable, changed.Status);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, changed.Unavailable);
                Assert.Empty(changed.Bytes);

                File.Delete(Path.Combine(space, "series"));

                int before = s.Store.Calls.Count;
                SeriesAnswer series = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);
                PublicationResult retry = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(SeriesReadStatus.Unavailable, series.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, series.Unavailable);
                Assert.Equal(PublicationReadStatus.Incomplete, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
                Assert.Equal(PublicationStatus.Incomplete, retry.Status);
                Assert.DoesNotContain("StageVerifyRename", s.Store.Calls.GetRange(before, s.Store.Calls.Count - before));
            }
        }

        // [Constraint] Exactly-permitted reads succeed (Expected equal to the sealed series, MaxItems 1, the last
        //   index) while malformed ones are Refused and another Expected is DigestMismatch; nothing published is
        //   Missing.
        [Fact]
        public void ReadPublishedSeriesAndPayload_RefuseMalformedRequests_AndAdmitExactlyPermittedOnes()
        {
            using (var s = new SourceCopy(true))
            {
                Assert.Equal(SeriesReadStatus.Missing, s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Missing, Payload(s, s.A).Status);
                Assert.Equal(PublicationReadStatus.Absent, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
                Assert.Equal(PublicationReadStatus.Absent, s.Copy.ReadFoundation(s.ReadRequest(), CancellationToken.None).Status);
                s.Copy.PublishReview(s.Request(), CancellationToken.None);
                SampleSeriesReference same = new SampleSeriesReference(5, new string('5', 64), 31);

                SeriesAnswer exact = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, same, 4, 1, s.Cut()), CancellationToken.None);
                Assert.Equal(SeriesReadStatus.Read, exact.Status);
                Assert.True(exact.Exhausted);
                ReviewBundleFormatUnitTest.SameSample(s.Samples[4], Assert.Single(exact.Samples));
                SeriesAnswer other = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, new SampleSeriesReference(5, new string('5', 64), 32), 0, 1, s.Cut()), CancellationToken.None);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, other.Unavailable);

                var refused = new[]
                {
                    new ReadSeriesRequest(s.Binding, null, -1, 1, s.Cut()),
                    new ReadSeriesRequest(s.Binding, null, 0, 0, s.Cut()),
                    new ReadSeriesRequest(null, null, 0, 1, s.Cut()),
                    new ReadSeriesRequest(s.Binding, new SampleSeriesReference(5, new string('A', 64), 31), 0, 1, s.Cut()),
                    new ReadSeriesRequest(s.Binding, new SampleSeriesReference(-1, new string('5', 64), 31), 0, 1, s.Cut()),
                };
                foreach (ReadSeriesRequest request in refused) Assert.Equal(SeriesReadStatus.Refused, s.Copy.ReadPublishedSeries(request, CancellationToken.None).Status);
                Assert.Equal(SeriesReadStatus.Refused, s.Copy.ReadPublishedSeries(null, CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Refused, s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 0, 0, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Refused, s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, -1, 1, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PayloadStatus.Refused, s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None).Status);
                PayloadAnswer one = s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, s.A, 9, 1, s.Cut()), CancellationToken.None);
                Assert.Equal<byte>(new byte[] { 9 }, one.Bytes);
            }
        }

        private static PayloadAnswer Payload(SourceCopy s, EvidenceReference item)
        {
            return s.Copy.ReadPublishedPayload(new PayloadRequest(s.Binding, item, 0, 100, s.Cut()), CancellationToken.None);
        }

        private static string[] Paths(ImmutableArray<PublishedFile> files)
        {
            var paths = new string[files.Length];
            for (int i = 0; i < paths.Length; i++) paths[i] = files[i].RelativePath;
            return paths;
        }

        private static long[] Offsets(SourceCopy s)
        {
            var offsets = new long[s.Evidence.Payloads.Count];
            for (int i = 0; i < offsets.Length; i++) offsets[i] = s.Evidence.Payloads[i].Offset;
            return offsets;
        }
    }
}
