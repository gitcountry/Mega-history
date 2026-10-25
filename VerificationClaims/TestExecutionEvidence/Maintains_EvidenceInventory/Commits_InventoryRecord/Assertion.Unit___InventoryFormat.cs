// ◆ Unit cases for the inventory log codec: lossless revision frames and fold, the head, damage, version and binding
//   refusals, and lengths admitted before allocation.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the frame layout (header of 56 bytes, then the binding's flags and texts) is named only here, in
    //   the unit's own cases, to place damage; it changes with the format. Expectations come from InventoryFormat,
    //   InventoryDelta and InventoryHead Constraints; the expected record is written out in InventorySpecimen.
    public sealed class InventoryFormatUnitTest
    {
        private const string Root = "D:\\owned-root";
        private const int FrameHeader = 56;
        // [Constraint] the Version 3 digest of SealSpecimen.Manifest(session-9, occurrence 4), pinned from this
        //   writer's output after the unadopted Version 3 gained its Elapsed presence flag: a regression pin for the
        //   new version, not evidence of its correctness.
        private const string V3Golden = "434540f2591d26db97df6c286ec95d1c310c1356550e8f8a0a4ececcaa1d18bc";
        private static readonly ExecutionBinding Binding = InventorySpecimen.Binding(Root);
        private static readonly InventoryHead Genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);

        private static List<byte[]> Frames(ExecutionBinding binding, InventoryDelta[] deltas)
        {
            var frames = new List<byte[]>();
            string previous = InventoryFormat.GenesisDigest;
            for (int i = 0; i < deltas.Length; i++)
            {
                byte[] frame = InventoryFormat.EncodeFrame(binding, i + 1, deltas[i], previous);
                frames.Add(frame);
                previous = InventoryFormat.FrameDigest(frame);
            }
            return frames;
        }

        private static byte[] Join(IList<byte[]> frames)
        {
            int length = 0;
            foreach (byte[] f in frames) length += f.Length;
            byte[] region = new byte[length];
            int at = 0;
            foreach (byte[] f in frames) { Array.Copy(f, 0, region, at, f.Length); at += f.Length; }
            return region;
        }

        private static InventoryHead HeadOf(IList<byte[]> frames)
        {
            return new InventoryHead(frames.Count, Join(frames).Length, InventoryFormat.FrameDigest(frames[frames.Count - 1]));
        }

        private static byte[] Redigest(byte[] frame)
        {
            byte[] copy = (byte[])frame.Clone();
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(copy, 0, copy.Length - 32); }
            Array.Copy(hash, 0, copy, copy.Length - 32, 32);
            return copy;
        }

        private static void PutInt32(byte[] bytes, int at, int value)
        {
            bytes[at] = (byte)value; bytes[at + 1] = (byte)(value >> 8); bytes[at + 2] = (byte)(value >> 16); bytes[at + 3] = (byte)(value >> 24);
        }

        // [Constraint] where the producers' count sits in a frame of Binding: after the header, the binding's two
        //   flags, its three texts (flag, length, UTF-16 units each) and the producers' presence flag.
        private static int ProducersCountOffset()
        {
            return FrameHeader + 2 + (5 + 2 * Root.Length) + (5 + 2 * Binding.ExecutionId.Length) + (5 + 2 * Binding.ActivationId.Length) + 1;
        }

        private static InventoryFold FoldAll(IList<byte[]> frames) { return InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), Binding); }

        [Fact]
        public void Fold_OfEncodedFrames_ReproducesEveryFieldExactly()
        {
            InventoryFold fold = FoldAll(Frames(Binding, InventorySpecimen.Sequence()));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(InventoryFieldView.Of(InventorySpecimen.Expected(Binding)), InventoryFieldView.Of(fold.Record));
        }

        [Fact]
        public void Fold_FromAFoldedPrefix_EqualsTheFoldFromGenesis()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            List<byte[]> prefix = frames.GetRange(0, 2);
            InventoryFold first = InventoryFormat.Fold(null, Genesis, Join(prefix), HeadOf(prefix), Binding);

            InventoryFold rest = InventoryFormat.Fold(first.Record, HeadOf(prefix), frames[2], HeadOf(frames), Binding);

            Assert.Equal(InventoryFrameStatus.Valid, rest.Status);
            Assert.Equal(InventoryFieldView.Of(FoldAll(frames).Record), InventoryFieldView.Of(rest.Record));
        }

        [Fact]
        public void Fold_OfNoFrames_IsTheGenesisState_AndAPriorThatDisagreesWithItsStartIsCorrupt()
        {
            InventoryFold empty = InventoryFormat.Fold(null, Genesis, new byte[0], Genesis, Binding);
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());

            Assert.Equal(InventoryFrameStatus.Valid, empty.Status);
            Assert.Null(empty.Record);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, HeadOf(frames.GetRange(0, 1)), Join(frames.GetRange(1, 2)), HeadOf(frames), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAFlippedByteATruncationOrTrailingBytes_AndAcceptsTheIntactRegion()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            byte[] region = Join(frames);
            InventoryHead head = HeadOf(frames);
            byte[] flipped = (byte[])region.Clone();
            flipped[FrameHeader + 3] ^= 0x01;
            byte[] truncated = new byte[region.Length - 1];
            Array.Copy(region, truncated, truncated.Length);
            byte[] trailing = new byte[region.Length + 1];
            Array.Copy(region, trailing, region.Length);

            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, region, head, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, flipped, head, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, truncated, new InventoryHead(3, truncated.Length, head.TailDigest), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, trailing, new InventoryHead(3, trailing.Length, head.TailDigest), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenTheHeadNamesAnotherRevisionOrTailThanTheFrames()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            InventoryHead head = HeadOf(frames);

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(frames), new InventoryHead(4, head.EndOffset, head.TailDigest), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(frames), new InventoryHead(3, head.EndOffset, InventoryFormat.FrameDigest(frames[1])), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForABrokenChainLinkOrARevisionStep_AndAcceptsTheChainedSequence()
        {
            InventoryDelta[] deltas = InventorySpecimen.Sequence();
            byte[] first = InventoryFormat.EncodeFrame(Binding, 1, deltas[0], InventoryFormat.GenesisDigest);
            byte[] unlinked = InventoryFormat.EncodeFrame(Binding, 2, deltas[1], InventoryFormat.GenesisDigest);
            byte[] skipped = InventoryFormat.EncodeFrame(Binding, 3, deltas[1], InventoryFormat.FrameDigest(first));
            byte[] linked = InventoryFormat.EncodeFrame(Binding, 2, deltas[1], InventoryFormat.FrameDigest(first));

            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(new[] { first, linked }).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(new[] { first, unlinked }), new InventoryHead(2, first.Length + unlinked.Length, InventoryFormat.FrameDigest(unlinked)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(new[] { first, skipped }), new InventoryHead(3, first.Length + skipped.Length, InventoryFormat.FrameDigest(skipped)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesIncompatible_ForAnIntactFrameOfAnotherVersion()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);
            byte[] other = (byte[])frame.Clone();
            PutInt32(other, 8, InventoryFormat.Version + 1);
            other = Redigest(other);

            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.Fold(null, Genesis, other, new InventoryHead(1, other.Length, InventoryFormat.FrameDigest(other)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherBinding()
        {
            List<byte[]> frames = Frames(InventorySpecimen.Binding(Root, activation: "act-2"), InventorySpecimen.Sequence());

            Assert.Equal(InventoryFrameStatus.Foreign, FoldAll(frames).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForACountOrTextLengthBeyondTheRemainingBytes_BeforeAllocating()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);
            byte[] count = (byte[])frame.Clone();
            PutInt32(count, ProducersCountOffset(), int.MaxValue);
            count = Redigest(count);
            byte[] text = (byte[])frame.Clone();
            PutInt32(text, FrameHeader + 3, int.MaxValue);
            text = Redigest(text);

            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, frame, new InventoryHead(1, frame.Length, InventoryFormat.FrameDigest(frame)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, count, new InventoryHead(1, count.Length, InventoryFormat.FrameDigest(count)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, text, new InventoryHead(1, text.Length, InventoryFormat.FrameDigest(text)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenADeltaBreaksAFoldRule_AndAcceptsItsLegalTwin()
        {
            InventoryDelta first = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")), samples: int.MaxValue, series: InventorySpecimen.Step(1));
            InventoryDelta repeatedGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")));
            InventoryDelta newGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-3")));
            InventoryDelta overflow = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(2));
            InventoryDelta negative = InventorySpecimen.Delta(samples: -1);
            InventoryDelta missing = new InventoryDelta(default(ImmutableArray<ProducerSummary>), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, InventorySpecimen.None<CleanupDuty>());
            InventoryDelta qualified = InventorySpecimen.Delta(qualifications: ImmutableArray.Create(new ItemQualification("item-1", CandidateKind.Jpeg, "r")));

            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(Frames(Binding, new[] { first, newGap })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { first, repeatedGap })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { first, overflow })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { negative })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { missing })).Status);
            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(Frames(Binding, new[] { qualified })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { qualified, qualified })).Status);
        }

        [Fact]
        public void Fold_ReachesTheSampleCountExactlyAtTheIntegerBound()
        {
            InventoryFold fold = FoldAll(Frames(Binding, new[] { InventorySpecimen.Delta(samples: int.MaxValue - 1, series: InventorySpecimen.Step(1)), InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(2)) }));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(int.MaxValue, fold.Record.Samples);
        }

        [Fact]
        public void Head_RoundTrips_AndTheGenesisHeadIsValid()
        {
            var head = new InventoryHead(3, 4242, InventoryFormat.FrameDigest(Frames(Binding, InventorySpecimen.Sequence())[2]));

            HeadDecoding decoded = InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, head), Binding);
            HeadDecoding genesis = InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, Genesis), Binding);

            Assert.Equal(InventoryFrameStatus.Valid, decoded.Status);
            Assert.True(InventoryFormat.SameHead(head, decoded.Head));
            Assert.Equal(InventoryFrameStatus.Valid, genesis.Status);
            Assert.True(InventoryFormat.SameHead(Genesis, genesis.Head));
        }

        [Fact]
        public void Head_RefusesCorrupt_ForAnInconsistentGenesisOrEmptyLaterHeadOrDamage()
        {
            string tail = InventoryFormat.FrameDigest(Frames(Binding, InventorySpecimen.Sequence())[0]);
            byte[] damaged = InventoryFormat.EncodeHead(Binding, new InventoryHead(1, 10, tail));
            damaged[14] ^= 0x01;

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 5, InventoryFormat.GenesisDigest)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 0, tail)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(1, 0, tail)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(damaged, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(new byte[InventoryFormat.MaxHeadBytes + 1], Binding).Status);
        }

        [Fact]
        public void Head_RefusesForeignForAnotherBinding_AndIncompatibleForAnotherVersion()
        {
            byte[] head = InventoryFormat.EncodeHead(Binding, Genesis);
            byte[] other = (byte[])head.Clone();
            PutInt32(other, 8, InventoryFormat.Version + 1);
            other = Redigest(other);

            Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(head, InventorySpecimen.Binding(Root, "exec-2")).Status);
            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(other, Binding).Status);
        }

        private static byte[] EmptyFrame() { return InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Delta(), InventoryFormat.GenesisDigest); }

        private static InventoryFold FoldOne(byte[] frame, ExecutionBinding binding = null)
        {
            return InventoryFormat.Fold(null, Genesis, frame, new InventoryHead(1, frame.Length, InventoryFormat.FrameDigest(frame)), binding ?? Binding);
        }

        private static InventoryDelta[] SealSequence(SourceManifest seal)
        {
            return new[] { Sections(jobs: SealSpecimen.Jobs()), Sections(handoff: SealSpecimen.Handoff()), Sections(seal: seal), InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))) };
        }

        [Fact]
        public void Fold_OfFramesCarryingJobsAHandoffAndASeal_ReproducesEveryNestedFieldExactly()
        {
            InventoryFold full = FoldAll(Frames(Binding, SealSequence(SealSpecimen.Manifest())));
            InventoryFold sparse = FoldAll(Frames(Binding, SealSequence(SealSpecimen.SparseManifest())));

            Assert.Equal(InventoryFrameStatus.Valid, full.Status);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Jobs()), SealFieldView.Of(full.Record.Jobs));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Handoff()), SealFieldView.Of(full.Record.Handoff));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest()), SealFieldView.Of(full.Record.Seal));
            Assert.Contains("l.authorityEnd=4|5", SealFieldView.Of(full.Record.Seal));
            Assert.Equal(InventoryFrameStatus.Valid, sparse.Status);
            Assert.Equal(SealFieldView.Of(SealSpecimen.SparseManifest()), SealFieldView.Of(sparse.Record.Seal));
        }

        // [Constraint] the body length sits in the frame header just before the body.
        [Fact]
        public void Fold_RefusesCorruptWithoutThrowing_ForEveryProperPrefixOfABodyCarryingTheSeal()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, Sections(handoff: SealSpecimen.Handoff(), seal: SealSpecimen.Manifest()), InventoryFormat.GenesisDigest);
            int body = frame.Length - FrameHeader - 32;
            var statuses = new HashSet<InventoryFrameStatus>();

            for (int cut = 1; cut < body; cut++)
            {
                byte[] shorter = new byte[frame.Length - cut];
                Array.Copy(frame, 0, shorter, 0, FrameHeader + body - cut);
                PutInt32(shorter, FrameHeader - 4, body - cut);
                statuses.Add(FoldOne(Redigest(shorter)).Status);
            }

            Assert.Equal(new[] { InventoryFrameStatus.Corrupt }, statuses);
            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(frame).Status);
        }

        [Fact]
        public void ManifestDigest_CoversEveryFieldButItself()
        {
            string digest = InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest());

            Assert.Matches("^[0-9a-f]{64}$", digest);
            Assert.Equal(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(digest: "another")));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(inventoryRevision: 12)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(historyRevision: 22)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(reviewCopy: false)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(lifecycleRevision: 32)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.SparseManifest()));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(executionId: "exec-2")));
        }

        // [Constraint] the specimen's digests written out, one per format version: they pin each version's canonical
        //   bytes, the codec version and the ExecutionId written beside the shared body, so any change to them is a
        //   reviewed format change. The Version 1 value is the one FREEZE 6b recorded and the Version 2 value the one
        //   the Version 2 writer gave, both unchanged and blind to the command facts' own observations; the Version 3
        //   value is this writer's, the first to cover them.
        [Fact]
        public void ManifestDigest_OfTheSpecimen_IsItsGoldenValue_UnderEachFormatVersion()
        {
            SourceManifest plain = SealSpecimen.Manifest();
            SourceManifest withSession = SealSpecimen.Manifest(session: new ObservedSession("session-9", 4));
            SourceManifest withoutObservations = SealSpecimen.Manifest(session: new ObservedSession("session-9", 4), factObservations: false);

            Assert.Equal("f875418115f5dd24b1048f25f4fd5931f487d906ed5f3c17af4f212f28d6a4df", InventoryFormat.ManifestDigestOf(plain, 1));
            Assert.Equal("f875418115f5dd24b1048f25f4fd5931f487d906ed5f3c17af4f212f28d6a4df", InventoryFormat.ManifestDigestOf(withSession, 1));
            Assert.Equal("88e1012315b52f1cc35b86e060c860d81c03692bb72ba7adacb96a3415715832", InventoryFormat.ManifestDigestOf(withSession, 2));
            Assert.Equal("88e1012315b52f1cc35b86e060c860d81c03692bb72ba7adacb96a3415715832", InventoryFormat.ManifestDigestOf(withoutObservations, 2));
            Assert.Equal(V3Golden, InventoryFormat.ManifestDigestOf(withSession));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(withSession), InventoryFormat.ManifestDigestOf(withoutObservations));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain), InventoryFormat.ManifestDigestOf(withSession));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain, 1), InventoryFormat.ManifestDigestOf(plain));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain, 2), InventoryFormat.ManifestDigestOf(plain));
        }

        [Fact]
        public void ARealVersion1SealFrame_FoldsAsWritten_WithEverySessionNull_AndItsStoredDigestStillMeasuresTheSame()
        {
            byte[] old = OldSealFrame.Bytes();
            InventoryFold fold = FoldOne(old);
            SourceManifest seal = fold.Record.Seal;
            var cleanup = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, ImmutableArray.Create(InventorySpecimen.Duty(true)));
            byte[] next = InventoryFormat.EncodeFrame(Binding, 2, cleanup, InventoryFormat.FrameDigest(old));
            var both = new List<byte[]> { old, next };

            Assert.Equal(OldSealFrame.Length, old.Length);
            Assert.Equal(1, BitConverter.ToInt32(old, 8));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(OldSealFrame.ManifestDigest, seal.ManifestDigest);
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 1));
            Assert.NotEqual(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 2));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest(digest: OldSealFrame.ManifestDigest, inventoryRevision: 1, factObservations: false)), SealFieldView.Of(seal));
            Assert.All(seal.Execution.Events.Where(e => e != null), e => Assert.Null(e.Session));
            Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(next, 8));
            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(both).Status);
            Assert.Equal(OldSealFrame.ManifestDigest, FoldAll(both).Record.Seal.ManifestDigest);
        }

        // [Constraint] the real Version 2 frame (Version2SealFrame, the Version 2 writer's bytes, not this writer's)
        //   keeps its non-null Session exactly, reads every sealed command fact's own Observations as null (absent)
        //   while the results keep every observation, and its stored digest still measures the same under Version 2
        //   and no other version.
        [Fact]
        public void AVersion2SealFrame_KeepsANonNullSessionExactly_AndItsDigestMeasuresTheSame()
        {
            byte[] frame = Version2SealFrame.Bytes();

            InventoryFold fold = FoldOne(frame);
            SourceManifest seal = fold.Record.Seal;
            ObservedSession kept = seal.Execution.Events[0].Session;

            Assert.Equal(Version2SealFrame.Length, frame.Length);
            Assert.Equal(2, BitConverter.ToInt32(frame, 8));
            Assert.Equal(Version2SealFrame.FrameDigest, InventoryFormat.FrameDigest(frame));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest(digest: Version2SealFrame.ManifestDigest, inventoryRevision: 1, session: new ObservedSession("session-9", 4), factObservations: false)), SealFieldView.Of(seal));
            Assert.Equal("session-9", kept.SessionId);
            Assert.Equal(4, kept.Occurrence);
            Assert.Null(seal.Execution.Events[1].Session);
            Assert.All(seal.Execution.Commands.Where(c => c != null), c => Assert.Null(c.Observations));
            Assert.Equal(Version2SealFrame.ManifestDigest, seal.ManifestDigest);
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 2));
            Assert.NotEqual(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 3));
        }

        // [Constraint] a Version 3 frame keeps every sealed command fact's own observations exactly (null, a missing
        //   array, an observed empty one and a null element all distinct), appends after the real Version 2 frame
        //   without touching it, and its digest measures the same under the version it was sealed with.
        [Fact]
        public void AVersion3SealFrame_KeepsSealedCommandObservationsExactly_AndFollowsAVersion2Frame()
        {
            SourceManifest seal = InventoryFormat.Finalized(SealSpecimen.Manifest(digest: null, inventoryRevision: 0, session: new ObservedSession("session-9", 4)), 1);
            var delta = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), SealSpecimen.Handoff(), seal, InventorySpecimen.None<CleanupDuty>());
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, delta, InventoryFormat.GenesisDigest);
            byte[] old = Version2SealFrame.Bytes();
            var cleanup = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, ImmutableArray.Create(InventorySpecimen.Duty(true)));
            byte[] next = InventoryFormat.EncodeFrame(Binding, 2, cleanup, InventoryFormat.FrameDigest(old));

            InventoryFold fold = FoldOne(frame);
            InventoryFold mixed = FoldAll(new List<byte[]> { old, next });

            Assert.Equal(3, BitConverter.ToInt32(frame, 8));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(SealFieldView.Of(seal), SealFieldView.Of(fold.Record.Seal));
            Assert.NotNull(fold.Record.Seal.Execution.Commands[0].Observations);
            Assert.True(fold.Record.Seal.Execution.Commands[0].Observations.Diagnostics.IsDefault);
            Assert.Null(fold.Record.Seal.Execution.Commands[0].Observations.Elapsed);
            Assert.Equal(TimeSpan.FromTicks(123456789), fold.Record.Seal.Execution.Commands[0].Result.Observations.Elapsed);
            Assert.False(fold.Record.Seal.Execution.Commands[0].Observations.Details.IsDefault);
            Assert.Null(fold.Record.Seal.Execution.Commands[1].Observations);
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(fold.Record.Seal, 3));
            Assert.Equal(InventoryFrameStatus.Valid, mixed.Status);
            Assert.Equal(Version2SealFrame.ManifestDigest, mixed.Record.Seal.ManifestDigest);
        }

        [Fact]
        public void Finalized_ResolvesTheCommitRevisionBeforeDigesting()
        {
            SourceManifest proposal = SealSpecimen.Manifest(digest: null, inventoryRevision: 0);

            SourceManifest atSeven = InventoryFormat.Finalized(proposal, 7);
            SourceManifest atEight = InventoryFormat.Finalized(proposal, 8);

            Assert.Equal(7, atSeven.InventoryRevision);
            Assert.Equal(InventoryFormat.ManifestDigestOf(atSeven), atSeven.ManifestDigest);
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(proposal), atSeven.ManifestDigest);
            Assert.NotEqual(atSeven.ManifestDigest, atEight.ManifestDigest);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest(digest: atSeven.ManifestDigest, inventoryRevision: 7)), SealFieldView.Of(atSeven));
        }

        [Fact]
        public void Apply_KeepsTheSealedManifestUnchangedThroughALaterCleanupRevision()
        {
            InventoryFold folded = FoldAll(Frames(Binding, SealSequence(SealSpecimen.Manifest())));

            Assert.Equal(4, folded.Record.Revision);
            Assert.True(folded.Record.Cleanup[0].Done);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest()), SealFieldView.Of(folded.Record.Seal));
        }

        [Fact]
        public void Apply_RefusesASealBeforeAHandoff_AndAcceptsItWithOrAfterTheHandoff()
        {
            SourceManifest seal = SealSpecimen.Manifest();

            Assert.Null(InventoryRevision.Apply(null, Binding, 1, Sections(seal: seal)));
            Assert.Same(seal, InventoryRevision.Apply(null, Binding, 1, Sections(handoff: SealSpecimen.Handoff(), seal: seal)).Seal);
            InventoryRecord bound = InventoryRevision.Apply(null, Binding, 1, Sections(handoff: SealSpecimen.Handoff()));
            Assert.Same(seal, InventoryRevision.Apply(bound, Binding, 2, Sections(seal: seal)).Seal);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAnEnumBeyondItsLastMember_AndAcceptsTheLastMember()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(), ProducerStanding.Registered, null))), InventoryFormat.GenesisDigest);
            int standing = ProducersCountOffset() + 4 + 1 + 1 + (5 + 2 * "exec-1".Length) + (5 + 2 * "capture".Length) + 4 + 8;
            byte[] beyond = (byte[])frame.Clone();
            PutInt32(beyond, standing, (int)ProducerStanding.Retired + 1);
            byte[] last = (byte[])frame.Clone();
            PutInt32(last, standing, (int)ProducerStanding.Retired);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(beyond)).Status);
            InventoryFold kept = FoldOne(Redigest(last));
            Assert.Equal(InventoryFrameStatus.Valid, kept.Status);
            Assert.Equal(ProducerStanding.Retired, kept.Record.Producers[0].Standing);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForTrailingBytesInsideAFrameBody()
        {
            byte[] frame = EmptyFrame();
            byte[] longer = new byte[frame.Length + 1];
            Array.Copy(frame, 0, longer, 0, frame.Length - 32);
            longer[frame.Length - 32] = 7;
            PutInt32(longer, FrameHeader - 4, BitConverter.ToInt32(frame, FrameHeader - 4) + 1);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(longer)).Status);
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherStorageRoot()
        {
            Assert.Equal(InventoryFrameStatus.Foreign, FoldOne(EmptyFrame(), InventorySpecimen.Binding("D:\\other-root")).Status);
        }

        [Fact]
        public void TheRootIdentity_StaysExact_SoARootDifferingOnlyInCaseIsForeign()
        {
            ExecutionBinding upper = InventorySpecimen.Binding("D:\\OWNED-ROOT");
            byte[] head = InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 0, InventoryFormat.GenesisDigest));

            Assert.Equal(InventoryFrameStatus.Foreign, FoldOne(EmptyFrame(), upper).Status);
            Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(head, upper).Status);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.DecodeHead(head, Binding).Status);
            Assert.False(InventoryFormat.SameBinding(Binding, upper));
        }

        [Fact]
        public void Fold_RefusesCorruptNotIncompatible_WhenTheVersionBytesAreDamagedUnderTheOldDigest()
        {
            byte[] damaged = EmptyFrame();
            PutInt32(damaged, 8, InventoryFormat.Version + 1);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(damaged).Status);
        }

        [Fact]
        public void Head_RefusesCorrupt_WhenTheLastByteOfItsOwnDigestIsDamaged()
        {
            byte[] head = InventoryFormat.EncodeHead(Binding, Genesis);
            head[head.Length - 1] ^= 0x01;

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(head, Binding).Status);
        }

        [Fact]
        public void Apply_KeepsTwoGenerationsOfOneProducerApart_AndReplacesTheSameGeneration()
        {
            var g1 = new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Registered, null);
            var g2 = new ProducerSummary(InventorySpecimen.Producer(2), ProducerStanding.Registered, null);
            var g1Retired = new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Retired, GrantPurpose.Live);

            InventoryRecord first = InventoryRevision.Apply(null, Binding, 1, InventorySpecimen.Delta(producers: ImmutableArray.Create(g1)));
            InventoryRecord second = InventoryRevision.Apply(first, Binding, 2, InventorySpecimen.Delta(producers: ImmutableArray.Create(g2)));
            InventoryRecord third = InventoryRevision.Apply(second, Binding, 3, InventorySpecimen.Delta(producers: ImmutableArray.Create(g1Retired)));

            Assert.Equal(2, second.Producers.Length);
            Assert.Equal(2, third.Producers.Length);
            Assert.Equal(ProducerStanding.Retired, third.Producers[0].Standing);
            Assert.Equal(ProducerStanding.Registered, third.Producers[1].Standing);
        }

        private static InventoryDelta Sections(Handoff handoff = null, SourceManifest seal = null, ImmutableArray<JobSummary> jobs = default(ImmutableArray<JobSummary>))
        {
            return new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, jobs.IsDefault ? InventorySpecimen.None<JobSummary>() : jobs, handoff, seal, InventorySpecimen.None<CleanupDuty>());
        }

        private static JobSummary Job(string jobId, JobDisposition disposition)
        {
            return new JobSummary(new JobRef("exec-1", jobId, "trig-1", 1), InventorySpecimen.Producer(), Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.BlockingFailure,
                disposition, PendingReason.None, null, null, ImmutableArray<JobWindow>.Empty, null, null);
        }

        [Fact]
        public void Apply_SetsTheHandoffAndTheSealOnceEach_AndRefusesASecondSetting()
        {
            var handoff = new Handoff("terminal-1", 0, ImmutableArray<OwedWork>.Empty, 1, 3);
            var seal = new SourceManifest("exec-1", "digest-1", 2, ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty,
                null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);

            InventoryRecord bound = InventoryRevision.Apply(null, Binding, 1, Sections(handoff: handoff));
            InventoryRecord sealedRecord = InventoryRevision.Apply(bound, Binding, 2, Sections(seal: seal));

            Assert.Same(handoff, sealedRecord.Handoff);
            Assert.Same(seal, sealedRecord.Seal);
            Assert.Null(InventoryRevision.Apply(bound, Binding, 2, Sections(handoff: handoff)));
            Assert.Null(InventoryRevision.Apply(sealedRecord, Binding, 3, Sections(seal: seal)));
        }

        [Fact]
        public void Apply_ReplacesAJobByItsJobId_AndAppendsAJobOfAnotherId()
        {
            InventoryRecord first = InventoryRevision.Apply(null, Binding, 1, Sections(jobs: ImmutableArray.Create(Job("job-1", JobDisposition.Pending))));
            InventoryRecord replaced = InventoryRevision.Apply(first, Binding, 2, Sections(jobs: ImmutableArray.Create(Job("job-1", JobDisposition.Completed))));
            InventoryRecord appended = InventoryRevision.Apply(replaced, Binding, 3, Sections(jobs: ImmutableArray.Create(Job("job-2", JobDisposition.Pending))));

            Assert.Single(replaced.Jobs);
            Assert.Equal(JobDisposition.Completed, replaced.Jobs[0].Disposition);
            Assert.Equal(2, appended.Jobs.Length);
            Assert.Equal("job-2", appended.Jobs[1].Job.JobId);
        }

        private static byte[] Hex(string hex)
        {
            hex = hex.Replace(" ", "");
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return bytes;
        }

        private static byte[] WithDigest(byte[] content)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(content); }
            byte[] all = new byte[content.Length + 32];
            Array.Copy(content, all, content.Length);
            Array.Copy(hash, 0, all, content.Length, 32);
            return all;
        }

        // [Constraint] version 1's layout written out byte by byte for the binding (R:, e, a): a changed accepted
        //   layout must change the version, so an old log reads Incompatible rather than Corrupt.
        private const string BindingBytes = "01 01 01 02000000 5200 3A00 01 01000000 6500 01 01000000 6100";

        [Fact]
        public void TheVersion1FrameOfAnEmptyDelta_StillFoldsFromItsLiteralBytes_AndTheWriterEmitsTheSameBodyAtEachLaterVersion()
        {
            var binding = new ExecutionBinding(new StorageRoot("R:"), "e", "a");
            string body = BindingBytes + " 01 00000000 01 00000000 01 00000000 01 00000000 00000000 01 00000000 00 00 01 00000000";
            byte[] literal = WithDigest(Hex("454E56494E46524D 01000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal2 = WithDigest(Hex("454E56494E46524D 02000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal3 = WithDigest(Hex("454E56494E46524D 03000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));

            byte[] encoded = InventoryFormat.EncodeFrame(binding, 1, InventorySpecimen.Delta(), InventoryFormat.GenesisDigest);

            Assert.Equal(literal3, encoded);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, literal, new InventoryHead(1, literal.Length, InventoryFormat.FrameDigest(literal)), binding).Status);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, literal2, new InventoryHead(1, literal2.Length, InventoryFormat.FrameDigest(literal2)), binding).Status);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, literal3, new InventoryHead(1, literal3.Length, InventoryFormat.FrameDigest(literal3)), binding).Status);
        }

        [Fact]
        public void TheVersion1Head_StillDecodesFromItsLiteralBytes_AndTheWriterEmitsTheSameHeadAtEachLaterVersion()
        {
            var binding = new ExecutionBinding(new StorageRoot("R:"), "e", "a");
            string tail = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";
            byte[] literal = WithDigest(Hex("454E564948454144 01000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal2 = WithDigest(Hex("454E564948454144 02000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal3 = WithDigest(Hex("454E564948454144 03000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));

            byte[] encoded = InventoryFormat.EncodeHead(binding, new InventoryHead(2, 0x1234, tail));
            HeadDecoding decoded = InventoryFormat.DecodeHead(literal, binding);
            HeadDecoding decoded2 = InventoryFormat.DecodeHead(literal2, binding);
            HeadDecoding decoded3 = InventoryFormat.DecodeHead(literal3, binding);

            Assert.Equal(literal3, encoded);
            Assert.Equal(InventoryFrameStatus.Valid, decoded.Status);
            Assert.True(InventoryFormat.SameHead(new InventoryHead(2, 0x1234, tail), decoded.Head));
            Assert.Equal(InventoryFrameStatus.Valid, decoded2.Status);
            Assert.Equal(InventoryFrameStatus.Valid, decoded3.Status);
            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(WithDigest(Hex("454E564948454144 04000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail)), binding).Status);
        }

        [Fact]
        public void Fold_ReadsTheSameExecutionUnderAnyAsciiCaseOfItsId_EvenFramesWrittenUnderEach_ButNotAnotherActivationCase()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            ExecutionBinding alias = InventorySpecimen.Binding(Root, "EXEC-1");
            ExecutionBinding activationCase = InventorySpecimen.Binding(Root, "exec-1", "ACT-1");
            InventoryDelta[] sequence = InventorySpecimen.Sequence();
            byte[] first = InventoryFormat.EncodeFrame(Binding, 1, sequence[0], InventoryFormat.GenesisDigest);
            byte[] second = InventoryFormat.EncodeFrame(alias, 2, sequence[1], InventoryFormat.FrameDigest(first));
            var mixed = new List<byte[]> { first, second };

            InventoryFold underAlias = InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), alias);
            InventoryFold mixedFrames = InventoryFormat.Fold(null, Genesis, Join(mixed), HeadOf(mixed), Binding);
            InventoryFold otherActivation = InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), activationCase);

            Assert.Equal(InventoryFrameStatus.Valid, underAlias.Status);
            Assert.Equal(InventoryFieldView.Of(FoldAll(frames).Record), InventoryFieldView.Of(underAlias.Record));
            Assert.Equal(InventoryFrameStatus.Valid, mixedFrames.Status);
            Assert.Equal(InventoryFrameStatus.Foreign, otherActivation.Status);
        }
        [Fact]
        public void Fold_TakesASeriesStepOnlyWithPositiveSamples_AndAnEndPastTheAcceptedOne_AndCountsTheBatches()
        {
            InventoryDelta first = InventorySpecimen.Delta(samples: 3, series: InventorySpecimen.Step(100));
            InventoryDelta later = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(140));
            InventoryDelta noStep = InventorySpecimen.Delta(samples: 1);
            InventoryDelta stepWithoutSamples = InventorySpecimen.Delta(series: InventorySpecimen.Step(140));
            InventoryDelta sameEnd = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(100));
            InventoryDelta badDigest = InventorySpecimen.Delta(samples: 1, series: new SeriesStep(140, "ABC"));
            InventoryRecord once = InventoryRevision.Apply(null, Binding, 1, first);

            InventoryFold fold = FoldAll(Frames(Binding, new[] { first, InventorySpecimen.Delta(), later }));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(4, fold.Record.Samples);
            Assert.Equal(140, fold.Record.Series.End);
            Assert.Equal(2, fold.Record.Series.Batches);
            Assert.Equal(3, fold.Record.Series.Revision);
            Assert.Equal(InventorySpecimen.Step(140).Digest, fold.Record.Series.Digest);
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, noStep));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, stepWithoutSamples));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, sameEnd));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, badDigest));
            Assert.Null(InventoryRevision.Apply(null, Binding, 1, InventorySpecimen.Delta()).Series);
        }
    }
}
