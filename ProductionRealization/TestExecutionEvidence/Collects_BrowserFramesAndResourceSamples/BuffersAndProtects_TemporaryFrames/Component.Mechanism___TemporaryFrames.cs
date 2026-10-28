// ◆ Temporary-disk frame files under <temporary root>/<binding key>; holds an Enforces_SingleExecutionWriter write
//   tail around each native call, answers each call's outcome and reports a late return to the buffer's pool.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Each admitted call runs its native work on its own thread and waits for it only within the cut, so
    //   a stalled Windows call answers Unfinished instead of holding its caller; the thread disposes the write tail
    //   only after its native work has returned. Before every native submission the worker checks the original cut and
    //   cancellation again; once either has ended it submits nothing further, and only closing or deleting this call's
    //   own file still runs (A32 storage). The root must be a fully qualified path; only a complete binding (a root
    //   identity, an ExecutionId by ExecutionBinding's rule, an ActivationId) and a frame id of 1 to 64 ASCII letters,
    //   digits, '-' or '_' reach a native call. A frame is <frame id>.jpg in the binding key's directory.
    // [Constraint] Physical completion: when the caller gave up (Unfinished) before the native call returned, the
    //   worker, still under the call's admitted tail, finishes it: a late write deletes its own file; then it reports
    //   the actual return to the received TemporaryFramePool (none for the later writer's view), before disposing the
    //   tail (ITemporaryFrames' completion report).
    internal sealed class TemporaryFrames : ITemporaryFrames
    {
        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const uint InvalidFileAttributes = 0xFFFFFFFF;
        private const uint FileAttributeDirectory = 0x10;
        private const uint FileAttributeReparsePoint = 0x400;
        private const int ErrorAlreadyExists = 183;
        private const string FrameSuffix = ".jpg";

        private readonly string _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly Dictionary<string, int> _acting = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly TemporaryFramePool _completions;

        internal TemporaryFrames(string temporaryRoot, IExecutionWriteTail writeTail, TimeProvider time, TemporaryFramePool completions)
        {
            _root = temporaryRoot;
            _writeTail = writeTail;
            _time = time;
            _completions = completions;
        }

        public TemporaryOutcome Write(WriterGrant grant, string frameId, ImmutableArray<byte> jpeg, MonotonicCut cut, CancellationToken cancellation)
        {
            string key, directory, file;
            if (!Locate(grant, out key, out directory) || !UsableFrameId(frameId) || jpeg.IsDefault) return new TemporaryOutcome(TemporaryStatus.Failed);
            file = Path.Combine(directory, frameId + FrameSuffix);
            var bytes = new byte[jpeg.Length];
            jpeg.CopyTo(bytes);
            TemporaryStatus refused;
            Call call = Submit(grant, key, cut, cancellation, admitted => WriteNative(directory, file, bytes, admitted), CompletionKind.Write, frameId, file, out refused);
            if (call == null) return new TemporaryOutcome(refused);
            return Await(call, cut, cancellation) ? new TemporaryOutcome(call.Status) : new TemporaryOutcome(TemporaryStatus.Unfinished);
        }

        public TemporaryRead Read(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation)
        {
            string key, directory;
            if (!Locate(grant, out key, out directory) || !UsableFrameId(frameId)) return new TemporaryRead(TemporaryStatus.Failed, null);
            string file = Path.Combine(directory, frameId + FrameSuffix);
            TemporaryStatus refused;
            Call call = Submit(grant, key, cut, cancellation, admitted => ReadNative(directory, file, admitted), CompletionKind.Read, frameId, file, out refused);
            if (call == null) return new TemporaryRead(refused, null);
            if (!Await(call, cut, cancellation)) return new TemporaryRead(TemporaryStatus.Unfinished, null);
            return new TemporaryRead(call.Status, call.Status == TemporaryStatus.Done ? call.Bytes : null);
        }

        public TemporaryOutcome Delete(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation)
        {
            string key, directory;
            if (!Locate(grant, out key, out directory) || !UsableFrameId(frameId)) return new TemporaryOutcome(TemporaryStatus.Failed);
            string file = Path.Combine(directory, frameId + FrameSuffix);
            TemporaryStatus refused;
            Call call = Submit(grant, key, cut, cancellation, admitted => DeleteNative(directory, file, admitted), CompletionKind.Delete, frameId, file, out refused);
            if (call == null) return new TemporaryOutcome(refused);
            return Await(call, cut, cancellation) ? new TemporaryOutcome(call.Status) : new TemporaryOutcome(TemporaryStatus.Unfinished);
        }

        public DirectoryRemoval RemoveExecution(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            string key, directory;
            if (!Locate(grant, out key, out directory)) return new DirectoryRemoval(DirectoryRemovalStatus.Unavailable, 0, 0);
            TemporaryStatus early;
            if (!Admitted(cut, cancellation, out early)) return new DirectoryRemoval(early == TemporaryStatus.Expired ? DirectoryRemovalStatus.Expired : DirectoryRemovalStatus.Cancelled, 0, Acting(key));
            if (HoldsTenure(grant).Status != TemporaryStatus.Done) return new DirectoryRemoval(DirectoryRemovalStatus.NotAdmitted, 0, Acting(key));
            CutEnd waited = AwaitQuiet(key, cut, cancellation);
            if (waited != CutEnd.None) return new DirectoryRemoval(DirectoryRemovalStatus.Unfinished, 0, Acting(key));
            TemporaryStatus refused;
            Call call = Submit(grant, key, cut, cancellation, admitted => RemoveNative(directory, admitted), null, null, null, out refused);
            if (call == null)
            {
                DirectoryRemovalStatus status = refused == TemporaryStatus.NotAdmitted ? DirectoryRemovalStatus.NotAdmitted : refused == TemporaryStatus.Expired ? DirectoryRemovalStatus.Expired : DirectoryRemovalStatus.Cancelled;
                return new DirectoryRemoval(status, 0, Acting(key));
            }
            if (!Await(call, cut, cancellation)) return new DirectoryRemoval(DirectoryRemovalStatus.Unfinished, call.Remaining, Acting(key));
            return new DirectoryRemoval(call.Removal, call.Remaining, Acting(key));
        }

        public TemporaryOutcome HoldsTenure(WriterGrant grant)
        {
            if (grant == null) return new TemporaryOutcome(TemporaryStatus.NotAdmitted);
            IWriteTail tail;
            if (_writeTail.BeginTail(new BeginTailRequest(grant), out tail) != BeginTailStatus.Admitted) return new TemporaryOutcome(TemporaryStatus.NotAdmitted);
            tail.Dispose();
            return new TemporaryOutcome(TemporaryStatus.Done);
        }

        // [Constraint] Elapsed first, then withdrawal; a call refused here or by the authority starts no thread.
        private Call Submit(WriterGrant grant, string key, MonotonicCut cut, CancellationToken cancellation, Action<Call> work, CompletionKind? kind, string frameId, string file, out TemporaryStatus refused)
        {
            refused = TemporaryStatus.Expired;
            if (!Admitted(cut, cancellation, out refused)) return null;
            IWriteTail tail;
            if (_writeTail.BeginTail(new BeginTailRequest(grant), out tail) != BeginTailStatus.Admitted)
            {
                refused = TemporaryStatus.NotAdmitted;
                return null;
            }
            if (!Admitted(cut, cancellation, out refused))
            {
                tail.Dispose();
                return null;
            }
            var call = new Call(cut, cancellation, _time, kind, frameId, file);
            lock (_gate)
            {
                int acting;
                _acting.TryGetValue(key, out acting);
                _acting[key] = acting + 1;
            }
            var thread = new Thread(() => Run(call, work, tail, key)) { IsBackground = true, Name = "Mega temporary frame call" };
            try
            {
                thread.Start();
            }
            catch (Exception)
            {
                Run(call, admitted => admitted.Status = TemporaryStatus.Failed, tail, key);
            }
            return call;
        }

        private void Run(Call call, Action<Call> work, IWriteTail tail, string key)
        {
            try
            {
                work(call);
            }
            catch (Exception)
            {
                call.Status = TemporaryStatus.Failed;
                call.Removal = DirectoryRemovalStatus.Unavailable;
            }
            try
            {
                if (!call.Complete()) Late(call);
            }
            catch (Exception)
            {
            }
            finally
            {
                tail.Dispose();
                lock (_gate)
                {
                    int acting = _acting[key] - 1;
                    if (acting == 0) _acting.Remove(key);
                    else _acting[key] = acting;
                    Monitor.PulseAll(_gate);
                }
                call.Finish();
            }
        }

        // [Constraint] a call its caller already answered Unfinished: a late write's own file is deleted (its absence
        //   established by Done or not-found), then the actual return is reported for the buffer's frame.
        private void Late(Call call)
        {
            if (call.Kind == null) return;
            TemporaryStatus status = call.Status;
            if (call.Kind == CompletionKind.Write) status = DeletedOrAbsent(call.File) ? TemporaryStatus.Done : TemporaryStatus.Failed;
            if (_completions != null) _completions.Completed(call.FrameId, call.Kind.Value, status);
        }

        // [Constraint] established absence: deleted now, not found, or its directory not found beneath the reachable
        //   root.
        private bool DeletedOrAbsent(string file)
        {
            if (DeleteFile(file)) return true;
            int error = Marshal.GetLastWin32Error();
            return error == ErrorFileNotFound || error == ErrorPathNotFound && RootReachable();
        }

        private bool Await(Call call, MonotonicCut cut, CancellationToken cancellation)
        {
            using (cancellation.Register(call.Wake))
            {
                return call.WaitDone(() => cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)));
            }
        }

        private CutEnd AwaitQuiet(string key, MonotonicCut cut, CancellationToken cancellation)
        {
            using (cancellation.Register(() => { lock (_gate) Monitor.PulseAll(_gate); }))
            {
                lock (_gate)
                {
                    while (_acting.ContainsKey(key))
                    {
                        TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                        if (remaining <= TimeSpan.Zero) return CutEnd.Expired;
                        if (cancellation.IsCancellationRequested) return CutEnd.Withdrawn;
                        Monitor.Wait(_gate, Bounded(remaining));
                    }
                    return CutEnd.None;
                }
            }
        }

        private int Acting(string key)
        {
            lock (_gate)
            {
                int acting;
                return _acting.TryGetValue(key, out acting) ? acting : 0;
            }
        }

        private bool Admitted(MonotonicCut cut, CancellationToken cancellation, out TemporaryStatus refused)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            refused = end == CutEnd.Expired ? TemporaryStatus.Expired : TemporaryStatus.Cancelled;
            return end == CutEnd.None;
        }

        // [Constraint] a wake interval for the remaining cut within Monitor.Wait's range; every wake rechecks elapsed
        //   time first.
        private static TimeSpan Bounded(TimeSpan remaining)
        {
            TimeSpan interval = MonotonicCut.ArmInterval(remaining);
            TimeSpan longest = TimeSpan.FromMilliseconds(int.MaxValue);
            return interval > longest ? longest : interval;
        }

        private bool Locate(WriterGrant grant, out string key, out string directory)
        {
            key = null;
            directory = null;
            if (grant == null || grant.Binding == null || !QualifiedRoot(_root) || !UsableExecutionId(grant.Binding.ExecutionId)) return false;
            key = FrameIdentity.BindingKey(grant.Binding);
            if (key == null) return false;
            directory = Path.Combine(_root, key);
            return true;
        }

        private static bool QualifiedRoot(string root)
        {
            if (string.IsNullOrEmpty(root) || root.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
            if (root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/') && char.IsLetter(root[0])) return true;
            return root.Length > 2 && root[0] == '\\' && root[1] == '\\';
        }

        private static bool UsableExecutionId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 96 || id[0] == '.' || id[id.Length - 1] == '.') return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            }
            int dot = id.IndexOf('.');
            string stem = (dot < 0 ? id : id.Substring(0, dot)).ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL") return false;
            return !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] >= '0' && stem[3] <= '9');
        }

        private static bool UsableFrameId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            }
            return true;
        }

        // [Constraint] Native steps, each admitted first: root query, creation of the one execution-directory segment
        //   (never an ancestor; a missing root is Failed), open (truncating an earlier file of this frame id), then the
        //   write. A step refused after the open closes and deletes this frame's file: Expired or Cancelled only once
        //   that deletion is established, otherwise Failed, so the caller keeps its reservation. A failure after the
        //   open deletes it too (best effort) and answers Failed.
        private void WriteNative(string directory, string file, byte[] bytes, Call call)
        {
            if (!call.Admitted()) return;
            if (!RootReachable())
            {
                call.Status = TemporaryStatus.Failed;
                return;
            }
            if (!call.Admitted()) return;
            if (!CreateDirectory(directory, IntPtr.Zero) && Marshal.GetLastWin32Error() != ErrorAlreadyExists || !PlainDirectory(directory))
            {
                call.Status = TemporaryStatus.Failed;
                return;
            }
            if (!call.Admitted()) return;
            FileStream stream;
            try
            {
                stream = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                call.Status = TemporaryStatus.Failed;
                return;
            }
            bool written = false;
            try
            {
                if (call.Admitted())
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                    written = true;
                }
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                call.Status = TemporaryStatus.Failed;
            }
            finally
            {
                stream.Dispose();
                if (!written && !DeleteFile(file) && Marshal.GetLastWin32Error() != ErrorFileNotFound) call.Status = TemporaryStatus.Failed;
            }
            if (written) call.Status = TemporaryStatus.Done;
        }

        // [Constraint] Native steps, each admitted first: the directory query (a reparse point is Failed), the open,
        //   then the read to end of file.
        private void ReadNative(string directory, string file, Call call)
        {
            if (!call.Admitted()) return;
            if (ReparsePoint(directory))
            {
                call.Status = TemporaryStatus.Failed;
                return;
            }
            if (!call.Admitted()) return;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                {
                    if (!call.Admitted()) return;
                    long length = stream.Length;
                    if (length > int.MaxValue)
                    {
                        call.Status = TemporaryStatus.Failed;
                        return;
                    }
                    var bytes = new byte[length];
                    int filled = 0;
                    while (filled < bytes.Length)
                    {
                        int read = stream.Read(bytes, filled, bytes.Length - filled);
                        if (read == 0) break;
                        filled += read;
                    }
                    if (filled != bytes.Length || stream.ReadByte() != -1)
                    {
                        call.Status = TemporaryStatus.Failed;
                        return;
                    }
                    call.Bytes = bytes;
                    call.Status = TemporaryStatus.Done;
                }
            }
            catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
            {
                call.Status = RootReachable() ? TemporaryStatus.AlreadyAbsent : TemporaryStatus.Failed;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                call.Status = TemporaryStatus.Failed;
            }
        }

        // [Constraint] Native steps, each admitted first: the directory query (a reparse point is Failed), then the
        //   deletion.
        private void DeleteNative(string directory, string file, Call call)
        {
            if (!call.Admitted()) return;
            if (ReparsePoint(directory))
            {
                call.Status = TemporaryStatus.Failed;
                return;
            }
            if (!call.Admitted()) return;
            if (DeleteFile(file))
            {
                call.Status = TemporaryStatus.Done;
                return;
            }
            int error = Marshal.GetLastWin32Error();
            call.Status = (error == ErrorFileNotFound || error == ErrorPathNotFound) && RootReachable() ? TemporaryStatus.AlreadyAbsent : TemporaryStatus.Failed;
        }

        // [Constraint] Native steps, each admitted first: root query, directory query (a reparse point is Unavailable,
        //   never followed), listing, each file's deletion, then the directory's removal. A step refused part way
        //   answers Expired or Cancelled after any deletions already done, with what remains.
        private void RemoveNative(string directory, Call call)
        {
            if (!call.Admitted())
            {
                call.Removal = call.Stopped;
                return;
            }
            call.Removal = DirectoryRemovalStatus.Unavailable;
            if (!RootReachable()) return;
            if (!call.Admitted())
            {
                call.Removal = call.Stopped;
                return;
            }
            uint attributes = GetFileAttributes(directory);
            if (attributes == InvalidFileAttributes)
            {
                int error = Marshal.GetLastWin32Error();
                if ((error == ErrorFileNotFound || error == ErrorPathNotFound) && RootReachable()) call.Removal = DirectoryRemovalStatus.AlreadyAbsent;
                return;
            }
            if ((attributes & FileAttributeDirectory) == 0 || (attributes & FileAttributeReparsePoint) != 0) return;
            if (!call.Admitted())
            {
                call.Removal = call.Stopped;
                return;
            }
            string[] files, directories;
            try
            {
                files = Directory.GetFiles(directory);
                directories = Directory.GetDirectories(directory);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return;
            }
            int remaining = files.Length + directories.Length;
            call.Remaining = remaining;
            foreach (string file in files)
            {
                if (!call.Admitted())
                {
                    call.Removal = call.Stopped;
                    return;
                }
                if (DeleteFile(file) || Marshal.GetLastWin32Error() == ErrorFileNotFound) remaining--;
                call.Remaining = remaining;
            }
            if (remaining > 0)
            {
                call.Removal = DirectoryRemovalStatus.Incomplete;
                return;
            }
            if (!call.Admitted())
            {
                call.Removal = call.Stopped;
                return;
            }
            if (RemoveDirectory(directory))
            {
                call.Removal = DirectoryRemovalStatus.Removed;
                return;
            }
            try
            {
                call.Remaining = Directory.GetFileSystemEntries(directory).Length;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                call.Remaining = 0;
            }
            call.Removal = DirectoryRemovalStatus.Incomplete;
        }

        private static bool ReparsePoint(string directory)
        {
            uint attributes = GetFileAttributes(directory);
            return attributes != InvalidFileAttributes && (attributes & FileAttributeReparsePoint) != 0;
        }

        private static bool PlainDirectory(string directory)
        {
            uint attributes = GetFileAttributes(directory);
            return attributes != InvalidFileAttributes && (attributes & FileAttributeDirectory) != 0 && (attributes & FileAttributeReparsePoint) == 0;
        }

        private bool RootReachable()
        {
            uint attributes = GetFileAttributes(_root);
            return attributes != InvalidFileAttributes && (attributes & FileAttributeDirectory) != 0;
        }

        // [Constraint] One admitted call: its outcome, written by its thread and read only after Finish, and the
        //   caller's bounded wait.
        private sealed class Call
        {
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private readonly TimeProvider _time;
            private readonly object _gate = new object();
            private bool _done;
            private bool _completing;
            private bool _abandoned;

            internal Call(MonotonicCut cut, CancellationToken cancellation, TimeProvider time, CompletionKind? kind, string frameId, string file)
            {
                _cut = cut;
                _cancellation = cancellation;
                _time = time;
                Kind = kind;
                FrameId = frameId;
                File = file;
                Status = TemporaryStatus.Expired;
                Removal = DirectoryRemovalStatus.Expired;
            }

            internal TemporaryStatus Status;
            internal DirectoryRemovalStatus Removal;
            internal byte[] Bytes;
            internal int Remaining;
            internal readonly CompletionKind? Kind;
            internal readonly string FrameId;
            internal readonly string File;

            // [Constraint] the worker's turn once native work returned: true when the caller still waits (it now
            //   waits for Finish), false when the caller already gave up (a late call).
            internal bool Complete()
            {
                lock (_gate)
                {
                    if (_abandoned) return false;
                    _completing = true;
                    return true;
                }
            }

            // [Constraint] the worker's admission before each native step; a refusal records Expired or Cancelled.
            internal bool Admitted()
            {
                CutEnd end = _cut.End(_time.GetElapsedTime(_cut.EntryTimestamp), _cancellation.IsCancellationRequested);
                if (end == CutEnd.None) return true;
                Status = end == CutEnd.Expired ? TemporaryStatus.Expired : TemporaryStatus.Cancelled;
                return false;
            }

            internal DirectoryRemovalStatus Stopped
            {
                get { return Status == TemporaryStatus.Cancelled ? DirectoryRemovalStatus.Cancelled : DirectoryRemovalStatus.Expired; }
            }

            internal void Finish()
            {
                lock (_gate)
                {
                    _done = true;
                    Monitor.PulseAll(_gate);
                }
            }

            internal void Wake()
            {
                lock (_gate) Monitor.PulseAll(_gate);
            }

            internal bool WaitDone(Func<TimeSpan> remaining)
            {
                lock (_gate)
                {
                    while (!_done)
                    {
                        if (_completing)
                        {
                            Monitor.Wait(_gate);
                            continue;
                        }
                        TimeSpan left = remaining();
                        if (left <= TimeSpan.Zero || _cancellation.IsCancellationRequested)
                        {
                            _abandoned = true;
                            return false;
                        }
                        Monitor.Wait(_gate, Bounded(left));
                    }
                    return true;
                }
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "DeleteFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool DeleteFile(string fileName);

        [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateDirectory(string pathName, IntPtr securityAttributes);

        [DllImport("kernel32.dll", EntryPoint = "RemoveDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool RemoveDirectory(string pathName);

        [DllImport("kernel32.dll", EntryPoint = "GetFileAttributesW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFileAttributes(string fileName);
    }
}
