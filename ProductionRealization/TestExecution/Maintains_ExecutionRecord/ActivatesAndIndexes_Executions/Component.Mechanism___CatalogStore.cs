// ◆ Index entry files; holds a tail across one append operation.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] one file per accepted binding under the root's catalog folder, named by its key. An append writes
    //   and flushes a sibling temporary file and renames it into place without replacing, so an entry once present is
    //   never rewritten: an equal entry is Existing, a valid different one Conflict, an unreadable or invalid one
    //   Unavailable. Listing considers only entry names, so a crash-left temporary file is neither listed nor damage;
    //   it is overwritten by the next append of that key.
    // [Constraint] Append answers Closed for a refused write tail, Stale or Closed alike: either way this grant may not
    //   write. A binding unlike the grant's, outside this root or with an unsafe key submits nothing (Unavailable).
    internal sealed class CatalogStore : ICatalogStore
    {
        private const string EntrySuffix = ".entry";
        private const string CatalogFolder = ".catalog";
        private const int MoveWriteThrough = 0x8;
        private const int MaxKeyLength = 96;

        private readonly StorageRoot _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;
        private readonly int _windowItems;

        internal CatalogStore(StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time, int catalogWindowItems)
        {
            if (catalogWindowItems <= 0) throw new ArgumentOutOfRangeException(nameof(catalogWindowItems));
            _root = root; _writeTail = writeTail; _time = time; _windowItems = catalogWindowItems;
        }

        // [Constraint] never infers absence from an error: IndexAbsent only when the root is observed to be a directory
        //   and listing the catalog folder reports that folder missing; a missing or unreachable root, or any other
        //   fault, is Unavailable. Entries stop the page when the next one would exceed the remaining byte budget, so a
        //   listing reads at most maxBytes of entry bytes; an entry over MaxEntryBytes is reported Oversize unread.
        //   Every outcome is classified after the native work returned: a lapsed cut answers Expired, faults included.
        // [Constraint] retain only the K+1 smallest eligible keys, K=min(requested items, configured owner window).
        //   Finish the name scan before reporting its ordinal window; the extra key prevents a false ReachedEnd.
        //   This bounds retained names, not total directory membership or the time a complete name scan needs.
        // [Constraint] K includes the original-user-path Current strings under the qualified Windows basename260
        //   representation, never a 260-character full path. BCL-private normalized/expanded managed paths,
        //   StringBuffer native storage and shared caches are explicit platform/process premises outside K;
        //   the admitted owned graph is not a CLR/OS heap certificate.
        public CatalogRead Read(StorageRoot root, string afterKey, int maxItems, long maxBytes, long maxOwnedBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before == CutEnd.Expired) return Listing(CatalogListingStatus.Expired);
            if (before == CutEnd.Withdrawn) return Listing(CatalogListingStatus.Unavailable);
            int windowItems = Math.Min(maxItems, _windowItems);
            long? required = root == null || root.Identity == null ? (long?)null : CatalogReadMemory.Store(root.Identity.Length, windowItems, maxBytes);
            if (!required.HasValue || required.Value > maxOwnedBytes) return After(cut, cancellation, Listing(CatalogListingStatus.Unavailable));
            string rootPath = RootPath(root);
            if (rootPath == null || maxItems <= 0 || maxBytes <= 0) return Listing(CatalogListingStatus.Unavailable);
            string folder = Path.Combine(rootPath, CatalogFolder);
            var keys = new List<string>(windowItems + 1);
            try
            {
                using (IEnumerator<string> files = Directory.EnumerateFiles(folder, "*" + EntrySuffix).GetEnumerator())
                {
                    while (true)
                    {
                        CutEnd end = End(cut, cancellation);
                        if (end != CutEnd.None) return Listing(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable);
                        bool present = files.MoveNext();
                        end = End(cut, cancellation);
                        if (end != CutEnd.None) return Listing(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable);
                        if (!present) break;
                        string name = Path.GetFileName(files.Current);
                        if (!name.EndsWith(EntrySuffix, StringComparison.Ordinal)) continue;
                        string key = name.Substring(0, name.Length - EntrySuffix.Length);
                        if (afterKey != null && string.CompareOrdinal(key, afterKey) <= 0) continue;
                        int position = keys.BinarySearch(key, StringComparer.Ordinal);
                        if (position >= 0) continue;
                        position = ~position;
                        if (position >= keys.Count && keys.Count > windowItems) continue;
                        if (keys.Count > windowItems) keys.RemoveAt(keys.Count - 1);
                        keys.Insert(position, key);
                    }
                }
            }
            catch (DirectoryNotFoundException)
            {
                return After(cut, cancellation, Listing(RootIsDirectory(rootPath) ? CatalogListingStatus.IndexAbsent : CatalogListingStatus.Unavailable));
            }
            catch (IOException) { return After(cut, cancellation, Listing(CatalogListingStatus.Unavailable)); }
            catch (UnauthorizedAccessException) { return After(cut, cancellation, Listing(CatalogListingStatus.Unavailable)); }
            var observed = new List<CatalogEntryObservation>(windowItems);
            long budget = maxBytes;
            int index = 0;
            for (; index < keys.Count && observed.Count < windowItems; index++)
            {
                CutEnd end = End(cut, cancellation);
                if (end != CutEnd.None) return Listing(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable);
                string path = Path.Combine(folder, keys[index] + EntrySuffix);
                long length;
                try { length = new FileInfo(path).Length; }
                catch (IOException) { observed.Add(new CatalogEntryObservation(keys[index], CatalogEntryOutcome.Unreadable, null)); continue; }
                catch (UnauthorizedAccessException) { observed.Add(new CatalogEntryObservation(keys[index], CatalogEntryOutcome.Unreadable, null)); continue; }
                end = End(cut, cancellation);
                if (end != CutEnd.None) return Listing(end == CutEnd.Expired ? CatalogListingStatus.Expired : CatalogListingStatus.Unavailable);
                if (length > CatalogEntryFormat.MaxEntryBytes) { observed.Add(new CatalogEntryObservation(keys[index], CatalogEntryOutcome.Oversize, null)); continue; }
                if (length > budget) break;
                bool exceedsBudget;
                long admittedBytes;
                byte[] bytes = ReadEntry(path, budget, out exceedsBudget, out admittedBytes);
                if (exceedsBudget) break;
                observed.Add(bytes == null ? new CatalogEntryObservation(keys[index], CatalogEntryOutcome.Unreadable, null) : new CatalogEntryObservation(keys[index], CatalogEntryOutcome.Read, bytes));
                budget -= Math.Max(length, admittedBytes);
            }
            return After(cut, cancellation, new CatalogRead(CatalogListingStatus.Listed, ImmutableArray.Create(observed.ToArray()), index >= keys.Count));
        }

        // [Constraint] an entry is written only below a root observed to be a directory (a missing root is never
        //   created) and only within MaxEntryBytes, so a stored entry above that bound is corrupt.
        public CatalogWrite Append(WriterGrant grant, CatalogItem item, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before == CutEnd.Expired) return new CatalogWrite(CatalogWriteStatus.Expired);
            if (before == CutEnd.Withdrawn) return new CatalogWrite(CatalogWriteStatus.Unavailable);
            if (grant == null || item == null || item.Binding == null || !SameBinding(grant.Binding, item.Binding)) return new CatalogWrite(CatalogWriteStatus.Unavailable);
            string rootPath = RootPath(item.Binding.Root);
            string key = CatalogEntryFormat.KeyOf(item.Binding);
            if (rootPath == null || !PlainSegment(key)) return new CatalogWrite(CatalogWriteStatus.Unavailable);
            byte[] content = CatalogEntryFormat.Encode(item);
            if (content.Length > CatalogEntryFormat.MaxEntryBytes) return new CatalogWrite(CatalogWriteStatus.Unavailable);
            IWriteTail tail;
            if (_writeTail.BeginTail(new BeginTailRequest(grant), out tail) != BeginTailStatus.Admitted) return new CatalogWrite(CatalogWriteStatus.Closed);
            try
            {
                return new CatalogWrite(AppendFile(rootPath, item.Binding.Root, key, content));
            }
            finally
            {
                // [Constraint] AppendFile returns only after its native calls returned.
                tail.Dispose();
            }
        }

        private static CatalogWriteStatus AppendFile(string rootPath, StorageRoot root, string key, byte[] content)
        {
            if (!RootIsDirectory(rootPath)) return CatalogWriteStatus.Unavailable;
            string folder = Path.Combine(rootPath, CatalogFolder);
            string path = Path.Combine(folder, key + EntrySuffix);
            try { Directory.CreateDirectory(folder); }
            catch (IOException) { return CatalogWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return CatalogWriteStatus.Unavailable; }
            CatalogWriteStatus present = Compare(path, root, key, content);
            if (present != CatalogWriteStatus.Committed) return present;
            string temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(content, 0, content.Length);
                    stream.Flush(true);
                }
            }
            catch (IOException) { TryDelete(temporary); return CatalogWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { TryDelete(temporary); return CatalogWriteStatus.Unavailable; }
            if (MoveFileExW(temporary, path, MoveWriteThrough)) return CatalogWriteStatus.Committed;
            if (File.Exists(temporary))
            {
                TryDelete(temporary);
                // [Constraint] a rename refused because an entry appeared meanwhile is judged by that entry.
                CatalogWriteStatus raced = Compare(path, root, key, content);
                return raced == CatalogWriteStatus.Committed ? CatalogWriteStatus.Unavailable : raced;
            }
            return CatalogWriteStatus.EndedUnestablished;
        }

        // [Constraint] Committed here means the entry file is observed absent (its open reports file not found);
        //   Existing equal bytes or the same fact under another spelling of the id; Conflict a valid entry of this key
        //   with different content; an entry that cannot be read, or does not decode as a valid entry of this root and
        //   key, is Unavailable: never repaired, rewritten or reported as conflicting reuse.
        private static CatalogWriteStatus Compare(string path, StorageRoot root, string key, byte[] content)
        {
            byte[] existing;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    long length = stream.Length;
                    if (length > CatalogEntryFormat.MaxEntryBytes) return CatalogWriteStatus.Unavailable;
                    existing = new byte[length];
                    int filled = 0;
                    while (filled < existing.Length)
                    {
                        int read = stream.Read(existing, filled, existing.Length - filled);
                        if (read == 0) return CatalogWriteStatus.Unavailable;
                        filled += read;
                    }
                }
            }
            catch (FileNotFoundException) { return CatalogWriteStatus.Committed; }
            catch (IOException) { return CatalogWriteStatus.Unavailable; }
            catch (UnauthorizedAccessException) { return CatalogWriteStatus.Unavailable; }
            CatalogItem stored = CatalogEntryFormat.Decode(existing, root, key);
            if (stored == null) return CatalogWriteStatus.Unavailable;
            bool equal = existing.Length == content.Length;
            for (int i = 0; equal && i < existing.Length; i++) if (existing[i] != content[i]) equal = false;
            if (equal) return CatalogWriteStatus.Existing;
            return CatalogEntryFormat.SameFact(stored, CatalogEntryFormat.Decode(content, root, key)) ? CatalogWriteStatus.Existing : CatalogWriteStatus.Conflict;
        }

        // [Constraint] true only when the root's attributes are read and name a directory; a read fault is not absence.
        private static bool RootIsDirectory(string rootPath)
        {
            try { return (File.GetAttributes(rootPath) & FileAttributes.Directory) == FileAttributes.Directory; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static byte[] ReadEntry(string path, long remainingBytes, out bool exceedsBudget, out long admittedBytes)
        {
            exceedsBudget = false;
            admittedBytes = 0;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    long length = stream.Length;
                    if (length > CatalogEntryFormat.MaxEntryBytes) return null;
                    if (length > remainingBytes) { exceedsBudget = true; return null; }
                    admittedBytes = length;
                    byte[] bytes = new byte[length];
                    int filled = 0;
                    while (filled < bytes.Length)
                    {
                        int read = stream.Read(bytes, filled, bytes.Length - filled);
                        if (read == 0) return null;
                        filled += read;
                    }
                    return bytes;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private CatalogRead After(MonotonicCut cut, CancellationToken cancellation, CatalogRead read)
        {
            CutEnd after = End(cut, cancellation);
            if (after == CutEnd.Expired) return Listing(CatalogListingStatus.Expired);
            if (after == CutEnd.Withdrawn) return Listing(CatalogListingStatus.Unavailable);
            return read;
        }

        private static CatalogRead Listing(CatalogListingStatus status)
        {
            return new CatalogRead(status, ImmutableArray<CatalogEntryObservation>.Empty, false);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        // [Constraint] the root directory path, or null unless the root is this store's; a drive-relative root "D:" is
        //   that volume's root. The catalog folder name starts with '.', which the canonical execution-id grammar
        //   refuses, so no execution owns it.
        private string RootPath(StorageRoot root)
        {
            if (root == null || _root == null || !string.Equals(root.Identity, _root.Identity)) return null;
            string path = _root.Identity;
            if (string.IsNullOrEmpty(path)) return null;
            if (path.Length == 2 && path[1] == ':') path += "\\";
            bool volume = path.Length >= 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
            bool share = path.StartsWith("\\\\", StringComparison.Ordinal);
            if (!volume && !share) return null;
            return path;
        }

        // [Constraint] the key is the ASCII-lower ExecutionId (KeyOf), so it must be the canonical name the
        //   single-writer authority also accepts: 1-96 of [a-z0-9._-], no leading or trailing '.', and no reserved
        //   device name before its first '.'. Any other key is refused, so every owner resolves one name; Bind's 64
        //   lowercase hex characters fit it.
        private static bool PlainSegment(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength || key[0] == '.' || key[key.Length - 1] == '.') return false;
            int stem = key.IndexOf('.');
            if (ReservedDevice(stem < 0 ? key : key.Substring(0, stem))) return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool plain = c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.';
                if (!plain) return false;
            }
            return true;
        }

        private static bool ReservedDevice(string stem)
        {
            if (stem == "con" || stem == "prn" || stem == "aux" || stem == "nul") return true;
            return stem.Length == 4 && (stem.StartsWith("com", StringComparison.Ordinal) || stem.StartsWith("lpt", StringComparison.Ordinal)) && stem[3] >= '0' && stem[3] <= '9';
        }

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.ActivationId, second.ActivationId);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileExW(string existingFileName, string newFileName, int flags);
    }
}
