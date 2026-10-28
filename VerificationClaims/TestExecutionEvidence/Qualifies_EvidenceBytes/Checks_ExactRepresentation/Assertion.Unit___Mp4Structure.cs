// ◆ Unit cases for Mp4Structure: the real Media Foundation output and its changed and truncated counterparts, and
//   hand-built corpora for each admitted form and each refused defect; pure.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;
using L = Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation.Mp4Layout;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class Mp4StructureUnitTest
    {
        [Fact]
        public void Decide_Qualifies_TheRealMediaFoundationOutput()
        {
            byte[] bytes = MediaFoundationMp4.OneFrame();
            QualificationResult result = Decide(bytes);
            Assert.Equal(QualificationStatus.Qualified, result.Status);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
            Assert.Equal(RepresentationKind.Mp4, result.Qualified.Kind);
            Assert.Equal(6697, result.Qualified.Length);
            Assert.Equal("5da24ebaa8065d1303a8749225eb4c9826fdd4142dadb5e9ead57816641c5b47", result.Qualified.Sha256);
            Assert.Equal(960, result.Qualified.Width);
            Assert.Equal(600, result.Qualified.Height);
            Assert.Equal("mp4-mega-encoder-layout-v1", result.Qualified.RuleId);
        }

        // [Constraint] each counterpart changes one field of the real bytes and is bound by its producer, so the
        //   layout, not the binding, refuses it. A changed sample byte still qualifies: frame content belongs to the
        //   encoder's decode-back, and this rule claims only the layout.
        [Fact]
        public void Decide_JudgesChangedAndTruncatedRealOutput_ByItsLayout()
        {
            byte[] real = MediaFoundationMp4.OneFrame();
            AssertRefused(QualificationRefusal.Truncated, Decide(Slice(real, real.Length - 1)));
            AssertRefused(QualificationRefusal.Truncated, Decide(Slice(real, MediaFoundationMp4.TypeAt(real, "moov") - 4)));
            AssertRefused(QualificationRefusal.UnsupportedLayout, Decide(Patched(real, "hdlr", 12, "soun")));
            AssertRefused(QualificationRefusal.UnsupportedLayout, Decide(Patched(real, "avc1", 0, "hvc1")));
            AssertRefused(QualificationRefusal.UnsupportedLayout, Decide(Patched(real, "ftyp", 4, "isom")));
            AssertRefused(QualificationRefusal.Malformed, Decide(Patched(real, "stco", 12, L.BigEndian32((uint)real.Length))));
            AssertRefused(QualificationRefusal.Malformed, Decide(Patched(real, "stsz", 12, L.BigEndian32(2))));
            AssertRefused(QualificationRefusal.Malformed, Decide(Patched(real, "tkhd", 80, L.BigEndian32(L.Pixels(961)))));
            byte[] sample = (byte[])real.Clone();
            sample[MediaFoundationMp4.TypeAt(real, "mdat") + 40] ^= 0x5A;
            Assert.Equal(QualificationStatus.Qualified, Decide(sample).Status);
        }

        // [Constraint] opaque uuid/free/skip, a 64-bit mdat, a version-1 tkhd, co64, several chunks and several stsc
        //   runs are the same layout; the exactly sufficient sizes (an empty 8-byte box, an empty 16-byte 64-bit box,
        //   an 8-byte ftyp payload, samples ending exactly at mdat's end, a uniform size filling mdat) are the twins of
        //   the refusals.
        [Fact]
        public void Decide_Qualifies_EquivalentAdmittedForms()
        {
            byte[] entry = L.SampleEntry("avc1", 960, 600, L.AvcC());
            uint d = L.DataPayload;
            byte[][] admitted =
            {
                L.Concat(L.Ftyp(), L.Box("uuid", new byte[23]), L.Box("free"), L.LargeBox("skip"), L.Mdat(), L.VideoMoov(320, 200, 24 + 31 + 8 + 16 + 8)),
                L.Concat(L.Ftyp(), L.LargeBox("mdat", new byte[6]), L.VideoMoov(320, 200, 24 + 16)),
                L.Concat(L.Box("ftyp", L.Ascii("mp42"), L.BigEndian32(0)), L.Mdat(), L.VideoMoov(320, 200, 16 + 8)),
                L.Concat(L.Ftyp(), L.Mdat(), L.Moov(L.Box("udta"), L.Trak(L.Box("edts"), L.Tkhd(1, L.Pixels(320), L.Pixels(200)), L.VideoMdia(L.VideoStbl(320, 200, d))), L.Mvhd())),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Co64(d))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(1), L.Stco(d + 5))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(5), L.Stco(d + 1))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.Stsc(2), L.Stsz(3, 3), L.Stco(d))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(2), L.StszUniform(3, 2), L.Stco(d))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.Stsc(1), L.Stsz(3, 3), L.Stco(d, d + 3))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(3), L.StscRuns(1, 1, 1, 2, 2, 1), L.Stsz(2, 2, 2), L.Stco(d, d + 2))),
            };
            for (int i = 0; i < admitted.Length; i++)
            {
                QualificationResult result = Decide(admitted[i]);
                Assert.True(result.Status == QualificationStatus.Qualified, "form " + i + " answered " + result.Status + "/" + result.Refusal);
            }
        }

        [Fact]
        public void Decide_RefusesOverBound_OnlyAboveEitherMaximum()
        {
            var bounds = new RepresentationBounds(1 << 20, 960, 600);
            Assert.Equal(QualificationStatus.Qualified, Decide(L.Admitted(960, 600), bounds).Status);
            AssertRefused(QualificationRefusal.OverBound, Decide(L.Admitted(961, 600), bounds));
            AssertRefused(QualificationRefusal.OverBound, Decide(L.Admitted(960, 601), bounds));
        }

        [Fact]
        public void Decide_RefusesTruncated_WhenTheBytesEndBeforeTheLayout()
        {
            byte[] admitted = L.Admitted(960, 600);
            byte[][] truncated =
            {
                new byte[0],
                new byte[7],
                Slice(admitted, admitted.Length - 1),
                L.Ftyp(),
                L.Concat(L.Ftyp(), L.Mdat()),
                L.Concat(L.Ftyp(), L.Box("uuid", new byte[23]), L.Mdat()),
                L.Concat(admitted, new byte[] { 0, 0, 0, 9 }),
                L.Concat(L.Ftyp(), L.Mdat(), L.RawBox(4096, "moov", new byte[16])),
                L.Concat(admitted, L.BigEndian32(1), L.Ascii("free"), new byte[4]),
                L.Concat(L.Ftyp(), L.BigEndian32(1), L.Ascii("mdat"), L.BigEndian32(0), L.BigEndian32(4096), new byte[8]),
            };
            for (int i = 0; i < truncated.Length; i++) AssertSpecimen(QualificationRefusal.Truncated, truncated, i);
        }

        [Fact]
        public void Decide_RefusesMalformed_ForSizesCountsAndOffsetsThatContradictTheBoxes()
        {
            byte[] entry = L.SampleEntry("avc1", 960, 600, L.AvcC());
            byte[][] malformed =
            {
                L.Concat(L.RawBox(4, "ftyp", new byte[4]), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.BigEndian32(1), L.Ascii("mdat"), L.BigEndian32(0), L.BigEndian32(15), new byte[8], L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Box("ftyp", L.Ascii("mp42")), L.Mdat(), L.VideoMoov(960, 600, 12 + 8)),
                L.WithMoov(L.Moov(L.Mvhd(), L.RawBox(4000, "trak", new byte[8]))),
                L.WithMoov(L.Moov(L.Mvhd(), L.RawBox(0, "trak", new byte[8]))),
                L.WithTrak(L.Trak(L.Box("tkhd", new byte[50]), L.VideoMdia(L.VideoStbl(960, 600, L.DataPayload)))),
                L.WithTrak(L.Trak(L.Box("tkhd", new byte[2]), L.VideoMdia(L.VideoStbl(960, 600, L.DataPayload)))),
                L.WithTrak(L.Trak(L.Tkhd(0, L.Pixels(960), L.Pixels(600)), L.Mdia(L.Mdhd(), L.Box("hdlr", new byte[11]), L.Minf(L.Vmhd(), L.VideoStbl(960, 600, L.DataPayload))))),
                L.WithStbl(L.Stbl(L.Box("stsd", new byte[7]), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry, L.Box("free")), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.Box("avc1", new byte[40])), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.Box("avc1", new byte[78], L.RawBox(64, "avcC", new byte[8]))), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.VideoStbl(961, 600, L.DataPayload)),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Box("stts", L.BigEndian32(0), L.BigEndian32(2), new byte[8]), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Box("stsc", L.BigEndian32(0), L.BigEndian32(0xFFFFFFFF), new byte[12]), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Box("stsz", L.BigEndian32(0), L.BigEndian32(0), L.BigEndian32(2), L.BigEndian32(6)), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(7), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.Stsc(1), L.Stsz(3, 4), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Box("stsz", L.BigEndian32(0), L.BigEndian32(0xFFFFFFFF), L.BigEndian32(0xFFFFFFFF)), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Box("stsz", L.BigEndian32(0), L.BigEndian32(0), L.BigEndian32(0xFFFFFFFF), L.BigEndian32(6)), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload - 1))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload + 6))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Co64(0x100000000UL + L.DataPayload))),
                L.WithStbl(L.VideoStbl(960, 601, L.DataPayload)),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload + 1))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(3), L.StszUniform(3, 3), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(2), L.StszUniform(3, 4), L.Stco(L.DataPayload, L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(4), L.Stsc(2), L.Stsz(3, 3, 3, 3), L.Stco(L.DataPayload, L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(2), L.Box("stsz", L.BigEndian32(0), L.BigEndian32(3), L.BigEndian32(2), L.BigEndian32(0)), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Box("stsz", L.BigEndian32(0), L.BigEndian32(0), L.BigEndian32(1), L.BigEndian32(6), L.BigEndian32(0)), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Box("stts", L.BigEndian32(0), L.BigEndian32(1), L.BigEndian32(1), L.BigEndian32(1000), L.BigEndian32(0)), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Box("stsc", L.BigEndian32(0), L.BigEndian32(1), L.BigEndian32(1), L.BigEndian32(1), L.BigEndian32(1), L.BigEndian32(0)), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Box("stco", L.BigEndian32(0), L.BigEndian32(1), L.BigEndian32(L.DataPayload), L.BigEndian32(0)))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Box("co64", L.BigEndian32(0), L.BigEndian32(1), L.BigEndian32(0), L.BigEndian32(L.DataPayload), L.BigEndian32(0)))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.StscRuns(2, 1, 1), L.Stsz(3, 3), L.Stco(L.DataPayload, L.DataPayload + 3))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.StscRuns(1, 1, 1, 1, 1, 1), L.Stsz(3, 3), L.Stco(L.DataPayload, L.DataPayload + 3))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.StscRuns(1, 1, 1, 3, 1, 1), L.Stsz(3, 3), L.Stco(L.DataPayload, L.DataPayload + 3))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.StscRuns(1, 0, 1, 2, 1, 1), L.Stsz(6), L.Stco(L.DataPayload, L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(0), L.Stco(L.DataPayload + 6))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.StscRuns(1, 1, 2), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(2), L.Stsc(1), L.Stsz(3, 3), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(2), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Box("stco", L.BigEndian32(0), L.BigEndian32(0xFFFFFFFF), L.BigEndian32(L.DataPayload)))),
            };
            for (int i = 0; i < malformed.Length; i++) AssertSpecimen(QualificationRefusal.Malformed, malformed, i);
        }

        // [Constraint] audio-only or another codec, fragmented or metadata without usable media, duplicate or
        //   missing required boxes and other top-level shapes are outside the admitted profile.
        [Fact]
        public void Decide_RefusesUnsupportedLayout_ForShapesOutsideTheAdmittedProfile()
        {
            byte[] trak = L.VideoTrak(960, 600, L.DataPayload);
            byte[] tkhd = L.Tkhd(0, L.Pixels(960), L.Pixels(600));
            byte[] tkhdV2 = (byte[])tkhd.Clone();
            tkhdV2[8] = 2;
            byte[] stbl = L.VideoStbl(960, 600, L.DataPayload);
            byte[] entry = L.SampleEntry("avc1", 960, 600, L.AvcC());
            byte[][] unsupported =
            {
                L.Concat(L.Mdat(), L.Ftyp(), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.VideoMoov(960, 600, (uint)(24 + L.VideoMoov(960, 600, 0).Length + 8)), L.Mdat()),
                L.Concat(L.Ftyp("isom"), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.Ftyp(), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.Mdat(), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload), L.VideoMoov(960, 600, L.DataPayload)),
                L.Concat(L.Ftyp(), L.Mdat(), L.VideoMoov(960, 600, L.DataPayload), L.Box("moof", new byte[16])),
                L.Concat(L.Ftyp(), L.VideoMoov(960, 600, 0), L.RawBox(0, "mdat", new byte[6])),
                L.WithMoov(L.Moov(L.Mvhd(), trak, L.Box("mvex", L.Box("trex", new byte[24])))),
                L.WithMoov(L.Moov(L.Mvhd())),
                L.WithMoov(L.Moov(L.Mvhd(), trak, trak)),
                L.WithMoov(L.Moov(trak)),
                L.WithMoov(L.Moov(L.Mvhd(), L.Mvhd(), trak)),
                L.WithTrak(L.Trak(tkhd)),
                L.WithTrak(L.Trak(L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(tkhd, tkhd, L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(tkhdV2, L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(L.Box("tkhd", new byte[85]), L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(L.Tkhd(0, L.Pixels(960) | 0x8000, L.Pixels(600)), L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(L.Tkhd(1, L.Pixels(960), L.Pixels(600) | 1), L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(L.Tkhd(0, 0, 0), L.VideoMdia(stbl))),
                L.WithTrak(L.Trak(tkhd, L.Mdia(L.Mdhd(), L.Minf(L.Vmhd(), stbl)))),
                L.WithTrak(L.Trak(tkhd, L.Mdia(L.Mdhd(), L.Hdlr("soun"), L.Minf(L.Box("smhd", new byte[8]), stbl)))),
                L.WithTrak(L.Trak(tkhd, L.Mdia(L.Mdhd(), L.Hdlr("vide"), L.Minf(L.Box("smhd", new byte[8]), stbl)))),
                L.WithTrak(L.Trak(tkhd, L.Mdia(L.Mdhd(), L.Hdlr("vide")))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload), L.Co64(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(2, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.SampleEntry("hvc1", 960, 600, L.Box("hvcC", new byte[8]))), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.SampleEntry("mp4a", 960, 600, L.Box("esds", new byte[8]))), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.SampleEntry("avc1", 960, 600)), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, L.SampleEntry("avc1", 960, 600, L.AvcC(), L.AvcC())), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(0), L.Stsc(1), L.Stsz(6), L.Stco(L.DataPayload))),
                L.WithStbl(L.Stbl(L.Stsd(1, entry), L.Stts(1), L.Stsc(1), L.Stsz(6), L.Stco())),
            };
            for (int i = 0; i < unsupported.Length; i++) AssertSpecimen(QualificationRefusal.UnsupportedLayout, unsupported, i);
        }

        // [Constraint] nesting inside an opaque box is never entered, and nesting where a required box belongs is
        //   refused without walking it; both answer promptly with no recursion.
        [Fact]
        public void Decide_WalksNoDeeperThanTheLayout_WhateverTheNesting()
        {
            byte[] deep = L.Box("udta");
            for (int i = 0; i < 2000; i++) deep = L.Box("udta", deep);
            Assert.Equal(QualificationStatus.Qualified, Decide(L.WithMoov(L.Moov(L.Mvhd(), L.VideoTrak(960, 600, L.DataPayload), deep))).Status);
            byte[] nestedTracks = L.Box("trak");
            for (int i = 0; i < 2000; i++) nestedTracks = L.Box("trak", nestedTracks);
            AssertRefused(QualificationRefusal.UnsupportedLayout, Decide(L.WithTrak(nestedTracks)));
        }

        [Fact]
        public void Decide_JudgesRuleAndBindingBeforeTheLayout()
        {
            byte[] broken = L.Ftyp();
            QualificationRequest unbound = QualificationSpecimen.Request(RepresentationKind.Mp4, QualificationSpecimen.Version, QualificationSpecimen.Mp4Rule, QualificationSpecimen.BindingOf(L.Admitted(960, 600)), QualificationSpecimen.Roomy);
            AssertRefused(QualificationRefusal.BindingMismatch, Mp4Structure.Decide(QualificationSpecimen.Read(broken), unbound));
            QualificationRequest rule = QualificationSpecimen.Request(RepresentationKind.Mp4, "1", "mp4-mega-encoder-layout", QualificationSpecimen.BindingOf(broken), QualificationSpecimen.Roomy);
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

        private static byte[] Slice(byte[] bytes, int length)
        {
            byte[] slice = new byte[length];
            System.Array.Copy(bytes, slice, length);
            return slice;
        }

        // [Constraint] a copy with `value` written `delta` bytes after the first occurrence of box type `type`.
        private static byte[] Patched(byte[] bytes, string type, int delta, byte[] value)
        {
            byte[] copy = (byte[])bytes.Clone();
            System.Array.Copy(value, 0, copy, MediaFoundationMp4.TypeAt(bytes, type) + delta, value.Length);
            return copy;
        }

        private static byte[] Patched(byte[] bytes, string type, int delta, string value)
        {
            return Patched(bytes, type, delta, L.Ascii(value));
        }

        private static void AssertSpecimen(QualificationRefusal refusal, byte[][] specimens, int index)
        {
            QualificationResult result = Decide(specimens[index]);
            Assert.NotNull(result);
            Assert.True(result.Status == QualificationStatus.Refused && result.Refusal == refusal, "specimen " + index + " answered " + result.Status + "/" + result.Refusal + ", expected " + refusal);
            Assert.Null(result.Qualified);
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
