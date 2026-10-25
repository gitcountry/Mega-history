// ◆ Named-pipe transport with exact peer process identity; decides nothing.
using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] One local overlapped byte pipe \\.\pipe\<endpoint>: the host creates its only instance (first
    //   instance, remote clients rejected, default security); the fixture opens it for read and write at
    //   identification level. Every frame is an int32 little-endian length and that many bytes. Handshake, after each
    //   side has checked the other's PID and start time (GetNamedPipeClientProcessId or ServerProcessId, then the
    //   process's creation time): the fixture's credential frame (raw UTF-16LE code units, at most HandshakeBytes),
    //   then the host's one-byte answer frame, 1 accepted or 0 refused. A credential frame of odd length or over the
    //   bound is a malformed shape: Refused. Any other answer frame (empty, longer, another byte) is Disconnected.
    // [Constraint] Provider limit: the peer PID (and the start time read for it) is the named-pipe provider's
    //   attribution of the connected endpoint, not proof of every later writer's identity; the credential match stays
    //   an independent check.
    // [Constraint] Every native operation is overlapped with its own event and has exactly one recorder, which reads
    //   its result and frees its memory: the submitting caller when it sees the completion within its cut and token,
    //   otherwise one completer thread the caller hands it to, so a held operation needs no later call. The handle is
    //   closed only when Close has been asked and no native operation or setup still acts. A token that ends a wait
    //   cancels the handle's I/O (CancelIoEx) on the waiting thread, a short nonblocking request; no cancellation
    //   registration is made.
    internal sealed class NamedPipeTransport : ITransport
    {
        private const int HandshakeBytes = 65536;
        private const int AnswerBytes = 1;
        private const int ChunkBytes = 65536;
        private const int PipeBufferBytes = 65536;
        private static readonly TimeSpan ConnectRetry = TimeSpan.FromMilliseconds(10);

        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly ManualResetEvent _releasedSignal = new ManualResetEvent(false);
        private bool _used;
        private bool _authenticated;
        private bool _ended;
        private bool _closing;
        private bool _releaseClaimed;
        private bool _released;
        private int _acting;
        private int _peerPid;
        private SafeFileHandle _handle;
        private NativeIo _readIo;
        private NativeIo _writeIo;
        private readonly byte[] _header = new byte[4];
        private int _headerHave;
        private byte[] _body;
        private int _bodyHave;

        internal NamedPipeTransport(TimeProvider time)
        {
            _time = time;
        }

        public TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!BeginSetup()) return Outcome(TransportStatus.Disconnected);
            try
            {
                TransportStatus admitted = Admit(cut, cancellation);
                if (admitted != TransportStatus.Done) return Outcome(admitted);
                if (!UsableEndpoint(endpoint) || expectedPeer == null || !DigestShaped(authenticationDigest)) return Outcome(TransportStatus.Refused);
                SafeFileHandle created = CreateNamedPipe(PipePath(endpoint), PipeAccessDuplex | FileFlagOverlapped | FileFlagFirstPipeInstance, PipeRejectRemoteClients, 1, PipeBufferBytes, PipeBufferBytes, 0, IntPtr.Zero);
                if (created.IsInvalid)
                {
                    created.Dispose();
                    return Outcome(TransportStatus.Disconnected);
                }
                if (!Adopt(created)) return Outcome(TransportStatus.Disconnected);
                NativeIo connect = Submit(Operation.Connect, null, 0);
                if (connect == null) return Outcome(TransportStatus.Disconnected);
                TransportStatus connected = Settle(connect, cut, cancellation);
                if (connected != TransportStatus.Done) return Outcome(connected);
                if (!connect.Succeeded) return Ended(TransportStatus.Disconnected);
                int pid;
                Identity identity = Peer(true, expectedPeer, out pid);
                if (identity == Identity.Unknown) return Ended(TransportStatus.Disconnected);
                if (identity == Identity.Other)
                {
                    WriteFrame(new byte[] { 0 }, cut, cancellation);
                    return Ended(TransportStatus.Refused);
                }
                byte[] presented;
                TransportStatus read = ReadFrame(HandshakeBytes, cut, cancellation, out presented);
                if (read != TransportStatus.Done && read != TransportStatus.OverBound) return Ended(read == TransportStatus.Expired ? TransportStatus.Expired : TransportStatus.Disconnected);
                string credential = read == TransportStatus.Done ? Utf16(presented) : null;
                if (credential == null || !CredentialMatches(credential, authenticationDigest))
                {
                    WriteFrame(new byte[] { 0 }, cut, cancellation);
                    return Ended(TransportStatus.Refused);
                }
                TransportStatus answered = WriteFrame(new byte[] { 1 }, cut, cancellation);
                if (answered != TransportStatus.Done) return Ended(answered);
                return Authenticated(pid);
            }
            finally
            {
                EndSetup();
            }
        }

        public TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!BeginSetup()) return Outcome(TransportStatus.Disconnected);
            try
            {
                if (!UsableEndpoint(endpoint) || expectedPeer == null || credential == null) return Outcome(TransportStatus.Refused);
                SafeFileHandle opened;
                while (true)
                {
                    TransportStatus admitted = Admit(cut, cancellation);
                    if (admitted != TransportStatus.Done) return Outcome(admitted);
                    if (!Open(false)) return Outcome(TransportStatus.Disconnected);
                    opened = CreateFile(PipePath(endpoint), GenericRead | GenericWrite, 0, IntPtr.Zero, OpenExisting, FileFlagOverlapped | SecuritySqosPresent | SecurityIdentification, IntPtr.Zero);
                    if (!opened.IsInvalid) break;
                    int error = Marshal.GetLastWin32Error();
                    opened.Dispose();
                    if (error != ErrorFileNotFound && error != ErrorPipeBusy) return Outcome(TransportStatus.Disconnected);
                    CutEnd paused = Await(null, cut, cancellation, ConnectRetry);
                    if (paused == CutEnd.Expired) return Outcome(TransportStatus.Expired);
                    if (paused == CutEnd.Withdrawn) return Outcome(TransportStatus.Disconnected);
                }
                if (!Adopt(opened)) return Outcome(TransportStatus.Disconnected);
                int pid;
                Identity identity = Peer(false, expectedPeer, out pid);
                if (identity == Identity.Unknown) return Ended(TransportStatus.Disconnected);
                if (identity == Identity.Other) return Ended(TransportStatus.Refused);
                TransportStatus presented = WriteFrame(Utf16(credential), cut, cancellation);
                if (presented != TransportStatus.Done) return Ended(presented);
                byte[] answer;
                TransportStatus read = ReadFrame(AnswerBytes, cut, cancellation, out answer);
                if (read != TransportStatus.Done) return Ended(read == TransportStatus.Expired ? TransportStatus.Expired : TransportStatus.Disconnected);
                if (answer.Length == 1 && answer[0] == 1) return Authenticated(pid);
                return Ended(answer.Length == 1 && answer[0] == 0 ? TransportStatus.Refused : TransportStatus.Disconnected);
            }
            finally
            {
                EndSetup();
            }
        }

        public TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!Open(true)) return Outcome(TransportStatus.Disconnected);
            if (frame.IsDefault) return Outcome(TransportStatus.Refused);
            byte[] bytes = new byte[frame.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = frame[i];
            return Outcome(WriteFrame(bytes, cut, cancellation));
        }

        public TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!Open(true)) return new TransportRead(TransportStatus.Disconnected, null);
            byte[] frame;
            TransportStatus status = ReadFrame(maxFrameBytes, cut, cancellation, out frame);
            return new TransportRead(status, frame);
        }

        public TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation)
        {
            bool cancel;
            lock (_gate)
            {
                _closing = true;
                _ended = true;
                cancel = _acting > 0 && _handle != null;
            }
            if (cancel) CancelAll();
            Release();
            CutEnd end = Await(_releasedSignal, cut, cancellation, Timeout.InfiniteTimeSpan);
            lock (_gate) return end == CutEnd.None || _released ? TransportCloseStatus.Closed : TransportCloseStatus.Acting;
        }

        private bool BeginSetup()
        {
            lock (_gate)
            {
                if (_used || _ended) return false;
                _used = true;
                _acting++;
                return true;
            }
        }

        private void EndSetup()
        {
            lock (_gate) _acting--;
            Release();
        }

        private bool Open(bool authenticated)
        {
            lock (_gate) return (_authenticated || !authenticated) && !_ended;
        }

        private bool Adopt(SafeFileHandle handle)
        {
            lock (_gate)
            {
                _handle = handle;
                return !_ended;
            }
        }

        private TransportOutcome Authenticated(int pid)
        {
            lock (_gate)
            {
                if (_ended) return new TransportOutcome(TransportStatus.Disconnected, 0);
                _authenticated = true;
                _peerPid = pid;
                return new TransportOutcome(TransportStatus.Done, pid);
            }
        }

        private TransportOutcome Ended(TransportStatus status)
        {
            lock (_gate) _ended = true;
            return Outcome(status);
        }

        private TransportOutcome Outcome(TransportStatus status)
        {
            lock (_gate) return new TransportOutcome(status, _authenticated ? _peerPid : 0);
        }

        private TransportStatus Admit(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return TransportStatus.Expired;
            return end == CutEnd.Withdrawn ? TransportStatus.Disconnected : TransportStatus.Done;
        }

        // [Constraint] One frame, resuming the held read's partial header or body; Expired keeps the read held.
        private TransportStatus ReadFrame(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation, out byte[] frame)
        {
            frame = null;
            while (true)
            {
                NativeIo io;
                lock (_gate) io = _readIo;
                if (io == null)
                {
                    TransportStatus admitted = Admit(cut, cancellation);
                    if (admitted != TransportStatus.Done) return admitted;
                    int want = _body == null ? _header.Length - _headerHave : _body.Length - _bodyHave;
                    io = Submit(Operation.Read, null, Math.Min(want, ChunkBytes));
                    if (io == null) return TransportStatus.Disconnected;
                    lock (_gate) _readIo = io;
                }
                TransportStatus settled = Settle(io, cut, cancellation);
                if (settled != TransportStatus.Done) return settled;
                lock (_gate) _readIo = null;
                if (!io.Succeeded || io.Transferred == 0)
                {
                    lock (_gate) _ended = true;
                    return TransportStatus.Disconnected;
                }
                if (_body == null)
                {
                    Array.Copy(io.Data, 0, _header, _headerHave, io.Transferred);
                    _headerHave += io.Transferred;
                    if (_headerHave < _header.Length) continue;
                    int length = _header[0] | (_header[1] << 8) | (_header[2] << 16) | (_header[3] << 24);
                    if (length < 0 || length > maxFrameBytes)
                    {
                        lock (_gate) _ended = true;
                        return TransportStatus.OverBound;
                    }
                    _body = new byte[length];
                    _bodyHave = 0;
                }
                else
                {
                    Array.Copy(io.Data, 0, _body, _bodyHave, io.Transferred);
                    _bodyHave += io.Transferred;
                }
                if (_bodyHave < _body.Length) continue;
                frame = _body;
                _body = null;
                _headerHave = 0;
                return TransportStatus.Done;
            }
        }

        // [Constraint] Waits for an earlier held write first, then writes the whole length-prefixed frame as one
        //   native operation; Expired keeps it held.
        private TransportStatus WriteFrame(byte[] frame, MonotonicCut cut, CancellationToken cancellation)
        {
            NativeIo held;
            lock (_gate) held = _writeIo;
            if (held != null)
            {
                TransportStatus earlier = Settle(held, cut, cancellation);
                if (earlier != TransportStatus.Done) return earlier;
                lock (_gate) _writeIo = null;
                if (!held.Succeeded || held.Transferred != held.Length)
                {
                    lock (_gate) _ended = true;
                    return TransportStatus.Disconnected;
                }
            }
            TransportStatus admitted = Admit(cut, cancellation);
            if (admitted != TransportStatus.Done) return admitted;
            byte[] bytes = new byte[4 + frame.Length];
            bytes[0] = (byte)frame.Length;
            bytes[1] = (byte)(frame.Length >> 8);
            bytes[2] = (byte)(frame.Length >> 16);
            bytes[3] = (byte)(frame.Length >> 24);
            Array.Copy(frame, 0, bytes, 4, frame.Length);
            NativeIo io = Submit(Operation.Write, bytes, bytes.Length);
            if (io == null) return TransportStatus.Disconnected;
            lock (_gate) _writeIo = io;
            TransportStatus settled = Settle(io, cut, cancellation);
            if (settled != TransportStatus.Done) return settled;
            lock (_gate) _writeIo = null;
            if (io.Succeeded && io.Transferred == io.Length) return TransportStatus.Done;
            lock (_gate) _ended = true;
            return TransportStatus.Disconnected;
        }

        // [Constraint] Done once the operation's record exists (its own success is read separately). The submitting
        //   caller records a completion it observes; when its cut lapses (Expired) or its token ends the wait
        //   (Disconnected, after cancelling the handle's I/O and ending admission) it hands the still-acting operation
        //   to one completer thread that waits for the native completion and records it. A later caller then waits
        //   for that record within its own cut.
        private TransportStatus Settle(NativeIo io, MonotonicCut cut, CancellationToken cancellation)
        {
            bool handedOff;
            lock (_gate) handedOff = io.HandedOff;
            CutEnd end = Await(handedOff ? io.Settled : io.Native, cut, cancellation, Timeout.InfiniteTimeSpan);
            if (end == CutEnd.None)
            {
                if (!handedOff) Complete(io);
                io.Settled.Dispose();
                return TransportStatus.Done;
            }
            if (end == CutEnd.Withdrawn)
            {
                lock (_gate) _ended = true;
                CancelAll();
            }
            if (!handedOff) HandOff(io);
            return end == CutEnd.Expired ? TransportStatus.Expired : TransportStatus.Disconnected;
        }

        // [Constraint] Waits for one signal, or (signal null) for pause; None when it came, otherwise how the cut
        //   ended, elapsed time read first. Readings and wakes come from the received TimeProvider.
        private CutEnd Await(WaitHandle signal, MonotonicCut cut, CancellationToken cancellation, TimeSpan pause)
        {
            long began = _time.GetTimestamp();
            using (var wake = new ManualResetEvent(false))
            using (ITimer timer = _time.CreateTimer(SetWake, wake, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan))
            {
                WaitHandle[] handles = signal == null
                    ? (cancellation.CanBeCanceled ? new WaitHandle[] { wake, cancellation.WaitHandle } : new WaitHandle[] { wake })
                    : (cancellation.CanBeCanceled ? new WaitHandle[] { signal, wake, cancellation.WaitHandle } : new WaitHandle[] { signal, wake });
                while (true)
                {
                    if (signal != null && signal.WaitOne(0)) return CutEnd.None;
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return end;
                    TimeSpan due = cut.Remaining(elapsed);
                    if (signal == null)
                    {
                        TimeSpan paused = _time.GetElapsedTime(began);
                        if (paused >= pause) return CutEnd.None;
                        if (pause - paused < due) due = pause - paused;
                    }
                    timer.Change(MonotonicCut.ArmInterval(due), Timeout.InfiniteTimeSpan);
                    WaitHandle.WaitAny(handles);
                    wake.Reset();
                }
            }
        }

        private static void SetWake(object state)
        {
            try { ((ManualResetEvent)state).Set(); }
            catch (ObjectDisposedException) { }
        }

        // [Constraint] Admits one native operation (counted as acting until its record exists) unless admission ended.
        //   A throw before the native call undoes that admission and frees what it allocated. Close may land between
        //   admission and the native call, before the operation exists for its CancelIoEx, so admission is read again
        //   once the call returns pending and an ended admission cancels that exact operation.
        private NativeIo Submit(Operation operation, byte[] outgoing, int length)
        {
            SafeFileHandle handle;
            lock (_gate)
            {
                if (_ended || _handle == null) return null;
                _acting++;
                handle = _handle;
            }
            NativeIo io = null;
            bool started;
            try
            {
                io = new NativeIo(operation, length);
                io.Handle = handle;
                io.Overlapped = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
                Marshal.StructureToPtr(new NativeOverlapped { EventHandle = io.Native.SafeWaitHandle.DangerousGetHandle() }, io.Overlapped, false);
                if (length > 0) io.Buffer = Marshal.AllocHGlobal(length);
                if (outgoing != null) Marshal.Copy(outgoing, 0, io.Buffer, length);
            }
            catch (Exception)
            {
                Abandon(io);
                throw;
            }
            if (operation == Operation.Connect) started = ConnectNamedPipe(handle, io.Overlapped);
            else if (operation == Operation.Read) started = ReadFile(handle, io.Buffer, length, IntPtr.Zero, io.Overlapped);
            else started = WriteFile(handle, io.Buffer, length, IntPtr.Zero, io.Overlapped);
            int error = started ? 0 : Marshal.GetLastWin32Error();
            if (!started && error != ErrorIoPending)
            {
                Record(io, operation == Operation.Connect && error == ErrorPipeConnected, 0, error);
                lock (_gate) io.HandedOff = true;
                return io;
            }
            bool ended;
            lock (_gate) ended = _ended;
            if (ended)
            {
                try { CancelIoEx(handle, io.Overlapped); }
                catch (ObjectDisposedException) { }
            }
            return io;
        }

        // [Constraint] Undoes an admission whose native call was never made.
        private void Abandon(NativeIo io)
        {
            if (io != null)
            {
                if (io.Buffer != IntPtr.Zero) Marshal.FreeHGlobal(io.Buffer);
                if (io.Overlapped != IntPtr.Zero) Marshal.FreeHGlobal(io.Overlapped);
                io.Native.Dispose();
                io.Settled.Dispose();
            }
            lock (_gate) _acting--;
            Release();
        }

        private void HandOff(NativeIo io)
        {
            lock (_gate) io.HandedOff = true;
            var completer = new Thread(() =>
            {
                io.Native.WaitOne();
                Complete(io);
            }) { IsBackground = true, Name = "Mega named-pipe completion" };
            completer.Start();
        }

        // [Constraint] Only after the operation's native event is set: reads its result without waiting.
        private void Complete(NativeIo io)
        {
            int transferred;
            bool succeeded = GetOverlappedResult(io.Handle, io.Overlapped, out transferred, false);
            Record(io, succeeded, transferred, succeeded ? 0 : Marshal.GetLastWin32Error());
        }

        // [Constraint] The one record of a native operation: copies what a read received, frees the operation's
        //   memory and event, stops counting it as acting and releases the handle when Close is waiting for that.
        private void Record(NativeIo io, bool succeeded, int transferred, int error)
        {
            if (io.Operation == Operation.Read && succeeded && transferred > 0)
            {
                io.Data = new byte[transferred];
                Marshal.Copy(io.Buffer, io.Data, 0, transferred);
            }
            if (io.Buffer != IntPtr.Zero) Marshal.FreeHGlobal(io.Buffer);
            Marshal.FreeHGlobal(io.Overlapped);
            io.Buffer = IntPtr.Zero;
            io.Overlapped = IntPtr.Zero;
            io.Native.Dispose();
            lock (_gate)
            {
                io.Succeeded = succeeded;
                io.Transferred = transferred;
                io.Error = error;
                _acting--;
            }
            io.Settled.Set();
            Release();
        }

        private void CancelAll()
        {
            SafeFileHandle handle;
            lock (_gate) handle = _handle;
            if (handle == null) return;
            try { CancelIoEx(handle, IntPtr.Zero); }
            catch (ObjectDisposedException) { }
        }

        private void Release()
        {
            SafeFileHandle handle;
            lock (_gate)
            {
                if (!_closing || _acting > 0 || _releaseClaimed) return;
                _releaseClaimed = true;
                handle = _handle;
            }
            if (handle != null) handle.Dispose();
            lock (_gate) _released = true;
            _releasedSignal.Set();
        }

        // [Constraint] The pipe peer's PID and creation time against expectedPeer; Unknown when either could not be
        //   read, never a match.
        private Identity Peer(bool host, ProcessRef expectedPeer, out int pid)
        {
            pid = 0;
            SafeFileHandle handle;
            lock (_gate) handle = _handle;
            uint peer;
            bool known = host ? GetNamedPipeClientProcessId(handle, out peer) : GetNamedPipeServerProcessId(handle, out peer);
            if (!known || peer == 0 || peer > int.MaxValue) return Identity.Unknown;
            pid = (int)peer;
            IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (process == IntPtr.Zero) return Identity.Unknown;
            try
            {
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) return Identity.Unknown;
                long startTicks = DateTime.FromFileTimeUtc(created).Ticks;
                return pid == expectedPeer.Pid && startTicks == expectedPeer.StartTime.UtcTicks ? Identity.Expected : Identity.Other;
            }
            finally
            {
                CloseHandle(process);
            }
        }

        // [Constraint] LaunchBootstrap.AuthenticationDigest's relation, recomputed here: ValueDigest.Of([credential]),
        //   case-sensitive. A digest that is not 64 lowercase hexadecimal characters is refused before any comparison;
        //   a well-formed one is compared over all 64 characters with one accumulator, no early mismatch return.
        internal static bool CredentialMatches(string credential, string authenticationDigest)
        {
            if (credential == null || !DigestShaped(authenticationDigest)) return false;
            string presented = ValueDigest.Of(ImmutableArray.Create(credential));
            if (presented.Length != authenticationDigest.Length) return false;
            int difference = 0;
            for (int i = 0; i < presented.Length; i++) difference |= presented[i] ^ authenticationDigest[i];
            return difference == 0;
        }

        internal static bool DigestShaped(string digest)
        {
            if (digest == null || digest.Length != 64) return false;
            for (int i = 0; i < digest.Length; i++)
            {
                char c = digest[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        private static byte[] Utf16(string text)
        {
            byte[] bytes = new byte[2 * text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                bytes[2 * i] = (byte)text[i];
                bytes[2 * i + 1] = (byte)(text[i] >> 8);
            }
            return bytes;
        }

        private static string Utf16(byte[] bytes)
        {
            if (bytes.Length % 2 != 0) return null;
            char[] text = new char[bytes.Length / 2];
            for (int i = 0; i < text.Length; i++) text[i] = (char)(bytes[2 * i] | (bytes[2 * i + 1] << 8));
            return new string(text);
        }

        private static bool UsableEndpoint(string endpoint)
        {
            return !string.IsNullOrEmpty(endpoint) && endpoint.IndexOf('\\') < 0 && endpoint.IndexOf('\0') < 0;
        }

        private static string PipePath(string endpoint)
        {
            return @"\\.\pipe\" + endpoint;
        }

        private enum Operation { Connect, Read, Write }

        private enum Identity { Expected, Other, Unknown }

        // [Constraint] One overlapped operation: its OVERLAPPED and buffer in unmanaged memory until its record, its
        //   native event, and Settled, set once by that record.
        private sealed class NativeIo
        {
            internal NativeIo(Operation operation, int length)
            {
                Operation = operation;
                Length = length;
            }

            internal readonly Operation Operation;
            internal readonly int Length;
            internal readonly ManualResetEvent Native = new ManualResetEvent(false);
            internal readonly ManualResetEvent Settled = new ManualResetEvent(false);
            internal IntPtr Overlapped;
            internal IntPtr Buffer;
            internal SafeFileHandle Handle;
            internal bool HandedOff;
            internal bool Succeeded;
            internal int Transferred;
            internal int Error;
            internal byte[] Data;
        }

        private const uint PipeAccessDuplex = 0x00000003;
        private const uint FileFlagOverlapped = 0x40000000;
        private const uint FileFlagFirstPipeInstance = 0x00080000;
        private const uint PipeRejectRemoteClients = 0x00000008;
        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint OpenExisting = 3;
        private const uint SecuritySqosPresent = 0x00100000;
        private const uint SecurityIdentification = 0x00010000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const int ErrorFileNotFound = 2;
        private const int ErrorPipeBusy = 231;
        private const int ErrorPipeConnected = 535;
        private const int ErrorIoPending = 997;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateNamedPipe(string name, uint openMode, uint pipeMode, uint maxInstances, uint outBuffer, uint inBuffer, uint defaultTimeout, IntPtr security);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ConnectNamedPipe(SafeFileHandle pipe, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int length, IntPtr read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, int length, IntPtr written, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr overlapped, out int transferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(SafeFileHandle pipe, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(SafeFileHandle pipe, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
