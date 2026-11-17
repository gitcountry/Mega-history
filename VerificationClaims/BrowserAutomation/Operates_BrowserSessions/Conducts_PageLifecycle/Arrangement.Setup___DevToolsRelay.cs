//◆ Scope: Owns and joins the DevTools relay and can withhold one chosen reply or connection boundary.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Launch through the Job arrangement, then point the profile's DevTools port file at a loopback
    //◆               relay before Launch returns, so the provider connects through it. Every other call is the
    //◆               Job arrangement's own.
    //◆   Excludes:   Any change to the launched process, its arguments or its containment.
    //◇ CiteReliedOnFact:
    //◇   Source:     Chrome remote debugging with --remote-debugging-port=0
    //◇   Fact:       Chrome writes the chosen port and the browser target path as the first two lines of
    //◇               DevToolsActivePort in the profile once it listens, and does not write that file again.
    internal sealed class RelayedChrome : IOwnedProcessControl, IDisposable
    {
        private const string UserDataDir = "--user-data-dir=";
        private static readonly TimeSpan PortFileWait = TimeSpan.FromSeconds(30);
        private readonly JobLaunchedChrome _launched;
        private readonly Action<DevToolsRelay> _prepared;
        private DevToolsRelay _relay;

        //◆ Invariant:    A case's preparation runs on the new relay before the port file names it, so it applies from
        //◆               the driver's first request.
        internal RelayedChrome(JobLaunchedChrome launched, Action<DevToolsRelay> prepared = null)
        {
            _launched = launched;
            _prepared = prepared;
        }

        //◆ BoundInference:
        //◆   From:       Relay
        //◆   Warrants:   The relay the provider was pointed at. Null when Chrome wrote no port file in time, so the
        //◆               provider then connects to Chrome directly.
        internal DevToolsRelay Relay { get { return Volatile.Read(ref _relay); } }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            LaunchResult result = _launched.Launch(request, cancellation);
            if (result == null || result.Status != LaunchStatus.Launched) return result;
            string profile = null;
            foreach (string argument in request.Arguments)
            {
                if (argument.StartsWith(UserDataDir, StringComparison.Ordinal)) profile = argument.Substring(UserDataDir.Length);
            }
            if (profile == null) return result;
            string file = Path.Combine(profile, "DevToolsActivePort");
            DateTime deadline = DateTime.UtcNow + PortFileWait;
            while (DateTime.UtcNow < deadline)
            {
                string[] lines = Lines(file);
                int port;
                if (lines != null && lines.Length >= 2 && int.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port))
                {
                    PrepareRelay(port, file, lines[1].Trim());
                    return result;
                }
                Thread.Sleep(20);
            }
            return result;
        }

        internal void PrepareRelay(int port, string file, string target)
        {
            var relay = new DevToolsRelay(port);
            try
            {
                if (_prepared != null) _prepared(relay);
                File.WriteAllText(file, relay.Port.ToString(CultureInfo.InvariantCulture) + "\n" + target + "\n");
                Volatile.Write(ref _relay, relay);
            }
            catch (Exception setup)
            {
                try { relay.Dispose(); }
                catch (Exception cleanup) { throw new AggregateException("relay setup and cleanup failed", setup, cleanup); }
                throw;
            }
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            return _launched.Register(request, cancellation);
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            return _launched.Intervene(request, cancellation);
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            return _launched.Retire(request, cancellation);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            return _launched.ReleaseExited(process, cut, cancellation);
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            return _launched.ObserveContainedMembers(scope, cut, cancellation);
        }

        public void Dispose()
        {
            DevToolsRelay relay = Relay;
            if (relay != null) relay.Dispose();
        }

        private static string[] Lines(string file)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllLines(file) : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    //◆ Invariant:    Bytes pass unchanged and in order in each direction, one whole WebSocket frame at a time,
    //◆               except the driver's compression offer, which is removed from its handshake, and the one reply
    //◆               a case chose to withhold: its bytes are written later, unchanged, or never. The relay never
    //◆               answers in Chrome's place and never changes a DevTools message.
    //◆ Scope:
    //◆   Covers:     The driver's loopback connections to Chrome's DevTools port. Requests are read for their
    //◆               method and id, replies for their id and Chrome's events for their method, from the first
    //◆               bytes of each unfragmented text frame.
    //◆   Excludes:   Fragmented messages; Chrome and the driver send none on this route.
    internal sealed class DevToolsRelay : IDisposable
    {
        private const int Inspected = 512;
        private static readonly Regex RequestId = new Regex("^\\{\"id\":(\\d+),", RegexOptions.CultureInvariant);
        private static readonly Regex Method = new Regex("\"method\":\"([^\"]+)\"", RegexOptions.CultureInvariant);
        private static readonly Regex ExtensionOffer = new Regex("^Sec-WebSocket-Extensions:[^\\r\\n]*\\r\\n",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
        private readonly object _gate = new object();
        private readonly TcpListener _listener;
        private readonly int _chrome;
        private readonly Action _beforeServe;
        private readonly List<string> _sent = new List<string>();
        private readonly Dictionary<string, int> _received = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<TcpClient> _sockets = new List<TcpClient>();
        private readonly List<Thread> _activities = new List<Thread>();
        private readonly List<Exception> _faults = new List<Exception>();
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(10);
        private string _holdMethod;
        private Func<string, bool> _releaseBefore;
        private long _heldId = -1;
        private byte[] _held;
        private ClientWriter _heldTo;
        private bool _released;
        private bool _disposed;

        internal DevToolsRelay(int chrome, Action beforeServe = null)
        {
            _chrome = chrome;
            _beforeServe = beforeServe;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            try { StartActivity(Accept, "Mega test DevTools relay"); }
            catch (Exception) { _listener.Stop(); throw; }
        }

        internal int Port { get; }
        internal bool IsClosing { get { lock (_gate) return _disposed; } }

        //◆ BoundInference:
        //◆   From:       Sent
        //◆   Warrants:   How many requests with that method the driver sent to Chrome through this relay.
        internal int Sent(string method)
        {
            lock (_gate)
            {
                int count = 0;
                foreach (string each in _sent)
                {
                    if (each == method) count++;
                }
                return count;
            }
        }

        //◆ BoundInference:
        //◆   From:       Received
        //◆   Warrants:   How many events with that method Chrome sent through this relay, each counted before it
        //◆               is passed on: an event not yet counted has not reached the driver. Replies are not counted.
        internal int Received(string method)
        {
            lock (_gate)
            {
                int count;
                return _received.TryGetValue(method, out count) ? count : 0;
            }
        }

        //◆ Invariant:    Withhold the reply to the next request with this method, and only that one.
        internal void HoldNextReply(string method)
        {
            lock (_gate) _holdMethod = method;
        }

        //◆ BoundInference:
        //◆   From:       Holding
        //◆   Warrants:   Chrome answered the chosen request and the driver has not been given that answer.
        internal bool Holding { get { lock (_gate) return _held != null; } }

        internal bool Released { get { lock (_gate) return _released; } }

        //◆ Invariant:    Give the withheld reply to the driver now, or let it pass when it arrives.
        internal void Release()
        {
            byte[] held;
            ClientWriter to;
            lock (_gate)
            {
                _released = true;
                held = _held;
                to = _heldTo;
                _held = null;
            }
            if (held != null) to.Write(held);
        }

        //◆ Invariant:    Release the withheld reply just before the first later request whose method matches is
        //◆               passed on to Chrome, so the driver reads that reply before Chrome sees that request.
        internal void ReleaseBefore(Func<string, bool> method)
        {
            lock (_gate) _releaseBefore = method;
        }

        internal string Describe()
        {
            lock (_gate)
            {
                int from = _sent.Count > 12 ? _sent.Count - 12 : 0;
                return "relay held-id=" + _heldId.ToString(CultureInfo.InvariantCulture) + " holding=" + (_held != null)
                    + " released=" + _released + " last-requests=[" + string.Join(",", _sent.GetRange(from, _sent.Count - from)) + "]";
            }
        }

        public void Dispose()
        {
            TcpClient[] sockets;
            Thread[] activities;
            lock (_gate)
            {
                _disposed = true;
                sockets = _sockets.ToArray();
                activities = _activities.ToArray();
            }
            var failures = new List<Exception>();
            try { _listener.Stop(); }
            catch (Exception failure) { failures.Add(failure); }
            foreach (TcpClient socket in sockets) Close(socket);
            var elapsed = Stopwatch.StartNew();
            foreach (Thread activity in activities)
            {
                TimeSpan left = JoinBound - elapsed.Elapsed;
                if (!activity.Join(left > TimeSpan.Zero ? left : TimeSpan.Zero))
                    failures.Add(new InvalidOperationException("relay activity did not join: " + activity.Name));
            }
            lock (_gate) failures.AddRange(_faults);
            if (failures.Count != 0) throw new AggregateException("relay cleanup failed", failures);
        }

        //◆ Invariant: Admission and retention precede Start under the same gate that ends activity admission.
        private void StartActivity(ThreadStart body, string name)
        {
            lock (_gate)
            {
                if (_disposed) return;
                var activity = new Thread(() =>
                {
                    try { body(); }
                    catch (Exception fault) { RecordFault(fault); }
                }) { IsBackground = true, Name = name };
                _activities.Add(activity);
                try { activity.Start(); }
                catch (Exception) { _activities.Remove(activity); throw; }
            }
        }

        private void RecordFault(Exception fault)
        {
            lock (_gate)
            {
                //◆ Invariant: Peer shutdown and disposal end the byte relay; other failures remain observable.
                if (_disposed || fault is IOException || fault is SocketException || fault is ObjectDisposedException) return;
                _faults.Add(fault);
            }
        }

        private void Accept()
        {
            while (true)
            {
                TcpClient driver;
                try { driver = _listener.AcceptTcpClient(); }
                catch (Exception fault) { RecordFault(fault); return; }
                lock (_gate)
                {
                    if (_disposed)
                    {
                        Close(driver);
                        return;
                    }
                    _sockets.Add(driver);
                }
                StartActivity(() =>
                {
                    if (_beforeServe != null) _beforeServe();
                    Serve(driver);
                }, "Mega test DevTools relay connection");
            }
        }

        private void Serve(TcpClient driver)
        {
            var chrome = new TcpClient();
            lock (_gate)
            {
                if (_disposed) { Close(driver); Close(chrome); return; }
                _sockets.Add(chrome);
            }
            try
            {
                driver.NoDelay = true;
                chrome.NoDelay = true;
                chrome.Connect(IPAddress.Loopback, _chrome);
                NetworkStream fromDriver = driver.GetStream();
                NetworkStream fromChrome = chrome.GetStream();
                byte[] request = Headers(fromDriver);
                if (request == null) return;
                request = Uncompressed(request);
                fromChrome.Write(request, 0, request.Length);
                byte[] response = Headers(fromChrome);
                if (response == null) return;
                var toDriver = new ClientWriter(fromDriver);
                toDriver.Write(response);
                bool upgraded = Encoding.ASCII.GetString(response).StartsWith("HTTP/1.1 101", StringComparison.Ordinal);
                StartActivity(() => Requests(fromDriver, fromChrome, upgraded, driver, chrome), "Mega test DevTools relay requests");
                Replies(fromChrome, toDriver, upgraded);
            }
            catch (Exception fault) { RecordFault(fault); }
            finally
            {
                Close(driver);
                Close(chrome);
            }
        }

        private void Requests(Stream from, Stream to, bool upgraded, TcpClient driver, TcpClient chrome)
        {
            try
            {
                while (true)
                {
                    Frame frame = upgraded ? Frame.Read(from) : Frame.Raw(from);
                    if (frame == null) return;
                    string method = frame.Text == null ? null : Captured(Method, frame.Text);
                    byte[] release = null;
                    ClientWriter releaseTo = null;
                    if (method != null)
                    {
                        string id = Captured(RequestId, frame.Text);
                        lock (_gate)
                        {
                            _sent.Add(method);
                            if (_holdMethod == method && id != null)
                            {
                                _heldId = long.Parse(id, CultureInfo.InvariantCulture);
                                _holdMethod = null;
                            }
                            if (_releaseBefore != null && _releaseBefore(method))
                            {
                                _releaseBefore = null;
                                _released = true;
                                release = _held;
                                releaseTo = _heldTo;
                                _held = null;
                            }
                        }
                    }
                    if (release != null) releaseTo.Write(release);
                    to.Write(frame.Bytes, 0, frame.Bytes.Length);
                }
            }
            catch (Exception fault) { RecordFault(fault); }
            finally
            {
                Close(driver);
                Close(chrome);
            }
        }

        private void Replies(Stream from, ClientWriter to, bool upgraded)
        {
            while (true)
            {
                Frame frame = upgraded ? Frame.Read(from) : Frame.Raw(from);
                if (frame == null) return;
                string id = frame.Text == null ? null : Captured(RequestId, frame.Text);
                bool hold = false;
                string evented = frame.Text == null || id != null ? null : Captured(Method, frame.Text);
                if (evented != null)
                {
                    lock (_gate)
                    {
                        int count;
                        _received.TryGetValue(evented, out count);
                        _received[evented] = count + 1;
                    }
                }
                if (id != null)
                {
                    long answered = long.Parse(id, CultureInfo.InvariantCulture);
                    lock (_gate)
                    {
                        if (answered == _heldId && !_released && _held == null)
                        {
                            _held = frame.Bytes;
                            _heldTo = to;
                            hold = true;
                        }
                    }
                }
                if (!hold) to.Write(frame.Bytes);
            }
        }

        private static string Captured(Regex shape, string text)
        {
            Match match = shape.Match(text);
            return match.Success ? match.Groups[1].Value : null;
        }

        //◆ Invariant:    Read one HTTP head through its blank line, byte by byte, so no frame byte is consumed.
        private static byte[] Headers(Stream from)
        {
            var head = new List<byte>();
            while (head.Count < 65536)
            {
                int next = from.ReadByte();
                if (next < 0) return null;
                head.Add((byte)next);
                int n = head.Count;
                if (n >= 4 && head[n - 4] == '\r' && head[n - 3] == '\n' && head[n - 2] == '\r' && head[n - 1] == '\n') return head.ToArray();
            }
            return null;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Remove the driver's permessage-deflate offer from its handshake before Chrome reads it.
        //◇   Because:    Chrome then compresses every message it sends, and one compressed window spans them all:
        //◇               a reply's id could not be read, and a withheld reply written later would break the
        //◇               driver's inflation. Without the offer neither side compresses.
        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Playwright driver 1.63.0, WebSocketTransport
        //◇   Fact:       It offers permessage-deflate and compresses only its own messages of 10 KB or more; a
        //◇               handshake answer without the extension leaves the connection uncompressed both ways.
        private static byte[] Uncompressed(byte[] head)
        {
            return Encoding.ASCII.GetBytes(ExtensionOffer.Replace(Encoding.ASCII.GetString(head), ""));
        }

        private static void Close(TcpClient socket)
        {
            try { socket.Close(); }
            catch (Exception) { }
        }

        //◆ Invariant:    One whole frame per write, so a released reply never lands inside another frame.
        private sealed class ClientWriter
        {
            private readonly object _write = new object();
            private readonly Stream _to;

            internal ClientWriter(Stream to)
            {
                _to = to;
            }

            //◆ Invariant:    A write to a connection that already closed is dropped; the driver is gone.
            internal void Write(byte[] bytes)
            {
                try
                {
                    lock (_write) _to.Write(bytes, 0, bytes.Length);
                }
                catch (IOException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }

        private sealed class Frame
        {
            private Frame(byte[] bytes, string text)
            {
                Bytes = bytes;
                Text = text;
            }

            internal byte[] Bytes { get; }

            //◆ BoundInference:
            //◆   From:       Text
            //◆   Warrants:   The first bytes of an unfragmented, uncompressed text frame's payload, unmasked. Null for
            //◆               any other frame.
            internal string Text { get; }

            internal static Frame Read(Stream from)
            {
                byte[] head = Exactly(from, 2);
                if (head == null) return null;
                int short7 = head[1] & 0x7F;
                byte[] extended = Exactly(from, short7 == 126 ? 2 : short7 == 127 ? 8 : 0);
                if (extended == null) return null;
                long length = short7 < 126 ? short7 : 0;
                foreach (byte each in extended) length = (length << 8) | each;
                if (length > int.MaxValue / 2) throw new InvalidDataException("a DevTools frame of " + length + " bytes");
                byte[] mask = Exactly(from, (head[1] & 0x80) != 0 ? 4 : 0);
                if (mask == null) return null;
                byte[] payload = Exactly(from, (int)length);
                if (payload == null) return null;
                var bytes = new byte[head.Length + extended.Length + mask.Length + payload.Length];
                Buffer.BlockCopy(head, 0, bytes, 0, head.Length);
                Buffer.BlockCopy(extended, 0, bytes, head.Length, extended.Length);
                Buffer.BlockCopy(mask, 0, bytes, head.Length + extended.Length, mask.Length);
                Buffer.BlockCopy(payload, 0, bytes, head.Length + extended.Length + mask.Length, payload.Length);
                bool text = (head[0] & 0xF0) == 0x80 && (head[0] & 0x0F) == 1;
                return new Frame(bytes, text ? Prefix(payload, mask) : null);
            }

            internal static Frame Raw(Stream from)
            {
                var buffer = new byte[16384];
                int read = from.Read(buffer, 0, buffer.Length);
                if (read <= 0) return null;
                var bytes = new byte[read];
                Buffer.BlockCopy(buffer, 0, bytes, 0, read);
                return new Frame(bytes, null);
            }

            private static string Prefix(byte[] payload, byte[] mask)
            {
                int count = payload.Length < Inspected ? payload.Length : Inspected;
                var plain = new byte[count];
                for (int at = 0; at < count; at++) plain[at] = mask.Length == 0 ? payload[at] : (byte)(payload[at] ^ mask[at % 4]);
                return Encoding.UTF8.GetString(plain);
            }

            private static byte[] Exactly(Stream from, int count)
            {
                var bytes = new byte[count];
                int at = 0;
                while (at < count)
                {
                    int read = from.Read(bytes, at, count - at);
                    if (read <= 0) return null;
                    at += read;
                }
                return bytes;
            }
        }
    }
}
