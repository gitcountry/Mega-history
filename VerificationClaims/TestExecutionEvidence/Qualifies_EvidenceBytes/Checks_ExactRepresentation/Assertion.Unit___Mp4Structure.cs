// ◆ Unit cases for Mp4Structure over hand-built box corpora: the admitted layout, its truncations, malformed sizes
//   and unsupported shapes; pure.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class Mp4StructureUnitTest
    {
        [Fact]
        public void Decide_Qualifies_TheAdmittedLayoutWithTrackDimensions()
        {
            byte[] bytes = Mp4Layout.Admitted(960, 600);
            QualificationResult result = Decide(bytes);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
            Assert.Equal(RepresentationKind.Mp4, result.Qualified.Kind);
            Assert.Equal(bytes.Length, result.Qualified.Length);
            Assert.Equal(QualificationSpecimen.Sha256Hex(bytes), result.Qualified.Sha256);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(600, result.Qualified.Height);
            Assert.Equal("mp4-mega-encoder-layout-v1", result.Qualified.RuleId);
        }

        // [Constraint] moov before mdat, free and skip padding, a 64-bit mdat and a version-1 tkhd are the same layout;
        //   the exactly sufficient sizes (an empty 8-byte box, an empty 16-byte 64-bit box, an 8-byte ftyp payload)
        //   are the twins of the Malformed refusals.
        [Fact]
        public void Decide_Qualifies_EquivalentAdmittedForms()
        {
            byte[][] admitted =
            {
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.VideoMoov(320, 200), Mp4Layout.Mdat()),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Box("free"), Mp4Layout.Mdat(), Mp4Layout.Box("skip", new byte[3]), Mp4Layout.VideoMoov(320, 200)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.LargeBox("mdat", new byte[5]), Mp4Layout.VideoMoov(320, 200)),
                Mp4Layout.Concat(Mp4Layout.Box("ftyp", Mp4Layout.Ascii("isom"), Mp4Layout.BigEndian32(0)), Mp4Layout.LargeBox("mdat"), Mp4Layout.VideoMoov(320, 200)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Box("udta"), Mp4Layout.Trak(Mp4Layout.Box("edts"), Mp4Layout.Tkhd(1, Mp4Layout.Pixels(320), Mp4Layout.Pixels(200))), Mp4Layout.Mvhd())),
            };
            foreach (byte[] bytes in admitted)
            {
                QualificationResult result = Decide(bytes);
                Assert.Equal(QualificationStatus.Qualified, result.Status);
                Assert.Equal(320, result.Qualified.Width);
                Assert.Equal(200, result.Qualified.Height);
            }
        }

        [Fact]
        public void Decide_RefusesOverBound_OnlyAboveEitherMaximum()
        {
            var bounds = new RepresentationBounds(1 << 20, 960, 600);
            Assert.Equal(QualificationStatus.Qualified, Decide(Mp4Layout.Admitted(960, 600), bounds).Status);
            AssertRefused(QualificationRefusal.OverBound, Decide(Mp4Layout.Admitted(961, 600), bounds));
            AssertRefused(QualificationRefusal.OverBound, Decide(Mp4Layout.Admitted(960, 601), bounds));
        }

        [Fact]
        public void Decide_RefusesTruncated_WhenTheBytesEndBeforeTheLayout()
        {
            byte[] admitted = Mp4Layout.Admitted(960, 600);
            byte[] cut = new byte[admitted.Length - 1];
            System.Array.Copy(admitted, cut, cut.Length);
            byte[][] truncated =
            {
                new byte[0],
                new byte[7],
                cut,
                Mp4Layout.Ftyp(),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat()),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Admitted(960, 600), new byte[] { 0, 0, 0, 9 }),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.RawBox(4096, "moov", new byte[16])),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600), Mp4Layout.BigEndian32(1), Mp4Layout.Ascii("free"), new byte[4]),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.VideoMoov(960, 600), Mp4Layout.BigEndian32(1), Mp4Layout.Ascii("mdat"), Mp4Layout.BigEndian32(0), Mp4Layout.BigEndian32(4096), new byte[8]),
            };
            foreach (byte[] bytes in truncated) AssertRefused(QualificationRefusal.Truncated, Decide(bytes));
        }

        [Fact]
        public void Decide_RefusesMalformed_ForSizesThatContradictTheBoxes()
        {
            byte[] shortTkhd = Mp4Layout.Box("tkhd", new byte[50]);
            byte[][] malformed =
            {
                Mp4Layout.Concat(Mp4Layout.RawBox(4, "ftyp", new byte[4]), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.BigEndian32(1), Mp4Layout.Ascii("mdat"), Mp4Layout.BigEndian32(0), Mp4Layout.BigEndian32(15), new byte[8], Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Box("ftyp", Mp4Layout.Ascii("isom")), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.RawBox(200, "trak", new byte[8]))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.RawBox(0, "trak", new byte[8]))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.RawBox(4, "tkhd", new byte[0])))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(shortTkhd))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Box("tkhd", new byte[2])))),
            };
            foreach (byte[] bytes in malformed) AssertRefused(QualificationRefusal.Malformed, Decide(bytes));
        }

        [Fact]
        public void Decide_RefusesUnsupportedLayout_ForShapesTheEncoderDoesNotWrite()
        {
            byte[] trak = Mp4Layout.Trak(Mp4Layout.Tkhd(0, Mp4Layout.Pixels(960), Mp4Layout.Pixels(600)));
            byte[] tkhdV2 = Mp4Layout.Tkhd(0, Mp4Layout.Pixels(960), Mp4Layout.Pixels(600));
            tkhdV2[8] = 2;
            byte[][] unsupported =
            {
                Mp4Layout.Concat(Mp4Layout.Mdat(), Mp4Layout.Ftyp(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600), Mp4Layout.VideoMoov(960, 600)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.VideoMoov(960, 600), Mp4Layout.Box("uuid", new byte[16])),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.VideoMoov(960, 600), Mp4Layout.RawBox(0, "mdat", new byte[6])),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd())),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), trak, trak)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(trak)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Mvhd(), trak)),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Box("mdia")))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(tkhdV2, tkhdV2))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(tkhdV2))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Box("tkhd", new byte[85])))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Tkhd(0, Mp4Layout.Pixels(960) | 0x8000, Mp4Layout.Pixels(600))))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Tkhd(1, Mp4Layout.Pixels(960), Mp4Layout.Pixels(600) | 1)))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Tkhd(0, 0, 0)))),
                Mp4Layout.Concat(Mp4Layout.Ftyp(), Mp4Layout.Mdat(), Mp4Layout.Moov(Mp4Layout.Mvhd(), Mp4Layout.Trak(Mp4Layout.Tkhd(0, Mp4Layout.Pixels(960), 0)))),
            };
            for (int i = 0; i < unsupported.Length; i++)
            {
                QualificationResult result = Decide(unsupported[i]);
                Assert.NotNull(result);
                Assert.True(result.Status == QualificationStatus.Refused && result.Refusal == QualificationRefusal.UnsupportedLayout, "specimen " + i + " answered " + result.Status + "/" + result.Refusal);
                Assert.Null(result.Qualified);
            }
        }

        [Fact]
        public void Decide_JudgesRuleAndBindingBeforeTheLayout()
        {
            byte[] broken = Mp4Layout.Ftyp();
            QualificationRequest unbound = QualificationSpecimen.Request(RepresentationKind.Mp4, QualificationSpecimen.Version, QualificationSpecimen.Mp4Rule, QualificationSpecimen.BindingOf(Mp4Layout.Admitted(960, 600)), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.BindingMismatch, Mp4Structure.Decide(QualificationSpecimen.Read(broken), unbound));
            QualificationRequest rule = QualificationSpecimen.Request(RepresentationKind.Mp4, "1", "utf8-strict-v1", QualificationSpecimen.BindingOf(broken), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.UnsupportedRule, Mp4Structure.Decide(QualificationSpecimen.Read(broken), rule));
        }

        private static QualificationResult Decide(byte[] bytes)
        {
            return Mp4Structure.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Mp4, bytes));
        }

        private static QualificationResult Decide(byte[] bytes, RepresentationBounds bounds)
        {
            return Mp4Structure.Decide(QualificationSpecimen.Read(bytes), QualificationSpecimen.Request(RepresentationKind.Mp4, bytes, bounds));
        }

        private static void AssertRefused(QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(QualificationStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
            Assert.Null(result.Qualified);
        }
    }
}
