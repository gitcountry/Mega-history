// ◆ Real Windows exclusion and epoch-file mechanics only; authority decisions belong to WriteAuthority.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Microsoft.Win32.SafeHandles;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The exclusion belongs to the execution across activations. Epoch/fence changes are a separate
    //   persisted operation. Take/Release/Probe answers are owned by IAuthorityStore.
    // [Constraint] A lock path is a full path without a trailing separator, except a volume root, which keeps its
    //   separator: on .NET Framework "D:" is drive-relative, so Path.Combine("D:", ...) would resolve under the
    //   process's current directory on that drive.
    // [Constraint] The exclusion is one lock file in the execution's directory, opened for read with no sharing and
    //   never inheritable: Windows ends it when that handle closes or its process exits, and no child keeps it alive.
    //   Only a binding of this store's exact root identity, which must be a fully qualified existing directory, and a
    //   usable ExecutionDirectory name reach a native call; anything else is Unavailable.
    // [Constraint] One monitor guards only this store's memory and is never held across a native call, so one
    //   execution's stalled open or close never delays another execution's call. Per execution, a claim marks the one
    //   native operation in flight; a concurrent call on that execution answers at once instead of waiting.
    // [Constraint] Native admission: each filesystem submission of a call starts only after the cut is checked again
    //   (Admitted); once the cut lapses or the caller withdraws, nothing further is submitted and the call ends through
    //   its single elapsed-first answer. A submission already started may return late (A32). Closing a handle or
    //   deleting a temporary this store acquired is cleanup and runs whatever the cut. Each call's checks, in order:
    //   - Take: root query, directory creation, open, then the admission of the opened handle;
    //   - Probe: open, then (only after "not found") the root query;
    //   - Release: none (it only closes what it owns);
    //   - ReadEpoch, and WriteEpoch's read of the current record: open, then each read up to end of file, or (only
    //     after "not found") the root query;
    //   - WriteEpoch's replacement: listing stale temporaries, each stale deletion, creating the temporary, the write,
    //     its flush, the rename, then the flush that commits the rename.
    // [Constraint] Absence is claimed only from a specific "not found" beneath a root positively found to exist; a
    //   failed, denied or indeterminate query is Unavailable. A local release comes only from this store's memory or a
    //   confirmed close, never from probing the file system.
    internal sealed class AuthorityStore : IAuthorityStore
    {
        private const string LockFileName = "authority.lock";
        private const string EpochFileName = "authority.epoch";
        private const string TemporarySuffix = ".tmp";
        private const string EpochHeader = "mega-authority-epoch 1";
        private const int MaximumFenceLength = 256;
        private const int MaximumRecordLength = 1024;
        private const uint MoveFileReplaceExisting = 0x1;
        private const uint MoveFileWriteThrough = 0x8;
        private const uint DeleteAccess = 0x00010000;
        private const uint GenericWrite = 0x40000000;
        private const uint CreateNew = 1;
        private const uint FileFlagWriteThrough = 0x80000000;
        private const int FileRenameInfoEx = 22;
        private const int RenameReplaceIfExists = 0x1;
        private const int RenamePosixSemantics = 0x2;
        private const int ErrorInvalidFunction = 1;
        private const int ErrorNotSupported = 50;
        private const int ErrorInvalidParameter = 87;
        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const int ErrorSharingViolation = 32;
        private const uint GenericRead = 0x80000000;
        private const uint OpenExisting = 3;
        private const uint OpenAlways = 4;
        private const uint FileAttributeNormal = 0x80;

        private readonly StorageRoot _root;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly Dictionary<string, LockEntry> _entries = new Dictionary<string, LockEntry>(StringComparer.Ordinal);
        private static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);

        internal AuthorityStore(StorageRoot root, TimeProvider time)
        {
            _root = root;
            _time = time;
        }

        public ExclusionOutcome TakeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            string name, directory;
            if (!Locate(binding, out name, out directory)) return Answer(cut, cancellation, ExclusionStatus.Unavailable);
            LockEntry entry;
            Claim claim = ClaimFor(name, true, out entry);
            if (claim == Claim.InFlight) return Answer(cut, cancellation, ExclusionStatus.Unavailable);
            if (claim == Claim.Holding) return Answer(cut, cancellation, ExclusionStatus.Held);
            ExclusionStatus established = ExclusionStatus.Unavailable;
            try
            {
                int error;
                LockHandle opened = OpenLock(directory, true, cut, cancellation, out error);
                if (opened == null) established = error == ErrorSharingViolation ? ExclusionStatus.Busy : ExclusionStatus.Unavailable;
                else if (Admitted(cut, cancellation))
                {
                    Keep(entry, opened, false);
                    established = ExclusionStatus.Held;
                }
                // [Constraint] A late open: the handle is closed again before answering; one that will not close stays
                //   owned for a later Release.
                else if (!CloseLock(opened)) Keep(entry, opened, true);
            }
            finally
            {
                Unclaim(name, entry);
            }
            return Answer(cut, cancellation, established);
        }

        // [Constraint] Closing the owned handle is cleanup, so it runs even after the cut, while the answer stays
        //   elapsed-first. After a failed close the handle cannot be closed again: ReleaseUnknown, with no file-system
        //   probe to claim otherwise.
        public ExclusionOutcome ReleaseExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            string name, directory;
            if (!Locate(binding, out name, out directory)) return Answer(cut, cancellation, ExclusionStatus.Unavailable);
            LockEntry entry;
            Claim claim = ClaimFor(name, false, out entry);
            if (claim == Claim.InFlight) return Answer(cut, cancellation, ExclusionStatus.ReleaseUnknown);
            if (claim == Claim.Nothing) return Answer(cut, cancellation, ExclusionStatus.Released);
            ExclusionStatus established = ExclusionStatus.ReleaseUnknown;
            try
            {
                LockHandle held = entry.Handle;
                if (!entry.CloseFailed)
                {
                    if (CloseLock(held))
                    {
                        Keep(entry, null, false);
                        established = ExclusionStatus.Released;
                    }
                    else Keep(entry, held, true);
                }
            }
            finally
            {
                Unclaim(name, entry);
            }
            return Answer(cut, cancellation, established);
        }

        public ExclusionOutcome ProbeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            string name, directory;
            if (!Locate(binding, out name, out directory)) return Answer(cut, cancellation, ExclusionStatus.Unavailable);
            LockEntry entry;
            Claim claim = ClaimFor(name, true, out entry);
            if (claim == Claim.InFlight) return Answer(cut, cancellation, ExclusionStatus.Unavailable);
            if (claim == Claim.Holding) return Answer(cut, cancellation, ExclusionStatus.Held);
            ExclusionStatus established = ExclusionStatus.Unavailable;
            try
            {
                int error;
                LockHandle opened = OpenLock(directory, false, cut, cancellation, out error);
                if (opened == null) established = error == ErrorSharingViolation ? ExclusionStatus.Held : KnownFree(error, directory, cut, cancellation) ? ExclusionStatus.Released : ExclusionStatus.Unavailable;
                else if (CloseLock(opened)) established = ExclusionStatus.Released;
                else Keep(entry, opened, true);
            }
            finally
            {
                Unclaim(name, entry);
            }
            return Answer(cut, cancellation, established);
        }

        // [Constraint] A read takes no claim: the record is only ever replaced whole, so a read sees the previous or
        //   the new record, never a mixture. Absent only from "not found" beneath a root found to exist; Corrupt when a
        //   record exists but is not a whole valid record. Elapsed-first end-of-call precedence applies.
        public EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            string name, directory;
            if (!Locate(binding, out name, out directory)) return ReadAnswer(cut, cancellation, new EpochRead(EpochReadStatus.Unavailable, 0, null));
            return ReadAnswer(cut, cancellation, ReadRecord(directory, cut, cancellation));
        }

        // [Constraint] Only while this store holds the execution's exclusion (otherwise Unavailable, nothing touched),
        //   and only as an advance (epoch above expectedEpoch, a one-line fence of at most 256 characters): when the
        //   durable epoch equals expectedEpoch (0 for no record) the record is replaced whole; a Corrupt or different
        //   record is Conflict and is never replaced. The claim also makes a concurrent Release of that execution
        //   answer ReleaseUnknown until the write returns.
        // [Constraint] A write stopped before its rename changed nothing durable and answers elapsed-first (Expired or
        //   Unavailable). Once the rename has happened the established outcome is answered, never Expired: Committed
        //   after the commit flush, Unknown when that flush could not be admitted or failed (the record already reads
        //   as the new one, its durability not established).
        public EpochWrite WriteEpoch(ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation)
        {
            string name, directory;
            if (!Locate(binding, out name, out directory) || expectedEpoch < 0 || epoch <= expectedEpoch || !Representable(fence)) return WriteAnswer(cut, cancellation, EpochWriteStatus.Unavailable);
            LockEntry entry;
            lock (_gate)
            {
                if (!_entries.TryGetValue(name, out entry) || entry.InFlight || entry.Handle == null || entry.CloseFailed) entry = null;
                else entry.InFlight = true;
            }
            if (entry == null) return WriteAnswer(cut, cancellation, EpochWriteStatus.Unavailable);
            try
            {
                EpochRead current = ReadRecord(directory, cut, cancellation);
                if (current.Status == EpochReadStatus.Unavailable) return WriteAnswer(cut, cancellation, EpochWriteStatus.Unavailable);
                long durable = current.Status == EpochReadStatus.Found ? current.Epoch : current.Status == EpochReadStatus.Absent ? 0 : -1;
                if (durable != expectedEpoch) return new EpochWrite(EpochWriteStatus.Conflict);
                Replacement replaced = Replace(directory, epoch, fence, expectedEpoch, cut, cancellation);
                if (replaced == Replacement.Stopped) return WriteAnswer(cut, cancellation, EpochWriteStatus.Unavailable);
                return new EpochWrite(replaced == Replacement.Committed ? EpochWriteStatus.Committed : replaced == Replacement.Unknown ? EpochWriteStatus.Unknown : EpochWriteStatus.Unavailable);
            }
            finally
            {
                Unclaim(name, entry);
            }
        }

        private enum Claim { Claimed, InFlight, Holding, Nothing }

        private enum Replacement { Committed, Unknown, Failed, Stopped }

        // [Constraint] Take and Probe claim even an entry whose close failed (the native open settles it); Release
        //   claims only an entry that owns a handle and reports Nothing otherwise.
        private Claim ClaimFor(string name, bool opening, out LockEntry entry)
        {
            lock (_gate)
            {
                if (!_entries.TryGetValue(name, out entry))
                {
                    if (!opening) return Claim.Nothing;
                    entry = new LockEntry();
                    _entries.Add(name, entry);
                }
                if (entry.InFlight) return Claim.InFlight;
                if (opening && entry.Handle != null && !entry.CloseFailed) return Claim.Holding;
                if (!opening && entry.Handle == null) return Claim.Nothing;
                entry.InFlight = true;
                return Claim.Claimed;
            }
        }

        private void Keep(LockEntry entry, LockHandle handle, bool closeFailed)
        {
            lock (_gate)
            {
                entry.Handle = handle;
                entry.CloseFailed = closeFailed;
            }
        }

        private void Unclaim(string name, LockEntry entry)
        {
            lock (_gate)
            {
                entry.InFlight = false;
                if (entry.Handle == null) _entries.Remove(name);
            }
        }

        private bool Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        // [Constraint] Elapsed-first end-of-call precedence (IAuthorityStore): read after the call's native work.
        private ExclusionOutcome Answer(MonotonicCut cut, CancellationToken cancellation, ExclusionStatus established)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new ExclusionOutcome(ExclusionStatus.Expired);
            if (end == CutEnd.Withdrawn) return new ExclusionOutcome(ExclusionStatus.Unavailable);
            return new ExclusionOutcome(established);
        }

        private EpochRead ReadAnswer(MonotonicCut cut, CancellationToken cancellation, EpochRead established)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new EpochRead(EpochReadStatus.Expired, 0, null);
            if (end == CutEnd.Withdrawn) return new EpochRead(EpochReadStatus.Unavailable, 0, null);
            return established;
        }

        private EpochWrite WriteAnswer(MonotonicCut cut, CancellationToken cancellation, EpochWriteStatus established)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new EpochWrite(EpochWriteStatus.Expired);
            if (end == CutEnd.Withdrawn) return new EpochWrite(EpochWriteStatus.Unavailable);
            return new EpochWrite(established);
        }

        private static bool Representable(string fence)
        {
            return !string.IsNullOrEmpty(fence) && fence.Length <= MaximumFenceLength && fence.IndexOf('\n') < 0 && fence.IndexOf('\r') < 0;
        }

        // [Constraint] The record is UTF-8 text: the header line, the epoch in invariant digits, the fence, then the
        //   lower-case SHA-256 of those three lines, each line ending in '\n'. Anything else, including any torn or
        //   truncated copy, is Corrupt.
        private static byte[] EncodeRecord(long epoch, string fence)
        {
            string body = EpochHeader + "\n" + epoch.ToString(CultureInfo.InvariantCulture) + "\n" + fence + "\n";
            return Strict.GetBytes(body + Checksum(body) + "\n");
        }

        private EpochRead ReadRecord(string directory, MonotonicCut cut, CancellationToken cancellation)
        {
            var unavailable = new EpochRead(EpochReadStatus.Unavailable, 0, null);
            var corrupt = new EpochRead(EpochReadStatus.Corrupt, 0, null);
            if (!Admitted(cut, cancellation)) return unavailable;
            var content = new byte[MaximumRecordLength + 1];
            int filled = 0;
            try
            {
                using (var stream = new FileStream(Path.Combine(directory, EpochFileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    while (true)
                    {
                        if (!Admitted(cut, cancellation)) return unavailable;
                        int read = stream.Read(content, filled, content.Length - filled);
                        if (read == 0) break;
                        filled += read;
                        if (filled > MaximumRecordLength) return corrupt;
                    }
                }
            }
            catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
            {
                if (!Admitted(cut, cancellation)) return unavailable;
                return Directory.Exists(Path.GetDirectoryName(directory)) ? new EpochRead(EpochReadStatus.Absent, 0, null) : unavailable;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return unavailable;
            }
            var record = new byte[filled];
            Array.Copy(content, record, filled);
            return ParseRecord(record);
        }

        private static EpochRead ParseRecord(byte[] content)
        {
            var corrupt = new EpochRead(EpochReadStatus.Corrupt, 0, null);
            string text;
            try
            {
                text = Strict.GetString(content);
            }
            catch (ArgumentException)
            {
                return corrupt;
            }
            string[] lines = text.Split('\n');
            long epoch;
            if (lines.Length != 5 || lines[0] != EpochHeader || lines[4].Length != 0 || !Representable(lines[2])) return corrupt;
            if (lines[1].Length == 0 || lines[1].Length > 19 || !long.TryParse(lines[1], NumberStyles.None, CultureInfo.InvariantCulture, out epoch) || epoch < 1) return corrupt;
            string body = lines[0] + "\n" + lines[1] + "\n" + lines[2] + "\n";
            if (lines[1] != epoch.ToString(CultureInfo.InvariantCulture) || lines[3] != Checksum(body)) return corrupt;
            return new EpochRead(EpochReadStatus.Found, epoch, lines[2]);
        }

        private static string Checksum(string body)
        {
            byte[] digest;
            using (var sha = new SHA256Managed()) digest = sha.ComputeHash(Strict.GetBytes(body));
            var text = new StringBuilder(digest.Length * 2);
            foreach (byte value in digest) text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        // [Constraint] Write-through and flushed beside the record, then renamed over it through the new file's own
        //   handle with POSIX semantics (Windows 10 1709 or later), and flushed again so the rename is committed
        //   before Committed is answered. The replace then succeeds while a reader that shares delete still has the
        //   previous record open, and that reader keeps reading it whole. Where POSIX rename is unsupported,
        //   MoveFileEx with replace and write-through is used instead; a concurrent reader can refuse that. A crash
        //   leaves the previous or the new record whole. Temporaries left by an interrupted earlier writer are removed
        //   first: this store holds the exclusion, so no live writer owns them. This call's own temporary is deleted
        //   whenever it was not renamed, whatever the cut.
        private Replacement Replace(string directory, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation)
        {
            string target = Path.Combine(directory, EpochFileName);
            string beside = Path.Combine(directory, EpochFileName + "." + Guid.NewGuid().ToString("N") + TemporarySuffix);
            byte[] record = EncodeRecord(epoch, fence);
            bool created = false, renamed = false, committed = false, stopped = false;
            int renameError = 0;
            try
            {
                if (!Admitted(cut, cancellation)) return Replacement.Stopped;
                foreach (string stale in Directory.GetFiles(directory, EpochFileName + ".*" + TemporarySuffix))
                {
                    if (!Admitted(cut, cancellation)) return Replacement.Stopped;
                    TryDelete(stale);
                }
                if (!Admitted(cut, cancellation)) return Replacement.Stopped;
                SafeFileHandle handle = CreateWritable(beside, DeleteAccess | GenericWrite, 0, IntPtr.Zero, CreateNew, FileAttributeNormal | FileFlagWriteThrough, IntPtr.Zero);
                if (handle.IsInvalid)
                {
                    handle.Dispose();
                    return Replacement.Failed;
                }
                created = true;
                using (var stream = new FileStream(handle, FileAccess.Write, 1, false))
                {
                    stopped = !Admitted(cut, cancellation);
                    if (!stopped) stream.Write(record, 0, record.Length);
                    stopped = stopped || !Admitted(cut, cancellation);
                    if (!stopped) stream.Flush(true);
                    stopped = stopped || !Admitted(cut, cancellation);
                    if (!stopped) renamed = RenameOver(handle, target, out renameError);
                    if (renamed && Admitted(cut, cancellation))
                    {
                        stream.Flush(true);
                        committed = true;
                    }
                }
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                if (renamed) return Replacement.Unknown;
                if (created) TryDelete(beside);
                return Replacement.Failed;
            }
            if (renamed) return committed ? Replacement.Committed : Replacement.Unknown;
            if (stopped)
            {
                TryDelete(beside);
                return Replacement.Stopped;
            }
            bool unsupported = renameError == ErrorInvalidFunction || renameError == ErrorNotSupported || renameError == ErrorInvalidParameter;
            if (!unsupported)
            {
                TryDelete(beside);
                return Replacement.Failed;
            }
            if (!Admitted(cut, cancellation))
            {
                TryDelete(beside);
                return Replacement.Stopped;
            }
            if (MoveFileEx(beside, target, MoveFileReplaceExisting | MoveFileWriteThrough)) return Replacement.Committed;
            TryDelete(beside);
            // [Constraint] A failed MoveFileEx may still have moved before its write-through failed: a disambiguation
            //   read, itself admitted, decides between Unknown and Failed; without it the outcome stays Unknown.
            EpochRead now = ReadRecord(directory, cut, cancellation);
            if (now.Status == EpochReadStatus.Found && now.Epoch == expectedEpoch || now.Status == EpochReadStatus.Absent && expectedEpoch == 0) return Replacement.Failed;
            return Replacement.Unknown;
        }

        // [Constraint] FILE_RENAME_INFO for FileRenameInfoEx: flags, a null root directory, the name's byte length,
        //   then the full target name; field offsets follow the process's pointer size.
        private static bool RenameOver(SafeFileHandle handle, string target, out int error)
        {
            bool wide = IntPtr.Size == 8;
            int nameOffset = wide ? 20 : 12;
            int size = Math.Max(wide ? 24 : 16, nameOffset + target.Length * 2 + 2);
            IntPtr information = Marshal.AllocHGlobal(size);
            try
            {
                for (int i = 0; i < size; i++) Marshal.WriteByte(information, i, 0);
                Marshal.WriteInt32(information, 0, RenameReplaceIfExists | RenamePosixSemantics);
                Marshal.WriteInt32(information, wide ? 16 : 8, target.Length * 2);
                char[] name = target.ToCharArray();
                Marshal.Copy(name, 0, information + nameOffset, name.Length);
                bool done = SetFileInformationByHandle(handle, FileRenameInfoEx, information, size);
                error = done ? 0 : Marshal.GetLastWin32Error();
                return done;
            }
            finally
            {
                Marshal.FreeHGlobal(information);
            }
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException) { }
        }

        private bool Locate(ExecutionBinding binding, out string name, out string directory)
        {
            name = null;
            directory = null;
            if (binding == null || binding.Root == null || _root == null || !string.Equals(binding.Root.Identity, _root.Identity, StringComparison.Ordinal)) return false;
            string root = RootPath(_root.Identity);
            string segment = ExecutionDirectory.Name(binding.ExecutionId);
            if (root == null || segment == null) return false;
            name = segment;
            directory = Path.Combine(root, segment);
            return true;
        }

        private static string RootPath(string identity)
        {
            if (string.IsNullOrEmpty(identity) || identity.Length < 3) return null;
            char first = identity[0];
            bool drive = (first >= 'A' && first <= 'Z' || first >= 'a' && first <= 'z') && identity[1] == ':' && (identity[2] == '\\' || identity[2] == '/');
            bool share = identity[0] == '\\' && identity[1] == '\\' && identity[2] != '?' && identity[2] != '.';
            if (!drive && !share) return null;
            string full;
            try
            {
                full = Path.GetFullPath(identity);
            }
            catch (Exception failure) when (failure is ArgumentException || failure is NotSupportedException || failure is PathTooLongException || failure is System.Security.SecurityException)
            {
                return null;
            }
            string volume = Path.GetPathRoot(full);
            return full.Length > volume.Length ? full.TrimEnd('\\', '/') : full;
        }

        // [Constraint] Take creates the execution directory beneath an existing root only, never the root itself. A
        //   null handle with error 0 means nothing was opened (not admitted, no root, or the directory step failed).
        private LockHandle OpenLock(string directory, bool create, MonotonicCut cut, CancellationToken cancellation, out int error)
        {
            error = 0;
            if (create)
            {
                try
                {
                    if (!Admitted(cut, cancellation) || !Directory.Exists(Path.GetDirectoryName(directory))) return null;
                    if (!Admitted(cut, cancellation)) return null;
                    Directory.CreateDirectory(directory);
                }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is ArgumentException || failure is NotSupportedException)
                {
                    return null;
                }
            }
            if (!Admitted(cut, cancellation)) return null;
            LockHandle handle = CreateFile(Path.Combine(directory, LockFileName), GenericRead, 0, IntPtr.Zero, create ? OpenAlways : OpenExisting, FileAttributeNormal, IntPtr.Zero);
            error = Marshal.GetLastWin32Error();
            if (!handle.IsInvalid) return handle;
            handle.Dispose();
            return null;
        }

        private static bool CloseLock(LockHandle handle)
        {
            handle.Dispose();
            return handle.CloseSucceeded;
        }

        // [Constraint] A missing lock file or execution directory means free only beneath a root that still exists:
        //   Windows answers "path not found" alike for a missing root and for a drive this logon session has not
        //   mapped, and neither establishes that no handle holds the lock. The root query is itself admitted.
        private bool KnownFree(int error, string directory, MonotonicCut cut, CancellationToken cancellation)
        {
            return (error == ErrorFileNotFound || error == ErrorPathNotFound) && Admitted(cut, cancellation) && Directory.Exists(Path.GetDirectoryName(directory));
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern LockHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string existingFileName, string newFileName, uint flags);

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateWritable(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file, int informationClass, IntPtr information, int size);

        private sealed class LockEntry
        {
            internal LockHandle Handle;
            internal bool CloseFailed;
            internal bool InFlight;
        }

        // [Constraint] Records whether CloseHandle succeeded: SafeHandle marks itself closed either way, and a failed
        //   close leaves the exclusion unknown.
        private sealed class LockHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            private LockHandle() : base(true) { }

            internal bool CloseSucceeded { get; private set; }

            protected override bool ReleaseHandle()
            {
                CloseSucceeded = CloseHandle(handle);
                return CloseSucceeded;
            }

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool CloseHandle(IntPtr handle);
        }
    }
}
