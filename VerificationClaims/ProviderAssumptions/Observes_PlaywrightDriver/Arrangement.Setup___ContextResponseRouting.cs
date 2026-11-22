//◆ Scope: Observe context routing and its bypass/closure boundaries in one owned SDK child per arm.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Microsoft.Playwright;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    internal static class ContextResponseRouting
    {
        internal const string HttpArm = "context-routing-http";
        internal const string BlockArm = "context-routing-block";
        internal const string ApiArm = "context-routing-api";
        internal const string CloseArm = "context-routing-close";
        private const int ObserveMs = 15000;

        internal static bool IsArm(string arm)
        { return arm == HttpArm || arm == BlockArm || arm == ApiArm || arm == CloseArm; }

        //◆ Invariant: Each arm uses fresh contexts, one local listener and its child's already owned browser.
        internal static int Observe(string arm, StringBuilder record, IPlaywright driver, IBrowser browser)
        {
            var server = new LoopbackHttpServer();
            Exception primary = null;
            try
            {
                server.Answer("/calibrate", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>probe", "text/html"));
                Context(browser, null, c =>
                {
                    IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                    IResponse response = page.GotoAsync(server.Origin + "/calibrate").GetAwaiter().GetResult();
                    Put(record, "calibrationStatus", response.Status);
                });
                Put(record, "calibrationServed", server.Requests().Count(r => r.Path == "/calibrate"));
                if (arm == HttpArm) Http(record, browser, server);
                else if (arm == BlockArm) Block(record, browser, server);
                else if (arm == ApiArm) Api(record, driver, browser, server);
                else if (arm == CloseArm) Close(record, browser, server);
                else throw new ArgumentException("unknown routing arm");
                return 0;
            }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                try { server.Dispose(); }
                catch (Exception cleanup)
                {
                    if (primary != null) throw new AggregateException("routing observation and listener cleanup failed", primary, cleanup);
                    throw;
                }
            }
        }

        private static void Http(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
        {
            int routes = 0, unknown = 0;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            object gate = new object();
            Context(browser, new BrowserNewContextOptions { ServiceWorkers = ServiceWorkerPolicy.Block }, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(async route =>
                {
                    string path = new Uri(route.Request.Url).AbsolutePath;
                    Interlocked.Increment(ref routes);
                    lock (gate) paths.Add(path);
                    string body = null;
                    string type = "text/plain";
                    switch (path)
                    {
                        case "/page":
                            type = "text/html";
                            body = "<link rel='icon' href='/icon'><link rel='prefetch' href='/prefetch'>"
                                + "<a id='popup' href='/popup' target='_blank'>open</a><p>page</p>";
                            break;
                        case "/fetch": body = "fetch-body"; break;
                        case "/worker.js":
                            type = "application/javascript";
                            body = "fetch('/worker-data').then(x=>x.text()).then(x=>postMessage(x));";
                            break;
                        case "/worker-data": body = "worker-body"; break;
                        case "/popup": type = "text/html"; body = "<link rel='icon' href='data:,'><p>popup-body</p>"; break;
                        case "/beacon": body = ""; break;
                        case "/icon": body = ""; break;
                        case "/prefetch": body = ""; break;
                    }
                    if (body == null)
                    {
                        Interlocked.Increment(ref unknown);
                        await route.AbortAsync("blockedbyclient").ConfigureAwait(false);
                        return;
                    }
                    await route.FulfillAsync(new RouteFulfillOptions { Status = 200, Body = body, ContentType = type }).ConfigureAwait(false);
                })).GetAwaiter().GetResult();
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                IResponse response = page.GotoAsync(server.Origin + "/page").GetAwaiter().GetResult();
                Put(record, "documentStatus", response.Status);
                Put(record, "fetchBody", page.EvaluateAsync<string>("async()=>await (await fetch('/fetch')).text()").GetAwaiter().GetResult());
                Put(record, "workerBody", page.EvaluateAsync<string>("()=>new Promise((ok,bad)=>{const w=new Worker('/worker.js');"
                    + "w.onmessage=e=>{w.terminate();ok(e.data)};w.onerror=e=>{w.terminate();bad(e.message)}})").GetAwaiter().GetResult());
                IPage popup = page.RunAndWaitForPopupAsync(() => page.ClickAsync("#popup")).GetAwaiter().GetResult();
                popup.WaitForLoadStateAsync(LoadState.Load).GetAwaiter().GetResult();
                Put(record, "popupBody", popup.TextContentAsync("body").GetAwaiter().GetResult());
                Put(record, "beaconQueued", page.EvaluateAsync<bool>("()=>navigator.sendBeacon('/beacon','test')").GetAwaiter().GetResult());
                Await(() => { lock (gate) return paths.Contains("/beacon"); }, "beacon route was not observed");
            });
            Put(record, "httpRoutes", routes);
            Put(record, "unknownRoutes", unknown);
            lock (gate)
            {
                foreach (string required in new[] { "/page", "/fetch", "/worker.js", "/worker-data", "/popup", "/beacon" })
                    Put(record, "routed" + required, paths.Contains(required));
                Put(record, "faviconObserved", paths.Contains("/icon"));
                Put(record, "prefetchObserved", paths.Contains("/prefetch"));
            }
            Put(record, "fakeBackendRequests", server.Requests().Count(r => r.Path != "/calibrate"));

            int aborted = 0;
            Context(browser, null, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(async route =>
                {
                    Interlocked.Increment(ref aborted);
                    await route.AbortAsync("blockedbyclient").ConfigureAwait(false);
                })).GetAwaiter().GetResult();
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                try { page.GotoAsync(server.Origin + "/unmatched").GetAwaiter().GetResult(); Put(record, "unmatchedNavigation", "completed"); }
                catch (PlaywrightException failure)
                {
                    Put(record, "unmatchedNavigation", "failed");
                    Put(record, "unmatchedBlockedCode", failure.Message.Contains("ERR_BLOCKED_BY_CLIENT"));
                }
            });
            Put(record, "abortedRoutes", aborted);
            Put(record, "unmatchedBackendRequests", server.Requests().Count(r => r.Path == "/unmatched"));
        }

        private static void Block(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
        {
            int websocketRoutes = 0;
            var websocketTasks = new List<Task>();
            Context(browser, new BrowserNewContextOptions { ServiceWorkers = ServiceWorkerPolicy.Block }, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(route => route.FulfillAsync(new RouteFulfillOptions
                { Status = 200, ContentType = "text/html", Body = "<link rel='icon' href='data:,'><p>blocked channels</p>" }))).GetAwaiter().GetResult();
                c.RouteWebSocketAsync("**/*", socket =>
                {
                    Interlocked.Increment(ref websocketRoutes);
                    Task socketClose = socket.CloseAsync(new WebSocketRouteCloseOptions { Code = 1008, Reason = "test policy" });
                    lock (websocketTasks) websocketTasks.Add(socketClose);
                }).GetAwaiter().GetResult();
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                page.GotoAsync(server.Origin + "/blocked-page").GetAwaiter().GetResult();
                Put(record, "serviceWorkerAvailable", page.EvaluateAsync<bool>("()=>!!navigator.serviceWorker").GetAwaiter().GetResult());
                Put(record, "serviceWorkerRegistration", page.EvaluateAsync<string>("async()=>{try{const r=await navigator.serviceWorker.register('/sw.js');return r?'registered':'blocked'}catch(e){return 'blocked'}}").GetAwaiter().GetResult());
                Put(record, "serviceWorkers", page.EvaluateAsync<int>("async()=>(await navigator.serviceWorker.getRegistrations()).length").GetAwaiter().GetResult());
                string ws = server.Origin.Replace("http://", "ws://") + "/socket";
                Put(record, "websocketEnded", page.EvaluateAsync<bool>("url=>new Promise(ok=>{const w=new WebSocket(url);w.onclose=()=>ok(true);w.onerror=()=>{};})", ws).GetAwaiter().GetResult());
                Await(() => { lock (websocketTasks) return websocketTasks.Count == 1; }, "websocket close was not collected");
                Task[] closing;
                lock (websocketTasks) closing = websocketTasks.ToArray();
                foreach (Task task in closing) task.GetAwaiter().GetResult();
            });
            Put(record, "websocketRoutes", websocketRoutes);
            Put(record, "websocketBackendRequests", server.Requests().Count(r => r.Path == "/socket"));
            Put(record, "serviceWorkerBackendRequests", server.Requests().Count(r => r.Path == "/sw.js"));
        }

        private static void Api(StringBuilder record, IPlaywright driver, IBrowser browser, LoopbackHttpServer server)
        {
            server.Answer("/api-isolated", new LoopbackHttpAnswer(203, "isolated-body"));
            int browserRoutes = 0;
            Context(browser, null, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(async route =>
                {
                    Interlocked.Increment(ref browserRoutes);
                    await route.AbortAsync("blockedbyclient").ConfigureAwait(false);
                })).GetAwaiter().GetResult();
                IAPIRequestContext api = driver.APIRequest.NewContextAsync().GetAwaiter().GetResult();
                Exception primary = null;
                try
                {
                    IAPIResponse response = api.GetAsync(server.Origin + "/api-isolated",
                        new APIRequestContextOptions { MaxRedirects = 0, MaxRetries = 0 }).GetAwaiter().GetResult();
                    Put(record, "isolatedStatus", response.Status);
                    Put(record, "isolatedBody", response.TextAsync().GetAwaiter().GetResult());
                }
                catch (Exception failure) { primary = failure; throw; }
                finally
                {
                    try { api.DisposeAsync().GetAwaiter().GetResult(); }
                    catch (Exception cleanup)
                    {
                        if (primary != null) throw new AggregateException("API observation and cleanup failed", primary, cleanup);
                        throw;
                    }
                }
            });
            Put(record, "apiBrowserRoutes", browserRoutes);
            Put(record, "isolatedBackendRequests", server.Requests().Count(r => r.Path == "/api-isolated"));
        }

        //◆ BoundInference:
        //◆   From: A held handler, close request, released handler and settled SDK tasks.
        //◆   Warrants: Observed SDK closure behavior. Production must still prevent its own late submissions.
        //◆   LeavesOpen: Whether SDK close always precedes a handler on another schedule.
        private static void Close(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
        {
            {
                var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Task fulfillment = null;
                Exception handlerFailure = null;
                int callbacks = 0;
                Context(browser, null, c =>
                {
                    c.RouteAsync("**/*", (Func<IRoute, Task>)(async route =>
                    {
                        Interlocked.Increment(ref callbacks);
                        entered.TrySetResult(true);
                        try
                        {
                            await release.Task.ConfigureAwait(false);
                            fulfillment = route.FulfillAsync(new RouteFulfillOptions { Status = 200, Body = "late" });
                            await fulfillment.ConfigureAwait(false);
                        }
                        catch (Exception failure) { handlerFailure = failure; }
                        finally { finished.TrySetResult(true); }
                    })).GetAwaiter().GetResult();
                    IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                    Task<IResponse> navigating = page.GotoAsync(server.Origin + "/held");
                    try
                    {
                        if (!entered.Task.Wait(ObserveMs)) throw new InvalidOperationException("held route never entered");
                        Task closing = c.CloseAsync();
                        Put(record, "closeCompletedBeforeRelease", closing.Wait(250));
                        release.TrySetResult(true);
                        if (!finished.Task.Wait(ObserveMs)) throw new InvalidOperationException("released route never settled");
                        closing.GetAwaiter().GetResult();
                        try { navigating.GetAwaiter().GetResult(); Put(record, "heldNavigation", "completed"); }
                        catch (PlaywrightException) { Put(record, "heldNavigation", "closed"); }
                        Put(record, "heldFulfillmentStatus", fulfillment == null ? "not-created" : fulfillment.Status.ToString());
                        Put(record, "heldHandlerFault", handlerFailure == null ? "none" :
                            handlerFailure is PlaywrightException ? "PlaywrightException" : handlerFailure.ToString());
                        Put(record, "heldCallbacks", callbacks);
                        Put(record, "heldHandlerSettled", finished.Task.IsCompleted);
                        if (handlerFailure != null && !(handlerFailure is PlaywrightException))
                            throw new InvalidOperationException("unexpected route handler failure", handlerFailure);
                    }
                    finally
                    {
                        release.TrySetResult(true);
                    }
                });
            }
            Put(record, "heldBackendRequests", server.Requests().Count(r => r.Path == "/held"));
            Context(browser, null, c =>
            {
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                Put(record, "healthyAfterClose", page.GotoAsync(server.Origin + "/calibrate").GetAwaiter().GetResult().Status);
            });
        }

        private static void Context(IBrowser browser, BrowserNewContextOptions options, Action<IBrowserContext> observe)
        {
            IBrowserContext context = browser.NewContextAsync(options).GetAwaiter().GetResult();
            Exception primary = null;
            try { observe(context); }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                try { context.CloseAsync().GetAwaiter().GetResult(); }
                catch (Exception cleanup)
                {
                    if (primary != null) throw new AggregateException("context observation and cleanup failed", primary, cleanup);
                    throw;
                }
            }
        }

        private static void Await(Func<bool> observed, string failure)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!observed())
            {
                if (watch.ElapsedMilliseconds >= ObserveMs) throw new InvalidOperationException(failure);
                Thread.Sleep(5);
            }
        }

        private static void Put(StringBuilder record, string key, object value)
        {
            string text = value is bool ? ((bool)value ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture);
            record.Append(key).Append('=').Append((text ?? "").Replace("\r", "\\r").Replace("\n", "\\n")).Append('\n');
        }
    }
}
