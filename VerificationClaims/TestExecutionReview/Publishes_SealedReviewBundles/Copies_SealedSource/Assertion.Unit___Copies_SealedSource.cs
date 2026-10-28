// ◆ Cases for Copies_SealedSource through VerifiedSourceCopy over a real store in a scratch root and a scripted
//   sealed source: publication, its retry, definitive and transient read failures, and reads after the source is gone.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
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

        // [Constraint] OpenSource keeps the seal's original spelling. A canonical ASCII alias must work on FIRST
        //   publication, without rewriting the manifest or foundation bytes; a distinct execution remains refused.
        [Fact]
        public void PublishReview_FirstAliasCopiesTheUnchangedSeal_AndFreshReadsKeepItsBytes()
        {
            using (var s = new SourceCopy(true))
            {
                try
                {
                    var different = new ExecutionBinding(s.Binding.Root, "other-execution", s.Binding.ActivationId);
                    var wrong = new WriterGrant(different, "holder", 3, "fence", GrantPurpose.Recovery);
                    Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(new PublishRequest(wrong, s.Manifest.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                    Assert.Empty(s.Root.Entries());
                    Assert.Empty(s.Projection.Derived);

                    var alias = new ExecutionBinding(s.Binding.Root, "EXEC-1", s.Binding.ActivationId);
                    var grant = new WriterGrant(alias, "holder", 3, "fence", GrantPurpose.Recovery);
                    byte[] expectedFoundation = ReviewBundleFormat.EncodeFoundation(SourceCopy.Derive(s.Manifest));
                    PublicationResult published = s.Copy.PublishReview(new PublishRequest(grant, s.Manifest.ManifestDigest, s.Cut()), CancellationToken.None);

                    Assert.Equal(PublicationStatus.Completed, published.Status);
                    Assert.Equal("exec-1", s.Manifest.ExecutionId);
                    Assert.Equal(SealedSourceValues.ManifestDigest, s.Manifest.ManifestDigest);
                    Assert.Same(s.Manifest, Assert.Single(s.Projection.Derived));
                    Assert.Equal("EXEC-1", s.Evidence.Opened[1].Binding.ExecutionId);
                    Assert.Equal(expectedFoundation, File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), "foundation")));
                    Assert.Equal(SourceCopy.PayloadA, File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.A))));

                    s.Evidence.OnOpenSource = null;
                    s.Evidence.OnReadPayload = null;
                    s.Evidence.OnReadSeries = null;
                    var fresh = new VerifiedSourceCopy(s.Evidence, s.Projection, new PublicationStore(s.Root.Path, s.Tail, s.Clock));
                    foreach (ExecutionBinding binding in new[] { s.Binding, alias })
                    {
                        var read = new ReadPublicationRequest(binding, s.Cut());
                        Assert.Equal(PublicationReadStatus.Found, fresh.ReadPublication(read, CancellationToken.None).Status);
                        FoundationAnswer foundation = fresh.ReadFoundation(read, CancellationToken.None);
                        Assert.Equal(PublicationReadStatus.Found, foundation.Status);
                        Assert.Equal(s.Manifest.ManifestDigest, foundation.Foundation.SourceManifestDigest);
                        Assert.Equal<byte>(SourceCopy.PayloadA, fresh.ReadPublishedPayload(new PayloadRequest(binding, s.A, 0, 100, s.Cut()), CancellationToken.None).Bytes);
                    }
                    Assert.Equal(PublicationStatus.Existing, fresh.PublishReview(new PublishRequest(grant, s.Manifest.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                    Assert.Equal(0, s.Tail.Open);
                }
                catch
                {
                    s.Root.Preserve();
                    throw;
                }
            }
        }

        // [Constraint] Exactly the copied payloads are read, each asked for whole and paged from offset 0 only as the
        //   source answers less, and the series with the sealed reference as Expected; the bundle holds the derived
        //   foundation, the series and those payloads, and nothing else.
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
                Assert.Equal(new long[] { 10, 7, 4, 1, 7, 4, 1 }, Asked(s));
                Assert.Same(s.Manifest, Assert.Single(s.Projection.Derived));
                Assert.Equal(new long[] { 0, 2, 4 }, new[] { s.Evidence.SeriesPages[0].FromIndex, s.Evidence.SeriesPages[1].FromIndex, s.Evidence.SeriesPages[2].FromIndex });

                string space = s.Root.Namespace(SealedSourceValues.ExecutionId);
                Assert.Equal(SourceCopy.PayloadA, File.ReadAllBytes(Path.Combine(space, "payloads", ReviewBundleFormat.PayloadPath(s.A).Substring(9))));
                SameFoundation(SourceCopy.Derive(s.Manifest), ReviewBundleFormat.DecodeFoundation(File.ReadAllBytes(Path.Combine(space, "foundation"))));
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
                SameFoundation(SourceCopy.Derive(s.Manifest), foundation.Foundation);
                Assert.Equal(Mega.TestExecution.Maintains_ExecutionRecord.OwnClosureScope.Execution, foundation.Foundation.Timeline[1].Lifecycle.ClosureScope);
                Assert.Equal("session-1", foundation.Foundation.Timeline[1].Lifecycle.ClosureTarget.SessionId);
                Assert.Null(foundation.Foundation.Timeline[1].Lifecycle.OwnClosureBegan);

                Assert.Equal(SeriesReadStatus.Read, first.Status);
                Assert.Equal(5, first.Total);
                Assert.False(first.Exhausted);
                Assert.Equal(3, first.Samples.Length);
                for (int i = 0; i < 3; i++) SameSample(s.Samples[i], first.Samples[i]);
                Assert.True(last.Exhausted);
                Assert.Equal(2, last.Samples.Length);
                SameSample(s.Samples[4], last.Samples[1]);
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
                    SameReference(s.A, Assert.Single(failed.Failure.Items));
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
                SameReference(s.A, Assert.Single(failed.Failure.Items));
            }
        }

        // [Constraint] A pinned series confirmed missing (ExpectedDataMissing) is SeriesUnreadable and one confirmed
        //   changed (DigestMismatch) is SeriesMismatch, with no payload named; the durable record, its standing read and
        //   the published series read keep lost apart from changed, while a Storage answer records nothing.
        [Fact]
        public void PublishReview_RecordsALostOrChangedPinnedSeries_AndItsReasonSurvivesPublishedReads()
        {
            var answers = new[] { RetainedDataUnavailableReason.ExpectedDataMissing, RetainedDataUnavailableReason.DigestMismatch, RetainedDataUnavailableReason.Storage };
            var recorded = new[] { PublicationFailureReason.SeriesUnreadable, PublicationFailureReason.SeriesMismatch };
            for (int i = 0; i < answers.Length; i++)
            {
                using (var s = new SourceCopy(true))
                {
                    RetainedDataUnavailableReason reason = answers[i];
                    s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Unavailable, ImmutableArray<MachineSample>.Empty, 0, false, reason);

                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    PublicationAnswer standing = s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None);
                    SeriesAnswer read = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);
                    SeriesAnswer expected = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 0, 1, s.Cut()), CancellationToken.None);

                    if (reason == RetainedDataUnavailableReason.Storage)
                    {
                        Assert.Equal(PublicationStatus.Unavailable, result.Status);
                        Assert.Equal(SeriesReadStatus.Missing, read.Status);
                        continue;
                    }
                    Assert.Equal(PublicationStatus.Failed, result.Status);
                    Assert.Equal(recorded[i], result.Failure.Reason);
                    Assert.Empty(result.Failure.Items);
                    Assert.Equal(PublicationReadStatus.Failed, standing.Status);
                    Assert.Equal(recorded[i], standing.Failure.Reason);
                    Assert.Equal(recorded[i], ReviewBundleFormat.DecodeFailure(File.ReadAllBytes(Path.Combine(s.Root.Namespace(SealedSourceValues.ExecutionId), ".failure-record"))).Reason);
                    foreach (SeriesAnswer answer in new[] { read, expected })
                    {
                        Assert.Equal(SeriesReadStatus.Unavailable, answer.Status);
                        Assert.Equal(reason, answer.Unavailable);
                        Assert.Empty(answer.Samples);
                    }
                }
            }
        }

        // [Constraint] The recorded Reason is the first cause only: with payload a changed, payload e lost and the
        //   series changed, the record is SourcePayloadMismatch over a and e; a's published read is DigestMismatch, while
        //   e and the series, whose causes the record does not name, read as the failed bundle's ExpectedDataMissing.
        [Fact]
        public void PublishReview_RecordsOnlyTheFirstCause_AndInfersNoOtherItemsOrSeriesCause()
        {
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts["a"] = request => new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(new byte[request.MaxBytes]), request.Item.Length, request.Item.Sha256, RetainedDataUnavailableReason.None);
                s.PayloadScripts["e"] = request => new PayloadAnswer(PayloadStatus.Missing, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None);
                s.SeriesScript = request => new SeriesAnswer(SeriesReadStatus.Unavailable, ImmutableArray<MachineSample>.Empty, 0, false, RetainedDataUnavailableReason.DigestMismatch);

                PublicationResult failed = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                PublicationAnswer standing = s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None);
                PayloadAnswer first = Payload(s, s.A);
                PayloadAnswer second = Payload(s, s.E);
                SeriesAnswer series = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);

                Assert.Equal(PublicationStatus.Failed, failed.Status);
                Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, failed.Failure.Reason);
                Assert.Equal(2, failed.Failure.Items.Length);
                SameReference(s.A, failed.Failure.Items[0]);
                SameReference(s.E, failed.Failure.Items[1]);
                Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, standing.Failure.Reason);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, first.Unavailable);
                Assert.Equal(PayloadStatus.Unavailable, second.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, second.Unavailable);
                Assert.Equal(SeriesReadStatus.Unavailable, series.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, series.Unavailable);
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

        // [Constraint] With no sealed series nothing is read or published for it; a read without Expected is Missing,
        //   one with an Expected the seal does not name is DigestMismatch.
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
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, expected.Unavailable);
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

        // [Constraint] A namespace already holding another seal's bundle or failure record is Unavailable: the source
        //   is not read, nothing is staged or recorded, and the namespace stays as it was; this seal's own bundle or
        //   record left by another writer is Existing or Failed with that record.
        [Fact]
        public void PublishReview_AdoptsNoOtherSealsBundleOrFailureRecord()
        {
            const string other = "manifest-digest-2";
            var cases = new[]
            {
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Publish(w, s, FoundationOnly(s, other))), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Unavailable },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Record(w, s, Failure(other, PublicationFailureReason.SourcePayloadLost, s.A))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Unavailable },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Publish(w, s, FoundationOnly(s, SealedSourceValues.ManifestDigest))), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Existing },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Record(w, s, Failure(SealedSourceValues.ManifestDigest, PublicationFailureReason.SeriesMismatch))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Failed },
            };
            foreach (var c in cases)
            {
                using (var s = new SourceCopy(true))
                {
                    Compete(s, store => c.Write(store, s), c.Done);
                    string[] before = s.Root.Entries();

                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                    Assert.Equal(c.Status, result.Status);
                    Assert.Empty(s.Evidence.Calls);
                    Assert.Equal(new[] { "Read" }, s.Store.Calls.ToArray());
                    Assert.Equal(before, s.Root.Entries());
                    if (c.Status == PublicationStatus.Unavailable)
                    {
                        Assert.Null(result.Publication);
                        Assert.Null(result.Failure);
                    }
                    if (c.Status == PublicationStatus.Existing) Assert.Equal(SealedSourceValues.ManifestDigest, result.Publication.ManifestDigest);
                    if (c.Status == PublicationStatus.Failed) Assert.Equal(PublicationFailureReason.SeriesMismatch, result.Failure.Reason);
                }
            }
        }

        // [Constraint] A competitor's write placed between the standing read and this call's own write is settled by
        //   the store and answered from the namespace read back: for the staging, an equal bundle is Existing with its
        //   files, this seal's recorded failure Failed with that record, and another seal's record or bundle
        //   Unavailable; for the failure write, an equal record is Failed, this seal's different record Failed with
        //   the competitor's record, this seal's bundle Existing, and another seal's record or bundle Unavailable.
        [Fact]
        public void PublishReview_SettlesACompetitorsWrite_FromTheNamespaceReadBack()
        {
            const string other = "manifest-digest-2";
            var stage = new[]
            {
                new { Write = (Func<PublicationStore, SourceCopy, ImmutableArray<StagedFile>, PublishOutcome>)((w, s, files) => Publish(w, s, files)), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Existing, Reason = (PublicationFailureReason?)null },
                new { Write = (Func<PublicationStore, SourceCopy, ImmutableArray<StagedFile>, PublishOutcome>)((w, s, files) => Record(w, s, Failure(SealedSourceValues.ManifestDigest, PublicationFailureReason.SourcePayloadLost, s.E))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Failed, Reason = (PublicationFailureReason?)PublicationFailureReason.SourcePayloadLost },
                new { Write = (Func<PublicationStore, SourceCopy, ImmutableArray<StagedFile>, PublishOutcome>)((w, s, files) => Record(w, s, Failure(other, PublicationFailureReason.SourcePayloadLost, s.E))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Unavailable, Reason = (PublicationFailureReason?)null },
                new { Write = (Func<PublicationStore, SourceCopy, ImmutableArray<StagedFile>, PublishOutcome>)((w, s, files) => Publish(w, s, FoundationOnly(s, other))), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Unavailable, Reason = (PublicationFailureReason?)null },
            };
            foreach (var c in stage)
            {
                using (var s = new SourceCopy(true))
                {
                    s.Store.BeforeWrite = files => Compete(s, store => c.Write(store, s, files), c.Done);

                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                    Assert.Equal(c.Status, result.Status);
                    Assert.Equal("StageVerifyRename", s.Store.Calls[1]);
                    Assert.Equal(c.Reason, result.Failure == null ? (PublicationFailureReason?)null : result.Failure.Reason);
                    if (c.Status == PublicationStatus.Existing)
                    {
                        Assert.Equal(4, result.Publication.Files.Length);
                        Assert.Equal(PublicationReadStatus.Found, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
                    }
                    else
                    {
                        Assert.Null(result.Publication);
                        Assert.Equal("Read", s.Store.Calls[s.Store.Calls.Count - 1]);
                    }
                    if (c.Reason != null) SameReference(s.E, Assert.Single(result.Failure.Items));
                }
            }
            var record = new[]
            {
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Record(w, s, Failure(SealedSourceValues.ManifestDigest, PublicationFailureReason.SourcePayloadLost, s.A))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Failed, Reason = (PublicationFailureReason?)PublicationFailureReason.SourcePayloadLost },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Record(w, s, Failure(SealedSourceValues.ManifestDigest, PublicationFailureReason.SeriesMismatch))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Failed, Reason = (PublicationFailureReason?)PublicationFailureReason.SeriesMismatch },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Record(w, s, Failure(other, PublicationFailureReason.SourcePayloadLost, s.A))), Done = PublishOutcomeStatus.FailureRecorded, Status = PublicationStatus.Unavailable, Reason = (PublicationFailureReason?)null },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Publish(w, s, FoundationOnly(s, SealedSourceValues.ManifestDigest))), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Existing, Reason = (PublicationFailureReason?)null },
                new { Write = (Func<PublicationStore, SourceCopy, PublishOutcome>)((w, s) => Publish(w, s, FoundationOnly(s, other))), Done = PublishOutcomeStatus.Published, Status = PublicationStatus.Unavailable, Reason = (PublicationFailureReason?)null },
            };
            foreach (var c in record)
            {
                using (var s = new SourceCopy(true))
                {
                    s.PayloadScripts["a"] = request => new PayloadAnswer(PayloadStatus.Missing, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.None);
                    s.Store.BeforeWrite = files => Compete(s, store => c.Write(store, s), c.Done);
                    PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);
                    string[] competitor = s.Root.Entries();

                    Assert.Equal(c.Status, result.Status);
                    Assert.Equal("RecordFailure", s.Store.Calls[1]);
                    Assert.Equal(c.Reason, result.Failure == null ? (PublicationFailureReason?)null : result.Failure.Reason);
                    if (c.Status == PublicationStatus.Existing) Assert.Equal(SealedSourceValues.ManifestDigest, result.Publication.ManifestDigest);
                    else Assert.Null(result.Publication);
                    if (c.Done == PublishOutcomeStatus.Published) Assert.DoesNotContain(SealedSourceValues.ExecutionId + "/.failure-record", competitor);
                }
            }
        }

        // [Constraint] Bytes whose digest verified but which this format version cannot decode are definitive, never
        //   transient: an undecodable foundation or failure record is Incomplete (publication, standing, foundation),
        //   and the series or payload reads of such a bundle, or an undecodable series file, are DigestMismatch.
        [Fact]
        public void VerifiedButUndecodableFiles_AreIncompleteOrDigestMismatch_NeverStorage()
        {
            byte[] junk = { 1, 2, 3 };
            using (var s = new SourceCopy(true))
            {
                Compete(s, store => Publish(store, s, ImmutableArray.Create(Staged(ReviewBundleFormat.FoundationPath, junk))), PublishOutcomeStatus.Published);

                Assert.Equal(PublicationStatus.Incomplete, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(PublicationReadStatus.Incomplete, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
                Assert.Equal(PublicationReadStatus.Incomplete, s.Copy.ReadFoundation(s.ReadRequest(), CancellationToken.None).Status);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None).Unavailable);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, Payload(s, s.A).Unavailable);
                Assert.Empty(s.Evidence.Calls);
            }
            using (var s = new SourceCopy(true))
            {
                ImmutableArray<StagedFile> foundation = FoundationOnly(s, SealedSourceValues.ManifestDigest);
                Compete(s, store => Publish(store, s, ImmutableArray.Create(foundation[0], Staged(ReviewBundleFormat.SeriesPath, junk))), PublishOutcomeStatus.Published);

                SeriesAnswer series = s.Copy.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, null, 0, 1, s.Cut()), CancellationToken.None);

                Assert.Equal(SeriesReadStatus.Unavailable, series.Status);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, series.Unavailable);
                Assert.Equal(PublicationReadStatus.Found, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
            }
            using (var s = new SourceCopy(true))
            {
                Compete(s, store => Record(store, s, junk), PublishOutcomeStatus.FailureRecorded);

                Assert.Equal(PublicationStatus.Incomplete, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                Assert.Equal(PublicationReadStatus.Incomplete, s.Copy.ReadPublication(s.ReadRequest(), CancellationToken.None).Status);
                Assert.Empty(s.Evidence.Calls);
            }
        }

        // [Constraint] The payload read serves only the binding's execution (ASCII case aside) and the requested
        //   inventory revision: an item naming another execution or revision with the same id, generation, length and
        //   digest is Missing with no bytes; the same item spelled in another ASCII case is served, and when no copy is
        //   read the standing answers it as it answers the sealed spelling (Retired, ExpectedDataMissing, and the
        //   recorded first item's DigestMismatch).
        [Fact]
        public void ReadPublishedPayload_ServesOnlyTheBindingsExecutionAndTheRequestedRevision()
        {
            using (var s = new SourceCopy(true))
            {
                s.Copy.PublishReview(s.Request(), CancellationToken.None);

                PayloadAnswer otherExecution = Payload(s, new EvidenceReference("exec-2", s.A.ItemId, s.A.InventoryRevision, s.A.Generation, s.A.Length, s.A.Sha256));
                PayloadAnswer otherRevision = Payload(s, new EvidenceReference(s.A.ExecutionId, s.A.ItemId, s.A.InventoryRevision + 1, s.A.Generation, s.A.Length, s.A.Sha256));
                PayloadAnswer otherCase = Payload(s, new EvidenceReference("EXEC-1", s.A.ItemId, s.A.InventoryRevision, s.A.Generation, s.A.Length, s.A.Sha256));

                Assert.Equal(PayloadStatus.Missing, otherExecution.Status);
                Assert.Empty(otherExecution.Bytes);
                Assert.Equal(PayloadStatus.Missing, otherRevision.Status);
                Assert.Empty(otherRevision.Bytes);
                Assert.Equal(PayloadStatus.Bytes, otherCase.Status);
                Assert.Equal<byte>(SourceCopy.PayloadA, otherCase.Bytes);
                Assert.Equal(PayloadStatus.Retired, Payload(s, Upper(s.B)).Status);
                Assert.Equal(PayloadStatus.Retired, Payload(s, Upper(s.C)).Status);
                PayloadAnswer sealedUnavailable = Payload(s, Upper(s.D));
                Assert.Equal(PayloadStatus.Unavailable, sealedUnavailable.Status);
                Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, sealedUnavailable.Unavailable);
            }
            using (var s = new SourceCopy(true))
            {
                s.PayloadScripts["a"] = request => new PayloadAnswer(PayloadStatus.Unavailable, ImmutableArray<byte>.Empty, 0, null, RetainedDataUnavailableReason.DigestMismatch);
                Assert.Equal(PublicationStatus.Failed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);

                PayloadAnswer failed = Payload(s, Upper(s.A));

                Assert.Equal(PayloadStatus.Unavailable, failed.Status);
                Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, failed.Unavailable);
            }
        }

        // [Constraint] An item longer than the runtime's byte-array bound (0x7FFFFFC7) answers a status, never an
        //   exception: its published read is Missing (nothing published, or not indexed), as is an item at the bound
        //   with no copy, and a sealed entry beyond the bound is never requested from the source, so publication is
        //   Unavailable with nothing written. Whether a buffer is allocated before the file is found is not observable
        //   here (an array at the bound can be allocated).
        [Fact]
        public void ItemsBeyondTheArrayBound_AnswerAStatus_AndAreNeverRequested()
        {
            const long Bound = 0x7FFFFFC7;
            using (var s = new SourceCopy(true))
            {
                foreach (long length in new[] { Bound + 1, int.MaxValue })
                    Assert.Equal(PayloadStatus.Missing, Payload(s, new EvidenceReference(SealedSourceValues.ExecutionId, "big", 11, "gen-big", length, new string('b', 64))).Status);
                s.Copy.PublishReview(s.Request(), CancellationToken.None);
                foreach (long length in new[] { Bound, Bound + 1, int.MaxValue })
                    Assert.Equal(PayloadStatus.Missing, Payload(s, new EvidenceReference(SealedSourceValues.ExecutionId, "big", 11, "gen-big", length, new string('b', 64))).Status);
            }
            using (var s = new SourceCopy(true))
            {
                var big = new EvidenceReference(SealedSourceValues.ExecutionId, "big", 11, "gen-big", Bound + 1, new string('b', 64));
                IndexEntry indexed = SealedSourceValues.Entry(big, SealedPayload.Present, true);
                var entries = s.Manifest.Entries.Add(new ManifestEntry(big, indexed.Producer, indexed.Occurrence, indexed.Uses, SealedPayload.Present, true));
                var manifest = new SourceManifest(SealedSourceValues.ExecutionId, SealedSourceValues.ManifestDigest, 40, entries, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, s.Manifest.Series, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);
                s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, manifest);
                s.PayloadScripts["big"] = request => new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create((byte)1), request.Item.Length, request.Item.Sha256, RetainedDataUnavailableReason.None);

                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Unavailable, result.Status);
                Assert.Null(result.Failure);
                foreach (PayloadRequest asked in s.Evidence.Payloads) Assert.NotEqual("big", asked.Item.ItemId);
                Assert.Empty(s.Root.Entries());
            }
        }

        // [Constraint] A buffer is allocated only once the first page of what it holds has arrived: a payload read of an
        //   absent copy declared 512 MiB long, and a publication whose sealed series of 64 Mi samples the source cannot
        //   answer, allocate far less than that before their first read. Allocation is observed through the
        //   AppDomain's allocated-bytes monitor at the first ReadFile or ReadSeries call; half the buffer's size is the
        //   margin for other cases' concurrent allocations.
        [Fact]
        public void Buffers_AreAllocatedOnlyAfterTheirFirstPageArrives()
        {
            const long Declared = 512L * 1024 * 1024;
            using (var s = new SourceCopy(true))
            {
                s.Copy.PublishReview(s.Request(), CancellationToken.None);
                long before = Allocated();
                long atFirstRead = -1;
                s.Store.OnReadFile = () => { if (atFirstRead < 0) atFirstRead = Allocated() - before; };

                PayloadAnswer absent = Payload(s, new EvidenceReference(SealedSourceValues.ExecutionId, "large", 11, "gen-large", Declared, new string('c', 64)));

                Assert.Equal(PayloadStatus.Missing, absent.Status);
                Assert.InRange(atFirstRead, 0, Declared / 2);
            }
            using (var s = new SourceCopy(true))
            {
                const long Samples = 64L * 1024 * 1024;
                var series = new SampleSeriesReference(Samples, new string('6', 64), 1);
                var manifest = new SourceManifest(SealedSourceValues.ExecutionId, SealedSourceValues.ManifestDigest, 40, s.Manifest.Entries, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, series, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);
                s.Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, manifest);
                long before = 0;
                long atFirstRead = -1;
                s.SeriesScript = request =>
                {
                    if (atFirstRead < 0) atFirstRead = Allocated() - before;
                    return new SeriesAnswer(SeriesReadStatus.Unavailable, ImmutableArray<MachineSample>.Empty, 0, false, RetainedDataUnavailableReason.Storage);
                };
                before = Allocated();

                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Unavailable, result.Status);
                Assert.Single(s.Evidence.SeriesPages);
                Assert.InRange(atFirstRead, 0, Samples * IntPtr.Size / 2);
            }
        }

        private static long Allocated()
        {
            AppDomain.MonitoringIsEnabled = true;
            return AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
        }

        // [Constraint] A publication root too long for the store's path budget is not a sealed-source loss: PublishReview
        //   answers Unavailable with no Failure and no reference, and nothing is written or recorded under that root;
        //   the same seal publishes Completed at a root within the budget.
        [Fact]
        public void PublishReview_AtARootBeyondThePathBudget_IsUnavailable_AndRecordsNoFailure()
        {
            using (var s = new SourceCopy(true))
            {
                const int DeepLength = 140;
                Assert.True(s.Root.Path.Length + 2 <= DeepLength, "the case's temporary root is too long for a " + DeepLength + "-character publication root");
                string deep = Path.Combine(s.Root.Path, new string('d', DeepLength - s.Root.Path.Length - 1));
                Directory.CreateDirectory(deep);
                var copy = new VerifiedSourceCopy(s.Evidence, s.Projection, new PublicationStore(deep, s.Tail, s.Clock));

                PublicationResult refused = copy.PublishReview(s.Request(), CancellationToken.None);
                PublicationResult healthy = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Unavailable, refused.Status);
                Assert.Null(refused.Failure);
                Assert.Null(refused.Publication);
                Assert.Empty(Directory.GetFileSystemEntries(deep));
                Assert.Contains("ReadPayload", s.Evidence.Calls);
                Assert.Equal(PublicationStatus.Completed, healthy.Status);
            }
        }

        private static EvidenceReference Upper(EvidenceReference item)
        {
            return new EvidenceReference("EXEC-1", item.ItemId, item.InventoryRevision, item.Generation, item.Length, item.Sha256);
        }

        // [Constraint] A source that answers each item whole is read once per copied payload, from offset 0 for its
        //   whole length, and the bundle holds those exact bytes.
        [Fact]
        public void PublishReview_RequestsEachPayloadWholeInOneCall()
        {
            using (var s = new SourceCopy(true))
            {
                s.PayloadPage = int.MaxValue;

                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None);

                Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(new long[] { 0, 0 }, Offsets(s));
                Assert.Equal(new long[] { s.A.Length, s.E.Length }, Asked(s));
                Assert.Equal(SourceCopy.PayloadE, File.ReadAllBytes(Path.Combine(s.Root.Namespace(SealedSourceValues.ExecutionId), "payloads", ReviewBundleFormat.PayloadPath(s.E).Substring(9))));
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
                SameSample(s.Samples[4], Assert.Single(exact.Samples));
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

        private static long[] Asked(SourceCopy s)
        {
            var asked = new long[s.Evidence.Payloads.Count];
            for (int i = 0; i < asked.Length; i++) asked[i] = s.Evidence.Payloads[i].MaxBytes;
            return asked;
        }

        // [Constraint] a competitor's store over the same root, with its own tail and clock, so its writes land in
        //   the namespace exactly where a case places them.
        private static void Compete(SourceCopy s, Func<PublicationStore, PublishOutcome> write, PublishOutcomeStatus expected)
        {
            var clock = new SteppingClock();
            var competitor = new PublicationStore(s.Root.Path, new ScriptedExecutionWriteTail(), clock);
            Assert.Equal(expected, write(competitor).Status);
        }

        private static PublishOutcome Publish(PublicationStore store, SourceCopy s, ImmutableArray<StagedFile> files)
        {
            return store.StageVerifyRename(s.Request().Grant, SealedSourceValues.ExecutionId, files, new MonotonicCut(1000, TimeSpan.FromMinutes(1)), CancellationToken.None);
        }

        private static PublishOutcome Record(PublicationStore store, SourceCopy s, byte[] record)
        {
            return store.RecordFailure(s.Request().Grant, SealedSourceValues.ExecutionId, record, new MonotonicCut(1000, TimeSpan.FromMinutes(1)), CancellationToken.None);
        }

        // [Constraint] a bundle holding only a foundation derived for the given seal, as a competitor would publish it.
        private static ImmutableArray<StagedFile> FoundationOnly(SourceCopy s, string manifestDigest)
        {
            byte[] foundation = ReviewBundleFormat.EncodeFoundation(SealedSourceValues.Foundation(manifestDigest, s.Manifest.Series, ImmutableArray<IndexEntry>.Empty));
            return ImmutableArray.Create(Staged(ReviewBundleFormat.FoundationPath, foundation));
        }

        private static StagedFile Staged(string path, byte[] bytes)
        {
            return new StagedFile(path, ImmutableArray.Create(bytes), bytes.Length, ReviewBundleFormat.Sha256(bytes));
        }

        private static byte[] Failure(string manifestDigest, PublicationFailureReason reason, params EvidenceReference[] items)
        {
            return ReviewBundleFormat.EncodeFailure(new PublicationFailure(reason, ImmutableArray.Create(items), manifestDigest));
        }
        private static void SameFoundation(ReviewFoundation expected, ReviewFoundation actual)
        {
            Assert.Equal<string>(ReviewFieldView.Of(expected), ReviewFieldView.Of(actual));
        }

        private static void SameReference(EvidenceReference expected, EvidenceReference actual)
        {
            Assert.Equal<string>(ReviewFieldView.Of(expected), ReviewFieldView.Of(actual));
        }

        private static void SameSample(MachineSample expected, MachineSample actual)
        {
            Assert.Equal<string>(ReviewFieldView.Of(expected), ReviewFieldView.Of(actual));
        }
    }
}
