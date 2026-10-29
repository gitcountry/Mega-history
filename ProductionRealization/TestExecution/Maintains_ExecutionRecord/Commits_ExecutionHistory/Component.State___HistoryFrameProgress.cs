// ◆ A bounded partial revision and scalar chain position; no stream, native handle, activity or complete record.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryFrameProgress
    {
        private ExecutionBinding _binding;
        private HistoryHead _head;
        private readonly long _encodedLimit;
        private readonly long _decodedLimit;
        private bool _assertedTail;
        private byte[] _pending;
        private int _filled;
        private int _index;
        private int _count;
        private int _version;
        private long _offset;
        private long _revision;
        private string _digest = HistoryFormat.GenesisDigest;
        private bool _terminal;
        private bool _closure;
        private long _lastStart;
        private string _lastPrevious;
        private bool _lastTerminal, _lastClosure;

        internal HistoryFrameProgress(long encodedLimit, long decodedLimit) { _encodedLimit = encodedLimit; _decodedLimit = decodedLimit; }
        internal void Reset(ExecutionBinding binding, HistoryHead head, bool assertedTail, long startOffset, long priorRevision,
            string previousDigest, bool hadTerminal, bool hadClosure)
        {
            Clear(); _binding = binding; _head = head; _assertedTail = assertedTail; _offset = startOffset;
            _revision = priorRevision; _digest = previousDigest; _terminal = hadTerminal; _closure = hadClosure;
        }
        internal void Clear()
        {
            _binding = null; _head = null; _pending = null; _digest = HistoryFormat.GenesisDigest;
            _filled = 0; _index = 0; _count = 0; _version = 0; _offset = 0; _revision = 0; _terminal = false; _closure = false;
            _lastStart = 0; _lastPrevious = null; _lastTerminal = false; _lastClosure = false; _assertedTail = false;
        }
        internal long NextOffset { get { return _offset; } }
        internal long Revision { get { return _revision; } }
        internal string TailDigest { get { return _digest; } }
        internal long LastStartOffset { get { return _lastStart; } }
        internal string LastPreviousDigest { get { return _lastPrevious; } }
        internal bool LastHadTerminal { get { return _lastTerminal; } }
        internal bool LastHadClosure { get { return _lastClosure; } }
        internal long RetainedBytes { get { return _pending == null ? 0 : _pending.Length; } }
        internal bool Complete { get { return _filled == 0 && _offset == _head.EndOffset && _revision == _head.Revision && string.Equals(_digest, _head.TailDigest); } }

        // [Constraint] null means an admitted partial revision made progress. A returned value is the sole shared
        //   codec's complete revision or a real failure. Capacity is established before the accumulating allocation.
        internal HistoryDecodedRevision Accept(HistoryChunks frame)
        {
            if (frame == null || frame.Content == null || frame.NextOffset <= _offset || frame.NextOffset > _head.EndOffset
                || frame.NextOffset - _offset != frame.Content.Length) return Broken(HistoryFrameStatus.Corrupt);
            ChunkHeader header = HistoryFormat.ReadChunkHeader(frame.Content);
            if (!header.Valid || frame.Content.Length != HistoryFormat.ChunkHeaderBytes + header.PayloadLength
                || header.Index != _index || header.Revision != _revision + 1
                || _index > 0 && (header.Count != _count || header.Version != _version)) return Broken(HistoryFrameStatus.Corrupt);
            if (frame.Content.Length > _encodedLimit - _filled) return Broken(HistoryFrameStatus.Oversize);
            if (_index == 0) { _lastStart = _offset; _lastPrevious = _digest; _lastTerminal = _terminal; _lastClosure = _closure; }
            if (_pending == null) _pending = new byte[header.Count == 1 ? frame.Content.Length
                : (int)Math.Min(_encodedLimit, (long)header.Count * (HistoryFormat.ChunkHeaderBytes + HistoryFormat.ChunkPayloadMax))];
            for (int i = 0; i < frame.Content.Length; i++) _pending[_filled + i] = frame.Content[i];
            _filled += frame.Content.Length;
            _offset = frame.NextOffset;
            _count = header.Count;
            _version = header.Version;
            _index++;
            if (_index != _count)
                return _offset == _head.EndOffset ? Broken(HistoryFrameStatus.Corrupt) : null;
            byte[] revision = new byte[_filled];
            for (int i = 0; i < revision.Length; i++) revision[i] = _pending[i];
            HistoryDecodedRevision decoded = HistoryFormat.DecodeBoundedRevision(revision, _revision, _digest, _binding,
                _revision != 0, _terminal, _closure, _encodedLimit, _decodedLimit);
            _pending = null; _filled = 0; _index = 0;
            if (decoded.Status != HistoryFrameStatus.Valid) return decoded;
            _revision = decoded.Revision;
            _digest = decoded.TailDigest;
            _terminal |= decoded.Delta.Terminal != null;
            _closure |= decoded.Delta.Closure != null;
            if (_offset == _head.EndOffset && !Complete) return Broken(_assertedTail && _revision == _head.Revision
                ? HistoryFrameStatus.DigestMismatch : HistoryFrameStatus.Corrupt);
            return decoded;
        }

        private static HistoryDecodedRevision Broken(HistoryFrameStatus status)
        { return new HistoryDecodedRevision(status, null, 0, null, null, 0); }
    }
}
