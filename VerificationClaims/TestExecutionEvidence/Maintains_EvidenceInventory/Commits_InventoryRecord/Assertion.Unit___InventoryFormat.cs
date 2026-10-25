// ◆ Unit cases for the inventory log codec: lossless revision frames and fold, the head, damage, version and binding
//   refusals, and lengths admitted before allocation.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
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
            InventoryDelta first = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")), samples: int.MaxValue);
            InventoryDelta repeatedGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")));
            InventoryDelta newGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-3")));
            InventoryDelta overflow = InventorySpecimen.Delta(samples: 1);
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
            InventoryFold fold = FoldAll(Frames(Binding, new[] { InventorySpecimen.Delta(samples: int.MaxValue - 1), InventorySpecimen.Delta(samples: 1) }));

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
    }
}
