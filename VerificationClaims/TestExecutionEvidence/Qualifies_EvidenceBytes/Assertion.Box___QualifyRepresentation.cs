// ◆ Box cases for QualifyRepresentation and its retirement through EvidenceBytesBox, with the real candidate reader
//   and the real platform decoder: real files on an owned root, inline values, and the clock the box receives.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public sealed class QualifyRepresentationBoxTest
    {
        private static readonly RepresentationBounds Bounds = new RepresentationBounds(1 << 20, 960, 600);
        private static readonly TimeSpan Ample = TimeSpan.FromSeconds(30);

        // [Constraint] C09: an unreadable candidate (missing, or outside the box's allowed root) answers Unavailable,
        //   never Qualified and never a representation defect.
        [Fact]
        public void QualifyRepresentation_AnswersUnavailable_WhenCandidateReadUnavailable()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] text = Text(64);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    string missing = Path.Combine(root.Path, "missing.txt");
                    string outside = Path.Combine(Path.GetDirectoryName(root.Path), "outside.txt");
                    foreach (string locator in new[] { missing, outside })
                    {
                        QualificationResult result = box.Qualification.QualifyRepresentation(TextRequest(Located(locator), text, Cut(TimeProvider.System)), CancellationToken.None);
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, result);
                    }
                    string present = root.Write("present.txt", text);
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TextRequest(Located(present), text, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        // [Constraint] U08 through public seams: the controlled clock the box receives (EvidenceBytesOptions.Time)
        //   lapses the cut at a reading taken during an inline read of four steps; the answer is Expired, never
        //   Qualified. The clock that never lapses is the twin and qualifies the same bytes.
        [Fact]
        public void QualifyRepresentation_AnswersExpired_WhenAttemptLapsesDuringRead()
        {
            byte[] text = Text(200 * 1024);
            for (long lapseAfter = 1; lapseAfter <= 3; lapseAfter++)
            {
                var clock = new SteppedClock(lapseAfter);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(null, clock);
                AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TextRequest(Inline(text), text, new MonotonicCut(0, Ample)), CancellationToken.None));
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(new MonotonicCut(0, Ample), CancellationToken.None));
            }
            var steady = new SteppedClock(SteppedClock.Never);
            EvidenceBytesOffer twin = QualifiesEvidenceBytesSetup.Compose(null, steady);
            Assert.Equal(QualificationStatus.Qualified, twin.Qualification.QualifyRepresentation(TextRequest(Inline(text), text, new MonotonicCut(0, Ample)), CancellationToken.None).Status);
            Assert.Equal(QualificationRetirement.Retired, twin.Retirement.Retire(new MonotonicCut(0, Ample), CancellationToken.None));
        }

        // [Constraint] C09/REQ-008: the reader holds the candidate against writers for the whole read, so a writer
        //   already holding it means exact bytes cannot be established: Unavailable with Changed, never Qualified or a
        //   definitive defect. Once the writer closes, the same candidate qualifies.
        [Fact]
        public void QualifyRepresentation_AnswersUnavailableChanged_WhenAWriterHoldsTheCandidate()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] text = Text(1024);
                string file = root.Write("held.txt", text);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                    {
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, box.Qualification.QualifyRepresentation(TextRequest(Located(file), text, Cut(TimeProvider.System)), CancellationToken.None));
                    }
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TextRequest(Located(file), text, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        // [Constraint] a writer that tries to change the candidate between two read steps is refused by the read's
        //   sharing; the answer qualifies exactly the producer-bound original bytes, and the file is unchanged.
        [Fact]
        public void QualifyRepresentation_QualifiesTheOriginalBytes_WhenAWriterTriesToChangeThemDuringTheRead()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] text = Text(200 * 1024);
                string file = root.Write("candidate.txt", text);
                bool refused = false;
                var clock = new SteppedClock(SteppedClock.Never, 3, () =>
                {
                    try
                    {
                        using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.WriteByte(0x7A);
                    }
                    catch (IOException) { refused = true; }
                });
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, clock);
                QualificationResult result = box.Qualification.QualifyRepresentation(TextRequest(Located(file), text, new MonotonicCut(0, Ample)), CancellationToken.None);
                Assert.True(refused);
                Assert.Equal(QualificationStatus.Qualified, result.Status);
                Assert.Equal(Sha256Hex(text), result.Qualified.Sha256);
                Assert.Equal(text, File.ReadAllBytes(file));
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(new MonotonicCut(0, Ample), CancellationToken.None));
            }
        }

        // [Constraint] a real JPEG from the platform encoder qualifies with the real decoder's dimensions, whether
        //   inline or from a file under the root.
        [Fact]
        public void QualifyRepresentation_QualifiesARealJpeg_InlineOrFromAFile()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                string file = root.Write("frame.jpg", jpeg);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    foreach (CandidateSource source in new[] { Inline(jpeg), Located(file) })
                    {
                        QualificationResult result = box.Qualification.QualifyRepresentation(JpegRequest(source, jpeg, Bounds), CancellationToken.None);
                        Assert.Equal(QualificationStatus.Qualified, result.Status);
                        Assert.Equal(RepresentationKind.Jpeg, result.Qualified.Kind);
                        Assert.Equal(jpeg.Length, result.Qualified.Length);
                        Assert.Equal(Sha256Hex(jpeg), result.Qualified.Sha256);
                        Assert.Equal(64, result.Qualified.Width);
                        Assert.Equal(40, result.Qualified.Height);
                        Assert.Equal(RepresentationRules.JpegV1RuleId, result.Qualified.RuleId);
                    }
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        // [Constraint] the producer bound each of these bytes, so only the representation refuses them: a real JPEG
        //   missing its last bytes is Truncated, a real PNG offered as JPEG is Malformed, and a real JPEG wider than
        //   the bounds is OverBound while the bound equal to its size qualifies.
        [Fact]
        public void QualifyRepresentation_RefusesTruncatedForeignAndOversizedImages()
        {
            byte[] jpeg = JpegSamples.Jpeg(64, 40);
            byte[] truncated = new byte[jpeg.Length - 64];
            Array.Copy(jpeg, truncated, truncated.Length);
            byte[] png = JpegSamples.Png(64, 40);
            EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(null, TimeProvider.System);
            try
            {
                AssertAnswer(QualificationStatus.Refused, QualificationRefusal.Truncated, box.Qualification.QualifyRepresentation(JpegRequest(Inline(truncated), truncated, Bounds), CancellationToken.None));
                AssertAnswer(QualificationStatus.Refused, QualificationRefusal.Malformed, box.Qualification.QualifyRepresentation(JpegRequest(Inline(png), png, Bounds), CancellationToken.None));
                AssertAnswer(QualificationStatus.Refused, QualificationRefusal.OverBound, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, new RepresentationBounds(1 << 20, 63, 40)), CancellationToken.None));
                Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, new RepresentationBounds(1 << 20, 64, 40)), CancellationToken.None).Status);
            }
            finally
            {
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            }
        }

        // [Constraint] after a real decode the box's retirement answers Retired once the decoder's context was torn
        //   down; from then on QualifyRepresentation answers Unavailable (never Qualified, never a defect), and
        //   retiring again stays Retired.
        [Fact]
        public void Retire_EndsQualification_AfterARealDecode()
        {
            byte[] jpeg = JpegSamples.Jpeg(64, 40);
            EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(null, TimeProvider.System);
            Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, Bounds), CancellationToken.None).Status);
            Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, Bounds), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TextRequest(Inline(Text(8)), Text(8), Cut(TimeProvider.System)), CancellationToken.None));
            Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
        }

        private static QualificationRequest TextRequest(CandidateSource source, byte[] bound, MonotonicCut cut)
        {
            return new QualificationRequest(source, RepresentationKind.Utf8Text, RepresentationRules.Utf8TextV1Version, RepresentationRules.Utf8TextV1RuleId, new ProducerBinding(bound.Length, Sha256Hex(bound)), Bounds, cut);
        }

        private static QualificationRequest JpegRequest(CandidateSource source, byte[] bound, RepresentationBounds bounds)
        {
            return new QualificationRequest(source, RepresentationKind.Jpeg, RepresentationRules.JpegV1Version, RepresentationRules.JpegV1RuleId, new ProducerBinding(bound.Length, Sha256Hex(bound)), bounds, Cut(TimeProvider.System));
        }

        private static CandidateSource Inline(byte[] bytes)
        {
            return new CandidateSource(CandidateSourceKind.InlineBytes, ImmutableArray.Create(bytes), null);
        }

        private static CandidateSource Located(string path)
        {
            return new CandidateSource(CandidateSourceKind.Locator, default(ImmutableArray<byte>), path);
        }

        private static MonotonicCut Cut(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), Ample);
        }

        private static byte[] Text(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)('a' + i % 26);
            return bytes;
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) hash = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static void AssertAnswer(QualificationStatus status, QualificationRefusal refusal, QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(refusal, result.Refusal);
            Assert.Null(result.Qualified);
        }
    }
}
