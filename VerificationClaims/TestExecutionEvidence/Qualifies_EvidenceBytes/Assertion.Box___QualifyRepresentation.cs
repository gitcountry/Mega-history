//◆ Scope: Checks public qualification and retirement with real candidate files and the platform decoder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        private static readonly TimeSpan AskCeiling = TimeSpan.FromMinutes(1);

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
                    Assert.Equal(QualificationStatus.Qualified, Asked(() => box.Qualification.QualifyRepresentation(TimedJpegRequest(present, jpeg, Cut(TimeProvider.System)), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(() => box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, Cut(TimeProvider.System)), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(() => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, new RepresentationBounds(1 << 20, 64, 40)), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(() => box.Qualification.QualifyRepresentation(JpegRequest(jpegFile, jpeg, new RepresentationBounds(1 << 20, 64, 40)), CancellationToken.None)).Status);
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
                Assert.Equal(QualificationStatus.Qualified, Asked(() => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None)).Status);
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TimedJpegRequest(second, other, Cut(TimeProvider.System)), CancellationToken.None));
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A first ask over a real JPEG on a cut still unspent after it answered, the same candidate and
        //◆               bounds asked again until an ask answered otherwise, then one more ask.
        //◆   Warrants:   The first ask submitted the decode and answered Pending: nothing expired. The collecting ask
        //◆               answered Qualified, which an ask that submits a decode never does, so it collected the first
        //◆               ask's decode. The ask after it submitted anew and answered Pending.
        [Fact]
        public void QualifyRepresentation_CollectsTheSubmittedDecode_OnALaterAskWithTheSameCandidate()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                string file = root.Write("collected.jpg", jpeg);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    MonotonicCut cut = Cut(TimeProvider.System);
                    QualificationResult first = box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, cut), CancellationToken.None);
                    Assert.False(cut.Lapsed(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp)), "the case's own cut ended");
                    AssertPending(first);
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, Asked(() => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None)));
                    AssertPending(box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None));
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       An ask whose own cut ended before it was asked, after an unspent ask of the same candidate
        //◆               submitted its decode.
        //◆   Warrants:   The ended cut answers Expired, not the Pending of a decode still to collect.
        [Fact]
        public void QualifyRepresentation_AnswersExpired_WhenTheAsksOwnCutHasEnded()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] jpeg = JpegSamples.Jpeg(64, 40);
                string file = root.Write("expired.jpg", jpeg);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    Assert.NotNull(box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, Cut(TimeProvider.System)), CancellationToken.None));
                    MonotonicCut ended = new MonotonicCut(TimeProvider.System.GetTimestamp() - 2 * TimeProvider.System.TimestampFrequency, TimeSpan.FromSeconds(1));
                    AssertAnswer(QualificationStatus.Expired, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, ended), CancellationToken.None));
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       Two real JPEGs of different bytes asked in turn, as two courses of one worker ask: one ask
        //◆               each per turn with a fresh unspent cut, a gap longer than either decode after every ask, and a
        //◆               candidate asked no more once it answered other than Pending or Unavailable.
        //◆   Warrants:   Each candidate's decode is collected by a later ask of its own bytes, so neither caller's ask
        //◆               loses the other's finished decode and both qualify within the case's turns.
        //◆   LeavesOpen: How long a real worker's passes take between two asks of one course.
        [Fact]
        public void QualifyRepresentation_QualifiesBothCandidates_WhenTwoCallersAskInTurn()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] first = JpegSamples.Jpeg(64, 40);
                byte[] second = JpegSamples.Jpeg(8, 8);
                string firstFile = root.Write("first.jpg", first);
                string secondFile = root.Write("second.jpg", second);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    QualificationResult one = null;
                    QualificationResult other = null;
                    var answers = new List<string>();
                    for (int turn = 0; turn < Turns && (Unsettled(one) || Unsettled(other)); turn++)
                    {
                        if (Unsettled(one)) one = Turn(box, firstFile, first, answers);
                        if (Unsettled(other)) other = Turn(box, secondFile, second, answers);
                    }
                    Assert.True(one != null && one.Status == QualificationStatus.Qualified && other != null
                        && other.Status == QualificationStatus.Qualified, "the asks answered " + string.Join(" ", answers));
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        private const int Turns = 6;
        private static readonly TimeSpan TurnGap = TimeSpan.FromMilliseconds(250);

        private static QualificationResult Turn(EvidenceBytesOffer box, string file, byte[] jpeg, List<string> answers)
        {
            QualificationResult result = box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None);
            answers.Add(Path.GetFileNameWithoutExtension(file) + ":" + (result == null ? "null" : result.Status.ToString()));
            Thread.Sleep(TurnGap);
            return result;
        }

        private static bool Unsettled(QualificationResult result)
        {
            return result == null || Pending(result)
                || (result.Status == QualificationStatus.Unavailable && result.Refusal == QualificationRefusal.None);
        }

        //◆ Duty:
        //◆   Actor:      The case, as the caller the offer answers at once.
        //◆   Do:         Ask again with the same candidate and bounds while the answer is Pending, and return the first
        //◆               other answer. A real-time ceiling turns a decode that never answers into a failed case rather
        //◆               than a hung run.
        private static QualificationResult Asked(Func<QualificationResult> ask)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                QualificationResult result = ask();
                if (result == null || !Pending(result)) return result;
                if (watch.Elapsed > AskCeiling) throw new TimeoutException("the offer answered Pending for longer than the case's ceiling");
                Thread.Sleep(2);
            }
        }

        private static bool Pending(QualificationResult result)
        {
            return result.Status == QualificationStatus.Pending;
        }

        private static void AssertPending(QualificationResult result)
        {
            Assert.NotNull(result);
            Assert.True(Pending(result), "the ask answered " + result.Status + "/" + result.Refusal);
            Assert.Equal(QualificationRefusal.None, result.Refusal);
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
