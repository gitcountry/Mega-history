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
                    Assert.Equal(QualificationStatus.Qualified, Asked(r => box.Qualification.QualifyRepresentation(TimedJpegRequest(present, jpeg, Cut(TimeProvider.System), r), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(r => box.Qualification.QualifyRepresentation(TimedJpegRequest(file, jpeg, Cut(TimeProvider.System), r), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(r => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, new RepresentationBounds(1 << 20, 64, 40), r), CancellationToken.None)).Status);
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
                    Assert.Equal(QualificationStatus.Qualified, Asked(r => box.Qualification.QualifyRepresentation(JpegRequest(jpegFile, jpeg, new RepresentationBounds(1 << 20, 64, 40), r), CancellationToken.None)).Status);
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
                Assert.Equal(QualificationStatus.Qualified, Asked(r => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds, r), CancellationToken.None)).Status);
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds), CancellationToken.None));
                AssertAnswer(QualificationStatus.Unavailable, QualificationRefusal.None, box.Qualification.QualifyRepresentation(TimedJpegRequest(second, other, Cut(TimeProvider.System)), CancellationToken.None));
                Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
            }
        }

        //◆ BoundInference:
        //◆   From:       A first ask over a real JPEG on a cut still unspent after it answered, the same candidate and
        //◆               bounds asked again with each answer's receipt until an ask answered otherwise, then one more
        //◆               ask without a receipt.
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
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, Asked(r => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg, Bounds, r), CancellationToken.None), first.Receipt));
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
        //◆   From:       Two real JPEGs of different bytes asked in turn, as two courses of one worker ask, each
        //◆               presenting the receipt of its own last answer with a fresh unspent cut. A turn asks again
        //◆               only while its candidate answers Unavailable, which here only a decode of the other
        //◆               candidate still acting gives, so each turn ends only after the other's decode finished. A
        //◆               candidate left alone is asked until it settles.
        //◆   Warrants:   A finished decode is collected by its own caller's next ask although the other candidate's
        //◆               decode was submitted after it finished, so both qualify within the rounds at any decode speed.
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
                    for (int round = 0; round < Rounds && (Unsettled(one) || Unsettled(other)); round++)
                    {
                        if (Unsettled(one)) one = Turn(box, firstFile, first, one, !Unsettled(other), answers);
                        if (Unsettled(other)) other = Turn(box, secondFile, second, other, !Unsettled(one), answers);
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

        //◆ BoundInference:
        //◆   From:       Three real JPEGs of different bytes: one asker asks once and never again, one asks until its
        //◆               decode is submitted and then finds its file rewritten with other bytes, and a healthy asker
        //◆               asks after both, presenting the receipt of its own last answer.
        //◆   Warrants:   The rewritten candidate is refused by the binding check before any decode. Neither the
        //◆               stopped asker's decode nor the refused one keeps the healthy candidate from qualifying.
        //◆   LeavesOpen: What the caller of the refused candidate does with its receipt.
        [Fact]
        public void QualifyRepresentation_QualifiesAHealthyCandidate_BesideAStoppedAskerAndOneWhoseBytesChanged()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] stopped = JpegSamples.Jpeg(64, 40);
                byte[] changed = JpegSamples.Jpeg(16, 12);
                byte[] healthy = JpegSamples.Jpeg(8, 8);
                string stoppedFile = root.Write("stopped.jpg", stopped);
                string changedFile = root.Write("changed.jpg", changed);
                string healthyFile = root.Write("healthy.jpg", healthy);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    AssertPending(box.Qualification.QualifyRepresentation(JpegRequest(stoppedFile, stopped, Bounds), CancellationToken.None));
                    QualificationResult submitted = AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(changedFile, changed, Bounds, r), CancellationToken.None), null, Busy);
                    AssertPending(submitted);
                    root.Write("changed.jpg", JpegSamples.Jpeg(24, 16));
                    AssertAnswer(QualificationStatus.Refused, QualificationRefusal.BindingMismatch, box.Qualification.QualifyRepresentation(JpegRequest(changedFile, changed, Bounds, submitted.Receipt), CancellationToken.None));
                    QualificationResult answer = AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(healthyFile, healthy, Bounds, r), CancellationToken.None), null, result => Busy(result) || Pending(result));
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, answer);
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       Three real JPEGs of different bytes. The first is submitted. The second is asked with the
        //◆               first's receipt and the third with a receipt no qualifier issued, each until its own decode is
        //◆               submitted, which also means the decode before it finished. Then the first is asked once with
        //◆               its own receipt.
        //◆   Warrants:   Neither the mismatched nor the foreign receipt collected anything: each answer was Pending
        //◆               under a receipt other than the one presented. The first candidate's finished decode was
        //◆               neither dropped nor blocked by the two decodes submitted after it: its own receipt collected
        //◆               it on the first ask. The other two then qualify with their own receipts.
        [Fact]
        public void QualifyRepresentation_CollectsOnlyWithItsOwnReceipt_WhileAForeignOrMismatchedReceiptDisturbsNothing()
        {
            using (var root = new OwnedEvidenceRoot())
            {
                byte[] first = JpegSamples.Jpeg(64, 40);
                byte[] mismatched = JpegSamples.Jpeg(16, 12);
                byte[] foreign = JpegSamples.Jpeg(8, 8);
                string firstFile = root.Write("first.jpg", first);
                string mismatchedFile = root.Write("mismatched.jpg", mismatched);
                string foreignFile = root.Write("foreign.jpg", foreign);
                EvidenceBytesOffer box = QualifiesEvidenceBytesSetup.Compose(root.Path, TimeProvider.System);
                try
                {
                    QualificationResult own = box.Qualification.QualifyRepresentation(JpegRequest(firstFile, first, Bounds), CancellationToken.None);
                    AssertPending(own);
                    QualificationResult other = AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(mismatchedFile, mismatched, Bounds, r), CancellationToken.None), own.Receipt, Busy);
                    AssertPending(other);
                    var unissued = new QualificationReceipt();
                    QualificationResult third = AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(foreignFile, foreign, Bounds, r), CancellationToken.None), unissued, Busy);
                    AssertPending(third);
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, box.Qualification.QualifyRepresentation(JpegRequest(firstFile, first, Bounds, own.Receipt), CancellationToken.None));
                    Assert.False(ReferenceEquals(own.Receipt, other.Receipt) || ReferenceEquals(unissued, third.Receipt), "a presented receipt that did not name these bytes was carried as if it did");
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(mismatchedFile, mismatched, Bounds, r), CancellationToken.None), other.Receipt, result => Busy(result) || Pending(result)));
                    AssertAnswer(QualificationStatus.Qualified, QualificationRefusal.None, AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(foreignFile, foreign, Bounds, r), CancellationToken.None), third.Receipt, result => Busy(result) || Pending(result)));
                }
                finally
                {
                    Assert.Equal(QualificationRetirement.Retired, box.Retirement.Retire(Cut(TimeProvider.System), CancellationToken.None));
                }
            }
        }

        private const int Rounds = 6;

        //◆ Duty:
        //◆   Actor:      The case, as one course's caller.
        //◆   Do:         Present the receipt of this candidate's last answer, ask again while the answer is
        //◆               Unavailable, and also while it is Pending when the other candidate has settled. Record the
        //◆               answer that ends the turn.
        private static QualificationResult Turn(EvidenceBytesOffer box, string file, byte[] jpeg, QualificationResult last,
            bool alone, List<string> answers)
        {
            QualificationResult result = AskedWhile(r => box.Qualification.QualifyRepresentation(JpegRequest(file, jpeg,
                Bounds, r), CancellationToken.None), last == null ? null : last.Receipt,
                answer => Busy(answer) || alone && Pending(answer));
            answers.Add(Path.GetFileNameWithoutExtension(file) + ":" + (result == null ? "null" : result.Status.ToString()));
            return result;
        }

        private static bool Unsettled(QualificationResult result)
        {
            return result == null || Pending(result) || Busy(result);
        }

        private static bool Busy(QualificationResult result)
        {
            return result.Status == QualificationStatus.Unavailable && result.Refusal == QualificationRefusal.None;
        }

        private static QualificationResult Asked(Func<QualificationReceipt, QualificationResult> ask,
            QualificationReceipt receipt = null)
        {
            return AskedWhile(ask, receipt, Pending);
        }

        //◆ Duty:
        //◆   Actor:      The case, as the caller the offer answers at once.
        //◆   Do:         Ask with the same candidate and bounds, presenting the given receipt and then each answer's
        //◆               own, again while the answer is one the case waits past, and return the first other answer. A
        //◆               real-time ceiling turns an answer that never changes into a failed case rather than a hung
        //◆               run.
        private static QualificationResult AskedWhile(Func<QualificationReceipt, QualificationResult> ask,
            QualificationReceipt receipt, Func<QualificationResult, bool> again)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                QualificationResult result = ask(receipt);
                if (result == null || !again(result)) return result;
                if (watch.Elapsed > AskCeiling) throw new TimeoutException("the offer answered " + result.Status + " for longer than the case's ceiling");
                receipt = result.Receipt;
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

        private static QualificationRequest TimedJpegRequest(string locator, byte[] bound, MonotonicCut cut,
            QualificationReceipt receipt = null)
        {
            return new QualificationRequest(locator, new ContentBinding(bound.Length, Sha256Hex(bound)), Bounds, cut, receipt);
        }

        private static QualificationRequest JpegRequest(string locator, byte[] bound, RepresentationBounds bounds,
            QualificationReceipt receipt = null)
        {
            return new QualificationRequest(locator, new ContentBinding(bound.Length, Sha256Hex(bound)), bounds, Cut(TimeProvider.System), receipt);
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
