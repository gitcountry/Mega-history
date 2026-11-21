//◆ Scope: Authenticates exact peer identities and carries length-prefixed pipe frames.
using System;
using System.Collections.Immutable;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    Use one local overlapped byte pipe with first-instance creation, remote clients rejected and
    //◆               default security. The fixture opens at identification level. Frames are an int32 little-endian
    //◆               length followed by exactly that many bytes.
    //◆ Duty:
    //◆   Actor:      Pipe transport.
    //◆   Do:         Check the peer PID and creation time on each side before exchanging credentials. Send the bounded
    //◆               raw UTF-16LE credential and a one-byte host answer, 1 accepted or 0 refused. Refuse odd or
    //◆               over-bound credentials. A malformed answer frame disconnects.
    //◇ CiteReliedOnFact:
    //◇   Source:     Named-pipe peer PID and process creation time.
    //◇   Fact:       They identify the connected endpoint as attributed by the provider. Later writer identity is
    //◇               unproven, so credential matching remains an independent check.
    //◆ Invariant:    Count setup, start, asynchronous stream operations and native cancellation. End publishes an
    //◆               operation outcome before dropping its count. The last acting party after Close performs release
    //◆               exactly once. Closed follows actual stream and handle disposal.
    //◆ Duty:
    //◆   When:       The caller withdraws, Close ends admission, or a start returns after admission ended.
    //◆   Actor:      Pipe transport.
    //◆   Do:         Use counted CancelIoEx on the observing thread. Framework WaitAsync and Delay provide notification
    //◆               on the supplied clock. Keep completion and disposal owned without adding a caller-token callback,
    //◆               event, timer or thread.
    //◇ CiteReliedOnFact:
    //◇   Source:     PIPE_WAIT byte pipes and PipeStream.EndWrite.
    //◇   Fact:       WriteFile completes only after all bytes or failure. EndWrite exposes the failure and no count, so
    //◇               successful completion transferred the whole frame.
    internal sealed class NamedPipeTransport : ITransport
    {
        private const int HandshakeBytes = 65536;
        private const int AnswerBytes = 1;
        private const int PipeBufferBytes = 65536;
        private static readonly TimeSpan ConnectRetry = TimeSpan.FromMilliseconds(10);

        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly TaskCompletionSource<bool> _released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _used;
        private bool _authenticated;
        private bool _ended;
        private bool _closing;
        private bool _releaseClaimed;
        private int _acting;
        private int _peerPid;
        private SafePipeHandle _handle;
        private IntPtr _peerExitHandle;
        private PipeStream _stream;
        private PipeOp _readOp;
        private PipeOp _writeOp;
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
            IntPtr provisional = IntPtr.Zero;
            try
            {
                TransportStatus admitted = Admit(cut, cancellation);
                if (admitted != TransportStatus.Done) return Outcome(admitted);
                if (!UsableEndpoint(endpoint) || expectedPeer == null || !CredentialDigest.Shaped(authenticationDigest)) return Outcome(TransportStatus.Refused);
                SafePipeHandle created = CreateNamedPipe(PipePath(endpoint), PipeAccessDuplex | FileFlagOverlapped | FileFlagFirstPipeInstance, PipeRejectRemoteClients, 1, PipeBufferBytes, PipeBufferBytes, 0, IntPtr.Zero);
                if (created.IsInvalid)
                {
                    created.Dispose();
                    return Outcome(TransportStatus.Disconnected);
                }
                if (!Adopt(created, true)) return Outcome(TransportStatus.Disconnected);
                PipeOp connect = Start(Operation.Connect, null, 0, 0);
                if (connect == null) return Ended(TransportStatus.Disconnected);
                TransportStatus connected = Settle(connect, cut, cancellation);
                if (connected != TransportStatus.Done) return Outcome(connected);
                if (connect.Failure != null) return Ended(TransportStatus.Disconnected);
                int pid;
                Identity identity = Peer(true, expectedPeer, out pid, out provisional);
                if (identity == Identity.Unknown) return Ended(TransportStatus.Disconnected);
                if (identity == Identity.Other)
                {
                    WriteFrame(new byte[] { 0 }, cut, cancellation);
                    return Ended(TransportStatus.Refused);
                }
                byte[] presented;
                TransportStatus read = ReadFrame(HandshakeBytes, false, cut, cancellation, out presented);
                if (read != TransportStatus.Done && read != TransportStatus.OverBound) return Ended(read == TransportStatus.Expired ? TransportStatus.Expired : TransportStatus.Disconnected);
                string credential = read == TransportStatus.Done ? Utf16(presented) : null;
                if (credential == null || !CredentialDigest.Matches(credential, authenticationDigest))
                {
                    WriteFrame(new byte[] { 0 }, cut, cancellation);
                    return Ended(TransportStatus.Refused);
                }
                TransportStatus answered = WriteFrame(new byte[] { 1 }, cut, cancellation);
                if (answered != TransportStatus.Done) return Ended(answered);
                TransportOutcome accepted = Authenticated(pid, provisional);
                if (accepted.Status == TransportStatus.Done) provisional = IntPtr.Zero;
                return accepted;
            }
            finally
            {
                if (provisional != IntPtr.Zero) CloseHandle(provisional);
                EndActing();
            }
        }

        public TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!BeginSetup()) return Outcome(TransportStatus.Disconnected);
            try
            {
                if (!UsableEndpoint(endpoint) || expectedPeer == null || credential == null) return Outcome(TransportStatus.Refused);
                SafePipeHandle opened;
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
                    if (error == ErrorFileNotFound && ExpectedLifetimeEnded(expectedPeer))
                    {
                        admitted = Admit(cut, cancellation);
                        return Outcome(admitted == TransportStatus.Done ? TransportStatus.Disconnected : admitted);
                    }
                    CutEnd paused = Pause(cut, cancellation);
                    if (paused == CutEnd.Expired) return Outcome(TransportStatus.Expired);
                    if (paused == CutEnd.Withdrawn) return Outcome(TransportStatus.Disconnected);
                }
                if (!Adopt(opened, false)) return Outcome(TransportStatus.Disconnected);
                int pid;
                Identity identity = Peer(false, expectedPeer, out pid, out _);
                if (identity == Identity.Unknown) return Ended(TransportStatus.Disconnected);
                if (identity == Identity.Other) return Ended(TransportStatus.Refused);
                TransportStatus presented = WriteFrame(Utf16(credential), cut, cancellation);
                if (presented != TransportStatus.Done) return Ended(presented);
                byte[] answer;
                TransportStatus read = ReadFrame(AnswerBytes, true, cut, cancellation, out answer);
                if (read != TransportStatus.Done) return Ended(read == TransportStatus.Expired ? TransportStatus.Expired : TransportStatus.Disconnected);
                if (answer.Length == 1 && answer[0] == 1) return Authenticated(pid);
                return Ended(answer.Length == 1 && answer[0] == 0 ? TransportStatus.Refused : TransportStatus.Disconnected);
            }
            finally
            {
                EndActing();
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
            TransportStatus status = ReadFrame(maxFrameBytes, true, cut, cancellation, out frame);
            return new TransportRead(status, frame);
        }

        public TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation)
        {
            bool cancel;
            bool release;
            lock (_gate)
            {
                _closing = true;
                _ended = true;
                cancel = _acting > 0;
                release = ClaimRelease();
            }
            if (cancel) CancelAll();
            if (release) ReleaseNow();
            WaitFor(_released.Task, cut, cancellation);
            return _released.Task.IsCompleted ? TransportCloseStatus.Closed : TransportCloseStatus.Acting;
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

        //◆ Invariant:    The last counted operation or setup to end after Close releases the connection.
        private void EndActing()
        {
            bool release;
            lock (_gate)
            {
                _acting--;
                release = ClaimRelease();
            }
            if (release) ReleaseNow();
        }

        //◆ Precondition: Hold _gate and claim release only after Close when no work acts.
        private bool ClaimRelease()
        {
            if (!_closing || _acting > 0 || _releaseClaimed) return false;
            _releaseClaimed = true;
            return true;
        }

        //◆ Duty:
        //◆   Actor:      Pipe transport.
        //◆   Do:         Dispose the stream and handle in guarded steps. Publish Closed only if both applicable
        //◆               disposals complete. Contain disposal failure and keep the join unconfirmed.
        private void ReleaseNow()
        {
            PipeStream stream;
            SafePipeHandle handle;
            IntPtr peer;
            lock (_gate)
            {
                stream = _stream;
                handle = _handle;
                peer = _peerExitHandle;
                _peerExitHandle = IntPtr.Zero;
            }
            bool disposed = true;
            try { if (stream != null) stream.Dispose(); }
            catch (Exception) { disposed = false; }
            try { if (handle != null) handle.Dispose(); }
            catch (Exception) { disposed = false; }
            if (peer != IntPtr.Zero && !CloseHandle(peer)) disposed = false;
            if (disposed) _released.TrySetResult(true);
        }

        private bool Open(bool authenticated)
        {
            lock (_gate) return (_authenticated || !authenticated) && !_ended;
        }

        //◆ Invariant:    An adopted handle stays owned for release if stream construction fails. Adoption refuses after
        //◆               admission closes.
        private bool Adopt(SafePipeHandle handle, bool host)
        {
            lock (_gate) _handle = handle;
            PipeStream stream;
            try
            {
                stream = host ? (PipeStream)new NamedPipeServerStream(PipeDirection.InOut, true, false, handle) : new NamedPipeClientStream(PipeDirection.InOut, true, true, handle);
            }
            catch (Exception)
            {
                lock (_gate) _ended = true;
                return false;
            }
            lock (_gate)
            {
                _stream = stream;
                return !_ended;
            }
        }

        private TransportOutcome Authenticated(int pid, IntPtr exitHandle = default(IntPtr))
        {
            lock (_gate)
            {
                if (_ended) return new TransportOutcome(TransportStatus.Disconnected, 0);
                _peerExitHandle = exitHandle;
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

        //◆ Invariant:    Resume a held read's partial header or body. Expired keeps it held. An over-bound read closes
        //◆               admission, except that Accept first writes the credential refusal and then closes the
        //◆               unsynchronized stream.
        private TransportStatus ReadFrame(int maxFrameBytes, bool endOnOverBound, MonotonicCut cut, CancellationToken cancellation, out byte[] frame)
        {
            frame = null;
            while (true)
            {
                PipeOp op;
                lock (_gate) op = _readOp;
                if (op == null)
                {
                    TransportStatus admitted = Admit(cut, cancellation);
                    if (admitted != TransportStatus.Done) return admitted;
                    op = _body == null
                        ? Start(Operation.Read, _header, _headerHave, _header.Length - _headerHave)
                        : Start(Operation.Read, _body, _bodyHave, _body.Length - _bodyHave);
                    if (op == null) return Ended(TransportStatus.Disconnected).Status;
                    lock (_gate) _readOp = op;
                }
                TransportStatus settled = Settle(op, cut, cancellation);
                if (settled != TransportStatus.Done) return settled;
                lock (_gate) _readOp = null;
                if (op.Failure != null || op.Transferred == 0) return Ended(TransportStatus.Disconnected).Status;
                if (op.Buffer == _header)
                {
                    _headerHave += op.Transferred;
                    if (_headerHave < _header.Length) continue;
                    int length = _header[0] | (_header[1] << 8) | (_header[2] << 16) | (_header[3] << 24);
                    if (length < 0 || length > maxFrameBytes)
                    {
                        if (endOnOverBound) return Ended(TransportStatus.OverBound).Status;
                        _headerHave = 0;
                        return TransportStatus.OverBound;
                    }
                    _body = new byte[length];
                    _bodyHave = 0;
                }
                else _bodyHave += op.Transferred;
                if (_bodyHave < _body.Length) continue;
                frame = _body;
                _body = null;
                _headerHave = 0;
                return TransportStatus.Done;
            }
        }

        //◆ Invariant:    An earlier held write completes before a whole new frame begins. Expired retains the held
        //◆               write.
        private TransportStatus WriteFrame(byte[] frame, MonotonicCut cut, CancellationToken cancellation)
        {
            PipeOp held;
            lock (_gate) held = _writeOp;
            if (held != null)
            {
                TransportStatus earlier = Settle(held, cut, cancellation);
                if (earlier != TransportStatus.Done) return earlier;
                lock (_gate) _writeOp = null;
                if (held.Failure != null) return Ended(TransportStatus.Disconnected).Status;
            }
            TransportStatus admitted = Admit(cut, cancellation);
            if (admitted != TransportStatus.Done) return admitted;
            byte[] bytes = new byte[4 + frame.Length];
            bytes[0] = (byte)frame.Length;
            bytes[1] = (byte)(frame.Length >> 8);
            bytes[2] = (byte)(frame.Length >> 16);
            bytes[3] = (byte)(frame.Length >> 24);
            Array.Copy(frame, 0, bytes, 4, frame.Length);
            PipeOp op = Start(Operation.Write, bytes, 0, bytes.Length);
            if (op == null) return Ended(TransportStatus.Disconnected).Status;
            lock (_gate) _writeOp = op;
            TransportStatus settled = Settle(op, cut, cancellation);
            if (settled != TransportStatus.Done) return settled;
            lock (_gate) _writeOp = null;
            if (op.Failure == null) return TransportStatus.Done;
            return Ended(TransportStatus.Disconnected).Status;
        }

        //◆ BoundInference:
        //◆   From:       A wait result for a native operation.
        //◆   Warrants:   Done admits a published outcome under the original cut, independent of success. Expired
        //◆               leaves it held even if bytes already crossed. A token-ended unfinished wait cancels native
        //◆               I/O and disconnects admission.
        private TransportStatus Settle(PipeOp op, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = WaitFor(op.Done.Task, cut, cancellation);
            if (end == CutEnd.None)
                return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp))
                    ? TransportStatus.Expired : TransportStatus.Done;
            if (end == CutEnd.Expired) return TransportStatus.Expired;
            lock (_gate) _ended = true;
            CancelAll();
            return TransportStatus.Disconnected;
        }

        //◆ Invariant:    Completion returns None. Otherwise determine elapsed before withdrawal and recheck after an
        //◆               early framework wake.
        private CutEnd WaitFor(Task done, MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                if (done.IsCompleted) return CutEnd.None;
                TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested);
                if (end != CutEnd.None) return end;
                Task waiter = done.WaitAsync(MonotonicCut.ArmInterval(cut.Remaining(elapsed)), _time, cancellation);
                try { waiter.Wait(); }
                catch (AggregateException) { }
            }
        }

        private CutEnd Pause(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
            CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return end;
            TimeSpan pause = cut.Remaining(elapsed) < ConnectRetry ? cut.Remaining(elapsed) : ConnectRetry;
            Task delay = _time.Delay(MonotonicCut.ArmInterval(pause), cancellation);
            try { delay.Wait(); }
            catch (AggregateException) { }
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count the start call separately until Begin and its post-start check return.
        //◇   Because:    An inline completion cannot release the stream while Begin still uses it.
        //◆ Invariant:    A thrown start leaves no started operation. After a returning start, cancel immediately if
        //◆               admission ended.
        private PipeOp Start(Operation operation, byte[] buffer, int offset, int count)
        {
            PipeStream stream;
            lock (_gate)
            {
                if (_ended || _stream == null) return null;
                _acting += 2;
                stream = _stream;
            }
            PipeOp op;
            try
            {
                op = new PipeOp(operation, buffer);
                if (operation == Operation.Connect) ((NamedPipeServerStream)stream).BeginWaitForConnection(Completed, op);
                else if (operation == Operation.Read) stream.BeginRead(buffer, offset, count, Completed, op);
                else stream.BeginWrite(buffer, offset, count, Completed, op);
            }
            catch (Exception)
            {
                EndActing();
                EndActing();
                return null;
            }
            try
            {
                bool ended;
                lock (_gate) ended = _ended;
                if (ended) CancelAll();
            }
            finally
            {
                EndActing();
            }
            return op;
        }

        //◆ Duty:
        //◆   Actor:      Framework completion callback.
        //◆   Do:         End the native operation, publish its outcome and then drop its acting count. Contain
        //◆               exceptions on the framework thread.
        private void Completed(IAsyncResult result)
        {
            var op = (PipeOp)result.AsyncState;
            PipeStream stream;
            lock (_gate) stream = _stream;
            try
            {
                if (op.Operation == Operation.Connect) ((NamedPipeServerStream)stream).EndWaitForConnection(result);
                else if (op.Operation == Operation.Read) op.Transferred = stream.EndRead(result);
                else stream.EndWrite(result);
            }
            catch (Exception failure)
            {
                op.Failure = failure;
            }
            op.Done.TrySetResult(true);
            EndActing();
        }

        //◆ Invariant:    CancelIoEx and its SafeHandle borrow count as acting until they return. Once release is
        //◆               claimed, cancellation makes no native call.
        private void CancelAll()
        {
            SafePipeHandle handle;
            lock (_gate)
            {
                if (_releaseClaimed || _handle == null) return;
                _acting++;
                handle = _handle;
            }
            try { CancelIoEx(handle, IntPtr.Zero); }
            catch (ObjectDisposedException) { }
            finally { EndActing(); }
        }

        //◆ BoundInference:
        //◆   From:       True for an absent endpoint's expected lifetime.
        //◆   Warrants:   Its positive PID is absent, its creation differs, or the same lifetime signals exit.
        //◆   LeavesOpen: Native observation failures, which leave ordinary bounded connection retry in force.
        private static bool ExpectedLifetimeEnded(ProcessRef expected)
        {
            if (expected.Pid <= 0) return false;
            IntPtr process = OpenProcess(ProcessQueryLimitedInformation | Synchronize, false, expected.Pid);
            if (process == IntPtr.Zero) return Marshal.GetLastWin32Error() == ErrorInvalidParameter;
            try
            {
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) return false;
                if (DateTime.FromFileTimeUtc(created).Ticks != expected.StartTime.UtcTicks) return true;
                return WaitForSingleObject(process, 0) == 0;
            }
            finally { CloseHandle(process); }
        }

        //◆ BoundInference:
        //◆   From:       Peer identity lookup returning Unknown.
        //◆   Warrants:   PID or creation time was unreadable, leaving the match unproven.
        private Identity Peer(bool host, ProcessRef expectedPeer, out int pid, out IntPtr exitHandle)
        {
            pid = 0;
            exitHandle = IntPtr.Zero;
            SafePipeHandle handle;
            lock (_gate) handle = _handle;
            uint peer;
            bool known;
            try { known = host ? GetNamedPipeClientProcessId(handle, out peer) : GetNamedPipeServerProcessId(handle, out peer); }
            catch (ObjectDisposedException) { return Identity.Unknown; }
            if (!known || peer == 0 || peer > int.MaxValue) return Identity.Unknown;
            pid = (int)peer;
            IntPtr process = host
                ? OpenProcess(ProcessQueryLimitedInformation | Synchronize, false, pid) : IntPtr.Zero;
            bool canObserveExit = process != IntPtr.Zero;
            if (!canObserveExit) process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (process == IntPtr.Zero) return Identity.Unknown;
            try
            {
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) return Identity.Unknown;
                long startTicks = DateTime.FromFileTimeUtc(created).Ticks;
                if (pid != expectedPeer.Pid || startTicks != expectedPeer.StartTime.UtcTicks) return Identity.Other;
                if (canObserveExit) exitHandle = process;
                return Identity.Expected;
            }
            finally
            {
                if (exitHandle == IntPtr.Zero) CloseHandle(process);
            }
        }

        //◆ Invariant:    Authenticated pin observation borrows through the same release arbitration as pipe I/O.
        public bool TryReadPeerExit(out DateTimeOffset? exitTime, uint waitMilliseconds = 0)
        {
            exitTime = null;
            IntPtr peer;
            lock (_gate)
            {
                peer = _peerExitHandle;
                if (_closing || peer == IntPtr.Zero) return false;
                _acting++;
            }
            try
            {
                if (WaitForSingleObject(peer, Math.Min(waitMilliseconds, 20u)) != 0) return false;
                if (GetProcessTimes(peer, out _, out long exited, out _, out _) && exited > 0)
                    exitTime = new DateTimeOffset(DateTime.FromFileTimeUtc(exited));
                return true;
            }
            finally { EndActing(); }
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

        private sealed class PipeOp
        {
            internal PipeOp(Operation operation, byte[] buffer)
            {
                Operation = operation;
                Buffer = buffer;
            }

            internal readonly Operation Operation;
            internal readonly byte[] Buffer;
            internal readonly TaskCompletionSource<bool> Done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal int Transferred;
            internal Exception Failure;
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
        private const uint Synchronize = 0x00100000;
        private const int ErrorFileNotFound = 2;
        private const int ErrorInvalidParameter = 87;
        private const int ErrorPipeBusy = 231;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafePipeHandle CreateNamedPipe(string name, uint openMode, uint pipeMode, uint maxInstances, uint outBuffer, uint inBuffer, uint defaultTimeout, IntPtr security);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafePipeHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(SafePipeHandle file, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
