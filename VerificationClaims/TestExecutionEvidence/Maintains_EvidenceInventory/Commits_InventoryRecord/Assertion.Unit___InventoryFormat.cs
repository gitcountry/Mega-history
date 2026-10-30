// ◆ Codec regressions at real bounded row/census/seal seams; original Fact identities retain their intent.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] no test Fold/Apply, ledger model or aggregate manifest. Structural claims use native row scans;
    //   logical claims use the actual bounded reader; once/sample laws use the bounded census computation.
    public sealed partial class InventoryFormatUnitTest
    {
        private const string Root = "D:\\owned-root";
        private static readonly ExecutionBinding Binding = InventorySpecimen.Binding(Root);
        private static readonly InventoryHead Genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
        private static List<byte[]> Frames(ExecutionBinding binding, params InventoryDelta[] deltas)
        {
            var result = new List<byte[]>(); string previous = InventoryFormat.GenesisDigest;
            for (int i = 0; i < deltas.Length; i++)
            { byte[] frame = InventoryFormat.EncodeFrame(binding, i + 1, deltas[i], previous); result.Add(frame); previous = InventoryFormat.FrameDigest(frame); }
            return result;
        }
        private static byte[] Join(IList<byte[]> frames) { return Concat(frames.ToArray()); }
        private static InventoryHead HeadOf(IList<byte[]> frames)
        { return new InventoryHead(BitConverter.ToInt64(frames[frames.Count - 1], 12), Join(frames).Length, InventoryFormat.FrameDigest(frames[frames.Count - 1])); }
        private static EvidenceReadPage Ready(InventoryCodecProbe p, EvidenceReadSelection selection, long from = 0, InventoryReadPin pin = null)
        { EvidenceAnswer a = p.Read(selection, from, pin); Assert.True(a.Status == EvidenceReadStatus.Ready, a.Status + "/" + a.Issue); Assert.NotNull(a.Page); return a.Page; }
        private static void Corrupt(EvidenceAnswer a)
        { Assert.Equal(EvidenceReadStatus.Unavailable, a.Status); Assert.Equal(SourceReadIssue.Corrupt, a.Issue); Assert.Null(a.Page); }
        private static InventoryDelta Jobs(params JobSummary[] jobs)
        { return new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty,
            ImmutableArray<EvidenceGap>.Empty, 0, ImmutableArray.Create(jobs), null, null, ImmutableArray<CleanupDuty>.Empty); }
        private static JobSummary Job(string id, JobDisposition disposition)
        { return new JobSummary(new JobRef("exec-1", id, "trig-1", 1), InventorySpecimen.Producer(), Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.BlockingFailure,
            disposition, PendingReason.None, null, null, ImmutableArray<JobWindow>.Empty, null, null); }

        [Fact]
        public void DescribeFrame_UsesOnlyTheHeader_AdmitsLengthBeforeBodyAllocation_AndDoesNotValidateTheFrame()
        {
            byte[] frame = OldSealFrame.Bytes(), header = Slice(frame, 0, 56);
            InventoryFrameMetadata m = InventoryFormat.DescribeFrame(header, frame.Length);
            Assert.NotNull(m); Assert.Equal(1, m.Version); Assert.Equal(1, m.Revision); Assert.Equal(InventoryFormat.GenesisDigest, m.PreviousDigest);
            Assert.Equal(frame.Length - 88, m.BodyLength); Assert.Equal(frame.Length, m.FrameLength);
            Assert.Null(InventoryFormat.DescribeFrame(header, frame.Length - 1)); Assert.Null(InventoryFormat.DescribeFrame(Slice(header, 0, 55), frame.Length));
            PutInt32(header, 52, int.MaxValue); long large = (long)int.MaxValue + 88;
            Assert.Equal(large, InventoryFormat.DescribeFrame(header, large).FrameLength); Assert.Null(InventoryFormat.DescribeFrame(header, large - 1));
            PutInt32(header, 52, int.MinValue); Assert.Null(InventoryFormat.DescribeFrame(header, large));
        }

        [Fact]
        public void Fold_OfEncodedFrames_ReproducesEveryFieldExactly()
        {
            using (var p = new InventoryCodecProbe())
            {
                p.Publish(Frames(p.Binding, InventorySpecimen.Sequence())); int producers = 0, items = 0, qualifications = 0, gaps = 0, cleanup = 0, uses = 0;
                Assert.Equal(InventoryRowScanStatus.Complete, p.Scan(row =>
                {
                    if (row.Kind == InventoryLogRowKind.Producer) { producers++; Assert.Equal(row.Revision == 1 ? ProducerStanding.Registered : ProducerStanding.Retired, row.Producer.Standing); }
                    if (row.Kind == InventoryLogRowKind.Item)
                    {
                        items++; ItemSummary expected = row.Item.Item.ItemId == "item-2" ? InventorySpecimen.BareItem("item-2") : InventorySpecimen.Item("item-1", 1,
                            row.Revision == 1 ? ImmutableArray.Create(InventorySpecimen.Window()) : ImmutableArray.Create(InventorySpecimen.Window(), InventorySpecimen.Still()), row.Revision == 2, row.Revision == 2);
                        Assert.Equal(InventoryFieldView.Of(expected), InventoryFieldView.Of(row.Item));
                    }
                    if (row.Kind == InventoryLogRowKind.Qualification) { qualifications++; Assert.Equal("rule-\uDC00", row.Qualification.RuleId); Assert.Equal(CandidateKind.Utf8Text, row.Qualification.Kind); }
                    if (row.Kind == InventoryLogRowKind.Gap) { gaps++; Assert.Equal(row.Index == 0 ? "lost" : null, row.Gap.Diagnostics); }
                    if (row.Kind == InventoryLogRowKind.Cleanup) { cleanup++; Assert.Equal(row.Revision == 3, row.Cleanup.Done); }
                    if (row.Kind == InventoryLogRowKind.ItemUse) { uses++; Assert.Equal(row.Revision == 1 ? 0 : 1, row.Index); Assert.Equal(row.Revision == 1 ? ItemRole.VideoInput : ItemRole.VideoOutput, row.Use.Role); }
                }));
                Assert.Equal(2, producers); Assert.Equal(3, items); Assert.Equal(1, qualifications); Assert.Equal(2, gaps); Assert.Equal(2, cleanup); Assert.Equal(2, uses);
                EvidenceSummary s = Ready(p, EvidenceReadSelection.ForSummary()).Summary;
                Assert.Equal(1, s.Counts.Producers); Assert.Equal(2, s.Counts.Items); Assert.Equal(2, s.Counts.Gaps); Assert.Equal(0, s.Counts.OpenCleanup);
                Assert.Equal(7, s.Series.Count); Assert.Equal(3, s.Series.Revision); Assert.Equal(InventorySpecimen.Step(160).Digest, s.Series.Sha256);
            }
        }

        [Fact]
        public void Fold_FromAFoldedPrefix_EqualsTheFoldFromGenesis()
        {
            using (var p = new InventoryCodecProbe())
            {
                List<byte[]> f = Frames(p.Binding, InventorySpecimen.Sequence()); InventoryHead prefix = HeadOf(f.GetRange(0, 2));
                p.Publish(f.GetRange(0, 2)); EvidenceSummary before = Ready(p, EvidenceReadSelection.ForSummary()).Summary;
                p.Publish(f); EvidenceSummary old = Ready(p, EvidenceReadSelection.ForSummary(), 0, new InventoryReadPin(p.Binding, prefix.Revision, prefix.EndOffset, prefix.TailDigest)).Summary;
                Assert.Equal(before.Series.Count, old.Series.Count); Assert.Equal(before.Series.Sha256, old.Series.Sha256); Assert.Equal(before.Counts.OpenCleanup, old.Counts.OpenCleanup);
                EvidenceSummary latest = Ready(p, EvidenceReadSelection.ForSummary()).Summary; Assert.Equal(7, latest.Series.Count); Assert.Equal(0, latest.Counts.OpenCleanup);
            }
        }

        [Fact]
        public void Fold_OfNoFrames_IsTheGenesisState_AndAPriorThatDisagreesWithItsStartIsCorrupt()
        {
            using (var p = new InventoryCodecProbe())
            {
                p.Publish(new byte[0], Genesis); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
                EvidenceSummary s = Ready(p, EvidenceReadSelection.ForSummary()).Summary; Assert.Null(s.Handoff); Assert.Null(s.Series); Assert.Equal(0, s.Counts.Items);
                List<byte[]> f = Frames(p.Binding, InventorySpecimen.Sequence()); byte[] suffix = Join(f.GetRange(1, 2));
                p.Publish(suffix, new InventoryHead(3, suffix.Length, InventoryFormat.FrameDigest(f[2]))); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAFlippedByteATruncationOrTrailingBytes_AndAcceptsTheIntactRegion()
        {
            using (var p = new InventoryCodecProbe())
            {
                List<byte[]> f = Frames(p.Binding, InventorySpecimen.Sequence()); byte[] bytes = Join(f); InventoryHead h = HeadOf(f);
                p.Publish(bytes, h); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
                byte[] flipped = (byte[])bytes.Clone(); flipped[63] ^= 1; p.Publish(flipped, h); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(Slice(bytes, 0, bytes.Length - 1), new InventoryHead(3, bytes.Length - 1, h.TailDigest)); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(Concat(bytes, new byte[1]), new InventoryHead(3, bytes.Length + 1, h.TailDigest)); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(bytes, h); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenTheHeadNamesAnotherRevisionOrTailThanTheFrames()
        {
            using (var p = new InventoryCodecProbe())
            {
                List<byte[]> f = Frames(p.Binding, InventorySpecimen.Sequence()); InventoryHead h = HeadOf(f);
                p.Publish(Join(f), new InventoryHead(4, h.EndOffset, h.TailDigest)); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(Join(f), new InventoryHead(3, h.EndOffset, InventoryFormat.FrameDigest(f[1]))); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(f); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForABrokenChainLinkOrARevisionStep_AndAcceptsTheChainedSequence()
        {
            using (var p = new InventoryCodecProbe())
            {
                InventoryDelta[] d = InventorySpecimen.Sequence(); byte[] first = Frames(p.Binding, d[0])[0];
                byte[] unlinked = InventoryFormat.EncodeFrame(p.Binding, 2, d[1], InventoryFormat.GenesisDigest), skipped = InventoryFormat.EncodeFrame(p.Binding, 3, d[1], InventoryFormat.FrameDigest(first));
                byte[] linked = InventoryFormat.EncodeFrame(p.Binding, 2, d[1], InventoryFormat.FrameDigest(first));
                p.Publish(new[] { first, unlinked }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(new[] { first, skipped }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(new[] { first, linked }); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesIncompatible_ForAnIntactFrameOfAnotherVersion()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] f = Frames(p.Binding, InventorySpecimen.Delta())[0];
                p.Publish(new[] { f }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete());
                PutInt32(f, 8, InventoryFormat.Version + 1); f = Redigest(f);
                p.Publish(new[] { f }); Assert.Equal(InventoryRowScanStatus.Incompatible, p.Scan());
                // [Constraint] unknown raw layout is not an integrity certificate; it establishes no selected facts.
                f[f.Length - 1] ^= 1; p.Publish(new[] { f });
                Assert.Equal(InventoryRowScanStatus.Incompatible, p.Scan(row => Assert.True(false, "unknown layout emitted a row")));
            }
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherBinding()
        { using (var p = new InventoryCodecProbe()) { p.Publish(Frames(InventorySpecimen.Binding(p.Binding.Root.Identity, activation: "act-2"), InventorySpecimen.Delta())); Assert.Equal(InventoryRowScanStatus.Foreign, p.Scan()); } }

        [Fact]
        public void Fold_RefusesCorrupt_ForACountOrTextLengthBeyondTheRemainingBytes_BeforeAllocating()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] f = Frames(p.Binding, InventorySpecimen.Sequence()[0])[0], count = (byte[])f.Clone(); PutInt64(count, 60 + BindingLength(p.Binding) + 1, long.MaxValue);
                p.Publish(new[] { Redigest(count) }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                byte[] text = (byte[])f.Clone(); PutInt32(text, 63, int.MaxValue); p.Publish(new[] { Redigest(text) }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                p.Publish(new[] { f }); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenADeltaBreaksAFoldRule_AndAcceptsItsLegalTwin()
        {
            using (var p = new InventoryCodecProbe())
            {
                InventoryDelta first = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")), samples: int.MaxValue, series: InventorySpecimen.Step(1));
                p.Publish(Frames(p.Binding, first, InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-2"))))); Ready(p, EvidenceReadSelection.ForSummary());
                foreach (InventoryDelta bad in new[] { InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1"))), InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(2)) })
                { p.Publish(Frames(p.Binding, first, bad)); Corrupt(p.Read(EvidenceReadSelection.ForSummary())); }
                var q = InventorySpecimen.Delta(qualifications: ImmutableArray.Create(new ItemQualification("item-1", CandidateKind.Jpeg, "r")));
                p.Publish(Frames(p.Binding, q)); Ready(p, EvidenceReadSelection.ForSummary()); p.Publish(Frames(p.Binding, q, q)); Corrupt(p.Read(EvidenceReadSelection.ForSummary()));
                Assert.Null(Physical(InventoryCensusRules.Empty(), -1, null));
                Assert.Null(InventoryCensusRules.ObservePhysical(InventoryCensusRules.Empty(), End(1, 0, null, new InventoryDeltaLayout(-1, 0, 0, 0, 0, 0))));
            }
        }

        [Fact]
        public void Fold_ReachesTheSampleCountExactlyAtTheIntegerBound()
        {
            InventoryCensus first = Physical(InventoryCensusRules.Empty(), int.MaxValue - 1, InventorySpecimen.Step(1)), second = Physical(first, 1, InventorySpecimen.Step(2));
            Assert.Equal(int.MaxValue, second.Samples); Assert.Equal(2, second.Series.Batches); Assert.Null(Physical(second, 1, InventorySpecimen.Step(3)));
        }

        [Fact]
        public void Head_RoundTrips_AndTheGenesisHeadIsValid()
        {
            var h = new InventoryHead(3, 4242, new string('a', 64));
            Assert.True(InventoryFormat.SameHead(h, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, h), Binding).Head));
            Assert.True(InventoryFormat.SameHead(Genesis, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, Genesis), Binding).Head));
        }

        [Fact]
        public void Head_RefusesCorrupt_ForAnInconsistentGenesisOrEmptyLaterHeadOrDamage()
        {
            foreach (InventoryHead h in new[] { new InventoryHead(0, 5, InventoryFormat.GenesisDigest), new InventoryHead(0, 0, new string('a', 64)), new InventoryHead(1, 0, new string('a', 64)) })
                Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, h), Binding).Status);
            byte[] damaged = InventoryFormat.EncodeHead(Binding, new InventoryHead(1, 10, new string('a', 64))); damaged[14] ^= 1;
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(damaged, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(new byte[InventoryFormat.MaxHeadBytes + 1], Binding).Status);
        }

        [Fact]
        public void Head_RefusesForeignForAnotherBinding_AndIncompatibleForAnotherVersion()
        {
            byte[] h = InventoryFormat.EncodeHead(Binding, Genesis), other = (byte[])h.Clone(); PutInt32(other, 8, InventoryFormat.Version + 1);
            Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(h, InventorySpecimen.Binding(Root, "exec-2")).Status);
            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(Redigest(other), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAnEnumBeyondItsLastMember_AndAcceptsTheLastMember()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] f = Frames(p.Binding, InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(), ProducerStanding.Registered, null))))[0];
                int at = OnlyIndex(f, Text("capture")) + Text("capture").Length + 12; byte[] last = (byte[])f.Clone(); PutInt32(last, at, (int)ProducerStanding.Retired);
                p.Publish(new[] { Redigest(last) }); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan(row => { if (row.Kind == InventoryLogRowKind.Producer) Assert.Equal(ProducerStanding.Retired, row.Producer.Standing); }));
                PutInt32(last, at, (int)ProducerStanding.Retired + 1); p.Publish(new[] { Redigest(last) }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForTrailingBytesInsideAFrameBody()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] f = Frames(p.Binding, InventorySpecimen.Delta())[0], longer = Concat(Slice(f, 0, f.Length - 32), new byte[] { 7 }, new byte[32]);
                PutInt64(longer, 52, BitConverter.ToInt64(f, 52) + 1); p.Publish(new[] { Redigest(longer) }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
            }
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherStorageRoot()
        { using (var p = new InventoryCodecProbe()) { p.Publish(Frames(Binding, InventorySpecimen.Delta())); Assert.Equal(InventoryRowScanStatus.Foreign, p.Scan()); } }

        [Fact]
        public void TheRootIdentity_StaysExact_SoARootDifferingOnlyInCaseIsForeign()
        {
            ExecutionBinding upper = InventorySpecimen.Binding("D:\\OWNED-ROOT"); byte[] h = InventoryFormat.EncodeHead(Binding, Genesis);
            Assert.False(InventoryFormat.SameBinding(Binding, upper)); Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(h, upper).Status);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.DecodeHead(h, Binding).Status);
            using (var p = new InventoryCodecProbe()) { p.Publish(Frames(InventorySpecimen.Binding(p.Binding.Root.Identity.ToUpperInvariant()), InventorySpecimen.Delta())); Assert.Equal(InventoryRowScanStatus.Foreign, p.Scan()); }
        }

        [Fact]
        public void Fold_RefusesCorruptNotIncompatible_WhenTheVersionBytesAreDamagedUnderTheOldDigest()
        {
            // [Constraint] supported layouts preserve checksum precedence; unsupported raw layout has its separate
            //   control.
            using (var p = new InventoryCodecProbe())
            {
                byte[] f = Relocate(Version2SealFrame.Bytes(), p.Binding); p.Publish(new[] { f }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete());
                PutInt32(f, 8, 1); p.Publish(new[] { f }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
            }
        }

        [Fact]
        public void Head_RefusesCorrupt_WhenTheLastByteOfItsOwnDigestIsDamaged()
        { byte[] h = InventoryFormat.EncodeHead(Binding, Genesis); h[h.Length - 1] ^= 1; Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(h, Binding).Status); }

        [Fact]
        public void Apply_KeepsTwoGenerationsOfOneProducerApart_AndReplacesTheSameGeneration()
        {
            using (var p = new InventoryCodecProbe())
            {
                p.Publish(Frames(p.Binding, InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Registered, null))),
                    InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(2), ProducerStanding.Registered, null))),
                    InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Retired, GrantPurpose.Live)))));
                Assert.Equal(2, Ready(p, EvidenceReadSelection.ForSummary()).Summary.Counts.Producers);
                ProducerSummary a = Ready(p, EvidenceReadSelection.ForProducers()).Producers.Single(), b = Ready(p, EvidenceReadSelection.ForProducers(), 1).Producers.Single();
                Assert.Equal(1, a.Producer.Generation); Assert.Equal(ProducerStanding.Retired, a.Standing); Assert.Equal(2, b.Producer.Generation); Assert.Equal(ProducerStanding.Registered, b.Standing);
            }
        }

        [Fact]
        public void Apply_ReplacesAJobByItsJobId_AndAppendsAJobOfAnotherId()
        {
            using (var p = new InventoryCodecProbe())
            {
                p.Publish(Frames(p.Binding, Jobs(Job("job-1", JobDisposition.Pending)), Jobs(Job("job-1", JobDisposition.Completed)), Jobs(Job("job-2", JobDisposition.Pending))));
                Assert.Equal(2, Ready(p, EvidenceReadSelection.ForSummary()).Summary.Counts.Jobs);
                Assert.Equal(JobDisposition.Completed, Ready(p, EvidenceReadSelection.ForJobs()).Jobs.Single().Disposition); Assert.Equal("job-2", Ready(p, EvidenceReadSelection.ForJobs(), 1).Jobs.Single().Job.JobId);
            }
        }

        [Fact]
        public void Fold_ReadsTheSameExecutionUnderAnyAsciiCaseOfItsId_EvenFramesWrittenUnderEach_ButNotAnotherActivationCase()
        {
            using (var p = new InventoryCodecProbe())
            {
                InventoryDelta[] d = InventorySpecimen.Sequence(); byte[] a = Frames(p.Binding, d[0])[0];
                byte[] b = InventoryFormat.EncodeFrame(InventorySpecimen.Binding(p.Binding.Root.Identity, "EXEC-1"), 2, d[1], InventoryFormat.FrameDigest(a));
                p.Publish(new[] { a, b }); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan()); Assert.Equal(2, Ready(p, EvidenceReadSelection.ForSummary()).Summary.Counts.Items);
                byte[] foreign = InventoryFormat.EncodeFrame(InventorySpecimen.Binding(p.Binding.Root.Identity, activation: "ACT-1"), 2, d[1], InventoryFormat.FrameDigest(a));
                p.Publish(new[] { a, foreign }); Assert.Equal(InventoryRowScanStatus.Foreign, p.Scan());
            }
        }

        private static InventoryLogRow End(long revision, int samples, SeriesStep series, InventoryDeltaLayout layout = null)
        { return new InventoryLogRow(revision, new InventoryHead(revision, revision * 100, new string('a', 64)), layout ?? new InventoryDeltaLayout(0, 0, 0, 0, 0, 0, 0), samples, series); }
        private static InventoryCensus Physical(InventoryCensus before, int samples, SeriesStep series)
        { return InventoryCensusRules.ObservePhysical(before, End(before.Revision + 1, samples, series)); }

        [Fact]
        public void NativeMissingUseHeader_StaysDefaultAtItsOldPin_AndQualifiedUnknownAppendIsReadableAfterReopen()
        {
            using (var p = new InventoryCodecProbe())
            {
                var item = new EvidenceReference("exec-1", "item-1", 1, "item-1-r1", 0, new string('a', 64));
                var producer = InventorySpecimen.Producer(); var occurrence = new SourceOccurrence("frame-1", null, InventorySpecimen.Time(1), false, null);
                var missing = new ItemSummary(item, producer, occurrence, new ItemUseSummary(item, ItemUseSetStanding.Missing, null, null, null), false, false);
                var unknown = new ItemSummary(item, producer, occurrence, new ItemUseSummary(item, ItemUseSetStanding.Unknown, null, null, null), false, false);
                var first = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(missing), ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                    0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                var use = InventorySpecimen.Window();
                var added = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(unknown), ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                    0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null, ImmutableArray.Create(new InventoryUseAppend(item, 0, use)), null);
                var grant = new WriterGrant(p.Binding, "holder", 1, "fence", GrantPurpose.Live);
                InventoryCommit one = p.Store.Commit(grant, p.Binding, Genesis, InventoryFormat.EncodeFrame(p.Binding, 1, first, Genesis.TailDigest), p.Cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, one.Status);
                var oldPin = new InventoryReadPin(p.Binding, one.Head.Revision, one.Head.EndOffset, one.Head.TailDigest);
                EvidenceReadPage before = Ready(p, EvidenceReadSelection.ForItemUses(item)); Assert.True(before.ItemUses.IsDefault); Assert.Equal(SourcePageEnd.Complete, before.End);
                byte[] firstBytes = System.IO.File.ReadAllBytes(p.Log);
                InventoryCommit two = p.Store.Commit(grant, p.Binding, one.Head, InventoryFormat.EncodeFrame(p.Binding, 2, added, one.Head.TailDigest), p.Cut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, two.Status); byte[] accepted = System.IO.File.ReadAllBytes(p.Log);
                EvidenceReadPage current = Ready(p, EvidenceReadSelection.ForItemUses(item)); Assert.Single(current.ItemUses); Assert.Equal(use.Role, current.ItemUses[0].Role); Assert.Equal(use.WindowId, current.ItemUses[0].WindowId);
                ItemSummary currentHeader = Ready(p, EvidenceReadSelection.ForItem(item)).Items.Single(); Assert.Equal(ItemUseSetStanding.Unknown, currentHeader.UseSummary.Standing); Assert.Null(currentHeader.UseSummary.Count); Assert.Null(currentHeader.UseSummary.AllVideoInput);
                Assert.True(Ready(p, EvidenceReadSelection.ForItemUses(item), 0, oldPin).ItemUses.IsDefault);
                Assert.Equal(ItemUseSetStanding.Missing, Ready(p, EvidenceReadSelection.ForItem(item), 0, oldPin).Items.Single().UseSummary.Standing);
                var contradiction = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(missing), ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty,
                    0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null, ImmutableArray.Create(new InventoryUseAppend(item, 0, use)), null);
                byte[] bad = InventoryFormat.EncodeFrame(p.Binding, 2, contradiction, one.Head.TailDigest);
                p.Publish(Concat(firstBytes, bad), new InventoryHead(2, firstBytes.Length + bad.Length, InventoryFormat.FrameDigest(bad))); Corrupt(p.Read(EvidenceReadSelection.ForItemUses(item)));
                p.Publish(accepted, two.Head); Assert.Single(Ready(p, EvidenceReadSelection.ForItemUses(item)).ItemUses);
            }
        }

        [Fact]
        public void Fold_TakesASeriesStepOnlyWithPositiveSamples_AndAnEndPastTheAcceptedOne_AndCountsTheBatches()
        {
            InventoryCensus once = Physical(InventoryCensusRules.Empty(), 3, InventorySpecimen.Step(100)), none = Physical(once, 0, null), last = Physical(none, 1, InventorySpecimen.Step(140));
            Assert.Equal(4, last.Samples); Assert.Equal(140, last.Series.End); Assert.Equal(2, last.Series.Batches); Assert.Equal(3, last.Series.Revision); Assert.Equal(InventorySpecimen.Step(140).Digest, last.Series.Digest);
            Assert.Null(Physical(once, 1, null)); Assert.Null(Physical(once, 0, InventorySpecimen.Step(140))); Assert.Null(Physical(once, 1, InventorySpecimen.Step(100)));
            Assert.Null(Physical(once, 1, new SeriesStep(140, "ABC"))); Assert.Null(Physical(InventoryCensusRules.Empty(), 0, null).Series);
        }

        // [Constraint] finite specimen input fragments, not a manifest model or an implementation of the hash/commit.
        private static IEnumerable<byte[]> SourcePieces(ExecutionBinding b, bool review = true, bool attempts = true)
        {
            yield return InventoryFormat.EncodeSourceCount(3);
            foreach (ManifestEntry entry in SealSpecimen.Entries(review))
            {
                yield return InventoryFormat.EncodeEntryPrefix(entry, entry == null || entry.Item == null ? (long?)null : 2);
                if (entry == null) continue;
                if (entry.Item != null) { yield return InventoryFormat.EncodeEntryUse(0, InventorySpecimen.Window()); yield return InventoryFormat.EncodeEntryUse(1, InventorySpecimen.Still()); }
                yield return InventoryFormat.EncodeEntryEnd(entry);
            }
            yield return InventoryFormat.EncodeSourceCount(3); foreach (SealedJob j in SealSpecimen.SealedJobs(attempts)) yield return InventoryFormat.EncodeSealedJob(j);
            yield return InventoryFormat.EncodeSourceCount(3); foreach (TriggerFact t in SealSpecimen.Triggers()) yield return InventoryFormat.EncodeTrigger(t);
            yield return InventoryFormat.EncodeSourcePolicy(SealSpecimen.Policy(), new SampleSeriesReference(1L << 40, "series-sha", 12), Completeness.Unknown);
            yield return InventoryFormat.EncodeSourceCount(2); yield return InventoryFormat.EncodeSourceGap(InventorySpecimen.Gap("gap-s")); yield return InventoryFormat.EncodeSourceGap(null);
            yield return InventoryFormat.EncodePinnedExecution(SealedWire.WireExecution(b, 4, 3));
        }
        private static SourceManifest Seal(InventoryCodecProbe p, bool review = true, bool attempts = true)
        {
            p.Publish(new byte[0], Genesis); var grant = new WriterGrant(p.Binding, "holder", 1, "fence", GrantPurpose.Live);
            InventoryHead h = SealedWire.EstablishHandoff(p.Store, grant, p.Cut); InventoryCommitStatus? failure;
            IInventorySealWrite w = p.Store.BeginSeal(grant, p.Binding, h, 0, InventorySealMemory.Control(p.Binding), p.Cut, CancellationToken.None, out failure);
            Assert.NotNull(w); Assert.Null(failure);
            try { SealedWire.Emit(w, SourcePieces(p.Binding, review, attempts).ToArray()); Assert.Equal(InventoryCommitStatus.Committed, w.Complete().Status); }
            finally { w.Close(); }
            p.Publish(System.IO.File.ReadAllBytes(p.Log), p.Store.ReadHead(p.Binding, p.Cut, CancellationToken.None).Head);
            Assert.True(p.Scan() == InventoryRowScanStatus.Complete, p.LastTrace);
            SourceAnswer a = p.Open(); Assert.True(a.Status == SourceStatus.Opened, a.Status + "/" + a.Issue); Assert.NotNull(a.Manifest); return a.Manifest;
        }

        [Fact]
        public void Fold_OfFramesCarryingJobsAHandoffAndASeal_ReproducesEveryNestedFieldExactly()
        {
            using (var p = new InventoryCodecProbe())
            {
                SourceManifest s = Seal(p); int entries = 0, jobs = 0, triggers = 0, gaps = 0;
                Assert.Equal(InventoryRowScanStatus.Complete, p.Scan(row =>
                {
                    if (row.Kind == InventoryLogRowKind.Entry) { Assert.Equal(SealFieldView.Of(SealSpecimen.Entries()[(int)row.Index]), SealFieldView.Of(row.Entry)); entries++; }
                    if (row.Kind == InventoryLogRowKind.EntryUse) AssertUse(row.Index == 0 ? InventorySpecimen.Window() : InventorySpecimen.Still(), row.Use);
                    if (row.Kind == InventoryLogRowKind.SealedJob) { Assert.Equal(SealFieldView.Of(SealSpecimen.SealedJobs()[(int)row.Index]), SealFieldView.Of(row.SealedJob)); jobs++; }
                    if (row.Kind == InventoryLogRowKind.Trigger) { Assert.Equal(SealFieldView.Of(SealSpecimen.Triggers()[(int)row.Index]), SealFieldView.Of(row.Trigger)); triggers++; }
                    if (row.Kind == InventoryLogRowKind.SourceGap) { Assert.Equal(row.Index == 0 ? "gap-s" : null, row.Gap == null ? null : row.Gap.GapId); gaps++; }
                }));
                Assert.Equal(3, entries); Assert.Equal(3, jobs); Assert.Equal(3, triggers); Assert.Equal(2, gaps); Assert.Equal(4, s.Counts.Commands);
                Assert.Equal(SealFieldView.Of(SealSpecimen.Policy()), SealFieldView.Of(s.Policy));
                Assert.Equal(SealFieldView.Of(SealedWire.WireExecution(p.Binding, 4, 3)), SealFieldView.Of(s.Execution));
            }
        }

        [Fact]
        public void ManifestDigest_CoversEveryFieldButItself()
        {
            using (var p = new InventoryCodecProbe())
            {
                SourceManifest s = Seal(p); byte[] canonical = Concat(new[] { InventoryFormat.EncodeManifestPrefix(p.Binding.ExecutionId, 2) }.Concat(SourcePieces(p.Binding)).ToArray());
                Assert.Equal(Hash(canonical), s.Reference.ManifestDigest);
                Assert.NotEqual(s.Reference.ManifestDigest, Hash(Concat(new[] { InventoryFormat.EncodeManifestPrefix(p.Binding.ExecutionId, 3) }.Concat(SourcePieces(p.Binding)).ToArray())));
                Assert.NotEqual(s.Reference.ManifestDigest, Seal(p, review: false).Reference.ManifestDigest); Assert.NotEqual(s.Reference.ManifestDigest, Seal(p, attempts: false).Reference.ManifestDigest);
                Assert.NotEqual(InventoryFormat.EncodeSealPrefix("exec-1", "another", 2), InventoryFormat.EncodeSealPrefix("exec-1", s.Reference.ManifestDigest, 2));
                Assert.Equal(canonical, Concat(new[] { InventoryFormat.EncodeManifestPrefix(p.Binding.ExecutionId, 2) }.Concat(SourcePieces(p.Binding)).ToArray()));
            }
        }

        [Fact]
        public void Finalized_ResolvesTheCommitRevisionBeforeDigesting()
        {
            using (var p = new InventoryCodecProbe())
            {
                SourceManifest s = Seal(p); Assert.Equal(2, s.Reference.InventoryRevision);
                Assert.Equal(Hash(Concat(new[] { InventoryFormat.EncodeManifestPrefix(p.Binding.ExecutionId, 2) }.Concat(SourcePieces(p.Binding)).ToArray())), s.Reference.ManifestDigest);
                Assert.NotEqual(s.Reference.ManifestDigest, Hash(Concat(new[] { InventoryFormat.EncodeManifestPrefix(p.Binding.ExecutionId, 0) }.Concat(SourcePieces(p.Binding)).ToArray())));
            }
        }

        [Fact]
        public void Apply_KeepsTheSealedManifestUnchangedThroughALaterCleanupRevision()
        {
            using (var p = new InventoryCodecProbe())
            {
                SourceManifest before = Seal(p); byte[] bytes = System.IO.File.ReadAllBytes(p.Log);
                byte[] added = InventoryFormat.EncodeFrame(p.Binding, 3, InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))), p.Head.TailDigest);
                p.Publish(Concat(bytes, added), new InventoryHead(3, bytes.Length + added.Length, InventoryFormat.FrameDigest(added)));
                SourceAnswer after = p.Open(); Assert.Equal(SourceStatus.Opened, after.Status); Assert.Equal(SealFieldView.Of(before), SealFieldView.Of(after.Manifest));
                Assert.Equal(0, Ready(p, EvidenceReadSelection.ForSummary()).Summary.Counts.OpenCleanup);
            }
        }

        [Fact]
        public void Apply_RefusesASealBeforeAHandoff_AndAcceptsItWithOrAfterTheHandoff()
        {
            InventorySourceHeader source = SourceHeader(); var row = new InventoryLogRow(1, "exec-1", source, 1);
            Assert.Null(InventoryCensusRules.ObservePhysical(InventoryCensusRules.Empty(), row));
            InventoryCensus bound = InventoryCensusRules.ObservePhysical(InventoryCensusRules.Empty(), new InventoryLogRow(1, SealSpecimen.Handoff(), 4, 1));
            Assert.Same(source, InventoryCensusRules.ObservePhysical(bound, row).Source);
            InventoryCensus next = Physical(bound, 0, null); Assert.Same(source, InventoryCensusRules.ObservePhysical(next, new InventoryLogRow(2, "exec-1", source, 1)).Source);
        }
        private static InventorySourceHeader SourceHeader()
        { return new InventorySourceHeader(Binding, "exec-1", new string('a', 64), 1, 7, new InventorySourceLedgerCounts(0, 0, 0, 0, 0, 0), null, null, Completeness.Complete, null); }

        [Fact]
        public void Apply_SetsTheHandoffAndTheSealOnceEach_AndRefusesASecondSetting()
        {
            var h = SealSpecimen.Handoff(); InventorySourceHeader s = SourceHeader();
            InventoryCensus bound = InventoryCensusRules.ObservePhysical(InventoryCensusRules.Empty(), new InventoryLogRow(1, h, 4, 1));
            Assert.Null(InventoryCensusRules.ObservePhysical(bound, new InventoryLogRow(1, h, 4, 1)));
            InventoryCensus sealedCensus = InventoryCensusRules.ObservePhysical(bound, new InventoryLogRow(1, "exec-1", s, 1));
            Assert.Same(h, sealedCensus.Handoff); Assert.Same(s, sealedCensus.Source); Assert.Null(InventoryCensusRules.ObservePhysical(sealedCensus, new InventoryLogRow(1, "exec-1", s, 1)));
        }

        [Fact]
        public void Fold_RefusesCorruptWithoutThrowing_ForEveryProperPrefixOfABodyCarryingTheSeal()
        {
            byte[] command = LegacyCommand(Version2SealFrame.Bytes(), 2);
            for (int length = 0; length < command.Length; length++)
                Assert.NotEqual(InventoryScalarStatus.Valid, InventoryFormat.DecodeCommandScalar(command, 0, length, length, 4L << 20, 2).Shape.Status);
            Assert.Equal(InventoryScalarStatus.Valid, InventoryFormat.DecodeCommandScalar(command, 0, command.Length, command.Length, 4L << 20, 2).Shape.Status);
            using (var p = new InventoryCodecProbe())
            {
                byte[] full = Relocate(Version2SealFrame.Bytes(), p.Binding); int body = full.Length - 88;
                for (int length = 0; length < body; length++)
                {
                    byte[] prefix = Concat(Slice(full, 0, 56 + length), new byte[32]); PutInt32(prefix, 52, length);
                    p.Publish(new[] { Redigest(prefix) }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                }
                p.Publish(new[] { full }); Assert.Equal(InventoryRowScanStatus.Complete, p.Scan());
            }
        }
    }
}
