//◆ Incremental frame hashing at a committed end; only fixed control bytes survive between bounded raw reads.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public IInventoryFrameScan BeginFrameScan(ExecutionBinding binding, InventoryHead head, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None || !ValidStoreBinding(binding) || !InventoryFormat.ValidHead(head)) return null;
            var context = new FrameScan(this, binding, head);
            if (End(cut, cancellation) == CutEnd.None) return context;
            context.Close(); return null;
        }

        private sealed class FrameScan : IInventoryFrameScan
        {
            private InventoryStore _store;
            private ExecutionBinding _binding;
            private InventoryHead _head;
            private Paths _paths;
            private FileStream _actingFile;
            private byte[] _header = new byte[InventoryFormat.MaximumFrameHeaderLength];
            private byte[] _digest = new byte[32];
            private SHA256Managed _hash;
            private InventoryHead _at = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
            private InventoryFrameMetadata _metadata;
            private InventoryFrameMetadata _pending;
            private InventoryHead _pendingEnd;
            private long _position;
            private long _bodyRemaining;
            private int _headerBytes;
            private int _digestBytes;
            private InventoryFrameScanStatus? _failure;
            private bool _closed;
            private readonly string _identity;

            internal FrameScan(InventoryStore store, ExecutionBinding binding, InventoryHead head)
            { _store = store; _binding = binding; _head = head; _paths = store.Locate(binding); _identity = Guid.NewGuid().ToString("N"); }
            public string Identity { get { return _identity; } }

            public InventoryFrameScanStep Advance(long maxInputBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_closed || _failure.HasValue || _pending != null || maxInputBytes <= 0 ||
                    _position == _head.EndOffset || _store.End(cut, cancellation) != CutEnd.None)
                    return AdvanceCore(maxInputBytes, cut, cancellation);
                InventoryFrameScanStep answer = null;
                try
                {
                    //◆ native custody is confined to this call, including every failure. The existing
                    //◆  context charge already includes these fixed paths and raw buffers; no new read budget is added.
                    using (var file = new FileStream(_paths.Log, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, 1))
                    {
                        _actingFile = file;
                        answer = AdvanceCore(maxInputBytes, cut, cancellation);
                        return answer;
                    }
                }
                catch (FileNotFoundException) { return ReadFailure(InventoryRegionStatus.Corrupt, answer == null ? 0 : answer.BytesExamined, cut, cancellation); }
                catch (DirectoryNotFoundException) { return ReadFailure(InventoryRegionStatus.Unavailable, answer == null ? 0 : answer.BytesExamined, cut, cancellation); }
                catch (IOException) { return ReadFailure(InventoryRegionStatus.Unavailable, answer == null ? 0 : answer.BytesExamined, cut, cancellation); }
                catch (UnauthorizedAccessException) { return ReadFailure(InventoryRegionStatus.Unavailable, answer == null ? 0 : answer.BytesExamined, cut, cancellation); }
                finally { _actingFile = null; }
            }

            //◆ folds the frames from genesis up to the trusted head and requires them to end exactly at it: its
            //◆  revision and tail digest, with no byte left over. A broken frame, chain link, revision step or leftover
            //◆  is Corrupt; an intact frame of another version is Incompatible.
            private InventoryFrameScanStep AdvanceCore(long maxInputBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                long examined = 0;
                if (_closed)
                    return new InventoryFrameScanStep(InventoryFrameScanStatus.Unavailable, 0, _position, null, null);
                if (maxInputBytes <= 0)
                    return Answer(InventoryFrameScanStatus.Unavailable, examined, cut, cancellation);
                if (_failure.HasValue) return Answer(_failure.Value, examined, cut, cancellation);
                if (_pending != null) return TakePending(examined, cut, cancellation);
                while (examined < maxInputBytes)
                {
                    CutEnd ended = _store.End(cut, cancellation);
                    if (ended != CutEnd.None) return Answer(InventoryFrameScanStatus.Scanning, examined, cut, cancellation);
                    if (_position == _head.EndOffset)
                    {
                        if (_metadata != null || _headerBytes != 0 || !InventoryFormat.SameHead(_at, _head))
                            return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        return Answer(InventoryFrameScanStatus.Complete, examined, cut, cancellation);
                    }
                    if (_metadata == null)
                    {
                        int size = _headerBytes < 12 ? 12 : InventoryFormat.FrameHeaderSize(_header);
                        if (size <= 0) return Fail(size < 0 ? InventoryFrameScanStatus.Incompatible :
                            InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        int wanted = (int)Math.Min(size - _headerBytes, maxInputBytes - examined);
                        InventoryRegion bytes = Read(wanted, cut, cancellation);
                        if (bytes.Status != InventoryRegionStatus.Found)
                            return ReadFailure(bytes.Status, examined, cut, cancellation);
                        if (bytes.Content.Length == 0) return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        Array.Copy(bytes.Content, 0, _header, _headerBytes, bytes.Content.Length);
                        _headerBytes += bytes.Content.Length;
                        _position = bytes.NextOffset;
                        examined += bytes.Content.Length;
                        if (_headerBytes < 12) continue;
                        size = InventoryFormat.FrameHeaderSize(_header);
                        if (size <= 0) return Fail(size < 0 ? InventoryFrameScanStatus.Incompatible :
                            InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        if (_headerBytes != size) continue;
                        _metadata = InventoryFormat.DescribeFrame(_header, _head.EndOffset - _at.EndOffset);
                        if (_metadata == null) return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        _hash = new SHA256Managed();
                        _hash.TransformBlock(_header, 0, _headerBytes, null, 0);
                        _bodyRemaining = _metadata.BodyLength;
                        continue;
                    }
                    if (_bodyRemaining > 0)
                    {
                        int wanted = (int)Math.Min(ReadStepBytes, Math.Min(_bodyRemaining, maxInputBytes - examined));
                        InventoryRegion bytes = Read(wanted, cut, cancellation);
                        if (bytes.Status != InventoryRegionStatus.Found)
                            return ReadFailure(bytes.Status, examined, cut, cancellation);
                        if (bytes.Content.Length == 0) return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                        _hash.TransformBlock(bytes.Content, 0, bytes.Content.Length, null, 0);
                        _position = bytes.NextOffset;
                        _bodyRemaining -= bytes.Content.Length;
                        examined += bytes.Content.Length;
                        continue;
                    }
                    int trailer = (int)Math.Min(_digest.Length - _digestBytes, maxInputBytes - examined);
                    InventoryRegion digest = Read(trailer, cut, cancellation);
                    if (digest.Status != InventoryRegionStatus.Found)
                        return ReadFailure(digest.Status, examined, cut, cancellation);
                    if (digest.Content.Length == 0) return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                    Array.Copy(digest.Content, 0, _digest, _digestBytes, digest.Content.Length);
                    _digestBytes += digest.Content.Length;
                    _position = digest.NextOffset;
                    examined += digest.Content.Length;
                    if (_digestBytes != _digest.Length) continue;
                    _hash.TransformFinalBlock(new byte[0], 0, 0);
                    byte[] actual = _hash.Hash;
                    _hash.Dispose();
                    _hash = null;
                    for (int i = 0; i < _digest.Length; i++)
                        if (actual[i] != _digest[i]) return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                    if (_metadata.Version < 1 || _metadata.Version > InventoryFormat.Version)
                        return Fail(InventoryFrameScanStatus.Incompatible, examined, cut, cancellation);
                    if (_at.Revision == long.MaxValue || _metadata.Revision != _at.Revision + 1 ||
                        !string.Equals(_metadata.PreviousDigest, _at.TailDigest, StringComparison.Ordinal))
                        return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                    _pending = _metadata;
                    _pendingEnd = new InventoryHead(_metadata.Revision, _position, Hex(_digest));
                    return TakePending(examined, cut, cancellation);
                }
                return Answer(InventoryFrameScanStatus.Scanning, examined, cut, cancellation);
            }

            private InventoryRegion Read(int wanted, MonotonicCut cut, CancellationToken cancellation)
            { return _store.ReadBytesCore(_actingFile, _head, _position, wanted, cut, cancellation); }

            private InventoryFrameScanStep ReadFailure(InventoryRegionStatus status, long examined,
                MonotonicCut cut, CancellationToken cancellation)
            {
                if (status == InventoryRegionStatus.Corrupt)
                    return Fail(InventoryFrameScanStatus.Corrupt, examined, cut, cancellation);
                return Answer(InventoryFrameScanStatus.Unavailable, examined, cut, cancellation);
            }

            private InventoryFrameScanStep Fail(InventoryFrameScanStatus status, long examined,
                MonotonicCut cut, CancellationToken cancellation)
            {
                _failure = status;
                if (_hash != null) { _hash.Dispose(); _hash = null; }
                return Answer(status, examined, cut, cancellation);
            }

            private InventoryFrameScanStep TakePending(long examined, MonotonicCut cut, CancellationToken cancellation)
            {
                CutEnd ended = _store.End(cut, cancellation);
                if (ended != CutEnd.None) return Answer(InventoryFrameScanStatus.Scanning, examined, cut, cancellation);
                InventoryFrameMetadata metadata = _pending;
                InventoryHead end = _pendingEnd;
                _at = end;
                _pending = null;
                _pendingEnd = null;
                _metadata = null;
                _headerBytes = 0;
                _digestBytes = 0;
                return new InventoryFrameScanStep(InventoryFrameScanStatus.Frame, examined, _position, metadata, end);
            }

            private InventoryFrameScanStep Answer(InventoryFrameScanStatus status, long examined,
                MonotonicCut cut, CancellationToken cancellation)
            {
                CutEnd ended = _store.End(cut, cancellation);
                if (ended != CutEnd.None)
                    status = ended == CutEnd.Expired ? InventoryFrameScanStatus.Expired : InventoryFrameScanStatus.Cancelled;
                return new InventoryFrameScanStep(status, examined, _position, null, null);
            }

            public void Close()
            {
                if (_closed) return;
                _closed = true;
                if (_hash != null) { _hash.Dispose(); _hash = null; }
                _header = null;
                _digest = null;
                _metadata = null;
                _pending = null;
                _pendingEnd = null;
                _at = null;
                _binding = null;
                _head = null;
                _paths = null;
                _store = null;
            }
        }
    }
}
