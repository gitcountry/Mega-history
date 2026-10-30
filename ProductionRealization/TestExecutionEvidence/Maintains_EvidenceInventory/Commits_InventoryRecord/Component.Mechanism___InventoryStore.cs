// ◆ The inventory log, its published head and the payload files of one storage root; each mutation is held under an
//   Enforces_SingleExecutionWriter write tail that is given back only after its native work joined.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] per execution: <root>\<execution id>\inventory\ holds the append-only log, the published head and
    //   the head's temporary file, and payloads\ holds one file per payload generation (and its temporary while
    //   written). A revision is committed exactly when the write-through rename of a flushed temporary head over the
    //   head returns success, after its frame was appended and flushed past the published end. Only bytes past the
    //   published end are ever truncated, and only by an admitted commit; committed bytes and the published head change
    //   only by that rename. Reads never repair. Absence is never inferred from an error: a fault is Unavailable.
    // [Constraint] the private resource series is the file "series" beside the log: records are appended past the
    //   accepted series end under an admitted write tail and flushed before the revision that pins them is committed;
    //   only bytes past that end are ever truncated. Readers read up to a pinned end only.
    internal sealed partial class InventoryStore : IInventoryStore
    {
        private const int MoveReplaceExisting = 0x1;
        private const int MoveWriteThrough = 0x8;
        private const int MaxIdLength = 96;
        // [Constraint] a mechanism value, not a product limit: the slice in which adopted bytes are copied and hashed.
        private const int CopyBufferBytes = 81920;
        // [Constraint] maximum raw-read buffer, independent of frame length; a caller may request a smaller slice.
        private const int ReadStepBytes = 64 * 1024;

        private readonly StorageRoot _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;

        internal InventoryStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time) { _root = root; _writeTail = writeTail; _time = time; }

        public InventoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) return new InventoryHeadRead(Late(before), null);
            Paths paths = Locate(binding);
            if (paths == null) return new InventoryHeadRead(InventoryHeadStatus.Foreign, null);
            InventoryHeadRead observed = ObserveHead(paths, binding, cut, cancellation);
            CutEnd after = End(cut, cancellation);
            if (after != CutEnd.None) return new InventoryHeadRead(Late(after), null);
            return observed;
        }

        public InventoryRegion ReadBytes(ExecutionBinding binding, InventoryHead head, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            InventoryRegion observed = ReadBytesCore(binding, head, fromOffset, maxBytes, cut, cancellation);
            return AfterRegion(cut, cancellation, observed);
        }

        private InventoryRegion ReadBytesCore(ExecutionBinding binding, InventoryHead head, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || !InventoryFormat.ValidHead(head) || fromOffset < 0 || fromOffset > head.EndOffset
                || maxBytes <= 0) return new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
            int count = (int)Math.Min(ReadStepBytes, Math.Min((long)maxBytes, head.EndOffset - fromOffset));
            if (count == 0) return new InventoryRegion(InventoryRegionStatus.Found, new byte[0], fromOffset);
            try
            {
                using (var log = new FileStream(paths.Log, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 1))
                {
                    return ReadBytesCore(log, head, fromOffset, maxBytes, cut, cancellation);
                }
            }
            catch (FileNotFoundException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset)); }
            catch (DirectoryNotFoundException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (IOException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
        }

        // [Constraint] a scanner may reuse this acting handle only within one Advance. The same bounds, preallocation
        //   and original cut checks apply to every scalar/block read; no file handle survives the owning call.
        private InventoryRegion ReadBytesCore(FileStream log, InventoryHead head, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (log == null || !InventoryFormat.ValidHead(head) || fromOffset < 0 || fromOffset > head.EndOffset || maxBytes <= 0)
                return new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
            int count = (int)Math.Min(ReadStepBytes, Math.Min((long)maxBytes, head.EndOffset - fromOffset));
            if (count == 0) return new InventoryRegion(InventoryRegionStatus.Found, new byte[0], fromOffset);
            try
            {
                if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                if (log.Length < head.EndOffset) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                log.Position = fromOffset;
                if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                byte[] bytes = new byte[count]; int at = 0;
                while (at < bytes.Length)
                {
                    if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                    int read = log.Read(bytes, at, bytes.Length - at);
                    if (read <= 0) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                    at += read;
                }
                if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                return new InventoryRegion(InventoryRegionStatus.Found, bytes, fromOffset + bytes.Length);
            }
            catch (FileNotFoundException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset)); }
            catch (DirectoryNotFoundException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (IOException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException)
            { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
        }

        public InventoryRegion ReadRegion(ExecutionBinding binding, InventoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || head == null || fromOffset < 0 || fromOffset > head.EndOffset || maxBytes <= 0) return new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
            if (head.EndOffset == fromOffset) return new InventoryRegion(InventoryRegionStatus.Found, new byte[0], fromOffset);
            try
            {
                using (var log = new FileStream(paths.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var page = new MemoryStream())
                {
                    if (log.Length < head.EndOffset) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                    log.Position = fromOffset;
                    long offset = fromOffset;
                    while (offset < head.EndOffset)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                        // [Constraint] every supported whole frame has at least 88 bytes. One fixed 60-byte prefix
                        //   preserves this call's original native-read/cut boundaries. Version is selected before
                        //   length; a legacy prefix also contains four original body/trailer bytes, copied without
                        //   rereading.
                        if (head.EndOffset - offset < InventoryFormat.MaximumFrameHeaderLength) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                        byte[] header = new byte[InventoryFormat.MaximumFrameHeaderLength];
                        if (!Fill(log, header, 0, header.Length)) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                        long length = InventoryFormat.FrameLength(header);
                        // [Constraint] admitted against the published end before the frame's bytes are allocated.
                        if (length < 0 || length > head.EndOffset - offset || length > int.MaxValue) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                        if (page.Length > 0 && page.Length + length > maxBytes) break;
                        if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                        byte[] frame = new byte[length];
                        for (int i = 0; i < header.Length; i++) frame[i] = header[i];
                        if (!Fill(log, frame, header.Length, frame.Length - header.Length)) return new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset);
                        page.Write(frame, 0, frame.Length);
                        offset += length;
                    }
                    if (End(cut, cancellation) != CutEnd.None) return LateRegion(cut, cancellation, fromOffset);
                    return new InventoryRegion(InventoryRegionStatus.Found, page.ToArray(), offset);
                }
            }
            catch (FileNotFoundException) { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Corrupt, null, fromOffset)); }
            catch (DirectoryNotFoundException) { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (IOException) { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException) { return AfterRegion(cut, cancellation, new InventoryRegion(InventoryRegionStatus.Unavailable, null, fromOffset)); }
        }

        public InventoryCommit Commit(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, byte[] frame, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Answer(InventoryCommitStatus.NotPublished);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.ValidHead(expected) || !InventoryFormat.SameBinding(grant.Binding, binding)) return Answer(InventoryCommitStatus.NotSubmitted);
            string tail = InventoryFormat.InspectFrame(frame, expected.Revision + 1, expected.TailDigest, binding);
            if (tail == null || expected.EndOffset > long.MaxValue - frame.Length) return Answer(InventoryCommitStatus.NotSubmitted);
            var proposed = new InventoryHead(expected.Revision + 1, expected.EndOffset + frame.Length, tail);
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return Answer(InventoryCommitStatus.Stale);
            if (admission != BeginTailStatus.Admitted) return Answer(InventoryCommitStatus.Closed);
            try
            {
                InventoryCommitStatus status = CommitUnderTail(paths, binding, expected, proposed, frame, cut, cancellation);
                return new InventoryCommit(status, status == InventoryCommitStatus.Committed ? proposed : null);
            }
            finally
            {
                // [Constraint] every native call above has returned and every owned handle is closed.
                admitted.Dispose();
            }
        }

        public StoreOutcome WritePayload(WriterGrant grant, ExecutionBinding binding, string generation, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.SameBinding(grant.Binding, binding) || !Canonical(generation) || bytes.IsDefault) return Outcome(StoreOutcomeStatus.NotSubmitted, generation, false);
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return Outcome(StoreOutcomeStatus.Stale, generation, false);
            if (admission != BeginTailStatus.Admitted) return Outcome(StoreOutcomeStatus.Closed, generation, false);
            try
            {
                return WriteUnderTail(paths, generation, bytes, cut, cancellation);
            }
            finally
            {
                // [Constraint] every native call above, the temporary's removal included, has returned.
                admitted.Dispose();
            }
        }

        public StoredPayload ReadPayload(ExecutionBinding binding, string generation, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || !Canonical(generation) || offset < 0 || maxBytes <= 0 || maxBytes > int.MaxValue) return new StoredPayload(StoredPayloadStatus.Unavailable, null, 0);
            if (End(cut, cancellation) != CutEnd.None) return LatePayload(cut, cancellation);
            StoredPayload read;
            try
            {
                using (var file = new FileStream(Path.Combine(paths.Payloads, generation), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    long total = file.Length;
                    long count = offset >= total ? 0 : Math.Min(maxBytes, total - offset);
                    byte[] bytes = new byte[count];
                    if (count > 0)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return LatePayload(cut, cancellation);
                        file.Position = offset;
                        if (!Fill(file, bytes, 0, bytes.Length)) return AfterPayload(cut, cancellation, new StoredPayload(StoredPayloadStatus.Unavailable, null, 0));
                    }
                    read = new StoredPayload(StoredPayloadStatus.Read, bytes, total);
                }
            }
            catch (FileNotFoundException) { read = MissingPayload(paths, cut, cancellation); }
            catch (DirectoryNotFoundException) { read = MissingPayload(paths, cut, cancellation); }
            catch (IOException) { read = new StoredPayload(StoredPayloadStatus.Unavailable, null, 0); }
            catch (UnauthorizedAccessException) { read = new StoredPayload(StoredPayloadStatus.Unavailable, null, 0); }
            return AfterPayload(cut, cancellation, read);
        }

        public StoreOutcome AdoptScratch(WriterGrant grant, ExecutionBinding binding, string generation, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.SameBinding(grant.Binding, binding) || !Canonical(generation) || string.IsNullOrEmpty(scratchLocator) || !Path.IsPathRooted(scratchLocator)
                || expected == null || expected.Length < 0 || !InventoryFormat.ValidDigest(expected.Sha256)) return Outcome(StoreOutcomeStatus.NotSubmitted, generation, false);
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return Outcome(StoreOutcomeStatus.Stale, generation, false);
            if (admission != BeginTailStatus.Admitted) return Outcome(StoreOutcomeStatus.Closed, generation, false);
            try
            {
                return AdoptUnderTail(paths, generation, scratchLocator, expected, cut, cancellation);
            }
            finally
            {
                // [Constraint] every native call above, the temporary's removal included, has returned.
                admitted.Dispose();
            }
        }

        public StoreOutcome DeletePayload(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.SameBinding(grant.Binding, binding) || !Canonical(generation)) return Outcome(StoreOutcomeStatus.NotSubmitted, generation, false);
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return Outcome(StoreOutcomeStatus.Stale, generation, false);
            if (admission != BeginTailStatus.Admitted) return Outcome(StoreOutcomeStatus.Closed, generation, false);
            try
            {
                return DeleteUnderTail(paths, generation, cut, cancellation);
            }
            finally
            {
                // [Constraint] the delete and its absence re-read have returned.
                admitted.Dispose();
            }
        }

        // [Constraint] the same admitted removal as DeletePayload (DeleteUnderTail): Committed only after the delete
        //   returned and a re-read found no name, AlreadyAbsent when none was found first. The store cannot see the
        //   record, so the caller's precondition (no committed item names `generation`) is what makes it safe.
        public StoreOutcome RemoveUnreferenced(WriterGrant grant, ExecutionBinding binding, string generation, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.SameBinding(grant.Binding, binding) || !Canonical(generation)) return Outcome(StoreOutcomeStatus.NotSubmitted, generation, false);
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return Outcome(StoreOutcomeStatus.Stale, generation, false);
            if (admission != BeginTailStatus.Admitted) return Outcome(StoreOutcomeStatus.Closed, generation, false);
            try
            {
                return DeleteUnderTail(paths, generation, cut, cancellation);
            }
            finally
            {
                // [Constraint] the delete and its absence re-read have returned.
                admitted.Dispose();
            }
        }

        // [Constraint] the canonical names of the files directly in this execution's payloads directory (payload
        //   generations and their temporaries), in ordinal order; another name, or a directory, is not this store's
        //   write and is not listed. Read with the names; Absent (empty) only when the directory is observed missing
        //   beneath this store's existing root; Unavailable for a root that is not an existing directory, a failed
        //   listing or a withdrawal; Expired when the cut lapsed by the end of the call. No other path is read.
        public StoredWrites ListWrites(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null) return new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty);
            if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
            if (!RootIsDirectory(paths.Root)) return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty));
            if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
            string[] files;
            try { files = Directory.GetFiles(paths.Payloads); }
            catch (DirectoryNotFoundException)
            {
                StoredPayloadStatus missing = RootIsDirectory(paths.Root) ? StoredPayloadStatus.Absent : StoredPayloadStatus.Unavailable;
                return AfterWrites(cut, cancellation, new StoredWrites(missing, ImmutableArray<string>.Empty));
            }
            catch (IOException) { return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty)); }
            catch (UnauthorizedAccessException) { return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty)); }
            var names = new List<string>();
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (Canonical(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Read, ImmutableArray.CreateRange(names)));
        }

        public InventoryCommitStatus AppendSeries(WriterGrant grant, ExecutionBinding binding, InventoryHead expected, long acceptedEnd, byte[] record, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            Paths paths = Locate(binding);
            if (paths == null || grant == null || !InventoryFormat.ValidHead(expected) || expected.Revision < 1 || !InventoryFormat.SameBinding(grant.Binding, binding)) return InventoryCommitStatus.NotSubmitted;
            if (acceptedEnd < 0 || !InventoryFormat.SeriesRecordFor(record, expected.Revision + 1) || acceptedEnd > long.MaxValue - record.Length) return InventoryCommitStatus.NotSubmitted;
            IWriteTail admitted;
            BeginTailStatus admission = _writeTail.BeginTail(new BeginTailRequest(grant), out admitted);
            if (admission == BeginTailStatus.Stale) return InventoryCommitStatus.Stale;
            if (admission != BeginTailStatus.Admitted) return InventoryCommitStatus.Closed;
            try
            {
                return AppendUnderTail(paths, binding, expected, acceptedEnd, record, cut, cancellation);
            }
            finally
            {
                // [Constraint] every native call above has returned and every owned handle is closed.
                admitted.Dispose();
            }
        }

        public StoredSeriesRegion ReadSeriesBytes(ExecutionBinding binding, long end, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            StoredSeriesRegion observed = ReadSeriesBytesCore(binding, end, fromOffset, maxBytes, cut, cancellation);
            CutEnd late = End(cut, cancellation);
            return late == CutEnd.None ? observed : new StoredSeriesRegion(
                late == CutEnd.Expired ? StoredSeriesStatus.Expired : StoredSeriesStatus.Unavailable, null, fromOffset);
        }

        private StoredSeriesRegion ReadSeriesBytesCore(ExecutionBinding binding, long end, long fromOffset, int maxBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || end < 0 || fromOffset < 0 || fromOffset > end || maxBytes <= 0)
                return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None)
                return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
            try
            {
                using (var file = new FileStream(paths.Series, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 1))
                {
                    if (End(cut, cancellation) != CutEnd.None)
                        return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                    if (file.Length < end) return new StoredSeriesRegion(StoredSeriesStatus.Corrupt, null, fromOffset);
                    if (End(cut, cancellation) != CutEnd.None)
                        return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                    file.Position = fromOffset;
                    if (End(cut, cancellation) != CutEnd.None)
                        return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                    byte[] bytes = new byte[(int)Math.Min(ReadStepBytes, Math.Min((long)maxBytes, end - fromOffset))];
                    int at = 0;
                    while (at < bytes.Length)
                    {
                        if (End(cut, cancellation) != CutEnd.None)
                            return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                        int read = file.Read(bytes, at, bytes.Length - at);
                        if (read <= 0) return new StoredSeriesRegion(StoredSeriesStatus.Corrupt, null, fromOffset);
                        at += read;
                    }
                    return new StoredSeriesRegion(StoredSeriesStatus.Found, bytes, fromOffset + bytes.Length);
                }
            }
            catch (FileNotFoundException)
            {
                if (End(cut, cancellation) != CutEnd.None)
                    return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                return new StoredSeriesRegion(MissingSeries(paths, fromOffset).Status, null, fromOffset);
            }
            catch (DirectoryNotFoundException)
            {
                if (End(cut, cancellation) != CutEnd.None)
                    return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset);
                return new StoredSeriesRegion(MissingSeries(paths, fromOffset).Status, null, fromOffset);
            }
            catch (IOException) { return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset); }
            catch (UnauthorizedAccessException) { return new StoredSeriesRegion(StoredSeriesStatus.Unavailable, null, fromOffset); }
        }

        public StoredSeries ReadSeries(ExecutionBinding binding, long end, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Paths paths = Locate(binding);
            if (paths == null || fromOffset < 0 || fromOffset >= end || maxBytes <= 0) return new StoredSeries(StoredSeriesStatus.Unavailable, null, fromOffset);
            if (End(cut, cancellation) != CutEnd.None) return LateSeries(cut, cancellation, fromOffset);
            try
            {
                using (var file = new FileStream(paths.Series, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var page = new MemoryStream())
                {
                    if (file.Length < end) return new StoredSeries(StoredSeriesStatus.Corrupt, null, fromOffset);
                    file.Position = fromOffset;
                    long offset = fromOffset;
                    while (offset < end)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return LateSeries(cut, cancellation, fromOffset);
                        if (end - offset < InventoryFormat.SeriesHeaderLength) return new StoredSeries(StoredSeriesStatus.Corrupt, null, fromOffset);
                        byte[] header = new byte[InventoryFormat.SeriesHeaderLength];
                        if (!Fill(file, header, 0, header.Length)) return new StoredSeries(StoredSeriesStatus.Corrupt, null, fromOffset);
                        long length = InventoryFormat.SeriesRecordLength(header, 0);
                        // [Constraint] admitted against the pinned end before the record's bytes are allocated.
                        if (length < 0 || length > end - offset || length > int.MaxValue) return new StoredSeries(StoredSeriesStatus.Corrupt, null, fromOffset);
                        if (page.Length > 0 && page.Length + length > maxBytes) break;
                        if (End(cut, cancellation) != CutEnd.None) return LateSeries(cut, cancellation, fromOffset);
                        byte[] record = new byte[length];
                        for (int i = 0; i < header.Length; i++) record[i] = header[i];
                        if (!Fill(file, record, header.Length, record.Length - header.Length)) return new StoredSeries(StoredSeriesStatus.Corrupt, null, fromOffset);
                        page.Write(record, 0, record.Length);
                        offset += length;
                    }
                    if (End(cut, cancellation) != CutEnd.None) return LateSeries(cut, cancellation, fromOffset);
                    return new StoredSeries(StoredSeriesStatus.Found, page.ToArray(), offset);
                }
            }
            catch (FileNotFoundException) { return AfterSeries(cut, cancellation, MissingSeries(paths, fromOffset)); }
            catch (DirectoryNotFoundException) { return AfterSeries(cut, cancellation, MissingSeries(paths, fromOffset)); }
            catch (IOException) { return AfterSeries(cut, cancellation, new StoredSeries(StoredSeriesStatus.Unavailable, null, fromOffset)); }
            catch (UnauthorizedAccessException) { return AfterSeries(cut, cancellation, new StoredSeries(StoredSeriesStatus.Unavailable, null, fromOffset)); }
        }

        private InventoryCommitStatus AppendUnderTail(Paths paths, ExecutionBinding binding, InventoryHead expected, long acceptedEnd, byte[] record, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            InventoryHeadRead current = ObserveHead(paths, binding, cut, cancellation);
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            if (current.Status == InventoryHeadStatus.Unavailable) return InventoryCommitStatus.Unavailable;
            if (current.Status == InventoryHeadStatus.Foreign) return InventoryCommitStatus.Foreign;
            if (current.Status == InventoryHeadStatus.Incompatible) return InventoryCommitStatus.Incompatible;
            if (current.Status != InventoryHeadStatus.Found) return InventoryCommitStatus.Corrupt;
            if (!InventoryFormat.SameHead(current.Head, expected)) return InventoryCommitStatus.Conflict;
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            try
            {
                using (var series = new FileStream(paths.Series, acceptedEnd == 0 ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough))
                {
                    // [Constraint] a series shorter than its accepted end is damage of accepted bytes: refused, never
                    //   extended or zero-filled.
                    if (series.Length < acceptedEnd) return InventoryCommitStatus.Corrupt;
                    if (series.Length > acceptedEnd)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                        series.SetLength(acceptedEnd);
                    }
                    series.Position = acceptedEnd;
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    series.Write(record, 0, record.Length);
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    series.Flush(true);
                }
            }
            catch (FileNotFoundException) { return InventoryCommitStatus.Corrupt; }
            catch (IOException) { return InventoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
            return End(cut, cancellation) != CutEnd.None ? InventoryCommitStatus.NotPublished : InventoryCommitStatus.Committed;
        }

        private InventoryCommitStatus CommitUnderTail(Paths paths, ExecutionBinding binding, InventoryHead expected, InventoryHead proposed, byte[] frame, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            InventoryHeadRead current = ObserveHead(paths, binding, cut, cancellation);
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            if (current.Status == InventoryHeadStatus.Unavailable) return InventoryCommitStatus.Unavailable;
            bool genesis = expected.Revision == 0;
            if (genesis && current.Status == InventoryHeadStatus.Absent)
            {
                try { Directory.CreateDirectory(paths.Folder); }
                catch (IOException) { return InventoryCommitStatus.Unavailable; }
                catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
                InventoryCommitStatus empty = Publish(paths, binding, expected, null, cut, cancellation);
                if (empty != InventoryCommitStatus.Committed) return empty;
            }
            else if (current.Status == InventoryHeadStatus.Absent) return InventoryCommitStatus.Corrupt;
            else if (current.Status == InventoryHeadStatus.Foreign) return InventoryCommitStatus.Foreign;
            else if (current.Status == InventoryHeadStatus.Incompatible) return InventoryCommitStatus.Incompatible;
            else if (current.Status != InventoryHeadStatus.Found) return InventoryCommitStatus.Corrupt;
            else if (!InventoryFormat.SameHead(current.Head, expected)) return InventoryCommitStatus.Conflict;
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            try
            {
                using (var log = new FileStream(paths.Log, genesis ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 4096, FileOptions.WriteThrough))
                {
                    // [Constraint] a log shorter than the published end is damage of committed bytes: refused, never
                    //   extended or zero-filled.
                    if (log.Length < expected.EndOffset) return InventoryCommitStatus.Corrupt;
                    if (log.Length > expected.EndOffset)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                        log.SetLength(expected.EndOffset);
                    }
                    log.Position = expected.EndOffset;
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    log.Write(frame, 0, frame.Length);
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    log.Flush(true);
                }
            }
            catch (FileNotFoundException) { return InventoryCommitStatus.Corrupt; }
            catch (IOException) { return InventoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            return Publish(paths, binding, proposed, expected, cut, cancellation);
        }

        // [Constraint] temporary head written and flushed, then renamed over the head: the publication point. A failed
        //   rename is decided by re-reading the head while the cut permits it (the proposed head: Committed; the prior
        //   head, or still no head when `prior` is null: NotPublished; anything else, or a failed re-read:
        //   EndedUnestablished); after the cut no further native read is started and the outcome stays
        //   EndedUnestablished. Seeing the proposed head, or neither head, after a failed rename needs a concurrent
        //   opener of this store's files or a rename reported failed after it applied; those two branches are decided
        //   here as written and have no test-only seam.
        private InventoryCommitStatus Publish(Paths paths, ExecutionBinding binding, InventoryHead proposed, InventoryHead prior, MonotonicCut cut, CancellationToken cancellation)
        {
            byte[] head = InventoryFormat.EncodeHead(binding, proposed);
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            try
            {
                using (var stream = new FileStream(paths.Temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    stream.Write(head, 0, head.Length);
                    if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
                    stream.Flush(true);
                }
            }
            catch (IOException) { return InventoryCommitStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return InventoryCommitStatus.Unavailable; }
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.NotPublished;
            if (MoveFileExW(paths.Temporary, paths.Head, MoveReplaceExisting | MoveWriteThrough)) return InventoryCommitStatus.Committed;
            if (End(cut, cancellation) != CutEnd.None) return InventoryCommitStatus.EndedUnestablished;
            InventoryHeadRead reread = ObserveHead(paths, binding, cut, cancellation);
            if (reread.Status == InventoryHeadStatus.Found && InventoryFormat.SameHead(reread.Head, proposed)) return InventoryCommitStatus.Committed;
            if (prior == null ? reread.Status == InventoryHeadStatus.Absent : reread.Status == InventoryHeadStatus.Found && InventoryFormat.SameHead(reread.Head, prior)) return InventoryCommitStatus.NotPublished;
            return InventoryCommitStatus.EndedUnestablished;
        }

        private StoreOutcome WriteUnderTail(Paths paths, string generation, ImmutableArray<byte> bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            string target = Path.Combine(paths.Payloads, generation);
            string temporary = target + ".tmp";
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            // [Constraint] the store never creates its root: a root that is not an existing directory may be
            //   unmounted or removed, and recreating it would hide lost history behind a successful write.
            if (!RootIsDirectory(paths.Root)) return Outcome(StoreOutcomeStatus.Unavailable, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            try { Directory.CreateDirectory(paths.Payloads); }
            catch (IOException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, false); }
            catch (UnauthorizedAccessException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, false); }
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            bool written = false;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    if (End(cut, cancellation) == CutEnd.None)
                    {
                        byte[] copy = new byte[bytes.Length];
                        bytes.CopyTo(copy);
                        stream.Write(copy, 0, copy.Length);
                        if (End(cut, cancellation) == CutEnd.None)
                        {
                            stream.Flush(true);
                            written = true;
                        }
                    }
                }
            }
            catch (IOException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary)); }
            catch (UnauthorizedAccessException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary)); }
            if (!written || End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, !RemoveTemporary(temporary));
            if (MoveFileExW(temporary, target, MoveReplaceExisting | MoveWriteThrough)) return Outcome(StoreOutcomeStatus.Committed, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.EndedUnestablished, generation, true);
            if (SameContent(target, bytes)) return Outcome(StoreOutcomeStatus.Committed, generation, !RemoveTemporary(temporary));
            return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary));
        }

        // [Constraint] the producer's scratch is opened for reading with writers excluded and copied to an owned
        //   temporary, which is flushed and then read back whole and hashed: Committed only when that copy has exactly
        //   `expected`'s length and SHA-256 and the rename published it (or, after a failed rename, a re-read found the
        //   name holding exactly that content). A source or copy of another length or digest is BindingMismatch; a
        //   missing, held or unreadable source, or a fault, Unavailable; a lapse NotPublished. The temporary is removed
        //   on every unpublished path or reported CleanupOwed; the scratch file itself is never changed.
        private StoreOutcome AdoptUnderTail(Paths paths, string generation, string scratchLocator, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation)
        {
            string target = Path.Combine(paths.Payloads, generation);
            string temporary = target + ".tmp";
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            if (!RootIsDirectory(paths.Root)) return Outcome(StoreOutcomeStatus.Unavailable, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            try { Directory.CreateDirectory(paths.Payloads); }
            catch (IOException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, false); }
            catch (UnauthorizedAccessException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, false); }
            bool late = false;
            bool different = false;
            try
            {
                if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
                using (var source = new FileStream(scratchLocator, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferBytes))
                {
                    if (source.Length != expected.Length) return Mismatch(generation, false, cut, cancellation);
                    if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
                    using (var copy = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, CopyBufferBytes, FileOptions.WriteThrough))
                    {
                        byte[] buffer = new byte[CopyBufferBytes];
                        long total = 0;
                        while (true)
                        {
                            if (End(cut, cancellation) != CutEnd.None) { late = true; break; }
                            int read = source.Read(buffer, 0, buffer.Length);
                            if (read == 0) break;
                            total += read;
                            if (total > expected.Length) { different = true; break; }
                            copy.Write(buffer, 0, read);
                        }
                        if (!late && !different && total != expected.Length) different = true;
                        if (!late && !different)
                        {
                            if (End(cut, cancellation) != CutEnd.None) late = true;
                            else copy.Flush(true);
                        }
                    }
                }
            }
            catch (IOException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary)); }
            catch (UnauthorizedAccessException) { return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary)); }
            if (late) return Outcome(StoreOutcomeStatus.NotPublished, generation, !RemoveTemporary(temporary));
            if (different) return Mismatch(generation, !RemoveTemporary(temporary), cut, cancellation);
            ContentVerdict copied = Holds(temporary, expected, cut, cancellation);
            if (copied == ContentVerdict.Late) return Outcome(StoreOutcomeStatus.NotPublished, generation, !RemoveTemporary(temporary));
            if (copied == ContentVerdict.Different) return Mismatch(generation, !RemoveTemporary(temporary), cut, cancellation);
            if (copied != ContentVerdict.Same) return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary));
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, !RemoveTemporary(temporary));
            if (MoveFileExW(temporary, target, MoveReplaceExisting | MoveWriteThrough)) return Outcome(StoreOutcomeStatus.Committed, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.EndedUnestablished, generation, true);
            if (Holds(target, expected, cut, cancellation) == ContentVerdict.Same) return Outcome(StoreOutcomeStatus.Committed, generation, !RemoveTemporary(temporary));
            return Outcome(StoreOutcomeStatus.Unavailable, generation, !RemoveTemporary(temporary));
        }

        // [Constraint] Committed only when the payload file was deleted and a re-read beneath the existing root then
        //   found no such name; AlreadyAbsent when the first observation found none. A root that is not an existing
        //   directory, or a first observation that fails, is Unavailable before any delete; a lapse before the delete
        //   NotPublished. A failed delete, a name still found (a delete pending behind an open reader included), a
        //   failed re-read or a lapse after the delete is EndedUnestablished: bytes stay charged, the deletion owed.
        private StoreOutcome DeleteUnderTail(Paths paths, string generation, MonotonicCut cut, CancellationToken cancellation)
        {
            string target = Path.Combine(paths.Payloads, generation);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            if (!RootIsDirectory(paths.Root)) return Outcome(StoreOutcomeStatus.Unavailable, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            bool? present = Present(target);
            if (present == false) return Outcome(StoreOutcomeStatus.AlreadyAbsent, generation, false);
            if (present == null) return Outcome(StoreOutcomeStatus.Unavailable, generation, false);
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.NotPublished, generation, false);
            try { File.Delete(target); }
            catch (IOException) { return Outcome(StoreOutcomeStatus.EndedUnestablished, generation, false); }
            catch (UnauthorizedAccessException) { return Outcome(StoreOutcomeStatus.EndedUnestablished, generation, false); }
            if (End(cut, cancellation) != CutEnd.None) return Outcome(StoreOutcomeStatus.EndedUnestablished, generation, false);
            bool? remaining = Present(target);
            return remaining == false && RootIsDirectory(paths.Root) ? Outcome(StoreOutcomeStatus.Committed, generation, false) : Outcome(StoreOutcomeStatus.EndedUnestablished, generation, false);
        }

        // [Constraint] an observed mismatch classified elapsed-first at its actual end: NotPublished once the cut
        //   lapsed or was withdrawn, BindingMismatch otherwise; nothing was published either way.
        private StoreOutcome Mismatch(string generation, bool cleanupOwed, MonotonicCut cut, CancellationToken cancellation)
        {
            return Outcome(End(cut, cancellation) != CutEnd.None ? StoreOutcomeStatus.NotPublished : StoreOutcomeStatus.BindingMismatch, generation, cleanupOwed);
        }

        // [Constraint] true when the name exists, false only when the observation established that it does not (the
        //   file or its directory not found), null when the observation failed.
        private static bool? Present(string path)
        {
            try
            {
                File.GetAttributes(path);
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private enum ContentVerdict { Same, Different, Unreadable, Late }

        // [Constraint] the whole file read and hashed in bounded slices with the cut checked between them: Same only
        //   for exactly `expected`'s length and lowercase SHA-256 hex.
        private ContentVerdict Holds(string path, ContentBinding expected, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, CopyBufferBytes))
                using (var sha = new SHA256Managed())
                {
                    if (file.Length != expected.Length) return ContentVerdict.Different;
                    byte[] buffer = new byte[CopyBufferBytes];
                    long total = 0;
                    while (true)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return ContentVerdict.Late;
                        int read = file.Read(buffer, 0, buffer.Length);
                        if (read == 0) break;
                        total += read;
                        if (total > expected.Length) return ContentVerdict.Different;
                        sha.TransformBlock(buffer, 0, read, null, 0);
                    }
                    if (total != expected.Length) return ContentVerdict.Different;
                    sha.TransformFinalBlock(buffer, 0, 0);
                    return string.Equals(Hex(sha.Hash), expected.Sha256) ? ContentVerdict.Same : ContentVerdict.Different;
                }
            }
            catch (IOException) { return ContentVerdict.Unreadable; }
            catch (UnauthorizedAccessException) { return ContentVerdict.Unreadable; }
        }

        private static string Hex(byte[] bytes)
        {
            const string Digits = "0123456789abcdef";
            char[] text = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                text[2 * i] = Digits[bytes[i] >> 4];
                text[2 * i + 1] = Digits[bytes[i] & 0xF];
            }
            return new string(text);
        }

        // [Constraint] owned cleanup after a lapse or failure: true once the temporary is established absent.
        private static bool RemoveTemporary(string temporary)
        {
            try
            {
                File.Delete(temporary);
                return !File.Exists(temporary);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // [Constraint] true only when the named file was read whole and equals `bytes`; any fault is false.
        private static bool SameContent(string path, ImmutableArray<byte> bytes)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    if (file.Length != bytes.Length) return false;
                    byte[] read = new byte[bytes.Length];
                    if (!Fill(file, read, 0, read.Length)) return false;
                    for (int i = 0; i < read.Length; i++) if (read[i] != bytes[i]) return false;
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // [Constraint] the head as published now, with the cut checked before each native probe (head, log, head
        //   temporary, root); a lapse answers Expired and a withdrawal Unavailable.
        private InventoryHeadRead ObserveHead(Paths paths, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return new InventoryHeadRead(Late(end), null);
            byte[] bytes;
            try { bytes = ReadSmall(paths.Head); }
            catch (FileNotFoundException) { return MissingHead(paths, binding, cut, cancellation); }
            catch (DirectoryNotFoundException) { return MissingHead(paths, binding, cut, cancellation); }
            catch (IOException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            if (bytes == null) return new InventoryHeadRead(InventoryHeadStatus.Corrupt, null);
            HeadDecoding decoded = InventoryFormat.DecodeHead(bytes, binding);
            switch (decoded.Status)
            {
                case InventoryFrameStatus.Valid: return new InventoryHeadRead(InventoryHeadStatus.Found, decoded.Head);
                case InventoryFrameStatus.Incompatible: return new InventoryHeadRead(InventoryHeadStatus.Incompatible, null);
                case InventoryFrameStatus.Foreign: return new InventoryHeadRead(InventoryHeadStatus.Foreign, null);
                default: return new InventoryHeadRead(InventoryHeadStatus.Corrupt, null);
            }
        }

        private InventoryHeadRead MissingHead(Paths paths, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return new InventoryHeadRead(Late(end), null);
            try
            {
                using (new FileStream(paths.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { }
                return new InventoryHeadRead(InventoryHeadStatus.Corrupt, null);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            end = End(cut, cancellation);
            if (end != CutEnd.None) return new InventoryHeadRead(Late(end), null);
            try
            {
                byte[] temporary = ReadSmall(paths.Temporary);
                HeadDecoding left = temporary == null ? null : InventoryFormat.DecodeHead(temporary, binding);
                if (left != null && left.Status == InventoryFrameStatus.Valid && left.Head.Revision >= 1) return new InventoryHeadRead(InventoryHeadStatus.Corrupt, null);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            catch (UnauthorizedAccessException) { return new InventoryHeadRead(InventoryHeadStatus.Unavailable, null); }
            end = End(cut, cancellation);
            if (end != CutEnd.None) return new InventoryHeadRead(Late(end), null);
            return new InventoryHeadRead(RootIsDirectory(paths.Root) ? InventoryHeadStatus.Absent : InventoryHeadStatus.Unavailable, null);
        }

        private StoredSeries MissingSeries(Paths paths, long offset)
        {
            return new StoredSeries(RootIsDirectory(paths.Root) ? StoredSeriesStatus.Absent : StoredSeriesStatus.Unavailable, null, offset);
        }

        private StoredSeries LateSeries(MonotonicCut cut, CancellationToken cancellation, long offset)
        {
            return new StoredSeries(End(cut, cancellation) == CutEnd.Expired ? StoredSeriesStatus.Expired : StoredSeriesStatus.Unavailable, null, offset);
        }

        private StoredSeries AfterSeries(MonotonicCut cut, CancellationToken cancellation, StoredSeries read)
        {
            return End(cut, cancellation) == CutEnd.None ? read : LateSeries(cut, cancellation, read.NextOffset);
        }

        private StoredPayload MissingPayload(Paths paths, MonotonicCut cut, CancellationToken cancellation)
        {
            if (End(cut, cancellation) != CutEnd.None) return LatePayload(cut, cancellation);
            return RootIsDirectory(paths.Root) ? new StoredPayload(StoredPayloadStatus.Absent, null, 0) : new StoredPayload(StoredPayloadStatus.Unavailable, null, 0);
        }

        // [Constraint] the whole small file (at most MaxHeadBytes), or null when it is larger or ends early.
        private static byte[] ReadSmall(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length > InventoryFormat.MaxHeadBytes) return null;
                byte[] bytes = new byte[stream.Length];
                return Fill(stream, bytes, 0, bytes.Length) ? bytes : null;
            }
        }

        private static bool Fill(FileStream stream, byte[] buffer, int offset, int count)
        {
            int filled = 0;
            while (filled < count)
            {
                int read = stream.Read(buffer, offset + filled, count - filled);
                if (read == 0) return false;
                filled += read;
            }
            return true;
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static InventoryHeadStatus Late(CutEnd end) { return end == CutEnd.Expired ? InventoryHeadStatus.Expired : InventoryHeadStatus.Unavailable; }

        private InventoryRegion LateRegion(MonotonicCut cut, CancellationToken cancellation, long offset)
        {
            return new InventoryRegion(End(cut, cancellation) == CutEnd.Expired ? InventoryRegionStatus.Expired : InventoryRegionStatus.Unavailable, null, offset);
        }

        private InventoryRegion AfterRegion(MonotonicCut cut, CancellationToken cancellation, InventoryRegion region)
        {
            return End(cut, cancellation) == CutEnd.None ? region : LateRegion(cut, cancellation, region.NextOffset);
        }

        private StoredPayload LatePayload(MonotonicCut cut, CancellationToken cancellation)
        {
            return new StoredPayload(End(cut, cancellation) == CutEnd.Expired ? StoredPayloadStatus.Expired : StoredPayloadStatus.Unavailable, null, 0);
        }

        private StoredPayload AfterPayload(MonotonicCut cut, CancellationToken cancellation, StoredPayload read)
        {
            return End(cut, cancellation) == CutEnd.None ? read : LatePayload(cut, cancellation);
        }

        private StoredWrites LateWrites(MonotonicCut cut, CancellationToken cancellation)
        {
            return new StoredWrites(End(cut, cancellation) == CutEnd.Expired ? StoredPayloadStatus.Expired : StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty);
        }

        private StoredWrites AfterWrites(MonotonicCut cut, CancellationToken cancellation, StoredWrites listed)
        {
            return End(cut, cancellation) == CutEnd.None ? listed : LateWrites(cut, cancellation);
        }

        private static InventoryCommit Answer(InventoryCommitStatus status) { return new InventoryCommit(status, null); }

        private static StoreOutcome Outcome(StoreOutcomeStatus status, string generation, bool cleanupOwed) { return new StoreOutcome(status, generation, cleanupOwed); }

        private sealed class Paths
        {
            internal string Root;
            internal string Folder;
            internal string Log;
            internal string Head;
            internal string Temporary;
            internal string Payloads;
            internal string Series;
        }

        // [Constraint] validate the existing authority grammar without allocating a folded id or paths. Its ASCII
        //   aliases share one lowercase storage key; root identity stays exact. A drive-relative root "D:" is that
        //   volume's root. Payload generations use the same grammar in canonical lowercase only.
        private bool ValidStoreBinding(ExecutionBinding binding)
        {
            if (binding == null || binding.Root == null || _root == null ||
                !string.Equals(binding.Root.Identity, _root.Identity, StringComparison.Ordinal)) return false;
            string root = _root.Identity;
            if (string.IsNullOrEmpty(root)) return false;
            bool volume = root.Length == 2 && root[1] == ':' || root.Length >= 3 && root[1] == ':' &&
                (root[2] == '\\' || root[2] == '/');
            bool share = root.Length >= 2 && root[0] == '\\' && root[1] == '\\';
            return (volume || share) && Canonical(binding.ExecutionId, true);
        }

        private Paths Locate(ExecutionBinding binding)
        {
            if (!ValidStoreBinding(binding)) return null;
            string root = _root.Identity;
            if (root.Length == 2 && root[1] == ':') root += "\\";
            string execution = InventoryFormat.ExecutionKey(binding.ExecutionId);
            string folder = Path.Combine(root, execution, "inventory");
            return new Paths
            {
                Root = root, Folder = folder, Log = Path.Combine(folder, "log"), Head = Path.Combine(folder, "head"),
                Temporary = Path.Combine(folder, "head.tmp"), Payloads = Path.Combine(folder, "payloads"), Series = Path.Combine(folder, "series"),
            };
        }

        private static bool Canonical(string id)
        { return Canonical(id, false); }

        private static bool Canonical(string id, bool asciiAlias)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength || id[0] == '.' || id[id.Length - 1] == '.') return false;
            int dot = id.IndexOf('.');
            int stem = dot < 0 ? id.Length : dot;
            if (stem == 3 && (Stem(id, "con", asciiAlias) || Stem(id, "prn", asciiAlias) ||
                Stem(id, "aux", asciiAlias) || Stem(id, "nul", asciiAlias))) return false;
            if (stem == 4 && (Stem(id, "com", asciiAlias) || Stem(id, "lpt", asciiAlias)) &&
                id[3] >= '0' && id[3] <= '9') return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (asciiAlias && c >= 'A' && c <= 'Z') c = (char)(c - 'A' + 'a');
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            }
            return true;
        }

        private static bool Stem(string id, string prefix, bool asciiAlias)
        {
            for (int i = 0; i < prefix.Length; i++)
            {
                char c = id[i];
                if (asciiAlias && c >= 'A' && c <= 'Z') c = (char)(c - 'A' + 'a');
                if (c != prefix[i]) return false;
            }
            return true;
        }

        private static bool RootIsDirectory(string root)
        {
            try { return (File.GetAttributes(root) & FileAttributes.Directory) == FileAttributes.Directory; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileExW(string existingFileName, string newFileName, int flags);
    }
}
