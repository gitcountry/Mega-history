//◆ Authenticates exact peer identities and carries length-prefixed pipe frames.
//◆ Best-known arts: authenticated IPC; exact process identity; owned handles.
//◇ Minimal sufficiency: one connection and framing transport; no broker service.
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
    //◆ One local overlapped byte pipe \\.\pipe\<endpoint>: the host creates its only instance (first
    //◆  instance, remote clients rejected, default security); the fixture opens it for read and write at
    //◆  identification level. Every frame is an int32 little-endian length and that many bytes. Handshake, after each
    //◆  side has checked the other's PID and start time (GetNamedPipeClientProcessId or ServerProcessId, then the
    //◆  process's creation time): the fixture's credential frame (raw UTF-16LE code units, at most HandshakeBytes),
    //◆  then the host's one-byte answer frame, 1 accepted or 0 refused. A credential frame of odd length or over the
    //◆  bound is a malformed shape: Refused. Any other answer frame (empty, longer, another byte) is Disconnected.
    //◆ Provider limit: the peer PID (and the start time read for it) is the named-pipe provider's
    //◆  attribution of the connected endpoint, not proof of every later writer's identity; the credential match stays
    //◆  an independent check.
    //◆ Native I/O goes through the framework's asynchronous PipeStream (BeginWaitForConnection,
    //◆  BeginRead, BeginWrite) over the handle created here. Each started operation is counted as acting and is
    //◆  ended by its own completion callback, which the framework invokes once the operation completes; the callback
    //◆  ends the operation, publishes its outcome, and only then stops counting it. A caller waits for that outcome
    //◆  within its own cut and token; one that leaves keeps the operation held, and no later call is needed. An
    //◆  operation whose start throws was never started and stops counting at once. The stream and handle are
    //◆  disposed exactly once, by whichever party ends the last acting operation, setup or cancellation after Close
    //◆  was asked (or by Close itself when none acts); Closed is published only after that disposal. Waits use the
    //◆  framework's WaitAsync and Delay over the received TimeProvider; nothing here owns an event, timer or thread.
    //◆ Mega registers no cancellation callback of its own. It reads the caller's token
    //◆  (IsCancellationRequested) at each admission and wait decision, and is woken by it only through the
    //◆  framework's registrations inside WaitAsync and Delay, which do short nonblocking notification; a token
    //◆  that ends a wait cancels the handle's I/O (CancelIoEx) on the waiting thread, itself counted as acting. An
    //◆  operation started after Close or a cancellation ended admission is cancelled the same way as soon as its start
    //◆  returns. Every Mega call that uses the pipe handle runs inside a counted setup, operation, start or
    //◆  cancellation, and none begins once the release is claimed.
    //◇ Both ends are blocking-mode (PIPE_WAIT) byte pipes, whose WriteFile completes only once every
    //◇ requested byte is written or it fails; the framework's EndWrite reports that failure and exposes no count,
    //◇ so a write that ends without failure transferred its whole frame.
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

        //◆ Ends one counted operation or setup; the last one to end after Close was asked releases.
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

        //◆ Under _gate: claims the one release once Close was asked and nothing acts.
        private bool ClaimRelease()
        {
            if (!_closing || _acting > 0 || _releaseClaimed) return false;
            _releaseClaimed = true;
            return true;
        }

        //◆ The one release: disposes the stream and, in its own guarded step, the handle it was made over
        //◆  (the handle alone when no stream was made), then publishes Closed as its last act. A disposal that throws
        //◆  certifies nothing: Closed is not published, so Close keeps answering Acting, and nothing escapes onto a
        //◆  framework thread.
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

        //◆ Wraps an adopted handle in the framework stream; a stream that cannot be made leaves the handle
        //◆  for the release. False when Close already ended admission.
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

        //◆ One frame, resuming the held read's partial header or body; Expired keeps the read held. An
        //◆  over-bound frame ends admission, except for the handshake's credential, whose 0 refusal is still written:
        //◆  there the read state is reset, and the stream is left unsynchronized, so its caller (Accept) must end the
        //◆  connection after that refusal; no later read is possible.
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

        //◆ Waits for an earlier held write first, then writes the whole length-prefixed frame as one
        //◆  operation; Expired keeps it held.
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

        //◆ Done once the operation's outcome is published (its own success is read separately). Expired
        //◆  leaves it held; a token that ended the wait cancels the handle's I/O and ends admission (Disconnected).
        private TransportStatus Settle(PipeOp op, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = WaitFor(op.Done.Task, cut, cancellation);
            if (end == CutEnd.None) return TransportStatus.Done;
            if (end == CutEnd.Expired) return TransportStatus.Expired;
            lock (_gate) _ended = true;
            CancelAll();
            return TransportStatus.Disconnected;
        }

        //◆ None once done completed, otherwise how the cut ended, elapsed time read first. Each wait is
        //◆  the framework's WaitAsync over the received clock; an early wake rechecks.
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

        //◆ One Connect retry pause of ConnectRetry, cut short by the cut or token.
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

        //◆ Starts one counted operation unless admission ended; null when it was not started (its start
        //◆  threw, so nothing acts for it). The starting call is counted too, until Begin has returned and its
        //◆  post-start check is done, so a completion callback that runs early (even inside Begin) cannot let the
        //◆  release happen while this call still uses the stream. After a start that returns, ended admission cancels
        //◆  it at once.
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

        //◆ The framework's one completion callback per started operation: ends it, publishes its outcome,
        //◆  then stops counting it (which may perform the release). Nothing escapes onto the framework's thread.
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

        //◆ The cancelling party is counted as acting for the whole native CancelIoEx call (its SafeHandle
        //◆  reference included), so the release, and Closed, cannot happen until that call has returned. Once the
        //◆  release is claimed there is nothing left to cancel and no call is made.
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

        //◆ The pipe peer's PID and creation time against expectedPeer; Unknown when either could not be
        //◆  read, never a match.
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

        //◆ Borrow the authenticated pin through the same release arbitration as pipe I/O.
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

        //◆ One started operation: its target buffer and the outcome its completion callback publishes.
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
