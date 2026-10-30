// ◆ Bounded native series traversal; the exact bytes decoded are hashed before a pinned page is returned.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public StoredSeriesPage ReadSeriesPage(ExecutionBinding binding, long end, SampleSeriesReference pinned,
            bool requireEnd, long fromIndex, int maxItems, long maxStateBytes, long maxDecodedRowBytes,
            MonotonicCut cut, CancellationToken cancellation, SeriesBatchQuery batch = null)
        {
            if (!ValidStoreBinding(binding) || end < 0 || pinned == null || pinned.Count < 0 || pinned.Revision < 0 ||
                !InventoryFormat.ValidDigest(pinned.Sha256) || fromIndex < 0 || maxItems < 0 ||
                maxStateBytes <= 0 || maxDecodedRowBytes <= 0 || batch != null && (batch.Producer == null || batch.Sequence < 0))
                return SeriesPageEnd(StoredSeriesPageStatus.Unavailable, cut, cancellation);
            try
            {
                int count = (int)Math.Min(maxItems, pinned.Count - Math.Min(fromIndex, pinned.Count));
                if (SeriesPageReader.ControlCharge(binding, count, batch) > maxStateBytes)
                    return SeriesPageEnd(StoredSeriesPageStatus.Capacity, cut, cancellation);
                var reader = new SeriesPageReader(this, binding, end, pinned, requireEnd, fromIndex, maxItems,
                    maxStateBytes, maxDecodedRowBytes, cut, cancellation, batch);
                StoredSeriesPage observed = reader.Read();
                if (End(cut, cancellation) != CutEnd.None)
                    return SeriesPageEnd(StoredSeriesPageStatus.Unavailable, cut, cancellation);
                return observed;
            }
            catch (SeriesReadingEnded ended) { return SeriesPageEnd(ended.Status, cut, cancellation); }
            catch (ArgumentException) { return SeriesPageEnd(StoredSeriesPageStatus.Unavailable, cut, cancellation); }
        }

        private StoredSeriesPage SeriesPageEnd(StoredSeriesPageStatus status, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CutEnd ended = End(cut, cancellation);
            if (ended != CutEnd.None)
                status = ended == CutEnd.Expired ? StoredSeriesPageStatus.Expired : StoredSeriesPageStatus.Cancelled;
            return new StoredSeriesPage(status, default(ImmutableArray<MachineSample>), 0, false, 0, 0);
        }

        private sealed class SeriesReadingEnded : Exception
        {
            internal SeriesReadingEnded(StoredSeriesPageStatus status) { Status = status; }
            internal StoredSeriesPageStatus Status { get; }
        }

        private sealed class SeriesPageReader
        {
            private readonly InventoryStore _store;
            private readonly ExecutionBinding _binding;
            private readonly long _end;
            private readonly SampleSeriesReference _pinned;
            private readonly bool _requireEnd;
            private readonly long _from;
            private readonly int _count;
            private readonly long _limit;
            private readonly long _rowLimit;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private byte[] _raw;
            private int _rawAt;
            private long _rawOffset;
            private long _readThrough;
            private long _position;
            private byte[] _window;
            private int _windowCount;
            private MachineSample[] _page;
            private long _retained;
            private long _peak;
            private SHA256Managed _hash;
            private SHA256Managed _bodyHash;
            private readonly SeriesBatchQuery _batchQuery;
            private SeriesBatchMatch _matchedBatch;
            private bool _batchMatches;

            // [Constraint] fixed native/codec context, header, SHA state and at most two raw-read buffers (a returned
            //   slice replaces an exhausted one). Output arrays are charged twice until ImmutableArray.Create joins.
            //   Variable path/binding strings are charged separately, even where inputs share references.
            private readonly long _fixed;
            private readonly long _arrays;

            internal SeriesPageReader(InventoryStore store, ExecutionBinding binding, long end,
                SampleSeriesReference pinned, bool requireEnd, long from, int maxItems, long limit,
                long rowLimit, MonotonicCut cut, CancellationToken cancellation, SeriesBatchQuery batchQuery)
            {
                _store = store; _binding = binding; _end = end; _pinned = pinned; _requireEnd = requireEnd;
                _from = Math.Min(from, pinned.Count); _count = (int)Math.Min(maxItems, pinned.Count - _from);
                _limit = limit; _rowLimit = rowLimit; _cut = cut; _cancellation = cancellation;
                _batchQuery = batchQuery;
                _fixed = 4096 + 2L * (32 + ReadStepBytes) +
                    12L * TextBytes(binding.Root == null ? null : binding.Root.Identity) +
                    12L * TextBytes(binding.ExecutionId) + 4L * TextBytes(binding.ActivationId) + BatchCharge(batchQuery);
                _arrays = 2L * (32 + 8L * _count);
            }

            private static long TextBytes(string text) { return text == null ? 0 : 32 + 2L * text.Length; }
            private static long BatchCharge(SeriesBatchQuery batch)
            {
                return batch == null ? 0 : 4096 + 512 + InventoryReadMemoryCharge.Producer(batch.Producer);
            }
            internal static long ControlCharge(ExecutionBinding binding, int count, SeriesBatchQuery batch = null)
            {
                return 4096 + 2L * (32 + ReadStepBytes) +
                    12L * TextBytes(binding.Root == null ? null : binding.Root.Identity) +
                    12L * TextBytes(binding.ExecutionId) + 4L * TextBytes(binding.ActivationId) +
                    2L * (32 + 8L * count) + 32 + 4096 + BatchCharge(batch);
            }
            private static byte DigestByte(string digest, int index)
            {
                char high = digest[index * 2], low = digest[index * 2 + 1];
                int h = high <= '9' ? high - '0' : high - 'a' + 10;
                int l = low <= '9' ? low - '0' : low - 'a' + 10;
                return (byte)(h * 16 + l);
            }
            private static long Int64(byte[] bytes, int at)
            {
                ulong value = 0;
                for (int i = 0; i < 8; i++) value |= (ulong)bytes[at + i] << (8 * i);
                return (long)value;
            }
            private static int Int32(byte[] bytes, int at)
            { return bytes[at] | bytes[at + 1] << 8 | bytes[at + 2] << 16 | bytes[at + 3] << 24; }
            private static void Broken() { throw new SeriesReadingEnded(StoredSeriesPageStatus.Corrupt); }
            private void Check()
            {
                CutEnd ended = _store.End(_cut, _cancellation);
                if (ended != CutEnd.None) throw new SeriesReadingEnded(ended == CutEnd.Expired
                    ? StoredSeriesPageStatus.Expired : StoredSeriesPageStatus.Cancelled);
            }
            private void Admit(long variable)
            {
                Check();
                if (variable < 0 || _fixed > _limit || _arrays > _limit - _fixed ||
                    _retained > _limit - _fixed - _arrays || variable > _limit - _fixed - _arrays - _retained)
                    throw new SeriesReadingEnded(StoredSeriesPageStatus.Capacity);
                long peak = _fixed + _arrays + _retained + variable;
                if (peak > _peak) _peak = peak;
            }
            private void FillRaw()
            {
                Check();
                int wanted = (int)Math.Min(ReadStepBytes, _readThrough - _rawOffset);
                if (wanted <= 0) { Broken(); return; }
                long requiredEnd = _requireEnd ? _end : _readThrough;
                StoredSeriesRegion read = _store.ReadSeriesBytes(_binding, requiredEnd, _rawOffset, wanted,
                    _cut, _cancellation);
                Check();
                if (read.Status != StoredSeriesStatus.Found)
                    throw new SeriesReadingEnded(read.Status == StoredSeriesStatus.Absent ? StoredSeriesPageStatus.Absent :
                        read.Status == StoredSeriesStatus.Corrupt ? StoredSeriesPageStatus.Corrupt : StoredSeriesPageStatus.Unavailable);
                if (read.Content == null || read.Content.Length == 0 || read.NextOffset <= _rawOffset) Broken();
                _raw = read.Content; _rawAt = 0; _rawOffset = read.NextOffset;
            }
            private void Take(byte[] target, int offset, int count)
            {
                while (count > 0)
                {
                    Check();
                    if (_raw == null || _rawAt == _raw.Length) FillRaw();
                    int take = Math.Min(count, _raw.Length - _rawAt);
                    if (target != null) Array.Copy(_raw, _rawAt, target, offset, take);
                    if (_hash != null) _hash.TransformBlock(_raw, _rawAt, take, null, 0);
                    if (_bodyHash != null) _bodyHash.TransformBlock(_raw, _rawAt, take, null, 0);
                    _rawAt += take; _position += take; offset += take; count -= take;
                }
            }
            private int Number(byte[] scratch) { Take(scratch, 0, 4); return Int32(scratch, 0); }
            private bool Flag(byte[] scratch)
            { Take(scratch, 0, 1); if (scratch[0] > 1) Broken(); return scratch[0] == 1; }
            private void SkipText(long bodyEnd, byte[] scratch)
            {
                if (!Flag(scratch)) return;
                int units = Number(scratch);
                if (units < 0 || 2L * units > bodyEnd - _position) Broken();
                long left = 2L * units;
                while (left > 0) { int take = (int)Math.Min(ReadStepBytes, left); Take(null, 0, take); left -= take; }
            }
            private void BodyHeader(long bodyEnd, int count, byte[] scratch)
            {
                if (!Flag(scratch)) Broken();
                bool execution = false, producer = false;
                if (_batchQuery == null) { SkipText(bodyEnd, scratch); SkipText(bodyEnd, scratch); }
                else
                {
                    execution = MatchText(bodyEnd, scratch, _batchQuery.Producer.ExecutionId, true);
                    producer = MatchText(bodyEnd, scratch, _batchQuery.Producer.ProducerId, false);
                }
                int kind = Number(scratch);
                if (kind < 0 || kind > (int)EvidenceSourceKind.FailureVideo) Broken();
                Take(scratch, 0, 8); // Original producer generation, with its original numeric meaning.
                long generation = Int64(scratch, 0);
                Take(scratch, 0, 8);
                long sequence = Int64(scratch, 0);
                if (sequence < 0 || Number(scratch) != count || _position > bodyEnd || count > bodyEnd - _position)
                    Broken();
                _batchMatches = _batchQuery != null && execution && producer && kind == (int)_batchQuery.Producer.Source &&
                    generation == _batchQuery.Producer.Generation && sequence == _batchQuery.Sequence;
                if (!_batchMatches && _bodyHash != null) { _bodyHash.Dispose(); _bodyHash = null; }
            }
            // [Constraint] the same raw UTF16 grammar as SkipText, compared in bounded scratch chunks. Only execution
            // ASCII letters fold, exactly as SeriesIdentity; no producer-id spelling, null or empty is rewritten.
            private bool MatchText(long bodyEnd, byte[] scratch, string expected, bool execution)
            {
                if (!Flag(scratch)) return expected == null;
                int units = Number(scratch);
                if (units < 0 || 2L * units > bodyEnd - _position) Broken();
                bool same = expected != null && expected.Length == units;
                int done = 0;
                while (done < units)
                {
                    int bytes = (int)Math.Min(scratch.Length & ~1, 2L * (units - done));
                    Take(scratch, 0, bytes);
                    if (same)
                        for (int i = 0; i < bytes / 2; i++)
                        {
                            char actual = (char)(scratch[2 * i] | scratch[2 * i + 1] << 8);
                            char wanted = expected[done + i];
                            if (execution)
                            {
                                if (actual >= 'A' && actual <= 'Z') actual = (char)(actual + ('a' - 'A'));
                                if (wanted >= 'A' && wanted <= 'Z') wanted = (char)(wanted + ('a' - 'A'));
                            }
                            if (actual != wanted) { same = false; break; }
                        }
                    done += bytes / 2;
                }
                return same;
            }
            private SeriesSampleDecoding Sample(long bodyEnd, bool keep)
            {
                while (true)
                {
                    long remaining = bodyEnd - (_position - _windowCount);
                    long window = 32L + _window.Length;
                    long available = _limit - _fixed - _arrays - _retained - window;
                    SeriesSampleDecoding shape = InventoryFormat.DecodeSeriesSample(_window, 0, _windowCount,
                        remaining, Math.Max(0, available), false);
                    if (shape.Status == SeriesSampleDecodingStatus.Corrupt) Broken();
                    if (shape.Status == SeriesSampleDecodingStatus.Capacity || shape.RetainedBytes > _rowLimit)
                        throw new SeriesReadingEnded(StoredSeriesPageStatus.Capacity);
                    if (shape.Status == SeriesSampleDecodingStatus.Valid)
                    {
                        Admit(window + shape.DecodeBytes);
                        if (keep) shape = InventoryFormat.DecodeSeriesSample(_window, 0, _windowCount,
                            remaining, available, true);
                        if (shape.Status != SeriesSampleDecodingStatus.Valid) Broken();
                        _windowCount -= shape.EncodedBytes;
                        if (_windowCount > 0) Array.Copy(_window, shape.EncodedBytes, _window, 0, _windowCount);
                        return shape;
                    }
                    long needed = shape.NeededBytes;
                    if (needed > remaining || needed <= _windowCount || needed > int.MaxValue) Broken();
                    if (needed > _window.Length)
                    {
                        int next = (int)Math.Min(int.MaxValue, Math.Max(needed, 2L * _window.Length));
                        Admit(window + 32L + next + shape.DecodeBytes);
                        byte[] grown = new byte[next];
                        Array.Copy(_window, 0, grown, 0, _windowCount);
                        _window = grown;
                    }
                    Admit(32L + _window.Length + shape.DecodeBytes);
                    int read = (int)Math.Min(_window.Length - _windowCount, bodyEnd - _position);
                    if (read <= 0) Broken();
                    Take(_window, _windowCount, read);
                    _windowCount += read;
                }
            }
            internal StoredSeriesPage Read()
            {
                Admit(32 + 4096);
                _window = new byte[4096];
                _page = new MachineSample[_count];
                byte[] header = new byte[InventoryFormat.SeriesHeaderLength];
                byte[] scratch = new byte[32];
                long batch = 0, count = 0, revision = 0;
                string previous = InventoryFormat.SeriesGenesis(_binding);
                int filled = 0;
                try
                {
                    while (count < _pinned.Count)
                    {
                        Check();
                        long start = _position;
                        if (_end - start < header.Length + 32) Broken();
                        _readThrough = start + header.Length;
                        Take(header, 0, header.Length);
                        long length = InventoryFormat.SeriesRecordLength(header, 0);
                        int amount = Int32(header, 36);
                        long currentRevision = Int64(header, 12);
                        if (length < 0 || length > _end - start || Int32(header, 8) != InventoryFormat.SeriesVersion ||
                            currentRevision <= revision || Int64(header, 20) != batch || Int64(header, 28) != count ||
                            amount <= 0 || amount > _pinned.Count - count) Broken();
                        _readThrough = start + length;
                        for (int i = 0; i < 32; i++)
                            if (header[40 + i] != DigestByte(previous, i)) Broken();
                        _hash = new SHA256Managed();
                        _hash.TransformBlock(header, 0, header.Length, null, 0);
                        if (_batchQuery != null) _bodyHash = new SHA256Managed();
                        long bodyEnd = start + length - 32;
                        BodyHeader(bodyEnd, amount, scratch);
                        _windowCount = 0;
                        for (int i = 0; i < amount; i++)
                        {
                            bool keep = count + i >= _from && filled < _page.Length;
                            SeriesSampleDecoding sample = Sample(bodyEnd, keep);
                            if (keep) { _page[filled++] = sample.Sample; _retained += sample.RetainedBytes; }
                        }
                        if (_position != bodyEnd || _windowCount != 0) Broken();
                        _hash.TransformFinalBlock(new byte[0], 0, 0);
                        byte[] actual = _hash.Hash;
                        _hash.Dispose(); _hash = null;
                        string bodyDigest = null;
                        if (_bodyHash != null)
                        {
                            _bodyHash.TransformFinalBlock(new byte[0], 0, 0); bodyDigest = Hex(_bodyHash.Hash);
                            _bodyHash.Dispose(); _bodyHash = null;
                        }
                        Take(scratch, 0, 32);
                        for (int i = 0; i < 32; i++) if (actual[i] != scratch[i]) Broken();
                        // SeriesIndex historically kept the last equal batch identity. Keep that exact winner with
                        // one scalar match, and withhold it until all subsequent pinned bytes have qualified too.
                        if (_batchMatches) _matchedBatch = new SeriesBatchMatch(amount, bodyDigest);
                        previous = Hex(scratch); revision = currentRevision; batch++; count += amount;
                    }
                    if (count != _pinned.Count || revision != _pinned.Revision ||
                        !string.Equals(previous, _pinned.Sha256, StringComparison.Ordinal) ||
                        _requireEnd && _position != _end || filled != _page.Length) Broken();
                    Admit(32L + _window.Length);
                    ImmutableArray<MachineSample> result = ImmutableArray.Create(_page);
                    Check();
                    return new StoredSeriesPage(StoredSeriesPageStatus.Found, result, count,
                        _from + filled >= count, _retained + 96 + 32 + 8L * filled + (_matchedBatch == null ? 0 : 192),
                        _peak, _matchedBatch, batch);
                }
                finally
                {
                    if (_hash != null) { _hash.Dispose(); _hash = null; }
                    if (_bodyHash != null) { _bodyHash.Dispose(); _bodyHash = null; }
                }
            }
        }
    }
}
