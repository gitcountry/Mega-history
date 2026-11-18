//◆ Scope: Calibrates the loopback server's scripted answers, value-free request log, delays, gates and disposal.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.TestFacilities.Serves_LoopbackHttp
{
    //◆ Invariant:    Each exchange is a raw socket with its own read bound, so no client cookie, redirect or retry
    //◆               policy stands between the test and the server.
    public sealed class LoopbackHttpServerToolTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

        [Fact]
        public void LoopbackHttpServer_AnswersTheScriptedStatusAndHeaders_AndLogsCookieNamesButNoValues()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/api/save", new LoopbackHttpAnswer(201, "saved", setCookie: "issued=fresh; Path=/",
                    location: "http://127.0.0.1:1/elsewhere"));

                string response = Exchange(server.Port, "POST /api/save?draft=1 HTTP/1.1\r\nHost: 127.0.0.1\r\n"
                    + "Cookie: session=secret-value; theme=dark\r\nContent-Length: 5\r\n\r\nhello");

                Assert.StartsWith("HTTP/1.1 201 ", response);
                Assert.Contains("\r\nSet-Cookie: issued=fresh; Path=/\r\n", response);
                Assert.Contains("\r\nLocation: http://127.0.0.1:1/elsewhere\r\n", response);
                Assert.EndsWith("\r\n\r\nsaved", response);
                LoopbackHttpRequest logged = Assert.Single(server.Requests());
                Assert.Equal(1, logged.Sequence);
                Assert.Equal("POST", logged.Method);
                Assert.Equal("/api/save", logged.Path);
                Assert.True(logged.HasQuery);
                Assert.True(logged.HasCookieHeader);
                Assert.Equal(new[] { "session", "theme" }, logged.CookieNames);
            }
        }

        [Fact]
        public void LoopbackHttpServer_AnswersADelayedRequestNoEarlierThanItsDelay()
        {
            using (var server = new LoopbackHttpServer())
            {
                TimeSpan delay = TimeSpan.FromMilliseconds(1500);
                server.Answer("/slow", new LoopbackHttpAnswer(200, "late", delay: delay));
                var elapsed = Stopwatch.StartNew();

                Task<string> exchange = Task.Run(() => Exchange(server.Port, "GET /slow HTTP/1.1\r\nHost: x\r\n\r\n"));
                Assert.True(server.AwaitRequests(1, Watchdog), "the delayed request was never logged");
                Assert.True(exchange.Wait(Watchdog), "the delayed answer never came");
                TimeSpan answered = elapsed.Elapsed;

                Assert.StartsWith("HTTP/1.1 200 ", exchange.Result);
                Assert.True(answered >= delay, "the answer came after " + answered + ", before its delay");
                LoopbackHttpRequest request = Assert.Single(server.Requests());
                Assert.False(request.HasQuery);
                Assert.False(request.HasCookieHeader);
                Assert.Empty(request.CookieNames);
            }
        }

        [Fact]
        public void LoopbackHttpServer_AnswersAnUnscriptedPathWith404_OnItsOwnRunTimeLoopbackPort()
        {
            using (var first = new LoopbackHttpServer())
            using (var second = new LoopbackHttpServer())
            {
                first.Answer("/known", new LoopbackHttpAnswer(200, "known"));

                string response = Exchange(first.Port, "GET /unknown HTTP/1.1\r\nHost: x\r\n\r\n");

                Assert.StartsWith("HTTP/1.1 404 ", response);
                Assert.NotEqual(first.Port, second.Port);
                Assert.Equal("http://127.0.0.1:" + first.Port.ToString(CultureInfo.InvariantCulture), first.Origin);
                Assert.Equal("/unknown", Assert.Single(first.Requests()).Path);
                Assert.Empty(second.Requests());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Dispose explicitly inside a using statement and assert what that Dispose did. The request
        //◇               is held five minutes, so its log entry stands while its answer cannot have been sent.
        //◇   Because:    The using statement releases the server when an assertion ends the case first; after the
        //◇               explicit Dispose, the second one returns at once. A held answer shows logging before
        //◇               answering without timing the test thread.
        [Fact]
        public void LoopbackHttpServer_LogsAHeldRequestBeforeAnswering_ThenDisposeEndsTheDelayAndRefusesConnections()
        {
            using (var server = new LoopbackHttpServer())
            {
                int port = server.Port;
                server.Answer("/held", new LoopbackHttpAnswer(200, "never", delay: TimeSpan.FromMinutes(5)));
                Task<string> held = Task.Run(() => Exchange(port, "GET /held HTTP/1.1\r\nHost: x\r\n\r\n"));
                Assert.True(server.AwaitRequests(1, Watchdog), "the held request was never logged");
                Assert.False(held.IsCompleted, "the held request's exchange ended before Dispose");
                Assert.Equal("/held", Assert.Single(server.Requests()).Path);
                var elapsed = Stopwatch.StartNew();

                server.Dispose();

                Assert.True(elapsed.Elapsed < Watchdog, "Dispose waited out the held delay: " + elapsed.Elapsed);
                Assert.True(held.Wait(Watchdog), "the held connection stayed open after Dispose");
                Assert.Equal("", held.Result);
                Assert.Throws<SocketException>(() => new TcpClient("127.0.0.1", port).Close());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the logged arrival and the still-incomplete exchange before releasing, and read the
        //◇               body only after the release.
        //◇   Because:    Only an answer that cannot have been written before the release makes the log entry a
        //◇               witness of a held request. A premature answer would complete the exchange here.
        [Fact]
        public void LoopbackHttpServer_AnswersAGatedRequestOnlyAfterItsRelease_AndLogsItsArrivalFirst()
        {
            using (var server = new LoopbackHttpServer())
            {
                LoopbackAnswerGate gate = server.CreateAnswerGate();
                server.Answer("/gated", new LoopbackHttpAnswer(200, "released", gate: gate));
                Task<string> held = Task.Run(() => Exchange(server.Port, "GET /gated HTTP/1.1\r\nHost: x\r\n\r\n"));

                Assert.True(server.AwaitRequests(1, Watchdog), "the gated request was never logged");
                Assert.Equal("/gated", Assert.Single(server.Requests()).Path);
                Assert.False(held.IsCompleted, "the gated answer was written before its release");

                gate.Release();

                Assert.True(held.Wait(Watchdog), "the released answer never came");
                Assert.StartsWith("HTTP/1.1 200 ", held.Result);
                Assert.EndsWith("\r\n\r\nreleased", held.Result);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave the gate closed and let the explicit Dispose end it, then use the port and ask the
        //◇               retired server for another gate.
        //◇   Because:    A gate that only its release could end would hold a connection thread, so Dispose would wait
        //◇               out its bound or close a handle another thread is still using. A gate handed out after that
        //◇               disposal would have no owner left to close it.
        [Fact]
        public void LoopbackHttpServer_DisposeEndsAnUnreleasedGateAndJoinsItsConnection_ThenRefusesANewGate()
        {
            using (var server = new LoopbackHttpServer())
            {
                int port = server.Port;
                server.Answer("/never", new LoopbackHttpAnswer(200, "never", gate: server.CreateAnswerGate()));
                Task<string> held = Task.Run(() => Exchange(port, "GET /never HTTP/1.1\r\nHost: x\r\n\r\n"));
                Assert.True(server.AwaitRequests(1, Watchdog), "the gated request was never logged");
                Assert.False(held.IsCompleted, "the unreleased gate answered its request");
                var elapsed = Stopwatch.StartNew();

                server.Dispose();

                Assert.True(elapsed.Elapsed < Watchdog, "Dispose waited on the unreleased gate: " + elapsed.Elapsed);
                Assert.True(held.Wait(Watchdog), "the gated connection stayed open after Dispose");
                Assert.Equal("", held.Result);
                Assert.Throws<SocketException>(() => new TcpClient("127.0.0.1", port).Close());
                Assert.Throws<ObjectDisposedException>(() => server.CreateAnswerGate());
            }
        }

        private static string Exchange(int port, string request)
        {
            using (var client = new TcpClient("127.0.0.1", port))
            {
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = (int)Watchdog.TotalMilliseconds;
                byte[] bytes = Encoding.ASCII.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                var response = new MemoryStream();
                var buffer = new byte[1024];
                try
                {
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) response.Write(buffer, 0, read);
                }
                catch (IOException failure) when (failure.InnerException is SocketException socket
                    && socket.SocketErrorCode == SocketError.ConnectionReset)
                {
                    //◆ Invariant:    A peer reset ends the exchange. A client read timeout fails the test.
                }
                return Encoding.UTF8.GetString(response.ToArray());
            }
        }
    }
}
