//◆ Scope: Serves scripted or held HTTP answers on a run-time 127.0.0.1 port and logs each request without its values.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Mega.Tests.TestFacilities.Serves_LoopbackHttp
{
    public sealed class LoopbackHttpAnswer
    {
        public LoopbackHttpAnswer(int status, string body = "", string contentType = "text/plain; charset=utf-8",
            TimeSpan delay = default(TimeSpan), string setCookie = null, string location = null,
            LoopbackAnswerGate gate = null, string authenticate = null)
        {
            if (status < 100 || status > 599) throw new ArgumentOutOfRangeException(nameof(status));
            if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay));
            Status = status;
            Body = body ?? "";
            ContentType = contentType ?? throw new ArgumentNullException(nameof(contentType));
            Delay = delay;
            SetCookie = setCookie;
            Location = location;
            Gate = gate;
            Authenticate = authenticate;
        }

        public int Status { get; }
        public string Body { get; }
        public string ContentType { get; }
        public TimeSpan Delay { get; }
        public string SetCookie { get; }
        public string Location { get; }
        public string Authenticate { get; }
        //◆ Invariant:    A gate holds this answer after any delay. Only its release owes the answer; the server
        //◆               stopping or the gate's own bound ends the hold with no answer at all.
        public LoopbackAnswerGate Gate { get; }
    }

    //◆ Scope:
    //◆   Covers:     One manually released hold on the answers scripted with it. Its server creates it, ends every
    //◆               wait on it when that server stops, and closes it after joining its connection threads.
    //◆   Excludes:   Which request arrived: the server's own log answers that.
    public sealed class LoopbackAnswerGate
    {
        private readonly ManualResetEvent _released = new ManualResetEvent(false);
        private readonly WaitHandle _stopping;

        internal LoopbackAnswerGate(LoopbackHttpServer server, WaitHandle stopping)
        {
            Server = server;
            _stopping = stopping;
        }

        internal LoopbackHttpServer Server { get; }

        //◆ Duty:
        //◆   Actor:      The test
        //◆   Do:         Open the gate once its case has established what the held request witnesses. Repeat calls are
        //◆               harmless. Only the owning server closes a gate.
        public void Release()
        {
            _released.Set();
        }

        //◆ BoundInference:
        //◆   From:       Which handle the wait observed first
        //◆   Warrants:   True means this gate was released, so the answer is owed. False means the server stopped or
        //◆               the bound elapsed, so the connection owes no answer at all.
        internal bool AwaitRelease(TimeSpan bound)
        {
            return WaitHandle.WaitAny(new[] { _released, _stopping }, bound) == 0;
        }

        internal void Close()
        {
            _released.Close();
        }
    }

    //◆ Invariant:    An entry keeps the method, the path before any query, whether a query and a Cookie header came,
    //◆               the cookie names and declared body length. No header values or body bytes are kept.
    public sealed class LoopbackHttpRequest
    {
        internal LoopbackHttpRequest(int sequence, string method, string path, bool query, bool cookieHeader,
            IReadOnlyList<string> cookieNames, int declaredBodyBytes)
        {
            Sequence = sequence;
            Method = method;
            Path = path;
            HasQuery = query;
            HasCookieHeader = cookieHeader;
            CookieNames = cookieNames;
            DeclaredBodyBytes = declaredBodyBytes;
        }

        public int Sequence { get; }
        public string Method { get; }
        public string Path { get; }
        public bool HasQuery { get; }
        public bool HasCookieHeader { get; }
        public IReadOnlyList<string> CookieNames { get; }
        public int DeclaredBodyBytes { get; }
    }

    //◆ Invariant:    Every connection gets at most one answer and is then closed. A path with no scripted answer gets
    //◆               an empty 404. A request is logged once its head is read, before its answer's delay or gate.
    public sealed class LoopbackHttpServer : IDisposable
    {
        private const int HeadBytesBound = 16 * 1024;
        private const int BodyBytesBound = 64 * 1024;
        private static readonly TimeSpan HeadReadBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(10);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give a gate wait a finite backstop as well as its release and stop exits.
        //◇   Because:    A release or Dispose ends the wait in every intended course. This is not a case budget and
        //◇               is not above every case's own bounds; it only keeps a case that does neither from holding a
        //◇               connection thread for the life of the test host. On expiry the connection closes unanswered.
        public static readonly TimeSpan GateBound = TimeSpan.FromMinutes(1);
        private readonly object _gate = new object();
        private readonly ManualResetEvent _stopping = new ManualResetEvent(false);
        private readonly Dictionary<string, LoopbackHttpAnswer> _answers =
            new Dictionary<string, LoopbackHttpAnswer>(StringComparer.Ordinal);
        private readonly List<LoopbackHttpRequest> _requests = new List<LoopbackHttpRequest>();
        private readonly List<LoopbackAnswerGate> _gates = new List<LoopbackAnswerGate>();
        private readonly List<Thread> _connections = new List<Thread>();
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        private readonly TcpListener _listener;
        private readonly Thread _accepting;
        private bool _disposed;

        public LoopbackHttpServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Origin = "http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture);
            _accepting = new Thread(Accept) { IsBackground = true, Name = "loopback-http-accept" };
            _accepting.Start();
        }

        public int Port { get; }
        public string Origin { get; }

        //◆ Duty:
        //◆   Actor:      The test
        //◆   Do:         Script the answer for one exact path. A later call replaces it for later requests.
        public void Answer(string path, LoopbackHttpAnswer answer)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/') throw new ArgumentException("an absolute path", nameof(path));
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            //◆ Precondition: A gate holds this server's own connection thread, so it must be this server's gate; a
            //◆               foreign gate would never see this server stop.
            if (answer.Gate != null && answer.Gate.Server != this)
                throw new ArgumentException("the answer's gate belongs to another loopback server", nameof(answer));
            lock (_gate) _answers[path] = answer;
        }

        //◆ Duty:
        //◆   Actor:      The test
        //◆   Do:         Take a gate for the answers it is about to script. The server owns and closes it.
        public LoopbackAnswerGate CreateAnswerGate()
        {
            //◆ Precondition: Admit the creation before allocating the gate's handle, so a refused or racing call
            //◆               leaves no handle whose only owner never received it.
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(LoopbackHttpServer));
                var created = new LoopbackAnswerGate(this, _stopping);
                _gates.Add(created);
                return created;
            }
        }

        public IReadOnlyList<LoopbackHttpRequest> Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        public bool AwaitRequests(int count, TimeSpan bound)
        {
            var elapsed = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_requests.Count < count)
                {
                    TimeSpan remaining = bound - elapsed.Elapsed;
                    if (remaining <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, remaining);
                }
                return true;
            }
        }

        private void Accept()
        {
            while (true)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                var serving = new Thread(() => Serve(client)) { IsBackground = true, Name = "loopback-http-connection" };
                lock (_gate)
                {
                    if (_disposed) { client.Close(); return; }
                    _clients.Add(client);
                    _connections.Add(serving);
                }
                serving.Start();
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     One thread per connection, each with its own bounded head read.
        //◇   Because:    A browser opens idle preconnected sockets; one must never delay another connection's request.
        private void Serve(TcpClient client)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                LoopbackHttpRequest request;
                int bodyLength;
                if (!ReadHead(stream, out request, out bodyLength)) return;
                if (!Discard(stream, bodyLength)) return;
                LoopbackHttpAnswer answer;
                lock (_gate)
                {
                    if (!_answers.TryGetValue(request.Path, out answer)) answer = new LoopbackHttpAnswer(404);
                }
                if (answer.Delay > TimeSpan.Zero)
                {
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Recheck the response delay after an unsignaled wait.
                    //◇   Because:    The Windows timer can return before the monotonic delay has elapsed.
                    var delayClock = Stopwatch.StartNew();
                    TimeSpan remaining = answer.Delay;
                    while (remaining > TimeSpan.Zero)
                    {
                        var wait = TimeSpan.FromMilliseconds(Math.Ceiling(remaining.TotalMilliseconds));
                        if (_stopping.WaitOne(wait)) return;
                        remaining = answer.Delay - delayClock.Elapsed;
                    }
                }
                if (answer.Gate != null && !answer.Gate.AwaitRelease(GateBound)) return;
                Write(stream, answer, string.Equals(request.Method, "HEAD", StringComparison.Ordinal));
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally { client.Close(); }
        }

        private bool ReadHead(NetworkStream stream, out LoopbackHttpRequest request, out int bodyLength)
        {
            request = null;
            bodyLength = 0;
            var elapsed = Stopwatch.StartNew();
            var text = new StringBuilder();
            var buffer = new byte[1024];
            int end;
            while ((end = text.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal)) < 0)
            {
                if (text.Length >= HeadBytesBound) return false;
                int remaining = (int)(HeadReadBound - elapsed.Elapsed).TotalMilliseconds;
                if (remaining <= 0) return false;
                stream.ReadTimeout = remaining;
                int read = stream.Read(buffer, 0, Math.Min(buffer.Length, HeadBytesBound - text.Length));
                if (read <= 0) return false;
                for (int at = 0; at < read; at++) text.Append((char)buffer[at]);
            }
            string[] lines = text.ToString(0, end).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] start = lines[0].Split(' ');
            if (start.Length != 3) return false;
            string target = start[1];
            int queryAt = target.IndexOf('?');
            string path = queryAt < 0 ? target : target.Substring(0, queryAt);
            bool cookieHeader = false;
            var cookieNames = new List<string>();
            for (int at = 1; at < lines.Length; at++)
            {
                int colon = lines[at].IndexOf(':');
                if (colon <= 0) continue;
                string name = lines[at].Substring(0, colon).Trim();
                string value = lines[at].Substring(colon + 1).Trim();
                if (string.Equals(name, "Cookie", StringComparison.OrdinalIgnoreCase))
                {
                    cookieHeader = true;
                    foreach (string pair in value.Split(';'))
                    {
                        int equals = pair.IndexOf('=');
                        string cookie = (equals < 0 ? pair : pair.Substring(0, equals)).Trim();
                        if (cookie.Length != 0) cookieNames.Add(cookie);
                    }
                }
                else if (string.Equals(name, "Content-Length", StringComparison.OrdinalIgnoreCase)
                    && !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out bodyLength)) return false;
            }
            int declaredBodyBytes = bodyLength;
            int overread = text.Length - (end + 4);
            bodyLength -= overread;
            lock (_gate)
            {
                request = new LoopbackHttpRequest(_requests.Count + 1, start[0], path, queryAt >= 0, cookieHeader,
                    cookieNames.ToArray(), declaredBodyBytes);
                _requests.Add(request);
                Monitor.PulseAll(_gate);
            }
            return true;
        }

        private static bool Discard(NetworkStream stream, int length)
        {
            if (length > BodyBytesBound) return false;
            var buffer = new byte[1024];
            while (length > 0)
            {
                int read = stream.Read(buffer, 0, Math.Min(buffer.Length, length));
                if (read <= 0) return false;
                length -= read;
            }
            return true;
        }

        private static void Write(NetworkStream stream, LoopbackHttpAnswer answer, bool head)
        {
            byte[] body = Encoding.UTF8.GetBytes(answer.Body);
            var text = new StringBuilder();
            text.Append("HTTP/1.1 ").Append(answer.Status.ToString(CultureInfo.InvariantCulture)).Append(' ')
                .Append(Reason(answer.Status)).Append("\r\n");
            text.Append("Content-Type: ").Append(answer.ContentType).Append("\r\n");
            text.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            if (answer.SetCookie != null) text.Append("Set-Cookie: ").Append(answer.SetCookie).Append("\r\n");
            if (answer.Location != null) text.Append("Location: ").Append(answer.Location).Append("\r\n");
            if (answer.Authenticate != null) text.Append("WWW-Authenticate: ").Append(answer.Authenticate).Append("\r\n");
            text.Append("Cache-Control: no-store\r\nConnection: close\r\n\r\n");
            byte[] start = Encoding.ASCII.GetBytes(text.ToString());
            stream.Write(start, 0, start.Length);
            if (!head) stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 201: return "Created";
                case 204: return "No Content";
                case 302: return "Found";
                case 404: return "Not Found";
                case 500: return "Internal Server Error";
                default: return "Scripted";
            }
        }

        //◆ Invariant:    Dispose ends delays and every held gate, closes every connection, and confirms custody ended
        //◆               only after the accept thread and every connection thread join. A gate is closed after those
        //◆               joins, so no thread can still be waiting on it.
        public void Dispose()
        {
            Thread[] connections;
            LoopbackAnswerGate[] gates;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                connections = _connections.ToArray();
                gates = _gates.ToArray();
            }
            var faults = new List<Exception>();
            _stopping.Set();
            try { _listener.Stop(); }
            catch (SocketException failure) { faults.Add(failure); }
            if (!_accepting.Join(JoinBound)) faults.Add(new InvalidOperationException("the accept thread did not join"));
            TcpClient[] clients;
            lock (_gate) clients = _clients.ToArray();
            foreach (TcpClient client in clients) client.Close();
            lock (_gate) connections = _connections.ToArray();
            foreach (Thread connection in connections)
                if (!connection.Join(JoinBound)) faults.Add(new InvalidOperationException("a connection thread did not join"));
            if (faults.Count != 0) throw new AggregateException("loopback server cleanup was not confirmed", faults);
            foreach (LoopbackAnswerGate gate in gates) gate.Close();
            _stopping.Dispose();
        }
    }
}
