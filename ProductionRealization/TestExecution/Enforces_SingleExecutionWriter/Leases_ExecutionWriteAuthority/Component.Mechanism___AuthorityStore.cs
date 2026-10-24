// ◆ Real Windows exclusion and epoch-file mechanics only; authority decisions belong to WriteAuthority.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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
    internal sealed class AuthorityStore : IAuthorityStore
    {
        private const string LockFileName = "authority.lock";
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
                if (Lapsed(cut, cancellation)) return Answer(cut, cancellation, established);
                int error;
                LockHandle opened = OpenLock(directory, true, out error);
                if (opened == null) established = error == ErrorSharingViolation ? ExclusionStatus.Busy : ExclusionStatus.Unavailable;
                else if (!Lapsed(cut, cancellation))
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
                if (Lapsed(cut, cancellation)) return Answer(cut, cancellation, established);
                LockHandle held = entry.Handle;
                if (!entry.CloseFailed)
                {
                    if (CloseLock(held)) established = ExclusionStatus.Released;
                    else entry.CloseFailed = true;
                }
                // [Constraint] After a failed close the handle cannot be closed again; the release is established only
                //   when a momentary exclusive open finds the lock file free (or gone).
                else if (ProbeLock(directory) == ExclusionStatus.Released) established = ExclusionStatus.Released;
                if (established == ExclusionStatus.Released) Keep(entry, null, false);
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
                if (Lapsed(cut, cancellation)) return Answer(cut, cancellation, established);
                int error;
                LockHandle opened = OpenLock(directory, false, out error);
                if (opened == null) established = error == ErrorSharingViolation ? ExclusionStatus.Held : KnownFree(error, directory) ? ExclusionStatus.Released : ExclusionStatus.Unavailable;
                else if (CloseLock(opened)) established = ExclusionStatus.Released;
                else Keep(entry, opened, true);
            }
            finally
            {
                Unclaim(name, entry);
            }
            return Answer(cut, cancellation, established);
        }

        public EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public EpochWrite WriteEpoch(ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }

        private enum Claim { Claimed, InFlight, Holding, Nothing }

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

        private bool Lapsed(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None;
        }

        // [Constraint] Elapsed-first end-of-call precedence (IAuthorityStore): read after the call's native work.
        private ExclusionOutcome Answer(MonotonicCut cut, CancellationToken cancellation, ExclusionStatus established)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new ExclusionOutcome(ExclusionStatus.Expired);
            if (end == CutEnd.Withdrawn) return new ExclusionOutcome(ExclusionStatus.Unavailable);
            return new ExclusionOutcome(established);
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

        // [Constraint] Take creates the execution directory beneath an existing root only, never the root itself.
        private static LockHandle OpenLock(string directory, bool create, out int error)
        {
            error = 0;
            if (create)
            {
                try
                {
                    if (!Directory.Exists(Path.GetDirectoryName(directory))) return null;
                    Directory.CreateDirectory(directory);
                }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is ArgumentException || failure is NotSupportedException)
                {
                    return null;
                }
            }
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

        private static ExclusionStatus ProbeLock(string directory)
        {
            int error;
            LockHandle opened = OpenLock(directory, false, out error);
            if (opened == null) return KnownFree(error, directory) ? ExclusionStatus.Released : ExclusionStatus.ReleaseUnknown;
            return CloseLock(opened) ? ExclusionStatus.Released : ExclusionStatus.ReleaseUnknown;
        }

        // [Constraint] A missing lock file or execution directory means free only beneath a root that still exists:
        //   Windows answers "path not found" alike for a missing root and for a drive this logon session has not
        //   mapped, and neither establishes that no handle holds the lock.
        private static bool KnownFree(int error, string directory)
        {
            return (error == ErrorFileNotFound || error == ErrorPathNotFound) && Directory.Exists(Path.GetDirectoryName(directory));
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern LockHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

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
