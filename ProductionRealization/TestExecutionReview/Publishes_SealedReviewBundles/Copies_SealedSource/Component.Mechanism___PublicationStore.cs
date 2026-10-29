// ◆ Holds one Enforces_SingleExecutionWriter write tail across stage, verify and rename, disposing it after the native
//   work joined.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Layout: <publication root>/<execution key>, the key being the ExecutionId by ExecutionBinding's rule
    //   folded to ASCII lower case. A published bundle is that directory holding its staged files and .bundle-index; a
    //   recorded failure is that directory holding only .failure-record. Either is first written, flushed to disk and
    //   read back in a fresh .staging-<key>-<nonce> directory beside it, then appears whole by one directory rename,
    //   which never replaces an existing namespace. The root must already exist as a fully qualified directory; it is
    //   never created. A staging directory is never read as a namespace, and one left by a dead process stays behind.
    // [Constraint] Path budget: the current declared conservative path profile, which assumes no long-path policy (not
    //   a universal Windows limit): every path the store creates is a file path of at most MaxFilePath (259)
    //   characters or a directory path of at most MaxDirectoryPath (247). The longest is a staged file: the root,
    //   StagingOverhead (44: a separator, ".staging-", '-', 32 hex digits, a separator) plus the key, then the relative
    //   path with native separators. A write whose staging would exceed either limit at this root is VerifyFailed
    //   before any native submission. With the longest key (MaxKeyLength 96) and the longest relative path a bundle
    //   stages (ReviewBundleFormat.LongestPath 73), every root of at most 259 - 44 - 96 - 73 = 46 characters fits:
    //   exactly the box's advertised PublicationRootBudget.MaxLength, which these private constants honour. This
    //   per-write refusal is the store's backstop. A root above the advertised budget loses the guarantee for every
    //   legal bundle; individual writes whose calculated staged paths fit are still admitted here.
    // [Constraint] Admission: every native submission is preceded by a check of the original cut, elapsed first, and of
    //   cancellation; once either has ended nothing further is submitted, only removing this call's own staging
    //   directory still runs (A32 storage: an admitted call may return late, synchronously). The write tail is held
    //   from before the first native write until after the last native call of the operation returned.
    // [Constraint] Limit: Published and FailureRecorded rest on the files' FlushFileBuffers, their read-back and the
    //   rename's success; the rename's own metadata durability is NTFS journaling, not a directory flush.
    internal sealed partial class PublicationStore : IPublicationStore
    {
        private const string IndexName = ".bundle-index";
        private const string FailureName = ".failure-record";
        private const string StagingPrefix = ".staging-";
        private const string IndexHeader = "mega-bundle-index/1";
        private const int MaxPathLength = 240;
        internal const int MaxFilePath = 259;
        internal const int MaxDirectoryPath = 247;
        internal const int StagingOverhead = 1 + 9 + 1 + 32 + 1;
        internal const int MaxKeyLength = 96;
        private const int MaxSegmentLength = 100;
        private const int MaxMetadataBytes = 16 * 1024 * 1024;
        private const int MaxReadBytes = 16 * 1024 * 1024;
        private const int ChunkBytes = 81920;

        private readonly string _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;
        private readonly PublicationReadAdmissionLimits _readAdmission;
        private readonly int _maxActivePublications;
        private readonly long _maxPublicationResidentBytes;
        private readonly long _maxTotalPublicationResidentBytes;

        internal PublicationStore(string publicationRoot, IExecutionWriteTail writeTail, TimeProvider time,
            PublicationReadAdmissionLimits readAdmission, int maxActivePublications,
            long maxPublicationResidentBytes, long maxTotalPublicationResidentBytes)
        {
            _root = publicationRoot;
            _writeTail = writeTail;
            _time = time;
            _readAdmission = readAdmission; _maxActivePublications = maxActivePublications;
            _maxPublicationResidentBytes = maxPublicationResidentBytes;
            _maxTotalPublicationResidentBytes = maxTotalPublicationResidentBytes;
        }

        public PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!QualifiedRoot(_root)) return Outcome(PublishOutcomeStatus.Unavailable);
            string key = Key(executionId);
            ImmutableArray<Entry> entries = Stageable(files);
            if (key == null || !Grants(grant, key) || entries.IsDefault) return Outcome(PublishOutcomeStatus.VerifyFailed);
            var paths = new string[entries.Length + 1];
            for (int i = 0; i < entries.Length; i++) paths[i] = entries[i].Path;
            paths[entries.Length] = IndexName;
            if (!WithinPathBudget(key, paths)) return Outcome(PublishOutcomeStatus.VerifyFailed);
            byte[] index = IndexOf(entries);
            Pending[] pending = new Pending[entries.Length + 1];
            for (int i = 0; i < entries.Length; i++) pending[i] = new Pending(entries[i].Path, entries[i].Bytes, entries[i].Sha256);
            pending[entries.Length] = new Pending(IndexName, ImmutableArray.Create(index), Sha256Of(index));
            string space = Path.Combine(_root, key);
            return Admitted(grant, cut, cancellation, () => Commit(key, pending, existing => Published(space, existing, entries, cut, cancellation), PublishOutcomeStatus.Published, Files(entries), cut, cancellation));
        }

        public PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!QualifiedRoot(_root)) return Outcome(PublishOutcomeStatus.Unavailable);
            string key = Key(executionId);
            if (key == null || !Grants(grant, key) || failureRecord == null || failureRecord.Length == 0 || failureRecord.Length > MaxMetadataBytes) return Outcome(PublishOutcomeStatus.VerifyFailed);
            if (!WithinPathBudget(key, new[] { FailureName })) return Outcome(PublishOutcomeStatus.VerifyFailed);
            ImmutableArray<byte> record = ImmutableArray.Create(failureRecord);
            Pending[] pending = { new Pending(FailureName, record, Sha256Of(record)) };
            string space = Path.Combine(_root, key);
            return Admitted(grant, cut, cancellation, () => Commit(key, pending, existing => Recorded(space, existing, record, cut, cancellation), PublishOutcomeStatus.FailureRecorded, ImmutableArray<PublishedFile>.Empty, cut, cancellation));
        }

        public PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation)
        {
            string key = Key(executionId);
            if (!QualifiedRoot(_root) || key == null) return ReadAnswer(PublishedReadStatus.Unavailable);
            PublishedReadStatus? ended = ReadEnded(cut, cancellation);
            if (ended != null) return ReadAnswer(ended.Value);
            string space = Path.Combine(_root, key);
            Existing existing = Inspect(space, cut, cancellation);
            switch (existing.Kind)
            {
                case ExistingKind.Absent: return ReadAnswer(PublishedReadStatus.Absent);
                case ExistingKind.Failure: return new PublishedRead(PublishedReadStatus.Failed, ImmutableArray<PublishedFile>.Empty, null, existing.FailureRecord);
                case ExistingKind.Other: return ReadAnswer(PublishedReadStatus.Incomplete);
                case ExistingKind.Bundle: break;
                default: return ReadAnswer(Ended(cut, cancellation) == PublishOutcomeStatus.Expired ? PublishedReadStatus.Expired : PublishedReadStatus.Unavailable);
            }
            byte[] foundation = null;
            for (int i = 0; i < existing.Index.Length; i++)
            {
                Entry entry = existing.Index[i];
                byte[] kept = null;
                string file = Path.Combine(space, Native(entry.Path));
                Check check = i == 0 ? CheckFile(file, entry.Length, entry.Sha256, true, out kept, cut, cancellation) : CheckLength(file, entry.Length, cut, cancellation);
                if (check == Check.Mismatch) return ReadAnswer(PublishedReadStatus.Incomplete);
                if (check == Check.Ended) return ReadAnswer(ReadEnded(cut, cancellation) ?? PublishedReadStatus.Unavailable);
                if (check != Check.Match) return ReadAnswer(PublishedReadStatus.Unavailable);
                if (i == 0) foundation = kept;
            }
            return new PublishedRead(PublishedReadStatus.Found, Files(existing.Index), foundation, null);
        }

        public byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            string key = Key(executionId);
            if (!QualifiedRoot(_root) || key == null || !UsablePath(relativePath) || offset < 0 || maxBytes < 0) return null;
            string space = Path.Combine(_root, key);
            try
            {
                if (Ended(cut, cancellation) != null || !PlainDirectory(space)) return null;
                if (Ended(cut, cancellation) != null || !File.Exists(Path.Combine(space, IndexName))) return null;
                if (Ended(cut, cancellation) != null) return null;
                using (var stream = new FileStream(Path.Combine(space, Native(relativePath)), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    long length = stream.Length;
                    if (offset >= length) return new byte[0];
                    long wanted = Math.Min(Math.Min(maxBytes, MaxReadBytes), length - offset);
                    var bytes = new byte[wanted];
                    stream.Position = offset;
                    int filled = 0;
                    while (filled < bytes.Length)
                    {
                        if (Ended(cut, cancellation) != null) return null;
                        int read = stream.Read(bytes, filled, Math.Min(ChunkBytes, bytes.Length - filled));
                        if (read == 0) return null;
                        filled += read;
                    }
                    return bytes;
                }
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // [Constraint] Elapsed first, then withdrawal, then the write tail: Stale for a grant the authority no longer
        //   holds current, Closed once release closed admission. A withdrawn call answers Unavailable having
        //   established nothing; its caller tells withdrawal from its own token.
        private PublishOutcome Admitted(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation, Func<PublishOutcome> work)
        {
            PublishOutcomeStatus? ended = Ended(cut, cancellation);
            if (ended != null) return Outcome(ended.Value);
            IWriteTail tail;
            BeginTailStatus begun = _writeTail.BeginTail(new BeginTailRequest(grant), out tail);
            if (begun == BeginTailStatus.Stale) return Outcome(PublishOutcomeStatus.Stale);
            if (begun != BeginTailStatus.Admitted || tail == null) return Outcome(PublishOutcomeStatus.Closed);
            try
            {
                return work();
            }
            finally
            {
                tail.Dispose();
            }
        }

        // [Constraint] An existing namespace is interpreted, never replaced: settle answers its status, or null when
        //   the namespace is absent and staging may proceed. A rename refused because the namespace appeared meanwhile
        //   is settled the same way. A rename whose staging directory is gone afterwards without an observed success is
        //   EndedUnestablished.
        private PublishOutcome Commit(string key, Pending[] pending, Func<Existing, PublishOutcome> settle, PublishOutcomeStatus done, ImmutableArray<PublishedFile> files, MonotonicCut cut, CancellationToken cancellation)
        {
            string space = Path.Combine(_root, key);
            PublishOutcome settled = Settle(space, settle, cut, cancellation);
            if (settled != null) return settled;
            string staging = Path.Combine(_root, StagingPrefix + key + "-" + Guid.NewGuid().ToString("N"));
            PublishOutcomeStatus? failed = Stage(staging, pending, cut, cancellation);
            if (failed != null)
            {
                RemoveOwn(staging);
                return Outcome(failed.Value);
            }
            PublishOutcomeStatus? ended = Ended(cut, cancellation);
            if (ended != null)
            {
                RemoveOwn(staging);
                return Outcome(ended.Value);
            }
            try
            {
                Directory.Move(staging, space);
                return new PublishOutcome(done, files);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                if (!StagingStillThere(staging)) return Outcome(PublishOutcomeStatus.EndedUnestablished);
                RemoveOwn(staging);
            }
            settled = Settle(space, settle, cut, cancellation);
            return settled ?? Outcome(PublishOutcomeStatus.Unavailable);
        }

        private PublishOutcome Settle(string space, Func<Existing, PublishOutcome> settle, MonotonicCut cut, CancellationToken cancellation)
        {
            Existing existing = Inspect(space, cut, cancellation);
            switch (existing.Kind)
            {
                case ExistingKind.Absent: return null;
                case ExistingKind.Bundle:
                case ExistingKind.Failure: return settle(existing);
                case ExistingKind.Ended: return Outcome(Ended(cut, cancellation) ?? PublishOutcomeStatus.Unavailable);
                default: return Outcome(PublishOutcomeStatus.Unavailable);
            }
        }

        // [Constraint] AlreadyPublished only for a bundle whose index equals this one exactly (paths, lengths, digests,
        //   order) and whose every file then re-reads whole with its recorded length and digest; another bundle, or
        //   one with a file missing or changed, is VerifyFailed, a recorded failure FailureRecorded; nothing is
        //   written.
        private PublishOutcome Published(string space, Existing existing, ImmutableArray<Entry> entries, MonotonicCut cut, CancellationToken cancellation)
        {
            if (existing.Kind == ExistingKind.Failure) return Outcome(PublishOutcomeStatus.FailureRecorded);
            if (!SameIndex(existing.Index, entries)) return Outcome(PublishOutcomeStatus.VerifyFailed);
            return Whole(space, existing.Index, cut, cancellation) ?? new PublishOutcome(PublishOutcomeStatus.AlreadyPublished, Files(existing.Index));
        }

        // [Constraint] an equal recorded failure is FailureRecorded (the retry's Existing); a different one is
        //   VerifyFailed and stays as recorded; a published bundle, verified whole as for AlreadyPublished, is
        //   AlreadyPublished (VerifyFailed when a file is missing or changed) and is never overwritten.
        private PublishOutcome Recorded(string space, Existing existing, ImmutableArray<byte> record, MonotonicCut cut, CancellationToken cancellation)
        {
            if (existing.Kind == ExistingKind.Bundle) return Whole(space, existing.Index, cut, cancellation) ?? new PublishOutcome(PublishOutcomeStatus.AlreadyPublished, Files(existing.Index));
            return Outcome(SameBytes(existing.FailureRecord, record) ? PublishOutcomeStatus.FailureRecorded : PublishOutcomeStatus.VerifyFailed);
        }

        // [Constraint] every file of an existing bundle re-read whole, each check admitted first: null when all match
        //   their recorded length and digest; VerifyFailed for one missing or changed; Expired or Unavailable when a
        //   check ended or could not read.
        private PublishOutcome Whole(string space, ImmutableArray<Entry> index, MonotonicCut cut, CancellationToken cancellation)
        {
            foreach (Entry entry in index)
            {
                byte[] kept;
                Check check = CheckFile(Path.Combine(space, Native(entry.Path)), entry.Length, entry.Sha256, false, out kept, cut, cancellation);
                if (check == Check.Match) continue;
                if (check == Check.Mismatch) return Outcome(PublishOutcomeStatus.VerifyFailed);
                if (check == Check.Ended) return Outcome(Ended(cut, cancellation) ?? PublishOutcomeStatus.Unavailable);
                return Outcome(PublishOutcomeStatus.Unavailable);
            }
            return null;
        }

        // [Constraint] Native steps, each admitted first: the root query (absent is Unavailable), the staging
        //   directory, then per file its parent directory, a create-new open, each bounded chunk's write (copied from
        //   the file's immutable bytes into one chunk buffer) and FlushFileBuffers; then every file is read back whole
        //   and compared with its expected length and digest. Null when every file verified.
        private PublishOutcomeStatus? Stage(string staging, Pending[] pending, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                PublishOutcomeStatus? ended = Ended(cut, cancellation);
                if (ended != null) return ended;
                if (!PlainDirectory(_root)) return PublishOutcomeStatus.Unavailable;
                if ((ended = Ended(cut, cancellation)) != null) return ended;
                Directory.CreateDirectory(staging);
                var chunk = new byte[ChunkBytes];
                foreach (Pending file in pending)
                {
                    string full = Path.Combine(staging, Native(file.Path));
                    string parent = Path.GetDirectoryName(full);
                    if (!string.Equals(parent, staging, StringComparison.Ordinal))
                    {
                        if ((ended = Ended(cut, cancellation)) != null) return ended;
                        Directory.CreateDirectory(parent);
                    }
                    if ((ended = Ended(cut, cancellation)) != null) return ended;
                    using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        for (int offset = 0; offset < file.Bytes.Length; offset += chunk.Length)
                        {
                            int count = Math.Min(chunk.Length, file.Bytes.Length - offset);
                            file.Bytes.CopyTo(offset, chunk, 0, count);
                            if ((ended = Ended(cut, cancellation)) != null) return ended;
                            stream.Write(chunk, 0, count);
                        }
                        if ((ended = Ended(cut, cancellation)) != null) return ended;
                        stream.Flush(true);
                    }
                }
                foreach (Pending file in pending)
                {
                    byte[] kept;
                    Check check = CheckFile(Path.Combine(staging, Native(file.Path)), file.Bytes.Length, file.Sha256, false, out kept, cut, cancellation);
                    if (check == Check.Ended) return Ended(cut, cancellation) ?? PublishOutcomeStatus.Unavailable;
                    if (check == Check.Mismatch) return PublishOutcomeStatus.VerifyFailed;
                    if (check != Check.Match) return PublishOutcomeStatus.Unavailable;
                }
                return null;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return PublishOutcomeStatus.Unavailable;
            }
        }

        // [Constraint] Native steps, each admitted first: the namespace query (not found beneath a present root is
        //   Absent; a reparse point or a non-directory is Other, never followed), then the index (parsed exactly; a
        //   malformed one is Other), else the failure record. A failed query is Unreadable, never Absent.
        private Existing Inspect(string space, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                if (Ended(cut, cancellation) != null) return Existing.Of(ExistingKind.Ended);
                FileAttributes attributes;
                try
                {
                    attributes = File.GetAttributes(space);
                }
                catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
                {
                    if (Ended(cut, cancellation) != null) return Existing.Of(ExistingKind.Ended);
                    return Existing.Of(PlainDirectory(_root) ? ExistingKind.Absent : ExistingKind.Unreadable);
                }
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0) return Existing.Of(ExistingKind.Other);
                byte[] index;
                Check read = ReadSmall(Path.Combine(space, IndexName), out index, cut, cancellation);
                if (read == Check.Match)
                {
                    ImmutableArray<Entry> entries = ParseIndex(index);
                    return entries.IsDefault ? Existing.Of(ExistingKind.Other) : new Existing(ExistingKind.Bundle, entries, null);
                }
                if (read != Check.Mismatch) return Existing.Of(read == Check.Ended ? ExistingKind.Ended : ExistingKind.Unreadable);
                byte[] record;
                read = ReadSmall(Path.Combine(space, FailureName), out record, cut, cancellation);
                if (read == Check.Match) return new Existing(ExistingKind.Failure, default(ImmutableArray<Entry>), record);
                if (read == Check.Mismatch) return Existing.Of(ExistingKind.Other);
                return Existing.Of(read == Check.Ended ? ExistingKind.Ended : ExistingKind.Unreadable);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return Existing.Of(ExistingKind.Unreadable);
            }
        }

        // [Constraint] Match with the whole bounded content; Mismatch only when the file is established not found
        //   (or over the bound); Unreadable for any other failure.
        private Check ReadSmall(string file, out byte[] bytes, MonotonicCut cut, CancellationToken cancellation)
        {
            bytes = null;
            if (Ended(cut, cancellation) != null) return Check.Ended;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    long length = stream.Length;
                    if (length > MaxMetadataBytes) return Check.Mismatch;
                    var content = new byte[length];
                    int filled = 0;
                    while (filled < content.Length)
                    {
                        if (Ended(cut, cancellation) != null) return Check.Ended;
                        int read = stream.Read(content, filled, Math.Min(ChunkBytes, content.Length - filled));
                        if (read == 0) return Check.Unreadable;
                        filled += read;
                    }
                    bytes = content;
                    return Check.Match;
                }
            }
            catch (FileNotFoundException)
            {
                return Check.Mismatch;
            }
        }

        // [Constraint] reads the whole file in admitted chunks: Match only for exactly the expected length and SHA-256;
        //   a file established not found, or of another length or digest, is Mismatch; any other failure Unreadable.
        private Check CheckFile(string file, long length, string sha256, bool keep, out byte[] kept, MonotonicCut cut, CancellationToken cancellation)
        {
            kept = null;
            if (Ended(cut, cancellation) != null) return Check.Ended;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var sha = new SHA256Managed())
                {
                    if (stream.Length != length) return Check.Mismatch;
                    if (keep && length > int.MaxValue) return Check.Unreadable;
                    byte[] whole = keep ? new byte[length] : null;
                    var chunk = new byte[ChunkBytes];
                    long total = 0;
                    while (true)
                    {
                        if (Ended(cut, cancellation) != null) return Check.Ended;
                        int read = stream.Read(chunk, 0, chunk.Length);
                        if (read == 0) break;
                        if (total + read > length) return Check.Mismatch;
                        if (whole != null) Buffer.BlockCopy(chunk, 0, whole, (int)total, read);
                        sha.TransformBlock(chunk, 0, read, null, 0);
                        total += read;
                    }
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    if (total != length || !string.Equals(Hex(sha.Hash), sha256, StringComparison.Ordinal)) return Check.Mismatch;
                    kept = whole;
                    return Check.Match;
                }
            }
            catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
            {
                return Check.Mismatch;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return Check.Unreadable;
            }
        }

        // [Constraint] Match for a file of exactly the recorded length; Mismatch when it is established not found or
        //   of another length; any other failure Unreadable. Its content is not read.
        private Check CheckLength(string file, long length, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Ended(cut, cancellation) != null) return Check.Ended;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    return stream.Length == length ? Check.Match : Check.Mismatch;
                }
            }
            catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
            {
                return Check.Mismatch;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return Check.Unreadable;
            }
        }

        // [Constraint] owned cleanup, run also after the cut; a failure leaves the staging directory behind, which no
        //   read ever takes for a namespace.
        private static void RemoveOwn(string staging)
        {
            try
            {
                Directory.Delete(staging, true);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
            }
        }

        private static bool StagingStillThere(string staging)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(staging);
                return (attributes & FileAttributes.Directory) != 0;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private PublishOutcomeStatus? Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.None) return null;
            return end == CutEnd.Expired ? PublishOutcomeStatus.Expired : PublishOutcomeStatus.Unavailable;
        }

        private PublishedReadStatus? ReadEnded(MonotonicCut cut, CancellationToken cancellation)
        {
            PublishOutcomeStatus? end = Ended(cut, cancellation);
            if (end == null) return null;
            return end == PublishOutcomeStatus.Expired ? PublishedReadStatus.Expired : PublishedReadStatus.Unavailable;
        }

        private static bool Grants(WriterGrant grant, string key)
        {
            return grant != null && grant.Binding != null && string.Equals(Key(grant.Binding.ExecutionId), key, StringComparison.Ordinal);
        }

        // [Constraint] staged files are verified against their own expectation before any native call: a usable unique
        //   relative path (ASCII-case-insensitively unique), bytes of exactly ExpectedLength and lowercase-hex
        //   ExpectedSha256, hashed in bounded chunks. The bytes are kept as given, never copied. Default when any is
        //   not.
        private static ImmutableArray<Entry> Stageable(ImmutableArray<StagedFile> files)
        {
            if (files.IsDefault || files.Length == 0) return default(ImmutableArray<Entry>);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var entries = new Entry[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                StagedFile file = files[i];
                if (file == null || file.Bytes.IsDefault || !UsablePath(file.RelativePath) || !seen.Add(file.RelativePath.ToLowerInvariant())) return default(ImmutableArray<Entry>);
                if (file.ExpectedLength != file.Bytes.Length || !string.Equals(Sha256Of(file.Bytes), file.ExpectedSha256, StringComparison.Ordinal)) return default(ImmutableArray<Entry>);
                entries[i] = new Entry(file.RelativePath, file.Bytes.Length, file.ExpectedSha256, file.Bytes);
            }
            return ImmutableArray.Create(entries);
        }

        // [Constraint] '/'-separated segments of 1 to 100 ASCII letters, digits, '-', '_' or '.', none starting with
        //   '.' (so no "..", and none collides with the store's own dot names), at most 240 characters in all.
        private static bool UsablePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length > MaxPathLength) return false;
            int segment = 0;
            for (int i = 0; i < path.Length; i++)
            {
                char c = path[i];
                if (c == '/')
                {
                    if (segment == 0) return false;
                    segment = 0;
                    continue;
                }
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
                if (segment == 0 && c == '.') return false;
                segment++;
                if (segment > MaxSegmentLength) return false;
            }
            return segment > 0;
        }

        private static string Native(string relativePath)
        {
            return relativePath.Replace('/', Path.DirectorySeparatorChar);
        }

        // [Constraint] the Path budget for one staging at this root: every staged file and each file's directory within
        //   their limits. Every write stages at least one file directly in the staging directory, so the staging
        //   directory itself is one of those directories. The nonce is always 32 hex digits, so the check needs no
        //   native call.
        private bool WithinPathBudget(string key, string[] relativePaths)
        {
            string staging = Path.Combine(_root, StagingPrefix + key + "-" + new string('0', 32));
            foreach (string relativePath in relativePaths)
            {
                string full = Path.Combine(staging, Native(relativePath));
                if (full.Length > MaxFilePath || full.LastIndexOf(Path.DirectorySeparatorChar) > MaxDirectoryPath) return false;
            }
            return true;
        }

        // [Constraint] ExecutionBinding's rule: 1 to 96 ASCII letters, digits, '-', '_' or '.', neither starting nor
        //   ending with '.', no reserved device name before the first '.'; null otherwise.
        private static string Key(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxKeyLength || id[0] == '.' || id[id.Length - 1] == '.') return null;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return null;
            }
            string folded = id.ToLowerInvariant();
            int dot = folded.IndexOf('.');
            string stem = dot < 0 ? folded : folded.Substring(0, dot);
            if (stem == "con" || stem == "prn" || stem == "aux" || stem == "nul") return null;
            if (stem.Length == 4 && (stem.StartsWith("com", StringComparison.Ordinal) || stem.StartsWith("lpt", StringComparison.Ordinal)) && stem[3] >= '0' && stem[3] <= '9') return null;
            return folded;
        }

        private static bool QualifiedRoot(string root)
        {
            if (string.IsNullOrEmpty(root) || root.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
            return root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/') && (root[0] >= 'A' && root[0] <= 'Z' || root[0] >= 'a' && root[0] <= 'z');
        }

        private static bool PlainDirectory(string directory)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(directory);
                return (attributes & FileAttributes.Directory) != 0 && (attributes & FileAttributes.ReparsePoint) == 0;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // [Constraint] the index format: ASCII lines ending in '\n': the header, then per staged file in staged order
        //   "<sha256> <length> <path>", then "end <count>". Parsing accepts exactly that and nothing else.
        private static byte[] IndexOf(ImmutableArray<Entry> entries)
        {
            var text = new StringBuilder();
            text.Append(IndexHeader).Append('\n');
            foreach (Entry entry in entries)
                text.Append(entry.Sha256).Append(' ').Append(entry.Length.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(entry.Path).Append('\n');
            text.Append("end ").Append(entries.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return Encoding.ASCII.GetBytes(text.ToString());
        }

        private static ImmutableArray<Entry> ParseIndex(byte[] index)
        {
            for (int i = 0; i < index.Length; i++)
                if (index[i] > 0x7F) return default(ImmutableArray<Entry>);
            string text = Encoding.ASCII.GetString(index);
            if (text.Length == 0 || text[text.Length - 1] != '\n') return default(ImmutableArray<Entry>);
            string[] lines = text.Substring(0, text.Length - 1).Split('\n');
            if (lines.Length < 3 || lines[0] != IndexHeader) return default(ImmutableArray<Entry>);
            int count = lines.Length - 2;
            if (lines[lines.Length - 1] != "end " + count.ToString(CultureInfo.InvariantCulture)) return default(ImmutableArray<Entry>);
            var entries = new Entry[count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string[] parts = lines[i + 1].Split(' ');
                long length;
                if (parts.Length != 3 || !LowerHex(parts[0]) || !Decimal(parts[1]) || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out length)) return default(ImmutableArray<Entry>);
                if (!UsablePath(parts[2]) || !seen.Add(parts[2].ToLowerInvariant())) return default(ImmutableArray<Entry>);
                entries[i] = new Entry(parts[2], length, parts[0], default(ImmutableArray<byte>));
            }
            return ImmutableArray.Create(entries);
        }

        private static bool Decimal(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 19 || text.Length > 1 && text[0] == '0') return false;
            for (int i = 0; i < text.Length; i++)
                if (text[i] < '0' || text[i] > '9') return false;
            return true;
        }

        private static bool LowerHex(string text)
        {
            if (text == null || text.Length != 64) return false;
            for (int i = 0; i < text.Length; i++)
                if (!(text[i] >= '0' && text[i] <= '9' || text[i] >= 'a' && text[i] <= 'f')) return false;
            return true;
        }

        private static bool SameIndex(ImmutableArray<Entry> a, ImmutableArray<Entry> b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i].Path != b[i].Path || a[i].Length != b[i].Length || a[i].Sha256 != b[i].Sha256) return false;
            return true;
        }

        private static bool SameBytes(byte[] a, ImmutableArray<byte> b)
        {
            if (a == null || b.IsDefault || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static string Sha256Of(byte[] bytes)
        {
            using (var sha = new SHA256Managed())
            {
                return Hex(sha.ComputeHash(bytes));
            }
        }

        private static string Sha256Of(ImmutableArray<byte> bytes)
        {
            using (var sha = new SHA256Managed())
            {
                var chunk = new byte[ChunkBytes];
                for (int offset = 0; offset < bytes.Length; offset += chunk.Length)
                {
                    int count = Math.Min(chunk.Length, bytes.Length - offset);
                    bytes.CopyTo(offset, chunk, 0, count);
                    sha.TransformBlock(chunk, 0, count, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Hex(sha.Hash);
            }
        }

        private static string Hex(byte[] hash)
        {
            const string Digits = "0123456789abcdef";
            var hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        private static ImmutableArray<PublishedFile> Files(ImmutableArray<Entry> entries)
        {
            var files = new PublishedFile[entries.Length];
            for (int i = 0; i < files.Length; i++) files[i] = new PublishedFile(entries[i].Path, entries[i].Length, entries[i].Sha256);
            return ImmutableArray.Create(files);
        }

        private static PublishOutcome Outcome(PublishOutcomeStatus status)
        {
            return new PublishOutcome(status, ImmutableArray<PublishedFile>.Empty);
        }

        private static PublishedRead ReadAnswer(PublishedReadStatus status)
        {
            return new PublishedRead(status, ImmutableArray<PublishedFile>.Empty, null, null);
        }

        private enum Check { Match, Mismatch, Unreadable, Ended }

        private enum ExistingKind { Absent, Bundle, Failure, Other, Unreadable, Ended }

        private sealed class Existing
        {
            internal Existing(ExistingKind kind, ImmutableArray<Entry> index, byte[] failureRecord) { Kind = kind; Index = index; FailureRecord = failureRecord; }
            internal ExistingKind Kind { get; }
            internal ImmutableArray<Entry> Index { get; }
            internal byte[] FailureRecord { get; }

            internal static Existing Of(ExistingKind kind)
            {
                return new Existing(kind, default(ImmutableArray<Entry>), null);
            }
        }

        private sealed class Entry
        {
            internal Entry(string path, long length, string sha256, ImmutableArray<byte> bytes) { Path = path; Length = length; Sha256 = sha256; Bytes = bytes; }
            internal string Path { get; }
            internal long Length { get; }
            internal string Sha256 { get; }
            internal ImmutableArray<byte> Bytes { get; }
        }

        private sealed class Pending
        {
            internal Pending(string path, ImmutableArray<byte> bytes, string sha256) { Path = path; Bytes = bytes; Sha256 = sha256; }
            internal string Path { get; }
            internal ImmutableArray<byte> Bytes { get; }
            internal string Sha256 { get; }
        }
    }
}
