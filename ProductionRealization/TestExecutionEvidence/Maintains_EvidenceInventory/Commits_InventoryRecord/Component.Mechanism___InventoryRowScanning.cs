//◆ Managed-only native row scan context: admitted byte windows, typed decoder overlap and original-cut progress.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public IInventoryRowScan BeginRowScan(ExecutionBinding binding, InventoryHead head, long maxStateBytes,
            long maxDecodedRowBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None || !ValidStoreBinding(binding) || !InventoryFormat.ValidHead(head) || maxDecodedRowBytes <= 0 ||
                RowScan.ControlCharge(binding) + 32 + 4096 > maxStateBytes) return null;
            var context = new RowScan(this, binding, head, maxStateBytes, maxDecodedRowBytes);
            if (End(cut, cancellation) == CutEnd.None) return context;
            context.Close(); return null;
        }

        //◆ folds the frames from genesis up to the trusted head and requires them to end exactly at it: its
        //◆  revision and tail digest, with no byte left over. A broken frame, chain link, revision step or leftover is
        //◆  Corrupt; an intact frame of another version is Incompatible, and of another binding Foreign.
        private sealed partial class RowScan : IInventoryRowScan
        {
            private InventoryStore _store;
            private ExecutionBinding _binding;
            private ExecutionBinding _actualBinding;
            private InventoryHead _head;
            private InventoryHead _at = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
            private InventoryFrameMetadata _metadata;
            private readonly long _limit;
            private readonly long _rowLimit;
            private readonly long _fixed;
            private long _kept;
            private long _currentBytes;
            private long _callerHeld;
            private byte[] _header = new byte[InventoryFormat.MaximumFrameHeaderLength];
            private int _headerCount;
            private byte[] _trailer = new byte[32];
            private int _trailerCount;
            private byte[] _window = new byte[4096];
            private int _windowCount;
            private long _offset;
            private long _logical;
            private long _bodyEnd;
            private long _remainingWork;
            private long _examined;
            private MonotonicCut _cut;
            private CancellationToken _cancellation;
            private InventoryRowScanStatus? _terminal;
            private InventoryRowScanStatus? _interrupted;
            private IEnumerator<InventoryLogRow> _rows;
            private bool _pending;
            private bool _closed;
            private bool _unsupported;
            private bool _badChain;
            private bool _foreign;
            private SHA256Managed _frameHash;
            private SHA256Managed _manifestHash;
            private InventoryScalarDecoding _decoded;
            private readonly string _identity;
            private long _startedOffset;
            public string Identity { get { return _identity; } }

            private delegate InventoryScalarDecoding ScalarDecoder(byte[] bytes, int offset, int available,
                long remaining, long limit, int version);

            internal static long ControlCharge(ExecutionBinding binding)
            {
                return InventoryReadMemoryCharge.NativeContext(binding);
            }
            internal RowScan(InventoryStore store, ExecutionBinding binding, InventoryHead head, long limit, long rowLimit)
            {
                _store = store; _binding = binding; _head = head; _limit = limit; _rowLimit = rowLimit;
                _fixed = ControlCharge(binding);
                _identity = Guid.NewGuid().ToString("N");
                _rows = Walk().GetEnumerator();
            }

            public InventoryRowScanStep Advance(long maxInputBytes, long callerHeldBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (_closed) return new InventoryRowScanStep(InventoryRowScanStatus.Unavailable, 0, _offset, 0, null, null);
                _cut = cut; _cancellation = cancellation; _callerHeld = callerHeldBytes;
                _remainingWork = maxInputBytes; _examined = 0; _interrupted = null;
                _startedOffset = _offset;
                if (maxInputBytes <= 0 || callerHeldBytes < 0)
                    return Answer(InventoryRowScanStatus.WorkBudget, null);
                if (!Check()) return Answer(_interrupted.Value, null);
                if (_terminal.HasValue) return Answer(_terminal.Value, null);
                if (!Admit(0)) return Answer(InventoryRowScanStatus.Capacity, null);
                if (_pending)
                {
                    _pending = false;
                    return Answer(InventoryRowScanStatus.Row, _rows.Current);
                }
                //◆ acknowledging a delivered row clears its iterator graph before the next decode.
                while (_rows.MoveNext())
                {
                    InventoryLogRow row = _rows.Current;
                    if (row == null)
                    {
                        _currentBytes = 0;
                        if (_terminal.HasValue) return Answer(_terminal.Value, null);
                        if (_interrupted.HasValue) return Answer(_interrupted.Value, null);
                        continue;
                    }
                    _currentBytes = row.RetainedBytes;
                    if (!Admit(0)) { _pending = true; return Answer(InventoryRowScanStatus.Capacity, null); }
                    if (!Check()) { _pending = true; return Answer(_interrupted.Value, null); }
                    return Answer(InventoryRowScanStatus.Row, row);
                }
                if (!InventoryFormat.SameHead(_at, _head)) return Answer(InventoryRowScanStatus.Corrupt, null);
                _terminal = InventoryRowScanStatus.Complete;
                return Answer(InventoryRowScanStatus.Complete, null);
            }

            private long Retained { get { return _fixed + 32L + (_window == null ? 0 : _window.Length) + _kept + _currentBytes; } }
            private bool Check()
            {
                CutEnd ended = _store.End(_cut, _cancellation);
                if (ended == CutEnd.None) return true;
                _interrupted = ended == CutEnd.Expired ? InventoryRowScanStatus.Expired : InventoryRowScanStatus.Cancelled;
                return false;
            }
            private bool Admit(long additional)
            {
                if (!Check()) return false;
                long retained = Retained;
                if (additional < 0 || retained > _limit || _callerHeld > _limit - retained ||
                    additional > _limit - retained - _callerHeld)
                { _interrupted = InventoryRowScanStatus.Capacity; return false; }
                return true;
            }
            private bool Spend(long input)
            {
                if (!Check()) return false;
                if (input < 0 || input > _remainingWork)
                { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                _remainingWork -= input; _examined += input; return true;
            }
            private bool Broken(InventoryRowScanStatus status = InventoryRowScanStatus.Corrupt)
            { _terminal = status; return false; }
            private InventoryRowScanStep Answer(InventoryRowScanStatus status, InventoryLogRow row)
            {
                if (!Check())
                {
                    if (row != null) _pending = true;
                    status = _interrupted.Value; row = null;
                }
                else if (status == InventoryRowScanStatus.WorkBudget && _offset > _startedOffset)
                    status = InventoryRowScanStatus.Scanning;
                return new InventoryRowScanStep(status, _examined, _offset, Retained, row,
                    status == InventoryRowScanStatus.Complete ? _actualBinding ?? _binding : null);
            }
            private bool Native(int wanted, out byte[] bytes)
            {
                bytes = null;
                if (!Spend(wanted)) return false;
                InventoryRegion read = _store.ReadBytes(_binding, _head, _offset, wanted, _cut, _cancellation);
                if (!Check()) return false;
                if (read.Status != InventoryRegionStatus.Found)
                {
                    if (read.Status == InventoryRegionStatus.Corrupt) return Broken();
                    _interrupted = read.Status == InventoryRegionStatus.Expired
                        ? InventoryRowScanStatus.Expired : InventoryRowScanStatus.Unavailable;
                    return false;
                }
                if (read.Content == null || read.Content.Length != wanted || read.NextOffset != _offset + wanted)
                    return Broken();
                bytes = read.Content; _offset = read.NextOffset; return true;
            }
            private bool Header()
            {
                int size = _headerCount < 12 ? 12 : InventoryFormat.FrameHeaderSize(_header);
                if (size <= 0) return Broken(size < 0 ? InventoryRowScanStatus.Incompatible : InventoryRowScanStatus.Corrupt);
                while (_headerCount < size)
                {
                    int wanted = (int)Math.Min(size - _headerCount, _remainingWork);
                    if (wanted <= 0) { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                    byte[] bytes;
                    if (!Native(wanted, out bytes)) return false;
                    Array.Copy(bytes, 0, _header, _headerCount, bytes.Length); _headerCount += bytes.Length;
                    if (_headerCount >= 12)
                    {
                        size = InventoryFormat.FrameHeaderSize(_header);
                        if (size <= 0) return Broken(size < 0 ? InventoryRowScanStatus.Incompatible : InventoryRowScanStatus.Corrupt);
                    }
                }
                if (!Spend(size)) return false;
                _metadata = InventoryFormat.DescribeFrame(_header, _head.EndOffset - _at.EndOffset);
                if (_metadata == null) return Broken();
                _unsupported = _metadata.Version < 1 || _metadata.Version > InventoryFormat.Version;
                _badChain = _at.Revision == long.MaxValue || _metadata.Revision != _at.Revision + 1 ||
                    !string.Equals(_metadata.PreviousDigest, _at.TailDigest, StringComparison.Ordinal);
                _foreign = false;
                _bodyEnd = _offset + _metadata.BodyLength; _logical = _offset;
                _frameHash = new SHA256Managed(); _frameHash.TransformBlock(_header, 0, size, null, 0);
                return true;
            }
            private bool SkipBody()
            {
                if (_windowCount > 0) Consume(_windowCount, false);
                while (_offset < _bodyEnd)
                {
                    int wanted = (int)Math.Min(ReadStepBytes, Math.Min(_bodyEnd - _offset, _remainingWork));
                    if (wanted <= 0) { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                    byte[] bytes;
                    if (!Native(wanted, out bytes)) return false;
                    _frameHash.TransformBlock(bytes, 0, bytes.Length, null, 0); _logical = _offset;
                }
                return true;
            }
            private bool Fill(int minimum)
            {
                if (minimum <= _windowCount) return true;
                if (minimum > _bodyEnd - _logical) return Broken();
                if (minimum > _window.Length)
                {
                    int next = (int)Math.Min(int.MaxValue, Math.Max((long)minimum, 2L * _window.Length));
                    if (!Admit(32L + next)) return false;
                    byte[] grown = new byte[next]; Array.Copy(_window, 0, grown, 0, _windowCount); _window = grown;
                }
                while (_windowCount < minimum)
                {
                    //◇ leave room for the allocation preflight, typed decode and optional manifest-digest
                    //◇  pass.
                    int wanted = (int)Math.Min(ReadStepBytes, Math.Min(_bodyEnd - _offset,
                        Math.Min(_window.Length - _windowCount, _remainingWork / 4)));
                    if (wanted <= 0) { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                    byte[] bytes;
                    if (!Native(wanted, out bytes)) return false;
                    _frameHash.TransformBlock(bytes, 0, bytes.Length, null, 0);
                    Array.Copy(bytes, 0, _window, _windowCount, bytes.Length); _windowCount += bytes.Length;
                }
                return true;
            }
            private void Consume(int count, bool manifest = true)
            {
                if (manifest && _manifestHash != null) _manifestHash.TransformBlock(_window, 0, count, null, 0);
                _windowCount -= count;
                if (_windowCount > 0) Array.Copy(_window, count, _window, 0, _windowCount);
                _logical += count;
            }
            private static int Number(byte[] bytes, int at)
            { return bytes[at] | bytes[at + 1] << 8 | bytes[at + 2] << 16 | bytes[at + 3] << 24; }
            private bool Count(out int count)
            {
                count = -1;
                if (!Fill(1)) return false;
                if (_window[0] > 1) return Broken();
                int length = _window[0] == 1 ? 5 : 1;
                if (!Fill(length) || !Spend(length * (_manifestHash == null ? 1L : 2L))) return false;
                if (length == 5)
                {
                    count = Number(_window, 1);
                    if (count < 0 || count > _bodyEnd - _logical - 5) return Broken();
                }
                Consume(length); return true;
            }
            private bool Integer(out int value)
            {
                value = 0;
                if (!Fill(4) || !Spend(_manifestHash == null ? 4 : 8)) return false;
                value = Number(_window, 0); Consume(4); return true;
            }
            private static long WideNumber(byte[] bytes, int offset)
            {
                ulong value = 0;
                for (int i = 0; i < 8; i++) value |= (ulong)bytes[offset + i] << (8 * i);
                return unchecked((long)value);
            }
            private bool WideCount(out long count, int minimumRowBytes = 1)
            {
                count = -1;
                if (!Fill(1)) return false;
                if (_window[0] > 1) return Broken();
                int length = _window[0] == 1 ? 9 : 1;
                if (!Fill(length) || !Spend(length * (_manifestHash == null ? 1L : 2L))) return false;
                if (length == 9)
                {
                    count = WideNumber(_window, 1);
                    if (count < 0 || minimumRowBytes < 1 || count > (_bodyEnd - _logical - 9) / minimumRowBytes)
                        return Broken();
                }
                Consume(length); return true;
            }
            private bool Integer64(out long value)
            {
                value = 0;
                if (!Fill(8) || !Spend(_manifestHash == null ? 8 : 16)) return false;
                value = WideNumber(_window, 0); Consume(8); return true;
            }
            private bool Scalar(InventoryScalarKind kind, ScalarDecoder decoder, long heldByRow = 0)
            {
                _decoded = null;
                while (true)
                {
                    if (!Check()) return false;
                    long factor = _manifestHash != null || kind == InventoryScalarKind.SealPrefix ? 3 : 2;
                    int offered = (int)Math.Min(_windowCount, _remainingWork / factor);
                    long available = _limit - Retained - _callerHeld;
                    InventoryScalarShape shape = InventoryFormat.DescribeScalar(kind, _window, 0, offered,
                        _bodyEnd - _logical, Math.Max(0, available), _metadata.Version);
                    if (shape.Status == InventoryScalarStatus.Corrupt) return Broken();
                    if (shape.Status == InventoryScalarStatus.Capacity || heldByRow < 0 ||
                        heldByRow > _rowLimit || InventoryLogRow.EnvelopeBytes > _rowLimit - heldByRow ||
                        shape.RetainedBytes > _rowLimit - heldByRow - InventoryLogRow.EnvelopeBytes)
                    { _interrupted = InventoryRowScanStatus.Capacity; return false; }
                    if (shape.Status == InventoryScalarStatus.Valid)
                    {
                        if (!Spend(factor * shape.EncodedBytes) ||
                            !Admit(shape.DecodeBytes + InventoryLogRow.EnvelopeBytes + heldByRow)) return false;
                        _decoded = decoder(_window, 0, offered, _bodyEnd - _logical, available, _metadata.Version);
                        shape = _decoded.Shape;
                        if (shape.Status != InventoryScalarStatus.Valid) { _decoded = null; return Broken(); }
                        if (kind == InventoryScalarKind.SealPrefix && _decoded.Seal != null) StartManifest();
                        Consume(shape.EncodedBytes, kind != InventoryScalarKind.SealPrefix);
                        return true;
                    }
                    if (shape.NeededBytes > int.MaxValue || shape.NeededBytes <= offered) return Broken();
                    if (shape.NeededBytes <= _windowCount)
                    { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                    if (!Fill((int)shape.NeededBytes)) return false;
                }
            }
            private static int TextExtent(byte[] bytes, int offset)
            { return bytes[offset] == 0 ? 1 : 5 + 2 * Number(bytes, offset + 1); }
            private void StartManifest()
            {
                _manifestHash = new SHA256Managed();
                int version = InventoryFormat.ManifestEncodingOf(_metadata.Version);
                byte[] bytes = { (byte)version, (byte)(version >> 8), (byte)(version >> 16), (byte)(version >> 24) };
                _manifestHash.TransformBlock(bytes, 0, bytes.Length, null, 0);
                int execution = TextExtent(_window, 1);
                _manifestHash.TransformBlock(_window, 1, execution, null, 0);
                int revision = 1 + execution + TextExtent(_window, 1 + execution);
                _manifestHash.TransformBlock(_window, revision, 8, null, 0);
            }
            private bool FinishManifest(string expected)
            {
                _manifestHash.TransformFinalBlock(new byte[0], 0, 0);
                string actual = Hex(_manifestHash.Hash);
                _manifestHash.Dispose(); _manifestHash = null;
                return string.Equals(expected, actual, StringComparison.Ordinal) || Broken();
            }
            private bool Trailer()
            {
                if (_windowCount != 0 || _logical != _bodyEnd || _offset != _bodyEnd + _trailerCount) return Broken();
                while (_trailerCount < _trailer.Length)
                {
                    int wanted = (int)Math.Min(_trailer.Length - _trailerCount, _remainingWork);
                    if (wanted <= 0) { _interrupted = InventoryRowScanStatus.WorkBudget; return false; }
                    byte[] bytes;
                    if (!Native(wanted, out bytes)) return false;
                    Array.Copy(bytes, 0, _trailer, _trailerCount, bytes.Length); _trailerCount += bytes.Length;
                }
                if (!Spend(_trailer.Length)) return false;
                _frameHash.TransformFinalBlock(new byte[0], 0, 0);
                byte[] actual = _frameHash.Hash;
                _frameHash.Dispose(); _frameHash = null;
                for (int i = 0; i < _trailer.Length; i++) if (actual[i] != _trailer[i]) return Broken();
                if (_unsupported) return Broken(InventoryRowScanStatus.Incompatible);
                if (_badChain) return Broken();
                if (_foreign) return Broken(InventoryRowScanStatus.Foreign);
                _at = new InventoryHead(_metadata.Revision, _offset, Hex(_trailer));
                _headerCount = 0; _trailerCount = 0;
                return true;
            }
            public void Close()
            {
                if (_closed) return;
                _closed = true;
                if (_rows != null) { _rows.Dispose(); _rows = null; }
                if (_frameHash != null) { _frameHash.Dispose(); _frameHash = null; }
                if (_manifestHash != null) { _manifestHash.Dispose(); _manifestHash = null; }
                _header = null; _trailer = null; _window = null; _actualBinding = null;
                _binding = null; _head = null; _at = null; _metadata = null; _store = null;
                _decoded = null;
                _kept = 0; _currentBytes = 0;
            }
        }
    }
}
