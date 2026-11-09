//◆ Scope: Checks public qualification and retirement with real candidate files and the platform decoder.
//◆ Best-known arts: public-contract integration tests.
//◇ Minimal sufficiency: owned candidate files and injected clock; no private-unit shortcut.
using System;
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
                        QualificationResult result = box.Qualification.QualifyRepresentation(TimedJpegRequest(locator, jpeg, Cut(TimeProvider.System)), CancellationToken.None);
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, result);
                    }
                    string present = root.Write("present.jpg", jpeg);
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TimedJpegRequest(present, jpeg, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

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
                        AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.Changed, box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, Cut(TimeProvider.System)), CancellationToken.None));
                    }
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, Cut(TimeProvider.System)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       A real 64-by-40 JPEG with each dimension ceiling one pixel below its size, then both ceilings
        //◆               at its size.
        //◆   Warrants:   The public answer enforces both ceilings. Framing refuses the over-bound twins before decode.
        //◆   LeavesOpen: Whether the native decoder would independently reject either dimension.
        [Fact]
        public void QualifyRepresentation_QualifiesARealJpeg_OnlyWithinItsOwnMeasuredDimensions()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                string file = root.Write("frame.jpg", jpeg);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.OverBound, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, new RepresentationBounds(1 << 20, 63, 40)), CancellationToken.None));
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.OverBound, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, new RepresentationBounds(1 << 20, 64, 39)), CancellationToken.None));
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, new RepresentationBounds(1 << 20, 64, 40)), CancellationToken.None).Status);
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.BindingMismatch, box.Qualification.QualifyRepresentation(new QualificationRequest(file, new ContentBinding(jpeg.Length, Sha256Hex(JpegSamples.Jpeg(8, 8))), Bounds, Cut(TimeProvider.System)), CancellationToken.None));
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bind each negative specimen to its own producer digest.
        //◇   Because:    Otherwise a binding refusal could prevent the intended representation check.
        [Fact]
        public void QualifyRepresentation_RefusesTruncatedForeignAndOversizedImages()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                byte[] truncated = new byte[jpeg.Length - 64];
                Array.Copy(jpeg, truncated, truncated.Length);
                byte[] png = JpegSamples.Png(64, 40);
                string jpegFile = root.Write("whole.jpg", jpeg);
                string truncatedFile = root.Write("truncated.jpg", truncated);
                string pngFile = root.Write("foreign.jpg", png);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.Truncated, box.Qualification.QualifyRepresentation(JpegRequest(truncatedFile, truncated, Bounds), CancellationToken.None));
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.Malformed, box.Qualification.QualifyRepresentation(JpegRequest(pngFile, png, Bounds), CancellationToken.None));
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.OverBound, box.Qualification.QualifyRepresentation(JpegRequest(jpegFile, jpeg, new RepresentationBounds(1 << 20, 63, 40)), CancellationToken.None));
                    Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(jpegFile, jpeg, new RepresentationBounds(1 << 20, 64, 40)), CancellationToken.None).Status);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        [Fact]
        public void Retire_EndsQualification_AfterARealDecode()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                byte[] other = JpegSamples.Jpeg(8, 8);
                string file = root.Write("decoded.jpg", jpeg);
                string second = root.Write("second.jpg", other);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                Assert.Equal(QualificationStatus.Qualified, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None).Status);
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TimedJpegRequest(second, other, Cut(TimeProvider.System)), CancellationToken.None));
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            }
        }

        private static QualificationRequest TimedJpegRequest(string locator, byte[] bound, MonotonicCut cut)
        {
            return new QualificationRequest(locator, new ContentBinding(bound.Length, Sha256Hex(bound)), Bounds, cut);
        }

        private static QualificationRequest JpegRequest(string locator, byte[] bound, RepresentationBounds bounds)
        {
            return new QualificationRequest(locator, new ContentBinding(bound.Length, Sha256Hex(bound)), bounds, Cut(TimeProvider.System));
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
        }
    }
}
