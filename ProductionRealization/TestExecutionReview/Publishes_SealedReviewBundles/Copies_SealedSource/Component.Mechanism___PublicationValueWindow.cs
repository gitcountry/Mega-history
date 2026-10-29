// ◆ A bounded operation-local byte window commits only completely decoded original grammar atoms.
using System;
using System.IO;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        // [Constraint] native read-ahead is charged to THIS call even when an unfinished final atom must be read
        //   again. The exact successful atom bytes alone advance the retained SHA and grammar/offset. The raw
        //   array, stream and trial scan do not survive this call; a residual quantum cannot poison its cursor.
        //   Capacity reserves the raw array plus overlapping old/trial/selected row graphs before allocation.
        private PublicationReadIssue AdvanceBundleWindow(PublicationReadHold hold, ref long work, ref long decodedWork,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CheckReadActive(hold, cut, cancellation);
            long row = Math.Max(8192, _readAdmission.MaxDecodedRowBytes);
            if (decodedWork < 8192 || row > (decodedWork - 8192) / 3)
                return PublicationReadIssue.ReaderCapacity;
            long rawCapacity = Math.Min(decodedWork / 2, decodedWork - 3 * row - 8192);
            long remaining = hold.InputLength - hold.InputOffset;
            if (remaining < 0) throw new InvalidDataException("Read position beyond original file.");
            if (remaining != 0 && rawCapacity <= 0) return PublicationReadIssue.ReaderCapacity;
            long wanted = Math.Min(work, remaining);
            long count = Math.Min(Math.Min(wanted, Math.Max(0, rawCapacity)), int.MaxValue);
            bool capacityLimited = count < wanted;
            if (remaining != 0 && count == 0) return PublicationReadIssue.WorkBudget;
            long rawReserved = checked(count + 1024);
            if (rawReserved > decodedWork) return PublicationReadIssue.ReaderCapacity;
            decodedWork -= rawReserved;
            var bytes = new byte[(int)count];
            string relative = hold.Part == PublicationReadPart.Foundation ? hold.FoundationFile.RelativePath : FailureName;
            string file = Path.Combine(_root, hold.Namespace, Native(relative));
            CheckReadActive(hold, cut, cancellation);
            using (var native = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                CheckReadActive(hold, cut, cancellation);
                if (native.Length != hold.InputLength) throw new PublicationDataMismatch(PublicationReadIssue.DigestMismatch);
                CheckReadActive(hold, cut, cancellation); native.Seek(hold.InputOffset, SeekOrigin.Begin);
                int filled = 0;
                while (filled < bytes.Length)
                {
                    CheckReadActive(hold, cut, cancellation);
                    int read = native.Read(bytes, filled, Math.Min(ChunkBytes, bytes.Length - filled));
                    if (read <= 0) throw new EndOfStreamException();
                    filled += read; work -= read;
                    CheckReadActive(hold, cut, cancellation);
                }
            }
            CheckReadActive(hold, cut, cancellation);
            long windowFrom = hold.InputOffset;
            using (var window = new MemoryStream(bytes, false))
            {
                int at = 0;
                while (true)
                {
                    CheckReadActive(hold, cut, cancellation);
                    if (decodedWork < row + 1024) return PublicationReadIssue.ReaderCapacity;
                    decodedWork -= 1024;
                    FoundationScan foundation = hold.Foundation == null ? null : hold.Foundation.Trial();
                    FailureScan failure = hold.Failure == null ? null : hold.Failure.Trial();
                    bool firstHeader = foundation != null ? foundation.Version == 0 : failure.Version == 0;
                    long pending = hold.PendingDecoded;
                    window.Position = at;
                    using (var binary = new BinaryReader(window, Encoding.UTF8, true))
                    {
                        var reader = new BundleValueReader(binary, hold.InputLength, windowFrom + at,
                            _time, cut, cancellation, _readAdmission.MaxDecodedRowBytes, bytes.Length - at);
                        try
                        {
                            if (foundation != null) foundation.Advance(reader); else failure.Advance(reader);
                        }
                        catch (BundleReadPressure pressure)
                        {
                            decodedWork -= _readAdmission.MaxDecodedRowBytes - reader.RemainingDecoded;
                            return pressure.InputWork
                                ? capacityLimited ? PublicationReadIssue.ReaderCapacity : PublicationReadIssue.WorkBudget
                                : PublicationReadIssue.ReaderCapacity;
                        }
                        long spent = _readAdmission.MaxDecodedRowBytes - reader.RemainingDecoded;
                        decodedWork -= spent;
                        int consumed = checked((int)(reader.Position - windowFrom - at));
                        if (consumed != 0) hold.Digest.TransformBlock(bytes, at, consumed, null, 0);
                        at += consumed; hold.InputOffset = windowFrom + at;
                        hold.Foundation = foundation; hold.Failure = failure;
                        if (firstHeader) hold.HeaderDecoded = spent;
                        else if (foundation != null ? foundation.Complete : failure.Complete)
                            hold.HeaderDecoded = checked(hold.HeaderDecoded + spent);
                        if (foundation != null)
                        {
                            if (foundation.HasPendingIndex && pending == 0) hold.PendingDecoded = spent;
                            if (!foundation.HasPendingIndex) hold.PendingDecoded = 0;
                            ObserveFoundationRow(hold, spent + (foundation.CurrentList == PublishedReviewList.Index ? pending : 0),
                                rawReserved, cut, cancellation);
                            foundation.ClearCurrent();
                        }
                        else
                        {
                            if (hold.Selected != null && failure.HasCurrent && hold.Selected.WantsFailure(failure.CurrentOrdinal))
                                hold.Selected.KeepFailure(failure.Current, SelectedEncodedBytes(failure.Current, cut, cancellation),
                                    spent, AvailableSelection(hold, rawReserved));
                            failure.ClearCurrent();
                        }
                        if (FilePhaseComplete(hold)) { CompleteFilePhase(hold); return PublicationReadIssue.None; }
                        if (consumed == 0 && at == bytes.Length)
                            return capacityLimited ? PublicationReadIssue.ReaderCapacity : PublicationReadIssue.WorkBudget;
                    }
                }
            }
        }
    }
}
