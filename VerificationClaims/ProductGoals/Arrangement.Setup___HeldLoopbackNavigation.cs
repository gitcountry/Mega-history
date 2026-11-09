//◆ Scope: Holds one authored loopback navigation request until its test releases the response.
//◆ Best-known arts: positive rendezvous; bounded socket custody.
//◇ Minimal sufficiency: A case-local listener answers one owned nonce without a web server.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Mega.Tests.ProductGoals
{
    internal sealed class HeldLoopbackNavigation : IDisposable
    {
        private const int RequestReadBoundMs = 1000;
        private const int RequestBytesBound = 8192;
        private static readonly TimeSpan AcceptJoin = TimeSpan.FromSeconds(10);
        private readonly string _body;
        private readonly object _gate = new object();
        private readonly ManualResetEvent _requested = new ManualResetEvent(false);
        private readonly TcpListener _listener;
        private readonly Thread _accepting;
        private TcpClient _holding;
        private string _requestTarget;
        private DateTimeOffset? _requestArrivedUtc;
        private int _otherRequests;
        private int _repeatedNonceRequests;
        private bool _answered;
        private bool _disposed;

        internal HeldLoopbackNavigation(string body)
        {
            _body = body ?? throw new ArgumentNullException(nameof(body));
            NavigationNonce = Guid.NewGuid().ToString("N");
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            StartLocation = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/" + NavigationNonce;
            _accepting = new Thread(Accept);
            _accepting.IsBackground = true;
            _accepting.Start();
        }

        internal string NavigationNonce { get; }
        internal string StartLocation { get; }
        internal string RequestTarget { get { lock (_gate) return _requestTarget; } }
        internal DateTimeOffset? RequestArrivedUtc { get { lock (_gate) return _requestArrivedUtc; } }
        internal DateTimeOffset? AnswerAttemptedUtc { get; private set; }
        internal int OtherRequests { get { lock (_gate) return _otherRequests; } }
        internal int RepeatedNonceRequests { get { lock (_gate) return _repeatedNonceRequests; } }
        internal string AnswerFault { get; private set; }

        internal bool AwaitNavigationRequest(TimeSpan bound) { return _requested.WaitOne(bound); }

        //◆ Duty:
        //◆   Actor:      Loopback navigation responder.
        //◆   Do:         Release the held request with a complete document and close its socket. Repeat calls are
        //◆               harmless. Record AnswerFault if the response cannot be delivered.
        internal void AnswerNavigation()
        {
            TcpClient answering;
            lock (_gate)
            {
                if (_answered) return;
                _answered = true;
                answering = _holding;
                AnswerAttemptedUtc = DateTimeOffset.UtcNow;
            }
            if (answering == null)
            {
                AnswerFault = "no navigation request was held to answer";
                return;
            }
            try
            {
                byte[] body = Encoding.UTF8.GetBytes(_body);
                byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8"
                    + "\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture)
                    + "\r\nConnection: close\r\n\r\n");
                NetworkStream stream = answering.GetStream();
                stream.Write(head, 0, head.Length);
                stream.Write(body, 0, body.Length);
                stream.Flush();
            }
            catch (IOException failure) { AnswerFault = failure.Message; }
            catch (SocketException failure) { AnswerFault = failure.Message; }
            catch (ObjectDisposedException failure) { AnswerFault = failure.Message; }
            finally { answering.Close(); }
        }

        //◆ Invariant:    Retain the first request for the exact nonce path. Answer and close other connections
        //◆               immediately on the owned listener thread.
        private void Accept()
        {
            while (true)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                string target = Target(client);
                bool held = false;
                bool nonce = string.Equals(target, "/" + NavigationNonce, StringComparison.Ordinal);
                lock (_gate)
                {
                    if (!_answered && _holding == null && nonce)
                    {
                        _holding = client;
                        _requestTarget = target;
                        _requestArrivedUtc = DateTimeOffset.UtcNow;
                        held = true;
                        _requested.Set();
                    }
                    else if (nonce) _repeatedNonceRequests++;
                    else _otherRequests++;
                }
                if (held) continue;
                Refuse(client);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bound complete-header reading on each socket.
        //◇   Because:    An idle browser preconnect must not delay the real navigation on this single thread.
        private static string Target(TcpClient client)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                var elapsed = Stopwatch.StartNew();
                var text = new StringBuilder();
                var buffer = new byte[512];
                while (text.Length < RequestBytesBound)
                {
                    int remaining = RequestReadBoundMs - (int)elapsed.ElapsedMilliseconds;
                    if (remaining <= 0) return null;
                    stream.ReadTimeout = remaining;
                    int read = stream.Read(buffer, 0, Math.Min(buffer.Length, RequestBytesBound - text.Length));
                    if (read <= 0) return null;
                    for (int at = 0; at < read; at++) text.Append((char)buffer[at]);
                    string seen = text.ToString();
                    if (seen.IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0) continue;
                    int end = seen.IndexOf("\r\n", StringComparison.Ordinal);
                    string[] parts = seen.Substring(0, end).Split(' ');
                    return parts.Length >= 2 ? parts[1] : null;
                }
                return null;
            }
            catch (IOException) { return null; }
            catch (SocketException) { return null; }
            catch (ObjectDisposedException) { return null; }
        }

        private static void Refuse(TcpClient client)
        {
            try
            {
                byte[] response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                NetworkStream stream = client.GetStream();
                stream.Write(response, 0, response.Length);
                stream.Flush();
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally { client.Close(); }
        }

        //◆ Invariant:    Stop confirms custody ended only after the accept thread joins.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var faults = new List<Exception>();
            try { AnswerNavigation(); }
            catch (Exception failure) { faults.Add(failure); }
            try { _listener.Stop(); }
            catch (SocketException failure) { faults.Add(failure); }
            bool ended;
            try { ended = _accepting.Join(AcceptJoin); }
            catch (Exception failure) { faults.Add(failure); ended = false; }
            if (ended) _requested.Dispose();
            else faults.Add(new InvalidOperationException("the held navigation accept thread did not join"));
            if (faults.Count != 0) throw new AggregateException("held navigation cleanup was not confirmed", faults);
        }
    }
}
