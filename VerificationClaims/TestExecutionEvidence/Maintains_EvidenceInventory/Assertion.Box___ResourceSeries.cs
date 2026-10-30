// ◆ Box cases for the resource series through the public box factory: batches appended and pinned, exact retries,
//   paging against the live or an expected pinned prefix, damage, unpublished bytes and the seal's verification.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Expectations come from the RecordSamples and ReadSeries Constraints, the committer's RecordSamples
    //   and ReadSeries protocol Constraints and IObligationRules.SealReadiness. The series file name and its record
    //   header (magic, body length at 72, 76 header and 32 digest bytes) are the store's private layout, named here
    //   only to place damage and unpublished bytes and to see what replaced them. BatchSequence values are assigned
    //   here as the capture submission owner would: once per pending batch, reused on its retries.
    public sealed class ResourceSeriesBoxTest : IDisposable
    {
        private const string Terminal = "terminal-1";
        private readonly MaintainsEvidenceInventorySetup _box = new MaintainsEvidenceInventorySetup();

        public void Dispose() { _box.Dispose(); }

        private string SeriesPath { get { return Path.Combine(_box.Folder, "series"); } }

        private ProducerRef Sampler(long generation = 1, string execution = MaintainsEvidenceInventorySetup.ExecutionId) { return new ProducerRef(execution, "sampler", EvidenceSourceKind.ResourceSeries, generation); }

        private static MachineSample Sample(long tick)
        {
            var observed = new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, new DateTimeOffset(2026, 10, 25, 3, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 25, 3, 0, 0, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));
            return new MachineSample(new Measured<double>(Disposition.Observed, tick / 10.0), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(tick)), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(tick * 4)),
                new Measured<long>(Disposition.Observed, tick), new Measured<long>(Disposition.Observed, 100 - tick), new Measured<long>(Disposition.Observed, 1L << 30), ImmutableArray<OwnProcessSample>.Empty, observed);
        }

        private static ImmutableArray<MachineSample> Batch(long first, int count)
        {
            MachineSample[] samples = new MachineSample[count];
            for (int i = 0; i < count; i++) samples[i] = Sample(first + i);
            return ImmutableArray.Create(samples);
        }

        private EvidenceInventoryOffer Registered(ProducerRef producer = null)
        {
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(_box.Grant, producer ?? Sampler(), _box.Cut()), CancellationToken.None).Status);
            return offer;
        }

        private SamplesAnswer Record(EvidenceInventoryOffer offer, long sequence, ImmutableArray<MachineSample> samples, ProducerRef producer = null, MonotonicCut? cut = null, WriterGrant grant = null)
        {
            return offer.Intake.RecordSamples(new SamplesRequest(grant ?? _box.Grant, producer ?? Sampler(), sequence, samples, cut ?? _box.Cut()), CancellationToken.None);
        }

        private SeriesAnswer Page(EvidenceInventoryOffer offer, long from, int max, SampleSeriesReference expected = null)
        {
            return offer.Read.ReadSeries(new ReadSeriesRequest(_box.Binding, expected, from, max, _box.Cut()), CancellationToken.None);
        }

        private SampleSeriesReference Series(EvidenceInventoryOffer offer)
        { return EvidenceSelections.Point(offer.Read, _box.Binding, _box.Cut()).Summary.Series; }

        private static long[] Ticks(SeriesAnswer answer) { return answer.Samples.Select(s => s.Observed.SourceTick).ToArray(); }

        [Fact]
        public void Batches_ArePinnedAndPaged_InOrder_AndAnEarlierPinnedPrefixStillReadsTheSameAfterAnAppend()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(SeriesReadStatus.Missing, Page(offer, 0, 10).Status);

            SamplesAnswer first = Record(offer, 0, Batch(1, 3));
            SampleSeriesReference pinned = Series(offer);
            SamplesAnswer second = Record(offer, 1, Batch(4, 2));
            SampleSeriesReference live = Series(offer);
            SeriesAnswer head = Page(offer, 0, 2);
            SeriesAnswer tail = Page(offer, 2, 10);
            SeriesAnswer prefix = Page(offer, 0, 10, pinned);
            SeriesAnswer beyond = Page(_box.Compose(), 9, 10);

            Assert.Equal(AcceptStatus.Accepted, first.Status);
            Assert.Equal(3, first.Recorded);
            Assert.Equal(AcceptStatus.Accepted, second.Status);
            Assert.Equal(3, pinned.Count);
            Assert.Equal(5, live.Count);
            Assert.NotEqual(pinned.Sha256, live.Sha256);
            Assert.True(live.Revision > pinned.Revision);
            Assert.Equal(new long[] { 1, 2 }, Ticks(head));
            Assert.False(head.Exhausted);
            Assert.Equal(5, head.Total);
            Assert.Equal(new long[] { 3, 4, 5 }, Ticks(tail));
            Assert.True(tail.Exhausted);
            Assert.Equal(new long[] { 1, 2, 3 }, Ticks(prefix));
            Assert.Equal(3, prefix.Total);
            Assert.True(prefix.Exhausted);
            Assert.Equal(SeriesReadStatus.Read, beyond.Status);
            Assert.Empty(beyond.Samples);
            Assert.True(beyond.Exhausted);
        }

        [Fact]
        public void ALostReplyRetry_AfterALaterBatch_FromAFreshComposition_IsExistingWithItsCount_AndChangesNothing()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 1, Batch(4, 2)).Status);
            SampleSeriesReference before = Series(offer);
            long log = _box.LogLength;
            long series = new FileInfo(SeriesPath).Length;

            SamplesAnswer retry = Record(_box.Compose(), 0, Batch(1, 3));
            SamplesAnswer changed = Record(_box.Compose(), 0, Batch(1, 2));
            SampleSeriesReference unchanged = Series(offer);
            long logUnchanged = _box.LogLength;
            long seriesUnchanged = new FileInfo(SeriesPath).Length;
            SamplesAnswer otherGeneration = Record(Registered(Sampler(2)), 0, Batch(1, 3), Sampler(2));
            SampleSeriesReference after = Series(offer);

            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(3, retry.Recorded);
            Assert.Equal(AcceptStatus.Refused, changed.Status);
            Assert.Equal(EvidenceRefusal.Conflict, changed.Refusal);
            Assert.Equal(AcceptStatus.Accepted, otherGeneration.Status);
            Assert.Equal(before.Count + 3, after.Count);
            Assert.Equal(before.Sha256, unchanged.Sha256);
            Assert.Equal(before.Revision, unchanged.Revision);
            Assert.Equal(before.Count, unchanged.Count);
            Assert.Equal(log, logUnchanged);
            Assert.Equal(series, seriesUnchanged);
        }

        [Fact]
        public void AnExactRetry_IsExistingAfterRetirementAndUnderAnEndedGrant_WhileANewBatchIsRefused()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, Sampler(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            long log = _box.LogLength;
            var ended = new WriterGrant(_box.Binding, "old-holder", 1, "fence-1", GrantPurpose.Live);

            SamplesAnswer retry = Record(_box.Compose(), 0, Batch(1, 2), grant: ended);
            SamplesAnswer fresh = Record(offer, 1, Batch(3, 1));

            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(2, retry.Recorded);
            Assert.Equal(AcceptStatus.Refused, fresh.Status);
            Assert.Equal(EvidenceRefusal.ProducerRetired, fresh.Refusal);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void RecordSamples_RefusesAnEmptyBatchANegativeSequenceOrAProducerOfAnotherSource_AsInvalid()
        {
            EvidenceInventoryOffer offer = Registered();

            Assert.Equal(EvidenceRefusal.Invalid, Record(offer, 0, ImmutableArray<MachineSample>.Empty).Refusal);
            Assert.Equal(EvidenceRefusal.Invalid, Record(offer, 0, default(ImmutableArray<MachineSample>)).Refusal);
            Assert.Equal(EvidenceRefusal.Invalid, Record(offer, -1, Batch(1, 1)).Refusal);
            Assert.Equal(EvidenceRefusal.Invalid, Record(offer, 0, Batch(1, 1), _box.Producer()).Refusal);
            Assert.False(File.Exists(SeriesPath));
        }

        [Fact]
        public void UnpublishedSeriesBytes_AreNeverRead_AndTheNextAppendReplacesThemWithoutTouchingTheAcceptedPrefix()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            SampleSeriesReference pinned = Series(offer);
            long accepted = new FileInfo(SeriesPath).Length;
            byte[] prefix = File.ReadAllBytes(SeriesPath);
            using (var series = new FileStream(SeriesPath, FileMode.Append)) series.Write(new byte[300], 0, 300);

            SeriesAnswer read = Page(_box.Compose(), 0, 10);
            Assert.Equal(AcceptStatus.Accepted, Record(_box.Compose(), 1, Batch(3, 1)).Status);
            byte[] now = File.ReadAllBytes(SeriesPath);

            Assert.Equal(new long[] { 1, 2 }, Ticks(read));
            Assert.Equal(prefix, now.Take(prefix.Length).ToArray());
            Assert.Equal("ENVISERS", System.Text.Encoding.ASCII.GetString(now, (int)accepted, 8));
            Assert.Equal(accepted + 76 + BitConverter.ToInt32(now, (int)accepted + 72) + 32, now.Length);
            Assert.Equal(new long[] { 1, 2, 3 }, Ticks(Page(_box.Compose(), 0, 10)));
            Assert.Equal(new long[] { 1, 2 }, Ticks(Page(_box.Compose(), 0, 10, pinned)));
        }

        [Fact]
        public void APinnedSeries_ThatIsDeletedDamagedOrMismatched_ReadsUnavailable_NeverShorterOrEmpty()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            SampleSeriesReference pinned = Series(offer);
            var wrongDigest = new SampleSeriesReference(pinned.Count, new string('a', 64), pinned.Revision);
            var wrongRevision = new SampleSeriesReference(pinned.Count, pinned.Sha256, pinned.Revision + 1);
            var tooMany = new SampleSeriesReference(pinned.Count + 1, pinned.Sha256, pinned.Revision);

            SeriesAnswer digest = Page(offer, 0, 10, wrongDigest);
            SeriesAnswer revision = Page(offer, 0, 10, wrongRevision);
            SeriesAnswer missing = Page(offer, 0, 10, tooMany);
            byte[] bytes = File.ReadAllBytes(SeriesPath);
            bytes[bytes.Length - 40] ^= 1;
            File.WriteAllBytes(SeriesPath, bytes);
            SeriesAnswer damaged = Page(offer, 0, 10);
            File.Delete(SeriesPath);
            SeriesAnswer deleted = Page(offer, 0, 10, pinned);

            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, digest.Unavailable);
            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, revision.Unavailable);
            Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, missing.Unavailable);
            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, damaged.Unavailable);
            Assert.Equal(RetainedDataUnavailableReason.ExpectedDataMissing, deleted.Unavailable);
            Assert.All(new[] { digest, revision, missing, damaged, deleted }, a => Assert.Equal(SeriesReadStatus.Unavailable, a.Status));
            Assert.All(new[] { digest, revision, missing, damaged, deleted }, a => Assert.Empty(a.Samples));
        }

        [Fact]
        public void ReadSeries_RefusesAnInvalidRangeOrExpectation_AndAHeadOfAnotherActivation()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            var otherActivation = new ExecutionBinding(_box.Root, MaintainsEvidenceInventorySetup.ExecutionId, "act-2");

            Assert.Equal(SeriesReadStatus.Refused, offer.Read.ReadSeries(null, CancellationToken.None).Status);
            Assert.Equal(SeriesReadStatus.Refused, Page(offer, -1, 10).Status);
            Assert.Equal(SeriesReadStatus.Refused, Page(offer, 0, 0).Status);
            Assert.Equal(SeriesReadStatus.Refused, Page(offer, 0, 10, new SampleSeriesReference(-1, new string('a', 64), 1)).Status);
            Assert.Equal(SeriesReadStatus.Refused, Page(offer, 0, 10, new SampleSeriesReference(1, "ABC", 1)).Status);
            Assert.Equal(SeriesReadStatus.Refused, offer.Read.ReadSeries(new ReadSeriesRequest(otherActivation, null, 0, 10, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(RetainedDataUnavailableReason.None, Page(offer, 0, 0).Unavailable);
        }

        [Fact]
        public void TwoExecutions_KeepTheirOwnSeries_AndProgressIndependently()
        {
            EvidenceInventoryOffer offer = Registered();
            var otherBinding = new ExecutionBinding(_box.Root, "exec-2", "act-1");
            var otherGrant = new WriterGrant(otherBinding, "live-holder", 3, "fence-3", GrantPurpose.Live);
            var otherSampler = new ProducerRef("exec-2", "sampler", EvidenceSourceKind.ResourceSeries, 1);
            _box.Tail.Current = otherGrant;
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(otherGrant, otherSampler, _box.Cut()), CancellationToken.None).Status);
            _box.Tail.Current = _box.Grant;

            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            _box.Tail.Current = otherGrant;
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.RecordSamples(new SamplesRequest(otherGrant, otherSampler, 0, Batch(10, 3), _box.Cut()), CancellationToken.None).Status);
            _box.Tail.Current = _box.Grant;
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 1, Batch(3, 1)).Status);

            Assert.Equal(new long[] { 1, 2, 3 }, Ticks(Page(offer, 0, 10)));
            Assert.Equal(new long[] { 10, 11, 12 }, Ticks(offer.Read.ReadSeries(new ReadSeriesRequest(otherBinding, null, 0, 10, _box.Cut()), CancellationToken.None)));
        }
        private void Terminated()
        {
            _box.History.Terminal = new TerminalSnapshot(Terminal, TerminalOutcome.Succeeded, 3, 7, MaintainsEvidenceInventorySetup.Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            _box.History.Closure = new CommandRecordingClosure(8, MaintainsEvidenceInventorySetup.Time(80));
            _box.History.Revision = 8;
        }

        // [Constraint] a sampler that recorded two batches and retired, with the handoff bound.
        private EvidenceInventoryOffer Sampled()
        {
            Terminated();
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 2)).Status);
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 1, Batch(3, 2)).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(_box.Grant, Sampler(), ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(HandoffStatus.Bound, offer.Finalization.BindHandoff(new HandoffRequest(_box.Grant, Terminal, true, _box.Cut()), CancellationToken.None).Status);
            return offer;
        }

        private SealAnswer Seal(EvidenceInventoryOffer offer) { return offer.Finalization.SealEvidenceSource(new SealRequest(_box.Grant, _box.Cut()), CancellationToken.None); }

        private string SeriesGapId { get { return Mega.SharedPrimitives.Computes_ValueDigests.ValueDigest.Of(ImmutableArray.Create(MaintainsEvidenceInventorySetup.ExecutionId, "series-unavailable", "ResourceSeries")); } }

        [Fact]
        public void TheSeal_VerifiesThePinnedSeries_AndSealsItComplete_AndALaterPinnedReadStillValidates()
        {
            EvidenceInventoryOffer offer = Sampled();
            SampleSeriesReference pinned = Series(offer);
            using (var series = new FileStream(SeriesPath, FileMode.Append)) series.Write(new byte[64], 0, 64);

            SealAnswer sealedAnswer = Seal(offer);
            SeriesAnswer later = Page(_box.Compose(), 0, 10, sealedAnswer.Manifest.Series);
            File.WriteAllBytes(SeriesPath, new byte[] { 1 });
            SeriesAnswer damagedLater = Page(_box.Compose(), 0, 10, sealedAnswer.Manifest.Series);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Equal(Completeness.Complete, sealedAnswer.Manifest.Completeness);
            Assert.Equal(pinned.Count, sealedAnswer.Manifest.Series.Count);
            Assert.Equal(pinned.Sha256, sealedAnswer.Manifest.Series.Sha256);
            Assert.Equal(pinned.Revision, sealedAnswer.Manifest.Series.Revision);
            Assert.DoesNotContain(EvidenceSelections.SourceRows(offer.Read, sealedAnswer.Manifest,
                SealedSourceList.Gaps, page => page.Gaps, _box.Cut()),
                g => g.Obligation != null && g.Obligation.Source == EvidenceSourceKind.ResourceSeries);
            Assert.Equal(new long[] { 1, 2, 3, 4 }, Ticks(later));
            Assert.Equal(SeriesReadStatus.Unavailable, damagedLater.Status);
            Assert.Equal(RetainedDataUnavailableReason.DigestMismatch, damagedLater.Unavailable);
        }

        [Fact]
        public void TheSeal_NamesARequiredSeriesGap_ForAConfirmedDamagedOrDeletedSeries_KeepingThePinnedReference()
        {
            foreach (bool deleted in new[] { false, true })
            {
                using (var box = new ResourceSeriesBoxTest())
                {
                    EvidenceInventoryOffer offer = box.Sampled();
                    SampleSeriesReference pinned = box.Series(offer);
                    if (deleted) File.Delete(box.SeriesPath);
                    else { byte[] bytes = File.ReadAllBytes(box.SeriesPath); bytes[100] ^= 1; File.WriteAllBytes(box.SeriesPath, bytes); }

                    SealAnswer sealedAnswer = box.Seal(offer);

                    Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
                    Assert.Equal(Completeness.Incomplete, sealedAnswer.Manifest.Completeness);
                    EvidenceGap gap = EvidenceSelections.SourceRows(offer.Read, sealedAnswer.Manifest,
                        SealedSourceList.Gaps, page => page.Gaps, box._box.Cut()).Single(g => g.GapId == box.SeriesGapId);
                    Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
                    Assert.Equal(GapKind.ExpectedRecordMissing, gap.Kind);
                    Assert.Equal(deleted ? "ConfirmedAbsent" : "ConfirmedMismatch", gap.Stage);
                    Assert.Equal(pinned.Sha256, sealedAnswer.Manifest.Series.Sha256);
                }
            }
        }

        [Fact]
        public void TheSeal_WaitsAsSourceUnread_WhileThePinnedSeriesCannotBeRead()
        {
            EvidenceInventoryOffer offer = Sampled();
            long log = _box.LogLength;
            SealAnswer unreadable;
            using (new FileStream(SeriesPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                unreadable = Seal(offer);
            }

            Assert.Equal(SealStatus.NotReady, unreadable.Status);
            Assert.Equal(new[] { SealNotReadyReason.SourceUnread }, unreadable.NotReady);
            Assert.Equal(log, _box.LogLength);
            Assert.Equal(SealStatus.Sealed, Seal(offer).Status);
        }

        private EvidenceInventoryOffer Counted(ReadingCountClock clock)
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(_box.Root, clock, _box.ReadLimits), _box.History, _box.Tail, _box.Qualification);
        }

        // [Constraint] reading counts follow the committer's elapsed checks on a fresh composition's exact retry: the
        //   gate, the head read, the index's series read and its rebuild decision, then the answer's own check. A check
        //   added, removed or moved changes these counts, and the Fact then fails.
        [Fact]
        public void AnExactRetry_FromAFreshComposition_IsExpiredForALapseAtEachCheck_IncludingTheIndexAndTheAnswer()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            var atZero = new MonotonicCut(0, TimeSpan.FromSeconds(30));

            SamplesAnswer atIndex = Counted(new ReadingCountClock(10)).Intake.RecordSamples(new SamplesRequest(_box.Grant, Sampler(), 0, Batch(1, 3), atZero), CancellationToken.None);
            SamplesAnswer atAnswer = Counted(new ReadingCountClock(16)).Intake.RecordSamples(new SamplesRequest(_box.Grant, Sampler(), 0, Batch(1, 3), atZero), CancellationToken.None);
            SamplesAnswer timely = Counted(new ReadingCountClock(17)).Intake.RecordSamples(new SamplesRequest(_box.Grant, Sampler(), 0, Batch(1, 3), atZero), CancellationToken.None);

            Assert.Equal(AcceptStatus.Expired, atIndex.Status);
            Assert.Equal(AcceptStatus.Expired, atAnswer.Status);
            Assert.Equal(AcceptStatus.Existing, timely.Status);
            Assert.Equal(3, timely.Recorded);
        }

        [Fact]
        public void AnAppendWhoseCommitLapsed_IsRetriedAsNewWork_AppendingExactlyOneRecord()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            long accepted = new FileInfo(SeriesPath).Length;
            int gave = 0;
            _box.Tail.AfterGiveBack = n => { if (++gave == 1) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };
            SamplesAnswer lapsed = Record(offer, 1, Batch(4, 2));
            _box.Tail.AfterGiveBack = null;
            long afterLapse = new FileInfo(SeriesPath).Length;

            SamplesAnswer retry = Record(offer, 1, Batch(4, 2));
            long afterRetry = new FileInfo(SeriesPath).Length;
            SamplesAnswer again = Record(_box.Compose(), 1, Batch(4, 2));

            Assert.Equal(AcceptStatus.Expired, lapsed.Status);
            Assert.True(afterLapse > accepted, "the lapsed attempt's append did not land");
            Assert.Equal(AcceptStatus.Accepted, retry.Status);
            Assert.Equal(2, retry.Recorded);
            Assert.Equal(afterLapse, afterRetry);
            Assert.Equal(AcceptStatus.Existing, again.Status);
            Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, Ticks(Page(offer, 0, 20)));
        }

        [Fact]
        public void ACommitPublishedAfterTheCut_IsUncertain_AndTheRetryIsExistingWithoutAppending()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            int gave = 0;
            _box.Tail.AfterGiveBack = n => { if (++gave == 2) _box.Clock.Advance(TimeSpan.FromSeconds(31)); };
            SamplesAnswer late = Record(offer, 1, Batch(4, 2));
            _box.Tail.AfterGiveBack = null;
            long series = new FileInfo(SeriesPath).Length;
            long log = _box.LogLength;

            SamplesAnswer retry = Record(offer, 1, Batch(4, 2));
            SamplesAnswer fresh = Record(_box.Compose(), 1, Batch(4, 2));

            Assert.Equal(AcceptStatus.Uncertain, late.Status);
            Assert.Equal(AcceptStatus.Existing, retry.Status);
            Assert.Equal(2, retry.Recorded);
            Assert.Equal(AcceptStatus.Existing, fresh.Status);
            Assert.Equal(series, new FileInfo(SeriesPath).Length);
            Assert.Equal(log, _box.LogLength);
        }

        [Fact]
        public void AnAppendThatCannotWrite_PinsNothing_AndTheNextAttemptIsNewWork()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            long log = _box.LogLength;
            SamplesAnswer blocked;
            using (new FileStream(SeriesPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                blocked = Record(offer, 1, Batch(4, 2));
            }
            long logAfter = _box.LogLength;

            SamplesAnswer retry = Record(offer, 1, Batch(4, 2));

            Assert.Equal(AcceptStatus.Unavailable, blocked.Status);
            Assert.Equal(log, logAfter);
            Assert.Equal(AcceptStatus.Accepted, retry.Status);
            Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, Ticks(Page(offer, 0, 20)));
        }

        [Fact]
        public void ASeriesRead_WhileThisProcessesCommitActs_AnswersChanging()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);
            SeriesAnswer during = null;
            int gave = 0;
            _box.Tail.AfterGiveBack = n => { if (++gave == 2 && during == null) during = Page(offer, 0, 10); };
            Record(offer, 1, Batch(4, 1));
            _box.Tail.AfterGiveBack = null;

            Assert.NotNull(during);
            Assert.Equal(SeriesReadStatus.Changing, during.Status);
            Assert.Equal(new long[] { 1, 2, 3, 4 }, Ticks(Page(offer, 0, 10)));
        }

        [Fact]
        public void TheSameIdentityAndCountWithOtherSamples_IsConflict_InTheSameAndAFreshComposition()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);

            SamplesAnswer changed = Record(offer, 0, Batch(10, 3));
            SamplesAnswer fresh = Record(_box.Compose(), 0, Batch(10, 3));

            Assert.Equal(AcceptStatus.Refused, changed.Status);
            Assert.Equal(EvidenceRefusal.Conflict, changed.Refusal);
            Assert.Equal(AcceptStatus.Refused, fresh.Status);
            Assert.Equal(EvidenceRefusal.Conflict, fresh.Refusal);
        }

        [Fact]
        public void APinWithANegativeRevision_IsRefused()
        {
            EvidenceInventoryOffer offer = Registered();
            Assert.Equal(AcceptStatus.Accepted, Record(offer, 0, Batch(1, 3)).Status);

            Assert.Equal(SeriesReadStatus.Refused, Page(offer, 0, 10, new SampleSeriesReference(1, new string('a', 64), -1)).Status);
        }

        [Fact]
        public void TheSeriesGap_UsesTheLowerSpelling_OfAnUpperCaseRecordedExecution()
        {
            Terminated();
            var upper = new ExecutionBinding(_box.Root, "EXEC-1", "act-1");
            var grant = new WriterGrant(upper, "live-holder", 3, "fence-3", GrantPurpose.Live);
            _box.Tail.Current = grant;
            var sampler = new ProducerRef("EXEC-1", "sampler", EvidenceSourceKind.ResourceSeries, 1);
            EvidenceInventoryOffer offer = _box.Compose();
            Assert.Equal(ProducerStatus.Registered, offer.Intake.RegisterProducer(new RegisterProducerRequest(grant, sampler, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(AcceptStatus.Accepted, offer.Intake.RecordSamples(new SamplesRequest(grant, sampler, 0, Batch(1, 2), _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(ProducerStatus.Retired, offer.Intake.RetireProducer(new RetireProducerRequest(grant, sampler, ImmutableArray<EvidenceGap>.Empty, _box.Cut()), CancellationToken.None).Status);
            Assert.Equal(HandoffStatus.Bound, offer.Finalization.BindHandoff(new HandoffRequest(grant, Terminal, true, _box.Cut()), CancellationToken.None).Status);
            File.Delete(SeriesPath);

            SealAnswer sealedAnswer = offer.Finalization.SealEvidenceSource(new SealRequest(grant, _box.Cut()), CancellationToken.None);

            Assert.Equal(SealStatus.Sealed, sealedAnswer.Status);
            Assert.Contains(EvidenceSelections.SourceRows(offer.Read, sealedAnswer.Manifest,
                SealedSourceList.Gaps, page => page.Gaps, _box.Cut()), g => g.GapId == SeriesGapId);
        }
    }
}
