//◆ Scope: Checks shared JPEG framing, declared image bounds and borrowed-input preservation.
//◆ Best-known arts: grammar boundary cases; own-unit testing; independent literal oracles.
//◇ Minimal sufficiency: framing facts never claim platform decodability or complete byte qualification.
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_JpegFraming
{
    public sealed class JpegFramingUnitTest
    {
        private static readonly RepresentationBounds Bounds = new RepresentationBounds(4096, 960, 600);

        [Fact]
        public void Inspect_RefusesMissingOrForeignFraming_BeforeAnyDecoder()
        {
            AssertFrame(QualificationRefusal.Truncated);
            AssertFrame(QualificationRefusal.Malformed, 0x00);
            AssertFrame(QualificationRefusal.Malformed, 0xFF);
            AssertFrame(QualificationRefusal.Malformed, 0x00, 0xD8, 0xFF, 0xC0);
            AssertFrame(QualificationRefusal.Malformed, 0xD8, 0xFF, 0xFF, 0xD9);
            AssertFrame(QualificationRefusal.Malformed, 0x89, 0x50, 0x4E, 0x47, 0xFF, 0xD9);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08);
            AssertFrame(QualificationRefusal.Truncated, 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0xFF, 0xD9);
            JpegFrameCheck minimal = Inspect(Bytes(0xFF, 0xD8, 0xFF, 0xD9));
            Assert.Equal(QualificationRefusal.None, minimal.Refusal);
            Assert.False(minimal.DimensionsKnown);
        }

        [Fact]
        public void Inspect_RefusesDeclaredDimensions_OnlyAboveEitherBound()
        {
            Assert.Equal(QualificationRefusal.OverBound, Inspect(Declaring(0xC0, 961, 600)).Refusal);
            Assert.Equal(QualificationRefusal.OverBound, Inspect(Declaring(0xC2, 960, 601)).Refusal);
            JpegFrameCheck exact = Inspect(Declaring(0xC0, 960, 600));
            Assert.Equal(QualificationRefusal.None, exact.Refusal);
            Assert.True(exact.DimensionsKnown);
            Assert.Equal(960, exact.Width);
            Assert.Equal(600, exact.Height);
            JpegFrameCheck smaller = Inspect(Declaring(0xC0, 320, 200));
            Assert.Equal(QualificationRefusal.None, smaller.Refusal);
            Assert.True(smaller.DimensionsKnown);
            Assert.Equal(320, smaller.Width);
            Assert.Equal(200, smaller.Height);
            JpegFrameCheck huffmanOnly = Inspect(Declaring(0xC4, 4000, 4000));
            Assert.Equal(QualificationRefusal.None, huffmanOnly.Refusal);
            Assert.False(huffmanOnly.DimensionsKnown);
        }

        [Fact]
        public void Inspect_ReadsOnlyFrameHeaders_BeforeTheFirstScan()
        {
            for (int marker = 0xC0; marker <= 0xCF; marker++)
            {
                bool frameHeader = marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                JpegFrameCheck over = Inspect(Declaring(marker, 961, 600));
                JpegFrameCheck within = Inspect(Declaring(marker, 960, 600));
                Assert.Equal(QualificationRefusal.None, within.Refusal);
                Assert.Equal(frameHeader, within.DimensionsKnown);
                Assert.Equal(frameHeader ? QualificationRefusal.OverBound : QualificationRefusal.None, over.Refusal);
            }
            int[] header = { 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x02, 0x58, 0x03, 0xC1, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 };
            int[] scan = { 0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00 };
            AssertDeclaredOverBound(true, new[] { 0xFF, 0xFF, 0xFF }, header, scan);
            AssertDeclaredOverBound(true, new[] { 0xFF, 0xD0, 0xFF, 0x01 }, header, scan);
            AssertDeclaredOverBound(false, scan, header);
            AssertDeclaredOverBound(true, header, scan);
            JpegFrameCheck noFrameBeforeScan = Inspect(Bytes(
                0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0xD9));
            Assert.Equal(QualificationRefusal.None, noFrameBeforeScan.Refusal);
            Assert.False(noFrameBeforeScan.DimensionsKnown);
            AssertFrame(QualificationRefusal.Malformed, 0xFF, 0x00, 0xFF, 0xE0, 0x00, 0x02, 0xFF, 0xD9);
        }

        [Fact]
        public void Inspect_PreservesTheBorrowedBytes_WhenAdmittedOrRefused()
        {
            foreach (byte[] bytes in new[] { Declaring(0xC0, 960, 600), Declaring(0xC0, 961, 600), Bytes(0x00) })
            {
                byte[] original = (byte[])bytes.Clone();
                Inspect(bytes);
                Assert.Equal(original, bytes);
            }
        }

        private static JpegFrameCheck Inspect(byte[] bytes)
        {
            return UnitFactory.Create().Inspect(bytes, Bounds);
        }

        private static void AssertFrame(QualificationRefusal refusal, params int[] values)
        {
            Assert.Equal(refusal, Inspect(Bytes(values)).Refusal);
        }

        private static void AssertDeclaredOverBound(bool overBound, params int[][] groups)
        {
            var values = new List<int> { 0xFF, 0xD8 };
            foreach (int[] group in groups) values.AddRange(group);
            values.Add(0xFF);
            values.Add(0xD9);
            Assert.Equal(overBound ? QualificationRefusal.OverBound : QualificationRefusal.None, Inspect(Bytes(values.ToArray())).Refusal);
        }

        //◆ BoundInference:
        //◆   From:       Hand-built marker bytes.
        //◆   Warrants:   The case exercises framing and declared dimensions.
        //◆   LeavesOpen: Native decodability.
        private static byte[] Declaring(int marker, int width, int height)
        {
            return Bytes(
                0xFF, 0xD8,
                0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
                0xFF, marker, 0x00, 0x11, 0x08, height >> 8, height & 0xFF, width >> 8, width & 0xFF, 0x03,
                0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
                0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00, 0x55,
                0xFF, 0xD9);
        }

        private static byte[] Bytes(params int[] values)
        {
            var bytes = new byte[values.Length];
            for (int i = 0; i < values.Length; i++) bytes[i] = checked((byte)values[i]);
            return bytes;
        }
    }
}
