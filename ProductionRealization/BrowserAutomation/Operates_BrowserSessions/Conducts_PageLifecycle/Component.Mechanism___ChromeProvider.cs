// ◆ PuppeteerSharp CDP mechanics over a B1-launched Chrome; the SDK browser, transport and pages stay in this file's
//   private classes behind IChromeProvider and IProviderPage. The launch route is proven by a real-child test.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using PuppeteerSharp;
using PuppeteerSharp.Transport;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] One provider, one browser, one control connection. The first Open launches the image through the
    //   received IOwnedProcessControl only (inheritance disabled, a fresh nondefault profile under ProfileRoot,
    //   loopback port 0, about:blank, headless) and reads the endpoint only from that profile's DevToolsActivePort;
    //   then ConnectAsync over this file's own transport. Each Open gets its own browser context and page. Never
    //   LaunchAsync, BrowserFetcher, Node, BrowserURL discovery, reflection or a second CDP engine.
    // [Constraint] Lifetime: every SDK task this provider starts (connect, sends, page calls, closes, acks) is held in
    //   one ledger until it actually completes, however late; a result arriving after its call answered is never
    //   published. The transport's receive task is the scheduler's own task, held and joined; the socket is the one
    //   this file created and disposed. Every SDK callback enters and leaves a counted section; Retire answers Done
    //   only when the ledger is empty, no callback runs, the receive task ended, the transport was disposed and every
    //   subscription ended. Disconnect, StopReading or Dispose returning is never taken as that join.
    // [Constraint] Members are only the B1-launched root; its children are never pinned or invented, so a submitted
    //   launch makes ReadMembership Partial for good (containment course (c)).
    // [Constraint] Every wait reads the received clock: elapsed first, then cancellation; a lapse answers Expired and
    //   a withdrawal leaves the call unsettled (Unknown/CompletionUnknown), its task still held.
    internal sealed class ChromeProvider : IChromeProvider
    {
        private const int DiagnosticCharacters = 2048;
        private static readonly TimeSpan EndpointPoll = TimeSpan.FromMilliseconds(50);

        private readonly IOwnedProcessControl _processes;
        private readonly IHostObservation _observation;
        private readonly IFrameIngress _ingress;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<Task> _pending = new List<Task>();
        private readonly List<SdkPage> _pages = new List<SdkPage>();
        private bool _retired;
        private bool _launched;
        private bool _disconnectRequested;
        private IBrowser _browser;
        private Task<IBrowser> _connecting;
        private ClientWebSocket _socket;
        private OwnedTransport _transport;
        private Task _receive;
        private ProviderDisconnect _disconnect = new ProviderDisconnect(false, null);
        private int _callbacks;
        private int _losses;
        private ProcessRef _root;

        internal ChromeProvider(IOwnedProcessControl processes, IHostObservation observation, IFrameIngress ingress, TimeProvider time)
        {
            if (processes == null) throw new ArgumentNullException(nameof(processes));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (ingress == null) throw new ArgumentNullException(nameof(ingress));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _processes = processes;
            _observation = observation;
            _ingress = ingress;
            _time = time;
        }

        public ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode)
        {
            page = null;
            members = ImmutableArray<ProcessRef>.Empty;
            providerCode = null;
            if (launch == null || scope == null || string.IsNullOrEmpty(launch.BrowserImage) || string.IsNullOrEmpty(launch.ProfileRoot))
            {
                providerCode = "invalid-launch-terms";
                return ProviderStatus.Failed;
            }
            IBrowser browser;
            bool launched;
            lock (_gate)
            {
                if (_retired)
                {
                    providerCode = "provider-retired";
                    return ProviderStatus.Failed;
                }
                browser = _browser;
                launched = _launched;
            }
            if (browser == null)
            {
                if (launched)
                {
                    providerCode = Disconnected() ? "browser-lost" : "browser-not-connected";
                    return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
                }
                ProviderStatus started = Start(launch, scope, cut, cancellation, ref members, out browser, out providerCode);
                if (started != ProviderStatus.Done) return started;
            }
            return OpenPage(browser, launch, cut, cancellation, out page, ref providerCode);
        }

        public ProviderCloseOutcome Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            IBrowser browser;
            SdkPage[] pages;
            bool first;
            lock (_gate)
            {
                first = !_retired;
                _retired = true;
                _disconnectRequested = true;
                browser = _browser;
                pages = _pages.ToArray();
            }
            foreach (SdkPage owned in pages) owned.RequestClose();
            if (first && browser != null)
            {
                Task close = Run(() => browser.CloseAsync());
                Await(close, cut, cancellation);
            }
            DisconnectOwned();
            Ended ended = AwaitQuiet(cut, cancellation);
            int running = Acting();
            if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            if (ended == Ended.Cancelled) return new ProviderCloseOutcome(ProviderStatus.Unknown, running);
            return new ProviderCloseOutcome(ProviderStatus.Expired, running);
        }

        public ProviderDisconnect ReadDisconnect()
        {
            lock (_gate) return _disconnect;
        }

        public ProcessMembership ReadMembership()
        {
            lock (_gate) return _launched ? ProcessMembership.Partial : ProcessMembership.None;
        }

        // [Constraint] the first Open's launch, endpoint and connection under one cut. A root created but not
        //   published by B1, or an unidentified creation, is never a member; the launch is still submitted, so
        //   membership is Partial. A root that exits before the connection is a Closed Open with its disconnect kept.
        private ProviderStatus Start(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, ref ImmutableArray<ProcessRef> members, out IBrowser browser, out string providerCode)
        {
            browser = null;
            providerCode = null;
            string profile;
            try
            {
                profile = Path.Combine(launch.ProfileRoot, "mega-profile-" + Guid.NewGuid().ToString("N"));
                if (Directory.Exists(profile))
                {
                    providerCode = "profile-not-fresh";
                    return ProviderStatus.Failed;
                }
                Directory.CreateDirectory(profile);
            }
            catch (Exception failure)
            {
                providerCode = "profile:" + Describe(failure);
                return ProviderStatus.Failed;
            }
            lock (_gate) _launched = true;
            LaunchResult result = _processes.Launch(new LaunchRequest(scope, launch.BrowserImage, Arguments(launch, profile), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, cut), cancellation);
            if (result == null)
            {
                providerCode = "launch:none";
                return ProviderStatus.Unknown;
            }
            providerCode = "launch:" + result.Status.ToString();
            if (result.Status != LaunchStatus.Launched || result.Process == null)
            {
                if (result.Status == LaunchStatus.Failed) providerCode += ":" + result.Win32Error.ToString(CultureInfo.InvariantCulture);
                if (result.Status == LaunchStatus.Refused) providerCode += ":" + result.Refusal.ToString();
                if (result.Status == LaunchStatus.Failed || result.Status == LaunchStatus.Refused) return ProviderStatus.Failed;
                return result.Status == LaunchStatus.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
            }
            lock (_gate) _root = result.Process;
            members = ImmutableArray.Create(result.Process);
            string endpoint;
            ProviderStatus found = ReadEndpoint(profile, result.Process, cut, cancellation, out endpoint, out providerCode);
            if (found != ProviderStatus.Done) return found;
            return Connect(endpoint, cut, cancellation, out browser, out providerCode);
        }

        private static ImmutableArray<string> Arguments(BrowserLaunchTerms launch, string profile)
        {
            return ImmutableArray.Create(
                "--user-data-dir=" + profile,
                "--remote-debugging-port=0",
                "--headless=new",
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-background-networking",
                "--disable-component-update",
                "--disable-sync",
                "--disable-default-apps",
                "--disable-extensions",
                "--disable-domain-reliability",
                "--disable-client-side-phishing-detection",
                "--no-pings",
                "--metrics-recording-only",
                "--disable-features=Translate,OptimizationHints,MediaRouter,AutofillServerCommunication",
                "--window-size=" + launch.ViewportWidth.ToString(CultureInfo.InvariantCulture) + "," + launch.ViewportHeight.ToString(CultureInfo.InvariantCulture),
                "about:blank");
        }

        // [Constraint] DevToolsActivePort of the owned profile: its port line and browser path line, loopback only.
        private ProviderStatus ReadEndpoint(string profile, ProcessRef root, MonotonicCut cut, CancellationToken cancellation, out string endpoint, out string providerCode)
        {
            endpoint = null;
            providerCode = null;
            string file = Path.Combine(profile, "DevToolsActivePort");
            while (true)
            {
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired)
                {
                    providerCode = "endpoint:expired";
                    return ProviderStatus.Expired;
                }
                if (end == CutEnd.Withdrawn)
                {
                    providerCode = "endpoint:withdrawn";
                    return ProviderStatus.Unknown;
                }
                string[] lines = null;
                try
                {
                    if (File.Exists(file)) lines = File.ReadAllLines(file);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                int port;
                if (lines != null && lines.Length >= 2 && int.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port > 0 && port < 65536 && lines[1].Trim().StartsWith("/devtools/browser/", StringComparison.Ordinal))
                {
                    endpoint = "ws://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + lines[1].Trim();
                    return ProviderStatus.Done;
                }
                if (Exited(root, cut, cancellation))
                {
                    RecordDisconnect();
                    providerCode = "browser-exited-before-endpoint";
                    return ProviderStatus.Closed;
                }
                Pause(EndpointPoll, cut, cancellation);
            }
        }

        private bool Exited(ProcessRef root, MonotonicCut cut, CancellationToken cancellation)
        {
            ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(root), cut), cancellation);
            if (observed == null || observed.Status != ReadingStatus.Found || observed.Standings.IsDefault) return false;
            foreach (ProcessStanding standing in observed.Standings)
            {
                if (standing != null && standing.State == ProcessState.Exited) return true;
            }
            return false;
        }

        // [Constraint] a connection that completes after its Open answered is never published: Retire disconnects it.
        private ProviderStatus Connect(string endpoint, MonotonicCut cut, CancellationToken cancellation, out IBrowser browser, out string providerCode)
        {
            browser = null;
            var options = new ConnectOptions { BrowserWSEndpoint = endpoint, TransportFactory = CreateTransport, DefaultViewport = null };
            Task<IBrowser> connect = Run(() => Puppeteer.ConnectAsync(options, null));
            lock (_gate) _connecting = connect;
            Ended ended = Await(connect, cut, cancellation);
            lock (_gate)
            {
                if (ended != Ended.Completed || _retired)
                {
                    providerCode = ended == Ended.Completed ? "provider-retired" : "connect:" + ended.ToString();
                    return ended == Ended.Expired ? ProviderStatus.Expired : ended == Ended.Completed ? ProviderStatus.Failed : ProviderStatus.Unknown;
                }
            }
            if (connect.Status != TaskStatus.RanToCompletion || connect.Result == null)
            {
                providerCode = "connect:" + Describe(connect.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            browser = connect.Result;
            browser.Disconnected += OnDisconnected;
            lock (_gate)
            {
                _browser = browser;
                _connecting = null;
            }
            providerCode = "connected";
            return ProviderStatus.Done;
        }

        private ProviderStatus OpenPage(IBrowser browser, BrowserLaunchTerms launch, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, ref string providerCode)
        {
            page = null;
            Task<IBrowserContext> context = Run(() => browser.CreateBrowserContextAsync(null));
            Ended ended = Await(context, cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "context", ref providerCode);
            if (context.Status != TaskStatus.RanToCompletion)
            {
                providerCode = "context:" + Describe(context.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            Task<IPage> created = Run(() => context.Result.NewPageAsync());
            ended = Await(created, cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "page", ref providerCode);
            if (created.Status != TaskStatus.RanToCompletion)
            {
                providerCode = "page:" + Describe(created.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            var opened = new SdkPage(this, context.Result, created.Result);
            Task viewport = Run(() => created.Result.SetViewportAsync(new ViewPortOptions { Width = launch.ViewportWidth, Height = launch.ViewportHeight }));
            ended = Await(viewport, cut, cancellation);
            lock (_gate)
            {
                _pages.Add(opened);
                if (_retired)
                {
                    providerCode = "provider-retired";
                    return ProviderStatus.Failed;
                }
            }
            if (ended != Ended.Completed) return Unsettled(ended, "viewport", ref providerCode);
            if (viewport.Status != TaskStatus.RanToCompletion)
            {
                providerCode = "viewport:" + Describe(viewport.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            page = opened;
            providerCode = "opened";
            return ProviderStatus.Done;
        }

        private static ProviderStatus Unsettled(Ended ended, string stage, ref string providerCode)
        {
            providerCode = stage + ":" + ended.ToString();
            return ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
        }

        private Task<IConnectionTransport> CreateTransport(Uri url, IConnectionOptions options, CancellationToken cancellation)
        {
            return Run(() => CreateTransportAsync(url, options, cancellation));
        }

        // [Constraint] the socket is created and held here before it connects, so a late or failed connect still
        //   leaves it owned for disposal; the receive loop is started through Schedule and held.
        private async Task<IConnectionTransport> CreateTransportAsync(Uri url, IConnectionOptions options, CancellationToken cancellation)
        {
            var socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.Zero;
            lock (_gate) _socket = socket;
            await socket.ConnectAsync(url, cancellation).ConfigureAwait(false);
            var transport = new OwnedTransport(socket, Schedule, options == null || options.EnqueueTransportMessages);
            lock (_gate) _transport = transport;
            return transport;
        }

        private void Schedule(Func<CancellationToken, Task> receive, CancellationToken cancellation)
        {
            Task loop = Task.Run(() => receive(cancellation));
            lock (_gate) _receive = loop;
            Own(loop);
        }

        // [Constraint] the browser disconnects its connection; the transport this file created is then disposed
        //   too, so the socket's own disposal is this file's act. Repeated calls change nothing.
        private void DisconnectOwned()
        {
            IBrowser browser;
            Task<IBrowser> connecting;
            OwnedTransport transport;
            ClientWebSocket socket;
            lock (_gate)
            {
                _disconnectRequested = true;
                browser = _browser;
                connecting = _connecting;
                transport = _transport;
                socket = _socket;
            }
            if (connecting != null && connecting.Status == TaskStatus.RanToCompletion && connecting.Result != null && !ReferenceEquals(connecting.Result, browser)) Quietly(connecting.Result);
            if (browser != null) Quietly(browser);
            if (transport != null)
            {
                try
                {
                    transport.Dispose();
                }
                catch (Exception)
                {
                }
            }
            else if (socket != null)
            {
                try
                {
                    socket.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }

        private static void Quietly(IBrowser browser)
        {
            try
            {
                browser.Disconnect();
            }
            catch (Exception)
            {
            }
        }

        // [Constraint] quiet: the ledger is empty, no callback runs, the receive task ended, the transport (or an
        //   unconnected socket) was disposed, and a connection still being made has completed.
        private int Acting()
        {
            lock (_gate)
            {
                int acting = _pending.Count + _callbacks;
                if (_receive != null && !_receive.IsCompleted) acting++;
                if (_transport != null && !_transport.Disposed) acting++;
                if (_transport == null && _socket != null && _socket.State != WebSocketState.Closed && _socket.State != WebSocketState.Aborted && _socket.State != WebSocketState.None) acting++;
                if (_connecting != null && !_connecting.IsCompleted) acting++;
                foreach (SdkPage page in _pages) acting += page.ActingLocked();
                return acting;
            }
        }

        // [Constraint] Retire drives every page's subscription end itself (no Unsubscribe or Close need come first):
        //   each pass ends a reservation that became quiet before counting what still acts.
        private Ended AwaitQuiet(MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                SdkPage[] pages;
                lock (_gate) pages = _pages.ToArray();
                foreach (SdkPage page in pages) page.TryEndCast();
                if (Acting() == 0) return Ended.Completed;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired) return Ended.Expired;
                if (end == CutEnd.Withdrawn) return Ended.Cancelled;
                DisconnectOwned();
                Pause(EndpointPoll, cut, cancellation);
            }
        }

        // [Constraint] starts an SDK call and holds its task in the ledger until it completes; a synchronous throw
        //   becomes that task's fault.
        private Task Run(Func<Task> start)
        {
            Task task;
            try
            {
                task = start() ?? Task.FromResult(true);
            }
            catch (Exception failure)
            {
                var faulted = new TaskCompletionSource<bool>();
                faulted.SetException(failure);
                task = faulted.Task;
            }
            Own(task);
            return task;
        }

        private Task<T> Run<T>(Func<Task<T>> start)
        {
            Task<T> task;
            try
            {
                task = start();
                if (task == null)
                {
                    var missing = new TaskCompletionSource<T>();
                    missing.SetException(new InvalidOperationException("the SDK returned no task"));
                    task = missing.Task;
                }
            }
            catch (Exception failure)
            {
                var faulted = new TaskCompletionSource<T>();
                faulted.SetException(failure);
                task = faulted.Task;
            }
            Own(task);
            return task;
        }

        private void Own(Task task)
        {
            lock (_gate)
            {
                if (task.IsCompleted) return;
                _pending.Add(task);
            }
            task.ContinueWith(Settled, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void Settled(Task task)
        {
            lock (_gate) _pending.Remove(task);
        }

        // [Constraint] waits for the task, the cut's lapse on the received clock or the caller's withdrawal; elapsed
        //   is read first after every wake.
        private Ended Await(Task task, MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                if (task.IsCompleted) return Ended.Completed;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired) return Ended.Expired;
                if (end == CutEnd.Withdrawn) return Ended.Cancelled;
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                var lapse = new TaskCompletionSource<bool>();
                using (ITimer wake = _time.CreateTimer(state => ((TaskCompletionSource<bool>)state).TrySetResult(true), lapse, MonotonicCut.ArmInterval(remaining), Timeout.InfiniteTimeSpan))
                {
                    try
                    {
                        Task.WaitAny(new[] { task, lapse.Task }, cancellation);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
        }

        private void Pause(TimeSpan interval, MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            TimeSpan due = interval < remaining ? interval : remaining;
            if (due <= TimeSpan.Zero) return;
            var lapse = new TaskCompletionSource<bool>();
            using (ITimer wake = _time.CreateTimer(state => ((TaskCompletionSource<bool>)state).TrySetResult(true), lapse, MonotonicCut.ArmInterval(due), Timeout.InfiniteTimeSpan))
            {
                try
                {
                    lapse.Task.Wait(cancellation);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        private bool Disconnected()
        {
            lock (_gate) return _disconnect.Disconnected;
        }

        private void OnDisconnected(object sender, EventArgs args)
        {
            if (!EnterCallback()) return;
            try
            {
                bool requested;
                lock (_gate) requested = _disconnectRequested;
                if (!requested) RecordDisconnect();
            }
            finally
            {
                ExitCallback();
            }
        }

        // [Constraint] the first control-connection loss only, with this box's receipt reading (null when unread).
        private void RecordDisconnect()
        {
            ClockReading reading = _observation.ReadClock();
            lock (_gate)
            {
                _losses++;
                if (!_disconnect.Disconnected) _disconnect = new ProviderDisconnect(true, reading == null ? null : reading.Observed);
            }
        }

        private bool EnterCallback()
        {
            lock (_gate)
            {
                _callbacks++;
                return true;
            }
        }

        private void ExitCallback()
        {
            lock (_gate) _callbacks--;
        }

        private int Losses()
        {
            lock (_gate) return _losses;
        }

        // [Constraint] a fixed category for a provider code, never free text from the SDK or the page.
        private static string Describe(Exception failure)
        {
            Exception inner = Unwrap(failure);
            if (inner == null) return "unknown";
            if (inner is TargetClosedException) return "target-closed";
            if (inner is NavigationException) return "navigation";
            if (inner is SelectorException) return "selector";
            if (inner is EvaluationFailedException) return "evaluation";
            if (inner is TimeoutException) return "timeout";
            if (inner is WebSocketException) return "websocket";
            if (inner is OperationCanceledException) return "cancelled";
            if (inner is ObjectDisposedException) return "disposed";
            if (inner is IOException) return "io";
            if (inner is UnauthorizedAccessException) return "access";
            if (inner is PuppeteerException) return "puppeteer";
            return "other";
        }

        private static Exception Unwrap(Exception failure)
        {
            var aggregate = failure as AggregateException;
            while (aggregate != null && aggregate.InnerExceptions.Count == 1)
            {
                failure = aggregate.InnerExceptions[0];
                aggregate = failure as AggregateException;
            }
            return failure;
        }

        // [Constraint] the bounded text a diagnostic keeps and the UTF-8 bytes it omits.
        private static string Bounded(string text, out int omittedBytes)
        {
            omittedBytes = 0;
            if (text == null) return null;
            if (text.Length <= DiagnosticCharacters) return text;
            omittedBytes = Encoding.UTF8.GetByteCount(text.Substring(DiagnosticCharacters));
            return text.Substring(0, DiagnosticCharacters);
        }

        // [Constraint] a JPEG's pixel size from its first start-of-frame marker; 0 x 0 when none is found.
        private static void JpegSize(byte[] jpeg, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (jpeg == null || jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return;
            int at = 2;
            while (at + 4 <= jpeg.Length)
            {
                if (jpeg[at] != 0xFF)
                {
                    at++;
                    continue;
                }
                byte marker = jpeg[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                if (marker == 0xD8 || marker == 0x01 || marker >= 0xD0 && marker <= 0xD7)
                {
                    at += 2;
                    continue;
                }
                int length = (jpeg[at + 2] << 8) | jpeg[at + 3];
                bool frame = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (frame && at + 8 < jpeg.Length)
                {
                    height = (jpeg[at + 5] << 8) | jpeg[at + 6];
                    width = (jpeg[at + 7] << 8) | jpeg[at + 8];
                    return;
                }
                if (length < 2) return;
                at += 2 + length;
            }
        }

        private enum Ended { Completed, Expired, Cancelled }

        // [Constraint] the protected transport constructor with this file's scheduler: the socket and receive task
        //   stay held by the provider; Disposed records that this transport's own disposal actually ran.
        private sealed class OwnedTransport : WebSocketTransport
        {
            private int _disposed;

            internal OwnedTransport(WebSocket socket, TransportTaskScheduler scheduler, bool queueRequests) : base(socket, scheduler, queueRequests)
            {
            }

            internal bool Disposed { get { return Volatile.Read(ref _disposed) != 0; } }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                Interlocked.Exchange(ref _disposed, 1);
            }
        }

        // [Constraint] Holds the SDK browser, context and page objects for one session; screencast, disconnect and
        //   page-closed callbacks only enqueue into ingress or record their receipt time, never call back into the
        //   Protocol.
        // [Constraint] a call that returned unsettled (Expired or withdrawn) keeps its SDK task held; the next Execute
        //   or Observe on this page waits for it within its own cut and dispatches nothing while it acts (answering
        //   Expired or CompletionUnknown). Close never waits for it: closing the context is how it is stopped. No call
        //   registers on an operation token beyond its own return.
        // [Constraint] diagnostics: console and page-error entries since the operation's BeginOperationSpan, each call
        //   returning those received since the previous call; Collection is Observed when the page and connection
        //   stayed attached through the call's span, Interrupted when a loss or closure fell inside it, NotCollected
        //   when nothing was attached. A closure while Mega's own Close acts is left out only once that Close answered
        //   Done.
        private sealed class SdkPage : IProviderPage
        {
            private readonly ChromeProvider _owner;
            private readonly IBrowserContext _context;
            private readonly IPage _page;
            private readonly List<DiagnosticEntry> _entries = new List<DiagnosticEntry>();
            private int _cursor;
            private int _spanLosses;
            private bool _attached = true;
            private ProviderPageClosure _closure = new ProviderPageClosure(false, null);
            private bool _closing;
            private bool _closureDuringOwnClose;
            private Task _close;
            private SessionRef _session;
            private FrameBounds _bounds;
            private ICDPSession _cast;
            private bool _reserved;
            private bool _castClosed;
            private bool _ended;
            private bool _subscribing;
            private int _castCallbacks;
            private Task _castStop;
            private Task _castDetach;
            private Task _unsettled;

            internal SdkPage(ChromeProvider owner, IBrowserContext context, IPage page)
            {
                _owner = owner;
                _context = context;
                _page = page;
                page.Console += OnConsole;
                page.PageError += OnPageError;
                page.Close += OnClose;
                page.Error += OnCrash;
                _spanLosses = owner.Losses();
            }

            public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Outcome(lost, false, "lost-before-call");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Outcome(previous, false, "previous-call-acting");
                Task call;
                switch (intent)
                {
                    case CommandIntent.Navigate:
                        int timeout = Milliseconds(cut);
                        call = _owner.Run(() => _page.GoToAsync(authoredTarget, new NavigationOptions { Timeout = timeout, WaitUntil = new[] { WaitUntilNavigation.Load } }));
                        break;
                    case CommandIntent.ActivateTarget:
                        call = _owner.Run(() => _page.ClickAsync(authoredTarget, null));
                        break;
                    case CommandIntent.EnterText:
                        call = _owner.Run(() => _page.TypeAsync(authoredTarget, value ?? "", null));
                        break;
                    case CommandIntent.SelectOption:
                        call = _owner.Run(() => _page.SelectAsync(authoredTarget, new[] { value ?? "" }));
                        break;
                    case CommandIntent.ConfigureViewport:
                        int width;
                        int height;
                        if (!Viewport(value, out width, out height)) return Outcome(ProviderOperationStatus.Failed, false, "viewport:invalid");
                        call = _owner.Run(() => _page.SetViewportAsync(new ViewPortOptions { Width = width, Height = height }));
                        break;
                    default:
                        return Outcome(ProviderOperationStatus.Failed, false, "unsupported:" + intent.ToString());
                }
                Ended ended = _owner.Await(call, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(call);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "call:Expired");
                if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, false, "call:Cancelled");
                if (call.Status == TaskStatus.RanToCompletion) return Outcome(ProviderOperationStatus.Completed, true, "completed");
                return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
            }

            public ProviderObservation Observe(CommandIntent intent, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Observation(lost, ImmutableArray<CommandDetail>.Empty);
                if (intent != CommandIntent.VerifyProperty && intent != CommandIntent.VerifyCollection && intent != CommandIntent.WaitCondition) return Observation(ProviderOperationStatus.Failed, ImmutableArray<CommandDetail>.Empty);
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Observation(previous, ImmutableArray<CommandDetail>.Empty);
                const string script = "target => Array.from(document.querySelectorAll(target)).map(e => (e.tagName === 'INPUT' || e.tagName === 'SELECT' || e.tagName === 'TEXTAREA') ? String(e.value) : (e.textContent || '').trim())";
                Task<string[]> read = _owner.Run(() => _page.EvaluateFunctionAsync<string[]>(script, authoredTarget));
                Ended ended = _owner.Await(read, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(read);
                if (ended == Ended.Expired) return Observation(ProviderOperationStatus.Expired, ImmutableArray<CommandDetail>.Empty);
                if (ended == Ended.Cancelled) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                if (read.Status != TaskStatus.RanToCompletion) return Observation(Classify(read.Exception, cut), ImmutableArray<CommandDetail>.Empty);
                string[] values = read.Result ?? new string[0];
                ClockReading reading = _owner._observation.ReadClock();
                var cells = new ComparisonCell[values.Length];
                for (int at = 0; at < values.Length; at++) cells[at] = new ComparisonCell(at, "text", null, Disposition.Observed, values[at], null, false);
                var detail = new CommandDetail(authoredTarget, null, "observe", values.Length > 0 ? Disposition.Observed : Disposition.Absent, reading == null ? null : reading.Observed, ImmutableArray.Create(cells));
                return Observation(ProviderOperationStatus.Completed, ImmutableArray.Create(detail));
            }

            public ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation)
            {
                if (bounds == null || session == null) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:invalid");
                lock (_owner._gate)
                {
                    if (_reserved || _closing) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:not-admitted");
                }
                if (!_owner._ingress.BeginSubscription()) return new ScreencastOutcome(ProviderStatus.Failed, "ingress:closed");
                lock (_owner._gate)
                {
                    _reserved = true;
                    _subscribing = true;
                    _session = session;
                    _bounds = bounds;
                }
                try
                {
                    return Subscribing(bounds, cut, cancellation);
                }
                finally
                {
                    lock (_owner._gate) _subscribing = false;
                }
            }

            // [Constraint] the reserved subscription's registration: a stop requested meanwhile makes it detach the
            //   new session and attach nothing.
            private ScreencastOutcome Subscribing(FrameBounds bounds, MonotonicCut cut, CancellationToken cancellation)
            {
                Task<ICDPSession> create = _owner.Run(() => _page.CreateCDPSessionAsync());
                Ended ended = _owner.Await(create, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-session:" + ended.ToString());
                if (create.Status != TaskStatus.RanToCompletion || create.Result == null) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-session:" + Describe(create.Exception));
                ICDPSession cast = create.Result;
                bool closing;
                lock (_owner._gate)
                {
                    closing = _closing || _castClosed;
                    if (!closing) _cast = cast;
                }
                if (closing)
                {
                    _owner.Run(() => cast.DetachAsync());
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                cast.MessageReceived += OnCastMessage;
                var start = new Dictionary<string, object> { { "format", "jpeg" }, { "quality", 60 }, { "maxWidth", bounds.MaxWidth }, { "maxHeight", bounds.MaxHeight }, { "everyNthFrame", 1 } };
                Task started = _owner.Run(() => cast.SendAsync("Page.startScreencast", start, true, null));
                ended = _owner.Await(started, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start:" + ended.ToString());
                if (started.Status != TaskStatus.RanToCompletion) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-start:" + Describe(started.Exception));
                return new ScreencastOutcome(ProviderStatus.Done, "screencast");
            }

            public void BeginOperationSpan()
            {
                lock (_owner._gate)
                {
                    _entries.Clear();
                    _cursor = 0;
                    _spanLosses = _owner._losses;
                }
            }

            public ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestUnsubscribe();
                Ended ended = AwaitCast(cut, cancellation);
                int running = CastActing();
                if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                return new ProviderCloseOutcome(ended == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            public ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestClose();
                Task close;
                lock (_owner._gate) close = _close;
                Ended ended = close == null ? Ended.Completed : _owner.Await(close, cut, cancellation);
                Ended cast = AwaitCast(cut, cancellation);
                int running = CastActing();
                bool done = ended == Ended.Completed && cast == Ended.Completed && running == 0 && (close == null || close.Status == TaskStatus.RanToCompletion || _context.IsClosed);
                lock (_owner._gate)
                {
                    if (done && _closureDuringOwnClose) _closure = new ProviderPageClosure(false, null);
                }
                if (done) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                if (ended == Ended.Completed && cast == Ended.Completed && close != null && close.Status != TaskStatus.RanToCompletion) return new ProviderCloseOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, running);
                return new ProviderCloseOutcome(ended == Ended.Cancelled || cast == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            public ProviderPageClosure ReadPageClosed()
            {
                lock (_owner._gate) return _closure;
            }

            // [Constraint] requests the screencast stop and the context close once, without waiting; false when an
            //   earlier call already requested them.
            internal bool RequestClose()
            {
                RequestUnsubscribe();
                lock (_owner._gate)
                {
                    if (_close != null) return false;
                    _closing = true;
                }
                Task close = _owner.Run(() => _context.CloseAsync());
                lock (_owner._gate) _close = close;
                return true;
            }

            // [Constraint] under the owner's gate: this page's screencast work still acting (a held callback, an
            //   unfinished stop or detach, or a reservation not yet ended).
            internal int ActingLocked()
            {
                int acting = _castCallbacks;
                if (_castStop != null && !_castStop.IsCompleted) acting++;
                if (_castDetach != null && !_castDetach.IsCompleted) acting++;
                if (_reserved && !_ended) acting++;
                if (_subscribing) acting++;
                return acting;
            }

            private void RequestUnsubscribe()
            {
                ICDPSession cast;
                bool first;
                lock (_owner._gate)
                {
                    first = _reserved && !_castClosed;
                    _castClosed = true;
                    cast = _cast;
                }
                if (!first) return;
                if (cast != null)
                {
                    cast.MessageReceived -= OnCastMessage;
                    Task stop = _owner.Run(() => cast.SendAsync("Page.stopScreencast", null, true, null));
                    Task detach = _owner.Run(() => cast.DetachAsync());
                    lock (_owner._gate)
                    {
                        _castStop = stop;
                        _castDetach = detach;
                    }
                }
            }

            // [Constraint] the reservation ends exactly once, after the stop request, no callback inside this page's
            //   cast handler, and the stop and detach tasks completed; a late callback sees the closed flag and
            //   enqueues nothing.
            private Ended AwaitCast(MonotonicCut cut, CancellationToken cancellation)
            {
                while (true)
                {
                    if (TryEndCast()) return Ended.Completed;
                    CutEnd lapse = cut.End(_owner._time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (lapse == CutEnd.Expired) return Ended.Expired;
                    if (lapse == CutEnd.Withdrawn) return Ended.Cancelled;
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            // [Constraint] non-blocking: ends the reservation once quiet (exactly once); true when none is open.
            internal bool TryEndCast()
            {
                lock (_owner._gate)
                {
                    if (!_reserved || _ended) return true;
                    bool quiet = _castClosed && !_subscribing && _castCallbacks == 0 && (_castStop == null || _castStop.IsCompleted) && (_castDetach == null || _castDetach.IsCompleted);
                    if (!quiet) return false;
                    _ended = true;
                }
                _owner._ingress.EndSubscription();
                return true;
            }

            private void Unsettled(Task call)
            {
                lock (_owner._gate) _unsettled = call;
            }

            // [Constraint] Completed when no earlier unsettled call of this page still acts; otherwise this call's own
            //   lapse (Expired) or withdrawal (CompletionUnknown), with nothing dispatched.
            private ProviderOperationStatus AwaitPrevious(MonotonicCut cut, CancellationToken cancellation)
            {
                Task previous;
                lock (_owner._gate) previous = _unsettled;
                if (previous == null || previous.IsCompleted) return ProviderOperationStatus.Completed;
                Ended ended = _owner.Await(previous, cut, cancellation);
                if (ended == Ended.Completed) return ProviderOperationStatus.Completed;
                return ended == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private int CastActing()
            {
                lock (_owner._gate) return ActingLocked();
            }

            private void OnCastMessage(object sender, MessageEventArgs message)
            {
                if (message == null || message.MessageID != "Page.screencastFrame") return;
                _owner.EnterCallback();
                bool open;
                SessionRef session;
                ICDPSession cast;
                lock (_owner._gate)
                {
                    _castCallbacks++;
                    open = !_castClosed;
                    session = _session;
                    cast = _cast;
                }
                try
                {
                    if (!open) return;
                    JsonElement data = message.MessageData;
                    int frameSession;
                    JsonElement id;
                    if (data.TryGetProperty("sessionId", out id) && id.TryGetInt32(out frameSession) && cast != null)
                    {
                        var ack = new Dictionary<string, object> { { "sessionId", frameSession } };
                        _owner.Run(() => cast.SendAsync("Page.screencastFrameAck", ack, false, null));
                    }
                    ClockReading reading = _owner._observation.ReadClock();
                    JsonElement encoded;
                    byte[] jpeg = data.TryGetProperty("data", out encoded) && encoded.ValueKind == JsonValueKind.String ? Convert.FromBase64String(encoded.GetString()) : null;
                    _owner._ingress.Enqueue(reading == null ? Unstamped(session) : Frame(session, jpeg, data, reading));
                }
                catch (Exception)
                {
                }
                finally
                {
                    lock (_owner._gate) _castCallbacks--;
                    _owner.ExitCallback();
                }
            }

            // [Constraint] a frame's represented point is its local receipt reading; the browser's own timestamp is
            //   the image's production UTC only, never a tick in this clock domain.
            private static FrameEvent Frame(SessionRef session, byte[] jpeg, JsonElement data, ClockReading reading)
            {
                int width;
                int height;
                JpegSize(jpeg, out width, out height);
                ObservationTime receipt = reading.Observed;
                Disposition utc = Disposition.Unavailable;
                DateTimeOffset produced = default(DateTimeOffset);
                JsonElement metadata;
                JsonElement timestamp;
                double seconds;
                if (data.TryGetProperty("metadata", out metadata) && metadata.TryGetProperty("timestamp", out timestamp) && timestamp.TryGetDouble(out seconds) && seconds > 0)
                {
                    produced = DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
                    utc = Disposition.Observed;
                }
                var source = new ObservationTime(receipt.ClockDomain, false, 0, receipt.ReceiptTick, utc, produced, produced, TimeShape.Point, receipt.Precision);
                ImmutableArray<byte> image = jpeg == null ? default(ImmutableArray<byte>) : ImmutableArray.Create(jpeg);
                return new FrameEvent(FrameEventKind.Frame, session.ExecutionId, session, image, width, height, source, null, null);
            }

            // [Constraint] a frame received when no clock reading could be taken: a provider loss of one known frame
            //   with unknown source and receipt, never a frame with an invented time.
            private static FrameEvent Unstamped(SessionRef session)
            {
                var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                return new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, default(ImmutableArray<byte>), 0, 0, null, "receipt-unread", loss);
            }

            private void OnConsole(object sender, ConsoleEventArgs args)
            {
                if (args == null || args.Message == null) return;
                Record("console." + args.Message.Type.ToString().ToLowerInvariant(), args.Message.Text);
            }

            private void OnPageError(object sender, PageErrorEventArgs args)
            {
                if (args == null) return;
                Record("pageerror", args.Message);
            }

            private void Record(string kind, string text)
            {
                _owner.EnterCallback();
                try
                {
                    int omitted;
                    string kept = Bounded(text, out omitted);
                    ClockReading reading = _owner._observation.ReadClock();
                    var entry = new DiagnosticEntry(kind, kept, omitted, reading == null ? null : reading.Observed);
                    lock (_owner._gate) _entries.Add(entry);
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private void OnClose(object sender, EventArgs args)
            {
                Closed();
            }

            private void OnCrash(object sender, PuppeteerSharp.ErrorEventArgs args)
            {
                Closed();
            }

            private void Closed()
            {
                _owner.EnterCallback();
                try
                {
                    ClockReading reading = _owner._observation.ReadClock();
                    lock (_owner._gate)
                    {
                        _owner._losses++;
                        _attached = false;
                        if (_closure.Closed) return;
                        _closure = new ProviderPageClosure(true, reading == null ? null : reading.Observed);
                        _closureDuringOwnClose = _closing;
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private ProviderOperationStatus Lost()
            {
                lock (_owner._gate)
                {
                    if (_owner._disconnect.Disconnected) return ProviderOperationStatus.ConnectionLost;
                    if (_closure.Closed || !_attached) return ProviderOperationStatus.PageClosed;
                    return ProviderOperationStatus.Completed;
                }
            }

            private ProviderOperationStatus Classify(Exception failure, MonotonicCut cut)
            {
                Exception inner = Unwrap(failure);
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return lost;
                if (inner is TargetClosedException) return _owner.Disconnected() ? ProviderOperationStatus.ConnectionLost : ProviderOperationStatus.CompletionUnknown;
                if (cut.Lapsed(_owner._time.GetElapsedTime(cut.EntryTimestamp))) return ProviderOperationStatus.Expired;
                if (inner is NavigationException || inner is SelectorException || inner is EvaluationFailedException || inner is PuppeteerException) return ProviderOperationStatus.Failed;
                return ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationOutcome Outcome(ProviderOperationStatus status, bool delivered, string code)
            {
                DiagnosticsCollection collection;
                return new ProviderOperationOutcome(status, delivered, code, TakeEntries(out collection), collection);
            }

            private ProviderObservation Observation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details)
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderObservation(status, details, entries, collection);
            }

            // [Constraint] the entries received since the previous call of this span, and the collection fact over it;
            //   the next call's span starts here.
            private ImmutableArray<DiagnosticEntry> TakeEntries(out DiagnosticsCollection collection)
            {
                lock (_owner._gate)
                {
                    var taken = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < taken.Length; at++) taken[at] = _entries[_cursor + at];
                    _cursor = _entries.Count;
                    bool interrupted = _owner._losses != _spanLosses;
                    collection = !_attached && !interrupted ? DiagnosticsCollection.NotCollected : interrupted ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    _spanLosses = _owner._losses;
                    return ImmutableArray.Create(taken);
                }
            }

            private int Milliseconds(MonotonicCut cut)
            {
                double remaining = cut.Remaining(_owner._time.GetElapsedTime(cut.EntryTimestamp)).TotalMilliseconds;
                if (remaining < 1) return 1;
                return remaining > int.MaxValue ? int.MaxValue : (int)remaining;
            }

            private static bool Viewport(string value, out int width, out int height)
            {
                width = 0;
                height = 0;
                if (string.IsNullOrEmpty(value)) return false;
                string[] parts = value.Split('x');
                return parts.Length == 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out width) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out height) && width > 0 && height > 0;
            }
        }
    }
}
