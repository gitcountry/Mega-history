//◆ Checks public qualification/retirement with real candidate reads and platform decoding.
//◆ Best-known arts: public-contract integration tests.
//◇ Minimal sufficiency: owned files/inline values and injected clock; no private-unit shortcut.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public sealed class QualifyRepresentationBoxTest
    {
        private static readonly RepresentationBounds Bounds = new RepresentationBounds(1 << 20, 960, 600);
        private static readonly TimeSpan Ample = TimeSpan.FromSeconds(30);

        [Fact]
        public void QualifyRepresentation_AnswersUnavailable_WhenCandidateReadUnavailable()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    string missing = Path.Combine(root.Path, "missing.jpg");
                    string outside = Path.Combine(Path.GetDirectoryName(root.Path), "outside.jpg");
                    foreach (string locator in new[] { missing, outside })
                    {
                        QualificationResult result = box.Qualification.QualifyRepresentation(TimedJpegRequest(Located(locator), jpeg, Cut(TimeProvider.System)), CancellationToken.None);
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, result);
                    }
                    string present = root.Write("present.jpg", jpeg);
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TimedJpegRequest(Located(present), jpeg, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◇ Twin: once the writer closes, the same candidate qualifies.
        [Fact]
        public void QualifyRepresentation_AnswersUnavailableChanged_WhenAWriterHoldsTheCandidate()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                string file = root.Write("held.jpg", jpeg);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                    {
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, box.Qualification.QualifyRepresentation(TimedJpegRequest(Located(file), jpeg, Cut(TimeProvider.System)), CancellationToken.None));
                    }
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TimedJpegRequest(Located(file), jpeg, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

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

        //◇ the producer bound each of these bytes, so only the representation refuses them; the bound equal
        //◇  to the JPEG's size is the qualifying twin.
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

        [Fact]
        public void Retire_EndsQualification_AfterARealDecode()
        {
            byte[] jpeg = JpegSamples.Jpeg(64, 40);
            EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(null, TimeProvider.System);
            Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, Bounds), CancellationToken.None).Status);
            Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(Inline(jpeg), jpeg, Bounds), CancellationToken.None));
            AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TimedJpegRequest(Inline(JpegSamples.Jpeg(8, 8)), JpegSamples.Jpeg(8, 8), Cut(TimeProvider.System)), CancellationToken.None));
            Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
        }

        private static QualificationRequest TimedJpegRequest(CandidateSource source, byte[] bound, MonotonicCut cut)
        {
            return new QualificationRequest(source, RepresentationKind.Jpeg, RepresentationRules.JpegV1Version, RepresentationRules.JpegV1RuleId, new ContentBinding(bound.Length, Sha256Hex(bound)), Bounds, cut);
        }

        private static QualificationRequest JpegRequest(CandidateSource source, byte[] bound, RepresentationBounds bounds)
        {
            return new QualificationRequest(source, RepresentationKind.Jpeg, RepresentationRules.JpegV1Version, RepresentationRules.JpegV1RuleId, new ContentBinding(bound.Length, Sha256Hex(bound)), bounds, Cut(TimeProvider.System));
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
