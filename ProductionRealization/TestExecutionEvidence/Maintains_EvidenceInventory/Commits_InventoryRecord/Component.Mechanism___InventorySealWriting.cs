//◆ One bounded native seal body, canonical digest and atomic publication; no manifest ledger is allocated.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public IInventorySealWrite BeginSeal(WriterGrant grant, ExecutionBinding binding, InventoryHead expected,
            long retirementHeaders, long maxStateBytes, MonotonicCut cut, CancellationToken cancellation,
            out InventoryCommitStatus? failure)
        {
            failure = InventoryCommitStatus.NotSubmitted;
            if (!ValidStoreBinding(binding) || grant == null || !InventoryFormat.SameBinding(grant.Binding, binding) ||
                !InventoryFormat.ValidHead(expected) || expected.Revision < 1 || expected.Revision == long.MaxValue || retirementHeaders < 0)
                return null;
            //◆ admission precedes variable path construction, encoding, file handles and control buffers.
            if (InventorySealMemory.Control(binding) > maxStateBytes)
            { failure = InventoryCommitStatus.Unavailable; return null; }
            if (End(cut, cancellation) != CutEnd.None)
            { failure = InventoryCommitStatus.NotPublished; return null; }
            Paths paths = Locate(binding);
            if (paths == null) return null;
            IWriteTail tail;
            BeginTailStatus admitted = _writeTail.BeginTail(new BeginTailRequest(grant), out tail);
            if (admitted != BeginTailStatus.Admitted)
            { failure = admitted == BeginTailStatus.Stale ? InventoryCommitStatus.Stale : InventoryCommitStatus.Closed; return null; }
            var writing = new SealWriting(this, paths, binding, expected, tail, cut, cancellation);
            InventoryCommitStatus opened = writing.Open(retirementHeaders);
            if (opened != InventoryCommitStatus.Committed)
            { writing.Close(); failure = opened; return null; }
            failure = null;
            return writing;
        }

        private sealed class SealWriting : IInventorySealWrite
        {
            private InventoryStore _store;
            private Paths _paths;
            private ExecutionBinding _binding;
            private readonly InventoryHead _expected;
            private IWriteTail _tail;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private FileStream _body;
            private byte[] _buffer;
            private long _digestOffset, _manifestTail;
            private bool _sourceStarted, _sourceEnded, _closed, _closeFailed;
            public string ManifestDigest { get; private set; }

            internal SealWriting(InventoryStore store, Paths paths, ExecutionBinding binding, InventoryHead expected,
                IWriteTail tail, MonotonicCut cut, CancellationToken cancellation)
            { _store = store; _paths = paths; _binding = binding; _expected = expected; _tail = tail; _cut = cut; _cancellation = cancellation; }

            private bool Ended() { return _store.End(_cut, _cancellation) != CutEnd.None; }
            private InventoryCommitStatus Current()
            {
                if (Ended()) return InventoryCommitStatus.NotPublished;
                InventoryHeadRead current = _store.ObserveHead(_paths, _binding, _cut, _cancellation);
                if (Ended()) return InventoryCommitStatus.NotPublished;
                if (current.Status == InventoryHeadStatus.Foreign) return InventoryCommitStatus.Foreign;
                if (current.Status == InventoryHeadStatus.Incompatible) return InventoryCommitStatus.Incompatible;
                if (current.Status == InventoryHeadStatus.Corrupt || current.Status == InventoryHeadStatus.Absent) return InventoryCommitStatus.Corrupt;
                if (current.Status != InventoryHeadStatus.Found) return InventoryCommitStatus.Unavailable;
                return InventoryFormat.SameHead(current.Head, _expected) ? InventoryCommitStatus.Committed : InventoryCommitStatus.Conflict;
            }
            internal InventoryCommitStatus Open(long retirementHeaders)
            {
                InventoryCommitStatus current = Current();
                if (current != InventoryCommitStatus.Committed) return current;
                try
                {
                    string temporary = _paths.Log + ".seal-" + Guid.NewGuid().ToString("N") + ".tmp";
                    _body = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096,
                        FileOptions.DeleteOnClose | FileOptions.WriteThrough);
                    _buffer = new byte[65536];
                    return Write(InventoryFormat.EncodeSealDeltaStart(_binding, retirementHeaders));
                }
                catch (IOException) { return InventoryCommitStatus.Unavailable; }
                catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
            }
            private InventoryCommitStatus Write(byte[] fragment)
            {
                if (fragment == null || _closed || _body == null)
                    return InventoryCommitStatus.NotSubmitted;
                if (Ended()) return InventoryCommitStatus.NotPublished;
                if (_body.Length > long.MaxValue - fragment.Length) return InventoryCommitStatus.NotSubmitted;
                try { _body.Write(fragment, 0, fragment.Length); }
                catch (IOException) { return InventoryCommitStatus.Unavailable; }
                catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
                return Ended() ? InventoryCommitStatus.NotPublished : InventoryCommitStatus.Committed;
            }
            public InventoryCommitStatus Append(byte[] fragment)
            { return _sourceEnded ? InventoryCommitStatus.NotSubmitted : Write(fragment); }
            public InventoryCommitStatus BeginSource()
            {
                if (_closed || _sourceStarted) return InventoryCommitStatus.NotSubmitted;
                if (Ended()) return InventoryCommitStatus.NotPublished;
                byte[] prefix = InventoryFormat.EncodeSealPrefix(_binding.ExecutionId, InventoryFormat.GenesisDigest, _expected.Revision + 1);
                long start = _body.Position;
                InventoryCommitStatus status = Write(prefix);
                if (status != InventoryCommitStatus.Committed) return status;
                _digestOffset = start + prefix.Length - 8 - 128;
                _manifestTail = _body.Position;
                _sourceStarted = true;
                return status;
            }
            //◆ the manifest digest: SHA-256, lowercase hex, of the Int32 manifest encoding number (ManifestEncodingOf;
            //◆  ManifestVersion for a new seal) followed by the manifest's encoding without its ManifestDigest (the
            //◆  execution id, then every other field in section order, the seal's own inventory and history revisions
            //◆  among them), so it covers all of it. It is computed once, over final fields, when the seal is committed
            //◆  and stored with it; a later read, cleanup revision or codec version never restamps a committed seal's
            //◆  digest, and a read recomputes it only to verify the stored value. The encoding stays private to this
            //◆  unit: a consumer compares the digest through OpenSource and never re-encodes the manifest.
            public InventoryCommitStatus EndSource()
            {
                if (_closed || !_sourceStarted || _sourceEnded) return InventoryCommitStatus.NotSubmitted;
                if (Ended()) return InventoryCommitStatus.NotPublished;
                try
                {
                    long end = _body.Position;
                    _body.Flush();
                    using (var hash = new SHA256Managed())
                    {
                        byte[] prefix = InventoryFormat.EncodeManifestPrefix(_binding.ExecutionId, _expected.Revision + 1);
                        hash.TransformBlock(prefix, 0, prefix.Length, null, 0);
                        _body.Position = _manifestTail;
                        while (_body.Position < end)
                        {
                            if (Ended()) return InventoryCommitStatus.NotPublished;
                            int count = _body.Read(_buffer, 0, (int)Math.Min(_buffer.Length, end - _body.Position));
                            if (count == 0) return InventoryCommitStatus.Corrupt;
                            hash.TransformBlock(_buffer, 0, count, null, 0);
                        }
                        hash.TransformFinalBlock(new byte[0], 0, 0);
                        ManifestDigest = Hex(hash.Hash);
                    }
                    byte[] digest = Encoding.Unicode.GetBytes(ManifestDigest);
                    _body.Position = _digestOffset; _body.Write(digest, 0, digest.Length); _body.Position = end;
                    _sourceEnded = true;
                    return Ended() ? InventoryCommitStatus.NotPublished : InventoryCommitStatus.Committed;
                }
                catch (IOException) { return InventoryCommitStatus.Unavailable; }
                catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
            }
            public InventoryCommit Complete()
            {
                if (_closed || !_sourceEnded) { Close(); return Answer(InventoryCommitStatus.NotSubmitted); }
                InventoryCommit result;
                try { result = CompleteUnderTail(); }
                finally { Close(); }
                return _closeFailed ? Answer(InventoryCommitStatus.EndedUnestablished) : result;
            }
            private InventoryCommit CompleteUnderTail()
            {
                //◆ the live cleanup section, written outside the manifest hash.
                InventoryCommitStatus status = Write(InventoryFormat.EncodeSourceCount(0));
                if (status != InventoryCommitStatus.Committed) return Answer(status);
                try
                {
                    _body.Flush();
                    long length = _body.Length;
                    if (length > long.MaxValue - InventoryFormat.MaximumFrameHeaderLength - 32 ||
                        _expected.EndOffset > long.MaxValue - InventoryFormat.MaximumFrameHeaderLength - length - 32)
                        return Answer(InventoryCommitStatus.NotSubmitted);
                    byte[] header = InventoryFormat.EncodeFrameHeader(_expected.Revision + 1, _expected.TailDigest, length);
                    byte[] digest;
                    using (var hash = new SHA256Managed())
                    {
                        hash.TransformBlock(header, 0, header.Length, null, 0); _body.Position = 0;
                        while (_body.Position < length)
                        {
                            if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                            int count = _body.Read(_buffer, 0, (int)Math.Min(_buffer.Length, length - _body.Position));
                            if (count == 0) return Answer(InventoryCommitStatus.Corrupt);
                            hash.TransformBlock(_buffer, 0, count, null, 0);
                        }
                        hash.TransformFinalBlock(new byte[0], 0, 0); digest = hash.Hash;
                    }
                    status = Current();
                    if (status != InventoryCommitStatus.Committed) return Answer(status);
                    using (var log = new FileStream(_paths.Log, FileMode.Open, FileAccess.ReadWrite,
                        FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough))
                    {
                        if (log.Length < _expected.EndOffset) return Answer(InventoryCommitStatus.Corrupt);
                        if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                        if (log.Length > _expected.EndOffset) log.SetLength(_expected.EndOffset);
                        log.Position = _expected.EndOffset; log.Write(header, 0, header.Length); _body.Position = 0;
                        while (_body.Position < length)
                        {
                            if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                            int count = _body.Read(_buffer, 0, (int)Math.Min(_buffer.Length, length - _body.Position));
                            if (count == 0) return Answer(InventoryCommitStatus.Corrupt);
                            log.Write(_buffer, 0, count);
                        }
                        if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                        log.Write(digest, 0, digest.Length);
                        if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                        log.Flush(true);
                    }
                    var proposed = new InventoryHead(_expected.Revision + 1,
                        _expected.EndOffset + header.Length + length + digest.Length, Hex(digest));
                    if (Ended()) return Answer(InventoryCommitStatus.NotPublished);
                    status = _store.Publish(_paths, _binding, proposed, _expected, _cut, _cancellation);
                    return new InventoryCommit(status, status == InventoryCommitStatus.Committed ? proposed : null);
                }
                catch (FileNotFoundException) { return Answer(InventoryCommitStatus.Corrupt); }
                catch (IOException) { return Answer(InventoryCommitStatus.Unavailable); }
                catch (UnauthorizedAccessException) { return Answer(InventoryCommitStatus.Unavailable); }
            }
            public void Close()
            {
                if (_closed) return;
                _closed = true;
                try
                {
                    try { if (_body != null) _body.Dispose(); }
                    catch (IOException) { _closeFailed = true; }
                    catch (UnauthorizedAccessException) { _closeFailed = true; }
                    finally { _body = null; _buffer = null; }
                }
                finally
                {
                    if (_tail != null) _tail.Dispose();
                    _tail = null; _paths = null; _binding = null; _store = null;
                }
            }
        }
    }
}
