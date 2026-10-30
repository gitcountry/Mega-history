// ◆ One finite resident reservation and owned stage, closed before the publication result is usable.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private readonly List<PublicationStage> _deferredPublicationCleanup = new List<PublicationStage>();
        public PublicationStageAdmission Admit(WriterGrant grant, long sourceReturnedDecodedBytes, int timelineRunRows,
            long sourceBytePageBytes, MonotonicCut cut, CancellationToken cancellation, out IPublicationStage stage)
        {
            stage = null;
            if (grant == null || grant.Binding == null || Key(grant.Binding.ExecutionId) == null || _writeTail == null
                || _projection == null || _time == null || !QualifiedRoot(_root) || sourceReturnedDecodedBytes < 1
                || sourceBytePageBytes < 1 || timelineRunRows < 1 || _maxActivePublications < 1
                || _maxPublicationResidentBytes < 1 || _maxTotalPublicationResidentBytes < _maxPublicationResidentBytes)
                return PublicationStageAdmission.Unavailable;
            PublicationStageAdmission? ended = PublicationAdmissionEnd(cut, cancellation);
            if (ended.HasValue) return ended.Value;
            int deferredCount;
            lock (_capacityGate) deferredCount = _deferredPublicationCleanup.Count;
            for (int at = 0; at < deferredCount; at++)
            {
                ended = PublicationAdmissionEnd(cut, cancellation);
                if (ended.HasValue) return ended.Value;
                PublicationStage prior;
                lock (_capacityGate) prior = at < _deferredPublicationCleanup.Count ? _deferredPublicationCleanup[at] : null;
                if (prior != null) prior.Close();
            }
            ended = PublicationAdmissionEnd(cut, cancellation);
            if (ended.HasValue) return ended.Value;
                // [Constraint] descriptor + entry/parent + use-page overlap is three returned graph ceilings. Two
                //   further graph ceilings reserve bounded derived coverage/path work; byte-page input/copy, bounded
                //   run wrappers/keys/permutation, fixed streams/hash state and actual root-path copies are separate.
                //   These are conservative declared reservations, not a universal CLR/producer/peak-memory proof.
                long fixedBytes = (long)timelineRunRows * 2048 + ChunkBytes * 5L + 65536 + (long)_root.Length * 16;
                if (fixedBytes > _maxPublicationResidentBytes
                    || sourceReturnedDecodedBytes > (_maxPublicationResidentBytes - fixedBytes) / 5)
                    return PublicationStageAdmission.Unavailable;
                long remaining = _maxPublicationResidentBytes - fixedBytes - sourceReturnedDecodedBytes * 5;
                if (sourceBytePageBytes > remaining / 2) return PublicationStageAdmission.Unavailable;
                lock (_capacityGate)
                {
                    if (_activePublications >= _maxActivePublications
                        || _maxPublicationResidentBytes > _maxTotalPublicationResidentBytes - _publicationResidentBytes)
                        return PublicationStageAdmission.Unavailable;
                    _activePublications++; _publicationResidentBytes += _maxPublicationResidentBytes;
                }
                try
                {
                    stage = new PublicationStage(this, grant, timelineRunRows, sourceBytePageBytes, cut,
                        cancellation, _maxPublicationResidentBytes);
                    return PublicationStageAdmission.Admitted;
                }
                catch { ReleasePublicationReservation(_maxPublicationResidentBytes); throw; }
        }

        private PublicationStageAdmission? PublicationAdmissionEnd(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.None ? (PublicationStageAdmission?)null
                : end == CutEnd.Expired ? PublicationStageAdmission.Expired : PublicationStageAdmission.Cancelled;
        }

        private void ReleasePublicationReservation(long bytes, PublicationStage stage = null)
        {
            lock (_capacityGate)
            {
                if (stage != null) _deferredPublicationCleanup.Remove(stage);
                _activePublications--; _publicationResidentBytes -= bytes;
            }
        }
        private void DeferPublicationCleanup(PublicationStage stage)
        { lock (_capacityGate) if (!_deferredPublicationCleanup.Contains(stage)) _deferredPublicationCleanup.Add(stage); }

        private sealed partial class PublicationStage : IPublicationStage
        {
            private readonly PublicationStore _owner;
            private readonly WriterGrant _grant;
            private readonly int _runRows;
            private readonly long _bytePageBytes;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private readonly long _reservation;
            private readonly string _key;
            private readonly object _closeGate = new object();
            private readonly long[] _counts = new long[6];
            private readonly long[] _sectionBytes = new long[6];
            private readonly bool[] _ended = new bool[6];
            private readonly SHA256Managed[] _sectionDigests = new SHA256Managed[6];
            private readonly string[] _sectionExpected = new string[6];
            private readonly long[] _planCounts = new long[6];
            private readonly long[] _planSectionBytes = new long[6];
            private SourceManifest _source;
            private ExecutionSpine _spine;
            private ContentKind _content;
            private bool _headerSeen;
            private bool _writing;
            private bool _closed;
            private bool _closing;
            private bool _closeEstablished;
            private bool _commitAttempted;
            private bool _committed;
            private string _staging;
            private IWriteTail _tail;
            private long _commands;
            private long _lifecycle;
            private long _runCount;
            private long _planFoundationBytes;
            private long _payloadBytes;
            private long _planPayloadBytes;
            private long _seriesBytes;
            private long _planSeriesBytes;
            private long _fileTableBytes;
            private long _planFileTableBytes;
            private long _scratchAllowance;
            private long _scratchReserved;
            private long _scratchHighWater;
            private long _copiedFiles;
            private long _planCopiedFiles;
            private PublicationFailureReason? _loss;
            private long _lostItems;
            private bool _seriesSeen;
            private bool _seriesComplete;
            private SampleSeriesReference _series;
            private long _samples;
            private EvidenceReference _payload;
            private string _payloadPath;
            private long _payloadWritten;
            private bool _payloadLost;
            private SHA256Managed _payloadDigest;
            private SHA256Managed _seriesDigest;
            private SHA256Managed _filesDigest;
            private SHA256Managed _lostDigest;
            private long _lostEncodedBytes;
            private long? _useCount;
            private long _usesWritten;
            private bool _indexOpen;
            private bool _usesBegun;
            private byte[] _buffer;

            internal PublicationStage(PublicationStore owner, WriterGrant grant, int runRows, long bytePageBytes,
                MonotonicCut cut, CancellationToken cancellation, long reservation)
            {
                _owner = owner; _grant = grant; _runRows = runRows; _bytePageBytes = bytePageBytes;
                _cut = cut; _cancellation = cancellation; _reservation = reservation; _key = Key(grant.Binding.ExecutionId);
            }

            private PublicationStatus? _stopped;
            public PublicationStatus? Checkpoint()
            {
                CutEnd end = _cut.End(_owner._time.GetElapsedTime(_cut.EntryTimestamp), _cancellation.IsCancellationRequested);
                if (end != CutEnd.None) _stopped = end == CutEnd.Expired ? PublicationStatus.Expired : PublicationStatus.Cancelled;
                return _stopped;
            }
            // [Constraint] once stopped, never permits more work; a null stage handle cannot pass a later guard.
            private bool Continue() { return !Checkpoint().HasValue; }
            private PublicationStatus? Guard(Action operation)
            {
                if (!Continue()) return _stopped;
                if (_closed || _committed) { StopStage(); return _stopped; }
                try { operation(); }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException
                    || failure is ArgumentException || failure is OverflowException)
                { StopStage(); }
                Checkpoint(); return _stopped;
            }
            public PublicationStatus? Header(SourceManifest source, ContentKind content, ExecutionSpine spine)
            {
                return Guard(() =>
                {
                    if (_headerSeen || source == null || source.Reference == null || spine == null) { StopStage(); return; }
                    if (!_writing) { _source = source; _spine = spine; _content = content; }
                    else if (!ReferenceEquals(source, _source) || !ReferenceEquals(spine, _spine) || content != _content) { StopStage(); return; }
                    _headerSeen = true;
                });
            }
            public PublicationStatus? EndList(PublishedReviewList list)
            {
                return Guard(() =>
                {
                    int slot = (int)list;
                    if (!_headerSeen || slot < 0 || slot >= _ended.Length || _ended[slot]
                        || list == PublishedReviewList.Index && _indexOpen) { StopStage(); return; }
                    _ended[slot] = true;
                    if (_writing && list == PublishedReviewList.Timeline)
                    {
                        _runExpectedDigest = FinishDigest(_runDigest); _runDigest.Dispose(); _runDigest = null;
                    }
                    else if (_writing)
                    {
                        _sectionExpected[slot] = FinishDigest(_sectionDigests[slot]);
                        _sectionDigests[slot].Dispose(); _sectionDigests[slot] = null;
                    }
                });
            }

            // [Constraint] cleanup is restricted to the exact nonce stage created by this scope, never a published
            //   namespace/source root. No cut suppresses cleanup. All native joins and tail disposal precede release
            //   of the capacity reservation. A cleanup/disposal failure remains false; an earlier success cannot hide
            //   it.
            public bool Close()
            {
                lock (_closeGate)
                {
                    if (_closing) return false;
                    _closing = true;
                    try { return CloseOwned(); }
                    finally { _closing = false; }
                }
            }
            private bool CloseOwned()
            {
                if (_closeEstablished) return true;
                _closed = true; bool clean = true;
                try
                {
                    if (_payloadDigest != null) { _payloadDigest.Dispose(); _payloadDigest = null; }
                    if (_seriesDigest != null) { _seriesDigest.Dispose(); _seriesDigest = null; }
                    if (_filesDigest != null) { _filesDigest.Dispose(); _filesDigest = null; }
                    if (_lostDigest != null) { _lostDigest.Dispose(); _lostDigest = null; }
                    if (_runDigest != null) { _runDigest.Dispose(); _runDigest = null; }
                    for (int at = 0; at < _sectionDigests.Length; at++)
                        if (_sectionDigests[at] != null) { _sectionDigests[at].Dispose(); _sectionDigests[at] = null; }
                    if (_staging != null)
                    {
                        string expectedParent = Path.GetFullPath(_owner._root);
                        while (expectedParent.Length > 3 && (expectedParent[expectedParent.Length - 1] == Path.DirectorySeparatorChar
                            || expectedParent[expectedParent.Length - 1] == Path.AltDirectorySeparatorChar))
                            expectedParent = expectedParent.Substring(0, expectedParent.Length - 1);
                        string full = Path.GetFullPath(_staging);
                        string parent = Path.GetDirectoryName(full);
                        string name = Path.GetFileName(full);
                        if (!string.Equals(parent, expectedParent, StringComparison.OrdinalIgnoreCase)
                            || name.Length != StagingPrefix.Length + _key.Length + 1 + 32
                            || !name.StartsWith(StagingPrefix + _key + "-", StringComparison.Ordinal)) clean = false;
                        else
                        {
                            try
                            {
                                FileAttributes attributes = File.GetAttributes(full);
                                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0) clean = false;
                                else Directory.Delete(full, true);
                            }
                            catch (Exception missing) when (missing is FileNotFoundException || missing is DirectoryNotFoundException) { }
                            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException) { clean = false; }
                        }
                    }
                }
                catch { clean = false; }
                finally
                {
                    try { if (_tail != null) { _tail.Dispose(); _tail = null; } }
                    catch { clean = false; }
                }
                if (clean)
                {
                    _scratchReserved = 0; _buffer = null; _source = null; _spine = null; _payload = null;
                    _owner.ReleasePublicationReservation(_reservation, this);
                }
                else _owner.DeferPublicationCleanup(this);
                _closeEstablished = clean; return clean;
            }
            private void StopStage() { if (!_stopped.HasValue) _stopped = PublicationStatus.Unavailable; }
        }
    }
}
