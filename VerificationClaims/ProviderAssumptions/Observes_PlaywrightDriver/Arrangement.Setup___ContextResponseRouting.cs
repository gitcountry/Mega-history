//◆ Scope: Observe owned SDK routing, network-fence candidates and their bypass/closure boundaries.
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
        internal const string BlockArm = "context-routing-block";
        internal const string ApiArm = "context-routing-api";
        internal const string SharedApiArm = "context-routing-shared-api";
        internal const string CloseArm = "context-routing-close";
        internal const string HostFenceArm = "context-routing-host-fence";
        internal const string HostControlArm = "context-routing-host-control";
        internal const string HostHttpArm = "context-routing-host-http";
        private const int ObserveMs = 15000;

        internal static bool IsArm(string arm)
        {
            return arm == BlockArm || arm == ApiArm || arm == SharedApiArm || arm == CloseArm
                || arm == HostFenceArm || arm == HostControlArm || arm == HostHttpArm;
        }

        internal static string BrowserArguments(string arm)
        {
            if (arm == HostControlArm) return " --no-proxy-server";
            if (arm == HostHttpArm) return " --no-proxy-server --host-rules=\"MAP * ^NOTFOUND, EXCLUDE localhost\"";
            return arm == HostFenceArm ? " --no-proxy-server --host-rules=\"MAP * ^NOTFOUND, EXCLUDE localhost, EXCLUDE 127.0.0.1\"" : "";
        }

        //◆ Invariant: Each arm uses fresh contexts, one local listener and its child's already owned browser.
        internal static void Observe(string arm, StringBuilder record, IPlaywright driver, IBrowser browser)
        {
            var server = new LoopbackHttpServer();
            Exception primary = null;
            try
            {
                server.Answer("/calibrate", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>probe", "text/html"));
                Context(browser, null, c =>
                {
                    IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                    string origin = arm == HostFenceArm || arm == HostHttpArm ? server.Origin.Replace("127.0.0.1", "localhost") : server.Origin;
                    IResponse response = page.GotoAsync(origin + "/calibrate").GetAwaiter().GetResult();
                    Put(record, "calibrationStatus", response.Status);
                });
                Put(record, "calibrationServed", server.Requests().Count(r => r.Path == "/calibrate"));
                if (arm == HostHttpArm) Http(record, browser, server);
                else if (arm == BlockArm) Block(record, browser, server);
                else if (arm == ApiArm) Api(record, driver, browser, server);
                else if (arm == SharedApiArm) SharedApi(record, browser, server);
                else if (arm == CloseArm) Close(record, browser, server);
                else if (arm == HostFenceArm || arm == HostControlArm) HostFence(record, browser, server);
                else throw new ArgumentException("unknown routing arm");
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
            int routes = 0, exits = 0, unknown = 0;
            Exception handlerFailure = null;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            object gate = new object();
            Context(browser, new BrowserNewContextOptions { ServiceWorkers = ServiceWorkerPolicy.Block }, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(async route =>
                {
                    string path = new Uri(route.Request.Url).AbsolutePath;
                    Interlocked.Increment(ref routes);
                    lock (gate) paths.Add(path);
                    try
                    {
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
                    }
                    catch (Exception failure) { lock (gate) if (handlerFailure == null) handlerFailure = failure; }
                    finally { Interlocked.Increment(ref exits); }
                })).GetAwaiter().GetResult();
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                IResponse response = page.GotoAsync(server.Origin + "/page").GetAwaiter().GetResult();
                Put(record, "documentStatus", response.Status);
                Put(record, "fetchBody", page.EvaluateAsync<string>("async()=>await (await fetch('/fetch')).text()").GetAwaiter().GetResult());
                Put(record, "workerBody", page.EvaluateAsync<string>("()=>new Promise((ok,bad)=>{const w=new Worker('/worker.js');"
                    + "w.onmessage=e=>{w.terminate();ok(e.data)};w.onerror=e=>{w.terminate();bad(e.message)}})").GetAwaiter().GetResult());
                IPage popup = null;
                try
                {
                    popup = page.RunAndWaitForPopupAsync(() => page.ClickAsync("#popup")).GetAwaiter().GetResult();
                    Put(record, "popupUrlAtEvent", popup.Url);
                    Put(record, "popupDocumentAtEvent", popup.EvaluateAsync<string>(
                        "()=>document.readyState+'|'+document.body?.textContent").GetAwaiter().GetResult());
                    //◇ CiteReliedOnFact:
                    //◇   Source: Playwright.PopupDocument@1.63.0
                    //◇   Fact: The route claim is the actual fake document, independently of driver load bookkeeping.
                    popup.WaitForFunctionAsync("()=>document.body?.textContent==='popup-body'").GetAwaiter().GetResult();
                    Put(record, "popupBody", popup.TextContentAsync("body").GetAwaiter().GetResult());
                }
                catch
                {
                    lock (gate) Put(record, "popupRoutedPathsAtFailure", string.Join("|", paths.OrderBy(p => p)));
                    Put(record, "popupPagesAtFailure", string.Join("|", c.Pages.Select(p => p.Url)));
                    if (popup != null) Put(record, "popupDocumentAtFailure", popup.EvaluateAsync<string>(
                        "()=>document.readyState+'|'+document.body?.textContent").GetAwaiter().GetResult());
                    throw;
                }
                Put(record, "beaconQueued", page.EvaluateAsync<bool>("()=>navigator.sendBeacon('/beacon','test')").GetAwaiter().GetResult());
                Await(() => { lock (gate) return paths.Contains("/beacon"); }, "beacon route was not observed");
                c.UnrouteAllAsync(new BrowserContextUnrouteAllOptions { Behavior = UnrouteBehavior.Wait }).GetAwaiter().GetResult();
                if (handlerFailure != null) throw new InvalidOperationException("HTTP route failed", handlerFailure);
            });
            Put(record, "httpRoutes", routes);
            Put(record, "httpRouteExits", exits);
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
            server.Answer("/worker-control", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>worker control", "text/html"));
            server.Answer("/sw.js", new LoopbackHttpAnswer(200,
                "self.addEventListener('install',()=>self.skipWaiting());", "application/javascript"));
            Context(browser, null, c =>
            {
                IPage control = c.NewPageAsync().GetAwaiter().GetResult();
                control.GotoAsync(server.Origin + "/worker-control").GetAwaiter().GetResult();
                Put(record, "workerControlRegistration", control.EvaluateAsync<string>(
                    "async()=>{await navigator.serviceWorker.register('/sw.js');await navigator.serviceWorker.ready;return 'registered'}").GetAwaiter().GetResult());
                Put(record, "workerControlCount", control.EvaluateAsync<int>("async()=>(await navigator.serviceWorker.getRegistrations()).length").GetAwaiter().GetResult());
                string controlWs = server.Origin.Replace("http://", "ws://") + "/socket-control";
                control.EvaluateAsync<bool>("url=>new Promise(ok=>{const w=new WebSocket(url);w.onclose=()=>ok(true);w.onerror=()=>{};})", controlWs).GetAwaiter().GetResult();
            });
            Put(record, "workerControlRequests", server.Requests().Count(r => r.Path == "/sw.js"));
            Put(record, "socketControlRequests", server.Requests().Count(r => r.Path == "/socket-control"));
            int websocketRoutes = 0;
            int workerRoutes = 0;
            var websocketTasks = new List<Task>();
            Context(browser, new BrowserNewContextOptions { ServiceWorkers = ServiceWorkerPolicy.Block }, c =>
            {
                c.RouteAsync("**/*", (Func<IRoute, Task>)(route =>
                {
                    bool worker = new Uri(route.Request.Url).AbsolutePath == "/sw.js";
                    if (worker) Interlocked.Increment(ref workerRoutes);
                    return route.FulfillAsync(new RouteFulfillOptions { Status = 200,
                        ContentType = worker ? "application/javascript" : "text/html",
                        Body = worker ? "self.addEventListener('install',()=>self.skipWaiting());" :
                            "<link rel='icon' href='data:,'><p>blocked channels</p>" });
                })).GetAwaiter().GetResult();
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
                Put(record, "websocketCloseCode", page.EvaluateAsync<int>("url=>new Promise(ok=>{const w=new WebSocket(url);w.onclose=e=>ok(e.code);w.onerror=()=>{};})", ws).GetAwaiter().GetResult());
                Await(() => { lock (websocketTasks) return websocketTasks.Count == 1; }, "websocket close was not collected");
                Task[] closing;
                lock (websocketTasks) closing = websocketTasks.ToArray();
                foreach (Task task in closing) task.GetAwaiter().GetResult();
                c.UnrouteAllAsync(new BrowserContextUnrouteAllOptions { Behavior = UnrouteBehavior.Wait }).GetAwaiter().GetResult();
            });
            Put(record, "websocketRoutes", websocketRoutes);
            Put(record, "websocketBackendRequests", server.Requests().Count(r => r.Path == "/socket"));
            Put(record, "serviceWorkerBackendRequests", server.Requests().Count(r => r.Path == "/sw.js"));
            Put(record, "blockedWorkerRoutes", workerRoutes);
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

        private static void SharedApi(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
        {
            server.Answer("/sign-in", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>", "text/html",
                setCookie: "session=fixture; Path=/; HttpOnly"));
            server.Answer("/send", new LoopbackHttpAnswer(307, "mock response", setCookie: "issued=fixture; Path=/; HttpOnly",
                location: "/follow"));
            server.Answer("/challenge", new LoopbackHttpAnswer(401, authenticate: "Basic realm=\"owned loopback\""));
            LoopbackAnswerGate held = server.CreateAnswerGate();
            server.Answer("/hold-api", new LoopbackHttpAnswer(200, "held", gate: held));
            int routes = 0;
            Context(browser, null, context =>
            {
                IPage page = context.NewPageAsync().GetAwaiter().GetResult();
                page.GotoAsync(server.Origin + "/sign-in").GetAwaiter().GetResult();
                context.RouteAsync("**/send", (Func<IRoute, Task>)(route =>
                {
                    Interlocked.Increment(ref routes);
                    return route.AbortAsync("blockedbyclient");
                })).GetAwaiter().GetResult();
                IAPIRequestContext api = context.APIRequest;
                var options = new APIRequestContextOptions
                {
                    MaxRedirects = 0, MaxRetries = 0, Timeout = ObserveMs, FailOnStatusCode = false
                };
                IAPIResponse sent = api.PostAsync(server.Origin + "/send", options).GetAwaiter().GetResult();
                try
                {
                    Put(record, "sharedStatus", sent.Status);
                    Put(record, "sharedBody", sent.TextAsync().GetAwaiter().GetResult());
                }
                finally { sent.DisposeAsync().GetAwaiter().GetResult(); }
                try { sent.BodyAsync().GetAwaiter().GetResult(); Put(record, "responseDisposed", false); }
                catch (PlaywrightException) { Put(record, "responseDisposed", true); }

                var cookies = context.CookiesAsync().GetAwaiter().GetResult();
                Put(record, "apiCookieReachedBrowser", cookies.Any(cookie => cookie.Name == "issued" && cookie.HttpOnly));
                IAPIResponse challenge = api.PostAsync(server.Origin + "/challenge", options).GetAwaiter().GetResult();
                try { Put(record, "challengeStatus", challenge.Status); }
                finally { challenge.DisposeAsync().GetAwaiter().GetResult(); }

                Task<IAPIResponse> sending = api.PostAsync(server.Origin + "/hold-api",
                    new APIRequestContextOptions { MaxRedirects = 0, MaxRetries = 0, Timeout = 4 * ObserveMs });
                try
                {
                    Await(() => server.Requests().Any(request => request.Path == "/hold-api"), "held API call did not arrive");
                    if (sending.IsCompleted) throw new InvalidOperationException("held API call already settled");
                    Task closing = context.CloseAsync();
                    Task joined = Task.WhenAll(closing, sending);
                    if (Task.WhenAny(joined, Task.Delay(ObserveMs)).GetAwaiter().GetResult() != joined)
                        throw new InvalidOperationException("the context or its held API call did not settle before the gate opened");
                    _ = joined.Exception;
                    closing.GetAwaiter().GetResult();
                    IAPIResponse finished = null;
                    try { finished = sending.GetAwaiter().GetResult(); }
                    catch (PlaywrightException) { }
                    Put(record, "heldApiClosed", finished == null);
                    if (finished != null) finished.DisposeAsync().GetAwaiter().GetResult();
                }
                finally { held.Release(); }
            });
            LoopbackHttpRequest[] requests = server.Requests().ToArray();
            Put(record, "sharedBrowserRoutes", routes);
            Put(record, "sharedSendCount", requests.Count(request => request.Path == "/send"));
            Put(record, "sharedSendMethod", requests.Single(request => request.Path == "/send").Method);
            Put(record, "browserCookieReachedApi", requests.Single(request => request.Path == "/send").CookieNames.Contains("session"));
            Put(record, "redirectFollowCount", requests.Count(request => request.Path == "/follow"));
            Put(record, "challengeCount", requests.Count(request => request.Path == "/challenge"));
            Put(record, "heldApiCount", requests.Count(request => request.Path == "/hold-api"));
        }

        //◆ BoundInference:
        //◆   From: A held handler, close request, released handler and settled SDK tasks.
        //◆   Warrants: Observed SDK closure behavior. Production must still prevent its own late submissions.
        //◆   LeavesOpen: Whether SDK close always precedes a handler on another schedule.
        private static void Close(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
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
                    if (!closing.Wait(ObserveMs)) throw new InvalidOperationException("context close waited for the held route");
                    Put(record, "closeCompletedBeforeRelease", true);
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
            Put(record, "heldBackendRequests", server.Requests().Count(r => r.Path == "/held"));
            Context(browser, null, c =>
            {
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                Put(record, "healthyAfterClose", page.GotoAsync(server.Origin + "/calibrate").GetAwaiter().GetResult().Status);
            });
        }

        private static void HostFence(StringBuilder record, IBrowser browser, LoopbackHttpServer server)
        {
            string allowed = server.Origin.Replace("127.0.0.1", "localhost");
            string denied = server.Origin.Replace("127.0.0.1", "blocked.localhost");
            string deniedIp = server.Origin.Replace("127.0.0.1", "127.0.0.2");
            string deniedV6 = server.Origin.Replace("127.0.0.1", "[::1]");
            server.Answer("/allowed", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>native allowed", "text/html"));
            server.Answer("/allowed-redirect", new LoopbackHttpAnswer(302, location: server.Origin + "/allowed"));
            server.Answer("/denied-redirect", new LoopbackHttpAnswer(302, location: denied + "/hop-denied"));
            server.Answer("/denied-name", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>name control", "text/html"));
            server.Answer("/hop-denied", new LoopbackHttpAnswer(200, "<link rel='icon' href='data:,'>hop control", "text/html"));
            server.Answer("/host-worker.js", new LoopbackHttpAnswer(200,
                "fetch('" + denied + "/worker-target').then(()=>postMessage('finished'),()=>postMessage('finished'));", "application/javascript"));
            server.Answer("/favicon.ico", new LoopbackHttpAnswer(200, "icon-body"));
            Context(browser, null, c =>
            {
                c.RouteAsync("**/fake-page", (Func<IRoute, Task>)(route => route.FulfillAsync(new RouteFulfillOptions
                { Status = 200, ContentType = "text/html", Body = "<link rel='icon' href='data:,'>host-fenced fake" }))).GetAwaiter().GetResult();
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                Put(record, "hostFenceOnline", page.EvaluateAsync<bool>("()=>navigator.onLine").GetAwaiter().GetResult());
                Put(record, "hostFenceAllowed", page.GotoAsync(allowed + "/allowed").GetAwaiter().GetResult().Status);
                Put(record, "hostFenceAllowedRedirect", page.GotoAsync(allowed + "/allowed-redirect").GetAwaiter().GetResult().Status);
                Put(record, "hostFenceRedirectHost", new Uri(page.Url).Host);
                page.GotoAsync(allowed + "/allowed").GetAwaiter().GetResult();
                Put(record, "hostFenceWorker", page.EvaluateAsync<string>("()=>new Promise((ok,bad)=>{const w=new Worker('/host-worker.js');"
                    + "w.onmessage=e=>{w.terminate();ok(e.data)};w.onerror=e=>{w.terminate();bad(e.message)}})").GetAwaiter().GetResult());
                string socket = denied.Replace("http://", "ws://") + "/socket-target";
                Put(record, "hostFenceSocketEnded", page.EvaluateAsync<bool>(
                    "url=>new Promise(ok=>{const w=new WebSocket(url);w.onclose=()=>ok(true);w.onerror=()=>{};})", socket).GetAwaiter().GetResult());
                Put(record, "routedFavicon", page.EvaluateAsync<string>(
                    "async()=>{try{await fetch('/favicon.ico');return 'completed'}catch(e){return 'blocked'}}").GetAwaiter().GetResult());
                Put(record, "hostFenceFake", page.GotoAsync(denied + "/fake-page").GetAwaiter().GetResult().Status);
                Put(record, "hostFenceFakeBody", page.TextContentAsync("body").GetAwaiter().GetResult());
                foreach (string target in new[] { denied + "/denied-name", deniedIp + "/denied-ip", allowed + "/denied-redirect",
                    deniedV6 + "/denied-ipv6", deniedIp.Replace("http://", "https://") + "/denied-https" })
                {
                    string path = new Uri(target).AbsolutePath;
                    try
                    {
                        page.GotoAsync(target, new PageGotoOptions { Timeout = ObserveMs }).GetAwaiter().GetResult();
                        Put(record, "hostFence" + path, "completed");
                    }
                    catch (PlaywrightException failure)
                    {
                        Put(record, "hostFence" + path, "failed");
                        Put(record, "hostFenceFault" + path, failure.Message);
                    }
                }
                c.UnrouteAllAsync(new BrowserContextUnrouteAllOptions { Behavior = UnrouteBehavior.Wait }).GetAwaiter().GetResult();
            });
            foreach (string path in new[] { "/denied-name", "/denied-ip", "/hop-denied", "/denied-redirect", "/worker-target", "/socket-target", "/favicon.ico" })
                Put(record, "hostFenceBackend" + path, server.Requests().Count(r => r.Path == path));
            Context(browser, null, c =>
            {
                IPage page = c.NewPageAsync().GetAwaiter().GetResult();
                page.GotoAsync(allowed + "/allowed").GetAwaiter().GetResult();
                Put(record, "unroutedFavicon", page.EvaluateAsync<string>("async()=>await (await fetch('/favicon.ico')).text()").GetAwaiter().GetResult());
            });
            Put(record, "unroutedFaviconRequests", server.Requests().Count(r => r.Path == "/favicon.ico"));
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
