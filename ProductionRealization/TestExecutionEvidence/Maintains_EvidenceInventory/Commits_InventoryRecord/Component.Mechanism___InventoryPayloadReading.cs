// ◆ Payload verification hashes the whole immutable handle while retaining only the admitted requested byte page.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public StoredPayloadPage ReadVerifiedPayload(ExecutionBinding binding, EvidenceReference item, long offset,
            long maxBytes, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            StoredPayloadPage read = ReadVerifiedPayloadCore(binding, item, offset, maxBytes, maxStateBytes,
                maxDecodedRowBytes, cut, cancellation);
            return End(cut, cancellation) == CutEnd.None ? read : PayloadPageEnd(read.Status, cut, cancellation);
        }

        private StoredPayloadPage ReadVerifiedPayloadCore(ExecutionBinding binding, EvidenceReference item, long offset,
            long maxBytes, long maxStateBytes, long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!ValidStoreBinding(binding) || item == null || !Canonical(item.Generation) || item.Length < 0 ||
                !InventoryFormat.ValidDigest(item.Sha256) || offset < 0 || maxBytes <= 0)
                return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
            long length = offset >= item.Length ? 0 : Math.Min(maxBytes, item.Length - offset);
            long control = InventoryReadMemoryCharge.NativeContext(binding) +
                8L * InventoryReadMemoryCharge.Text(item.Generation);
            long output = 256 + InventoryReadMemoryCharge.Text(item.Sha256);
            if (length > int.MaxValue || output > maxDecodedRowBytes || length > maxDecodedRowBytes - output ||
                maxStateBytes < 64 || control > maxStateBytes - 64 ||
                length > (maxStateBytes - control - 64) / 2)
                return PayloadPageEnd(StoredPayloadPageStatus.Capacity, cut, cancellation);
            if (End(cut, cancellation) != CutEnd.None) return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
            Paths paths = Locate(binding);
            if (paths == null) return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
            string path = Path.Combine(paths.Payloads, item.Generation);
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                    4096, FileOptions.SequentialScan))
                using (var hash = new SHA256Managed())
                {
                    if (End(cut, cancellation) != CutEnd.None) return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
                    if (file.Length != item.Length) return PayloadPageEnd(StoredPayloadPageStatus.Mismatch, cut, cancellation);
                    if (End(cut, cancellation) != CutEnd.None)
                        return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
                    byte[] page = new byte[(int)length];
                    byte[] buffer = new byte[ReadStepBytes];
                    long position = 0;
                    while (position < item.Length)
                    {
                        if (End(cut, cancellation) != CutEnd.None)
                            return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
                        int wanted = (int)Math.Min(buffer.Length, item.Length - position);
                        int read = file.Read(buffer, 0, wanted);
                        if (read <= 0) return PayloadPageEnd(StoredPayloadPageStatus.Mismatch, cut, cancellation);
                        hash.TransformBlock(buffer, 0, read, null, 0);
                        long first = Math.Max(position, offset);
                        long last = Math.Min(position + read, offset + length);
                        if (last > first) Array.Copy(buffer, (int)(first - position), page, (int)(first - offset), (int)(last - first));
                        position += read;
                    }
                    hash.TransformFinalBlock(new byte[0], 0, 0);
                    if (!string.Equals(Hex(hash.Hash), item.Sha256, StringComparison.Ordinal))
                        return PayloadPageEnd(StoredPayloadPageStatus.Mismatch, cut, cancellation);
                    if (End(cut, cancellation) != CutEnd.None)
                        return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation);
                    return new StoredPayloadPage(StoredPayloadPageStatus.Found, ImmutableArray.Create(page));
                }
            }
            catch (FileNotFoundException) { return PayloadPageEnd(RootIsDirectory(paths.Root)
                ? StoredPayloadPageStatus.Absent : StoredPayloadPageStatus.Unavailable, cut, cancellation); }
            catch (DirectoryNotFoundException) { return PayloadPageEnd(RootIsDirectory(paths.Root)
                ? StoredPayloadPageStatus.Absent : StoredPayloadPageStatus.Unavailable, cut, cancellation); }
            catch (IOException) { return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation); }
            catch (UnauthorizedAccessException) { return PayloadPageEnd(StoredPayloadPageStatus.Unavailable, cut, cancellation); }
        }

        private StoredPayloadPage PayloadPageEnd(StoredPayloadPageStatus status, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) status = end == CutEnd.Expired ? StoredPayloadPageStatus.Expired : StoredPayloadPageStatus.Cancelled;
            return new StoredPayloadPage(status, default(ImmutableArray<byte>));
        }
    }
}
