// ◆ Real writer, record and browser roots for one issuance cooperation; owns its loopback effect witness, exact
//   held-root handle, storage and profile roots, and every participant's checked cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Construction acquires nothing. Prepare's acquired resources remain accessible to Cleanup after
    //   any failed preparation. No authority, policy, binding, session or issuance answer is substituted.
    internal sealed class SessionLineParticipants
    {
        // [Constraint] Closed TEST corpus: Issuance admits two short commands; the two Cleanup cases admit none.
        //   This finite ER profile is not a shipping default and the same object governs every read of this fixture.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));
        internal static readonly TimeSpan LineBudget = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mega-real-session-line-" + Guid.NewGuid().ToString("N"));
        private readonly object _gate = new object();
        private readonly List<string> _effects = new List<string>();
        private TcpListener _listener;
        private TcpClient _client;
        private Thread _server;
        private bool _serverStarted;
        private bool _stopping;
        private Exception _serverFailure;
        private Process _rootHandle;
        private ProcessRef _rootProcess;
        private bool _acquireUnanswered;
        private bool _browserRetired, _framesRetired, _processesRetired, _writerReleased, _rootExitEstablished;
        private readonly Func<IHostObservation, IHostObservation> _hostView;

        internal SessionLineParticipants() : this(host => host) { }

        // [Constraint] The view receives the real host and may withhold its readings from this arrangement; it
        //   supplies no process, clock or exit fact the real host did not establish.
        internal SessionLineParticipants(Func<IHostObservation, IHostObservation> hostView)
        {
            _hostView = hostView;
        }

        internal IHostObservation Host { get; private set; }
        internal SingleExecutionWriterOffer Writer { get; private set; }
        internal ExecutionRecordOffer Record { get; private set; }
        internal WriterGrant Grant { get; private set; }
        internal ExecutionBinding Binding { get; private set; }
        internal OwnedScope Scope { get; private set; }
        internal OwnedProcessesOffer Owned { get; private set; }
        internal BrowserSessionsOffer Browser { get; private set; }
        internal string PageUrl { get; private set; }
        internal string OwnedRoot { get { return _root; } }
        internal int EffectCount { get { lock (_gate) return _effects.Count; } }
        internal string[] Effects { get { lock (_gate) return _effects.ToArray(); } }

        internal void Prepare()
        {
            string imageHash = PinnedChromeImage.Actual();
            if (imageHash != PinnedChromeImage.Sha256) throw new InvalidOperationException("pinned Chrome hash mismatch: " + imageHash);
            Directory.CreateDirectory(_root);
            string storage = Path.Combine(_root, "record");
            string profiles = Path.Combine(_root, "profiles");
            Directory.CreateDirectory(storage);
            Directory.CreateDirectory(profiles);
            Host = _hostView(HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, HostMachineBox.CreateClockContextSource().Acquire())));
            PolicyResolutionResult policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(Path.Combine(_root, "undeployed-policy"), TimeProvider.System)).ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, Cut()), CancellationToken.None);
            if (policy.Status != PolicyResolutionStatus.NoConfiguredCoverage) throw new InvalidOperationException("policy absence was not established: " + policy.Status);
            var root = new StorageRoot(storage);
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, TimeProvider.System));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(root, TimeProvider.System, _historyReadLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), 8), Writer.WriteTail);
            string invocation = "native-gate-" + Guid.NewGuid().ToString("N");
            Binding = Record.Activation.BindInvocation(invocation);
            _acquireUnanswered = true;
            AcquireResult acquired = Writer.Authority.Acquire(new AcquireRequest(Binding, "session-line-owner", GrantPurpose.Live, Cut()), CancellationToken.None);
            _acquireUnanswered = false;
            Grant = acquired.Grant;
            if (acquired.Status != AcquireStatus.Acquired || Grant == null) throw new InvalidOperationException("real authority acquisition answered " + acquired.Status);
            ClockReading observed = Reading();
            TimeSpan duration = TimeSpan.FromMinutes(5);
            ActivateResult activation = Record.Activation.Activate(new ActivateRequest(Grant, invocation, new ExternalReferences("gate-cooperation", null, null), new LifecycleSettings(duration, false, 4, false),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, policy.Digest, policy.Terms, policy.InvalidReason), new DeadlineCoordinates(observed.Observed.ReceiptTick, observed.Observed.ClockDomain, duration), observed.Observed, Cut()), CancellationToken.None);
            if (activation.Status != ActivateStatus.Accepted) throw new InvalidOperationException("real activation answered " + activation.Status);
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, null));
            Scope = new OwnedScope(Binding.ExecutionId, OwnedScopeKind.Execution);
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            PageUrl = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/page";
            _server = new Thread(Serve) { IsBackground = true, Name = "Mega session-line HTTP witness" };
            _server.Start();
            _serverStarted = true;
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(PinnedChromeImage.Image, profiles, 800, 600), TimeProvider.System), Owned.Control, Host, Record.Effects);
        }

        internal ClockReading Reading()
        {
            ClockReading reading = Host.ReadClock();
            if (reading == null || reading.Observed == null) throw new InvalidOperationException("the real host supplied no clock observation");
            return reading;
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), LineBudget);
        }

        internal static ProtectedCommandMeaning Meaning(string id, int row, CommandIntent intent, string session, string target, ImmutableArray<string> values)
        {
            return new ProtectedCommandMeaning(id, row, intent, intent.ToString(), target, "real-gate", session, ValueDigest.Of(values), WaitIntent.NotAWait, "local-witness", ImmutableArray.Create(target), null, LineBudget, "test-authored", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", null, ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        // [Constraint] Opens the exact root while it is alive and keeps its process object observable after B1's pin
        //   is released. A pid with a different creation time is a setup failure, never an observed exit.
        internal void HoldRoot(ProcessRef root)
        {
            _rootProcess = root;
            _rootHandle = Process.GetProcessById(root.Pid);
            IntPtr handle = _rootHandle.Handle;
            if (handle == IntPtr.Zero || new DateTimeOffset(_rootHandle.StartTime.ToUniversalTime()) != root.StartTime) throw new InvalidOperationException("the independent handle did not identify the returned held root");
        }

        internal bool AwaitEffects(int count)
        {
            DateTime end = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (_effects.Count < count && _serverFailure == null)
                {
                    TimeSpan left = end - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                if (_serverFailure != null) throw new InvalidOperationException("HTTP witness failed", _serverFailure);
                return _effects.Count >= count;
            }
        }

        // [Constraint] Both enabled buttons have the same observable native action. The healthy click calibrates
        //   the witness for a wrongly dispatched mismatch or replay; the listener owns its port continuously.
        private const string Page = "<!doctype html><button id='act' onclick=\"hit('act')\">act</button><button id='blocked' onclick=\"hit('blocked')\">blocked</button><span id='count'>0</span><script>function hit(which){let e=document.getElementById('count');e.textContent=String(Number(e.textContent)+1);fetch('/effect?button='+which,{cache:'no-store'});}</script>";

        private void Serve()
        {
            try
            {
                while (true)
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    lock (_gate)
                    {
                        if (_stopping) { client.Close(); return; }
                        _client = client;
                    }
                    using (client)
                    {
                        client.ReceiveTimeout = 1000;
                        client.SendTimeout = 5000;
                        using (NetworkStream stream = client.GetStream())
                        using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
                        {
                            string request;
                            // [Constraint] Chrome may preconnect without sending a request. Bound that idle socket;
                            //   the independently awaited effect must still arrive on a subsequent actual request.
                            try { request = reader.ReadLine(); }
                            catch (IOException) { continue; }
                            if (request == null) continue;
                            string header;
                            int bytes = request.Length;
                            do
                            {
                                header = reader.ReadLine();
                                if (header == null) throw new IOException("HTTP request headers ended early");
                                bytes += header.Length;
                                if (bytes > 16384) throw new IOException("HTTP request exceeded the witness header bound");
                            } while (header.Length != 0);
                            string[] fields = request.Split(' ');
                            if (fields.Length < 2) throw new IOException("malformed HTTP witness request");
                            string target = fields[1];
                            if (target.StartsWith("/effect?", StringComparison.Ordinal))
                            {
                                lock (_gate) { _effects.Add(target); Monitor.PulseAll(_gate); }
                            }
                            byte[] body = Encoding.UTF8.GetBytes(target == "/page" ? Page : "ok");
                            byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + (target == "/page" ? "text/html; charset=utf-8" : "text/plain") + "\r\nCache-Control: no-store\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n");
                            stream.Write(response, 0, response.Length);
                            stream.Write(body, 0, body.Length);
                        }
                    }
                    lock (_gate) _client = null;
                }
            }
            catch (Exception failure)
            {
                lock (_gate)
                {
                    if (!_stopping) _serverFailure = failure;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        // [Constraint] Every product owner must establish its own exit. Errors are returned for the assertion to
        //   combine with its primary failure; no cleanup error, Owed tail or failed root removal is swallowed.
        //   The owned roots hold the writer's durable record and the browser profiles: they are removed only after
        //   the browser, frame and process owners are joined, the held root's exit is established by the process still
        //   alive check and the real host's exact-identity observation, the listener activity has joined, and the real
        //   authority answered Released with zero acting for the grant (or no grant was ever held). Any other answer
        //   leaves the roots in place and reports them. A repeated call re-attempts only the owners that have not yet
        //   been established, with its own writer release budget; the held root's exact identity and independent
        //   handle are kept until its exit is established and are never dropped by a failed attempt.
        internal Exception Cleanup()
        {
            return Cleanup(LineBudget);
        }

        internal Exception Cleanup(TimeSpan writerReleaseBudget)
        {
            var failures = new List<Exception>();
            if (Browser != null)
            {
                if (!_browserRetired)
                {
                    try
                    {
                        DateTime end = DateTime.UtcNow + Watchdog;
                        BrowserRetireAnswer retired;
                        do
                        {
                            retired = Browser.Sessions.RetireBrowser(new RetireBrowserRequest(Binding, Scope, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(5))), CancellationToken.None);
                        } while (retired.Status != BrowserRetireStatus.Retired && DateTime.UtcNow < end);
                        if (retired.Status != BrowserRetireStatus.Retired || retired.PageUsesActing != 0 || retired.OutstandingOperations != 0 || !retired.StillOwned.IsEmpty) throw new InvalidOperationException("browser cleanup remains " + retired.Status);
                        _browserRetired = true;
                    }
                    catch (Exception failure) { failures.Add(failure); }
                }
                if (!_framesRetired)
                {
                    try
                    {
                        ClockReading cutoff = Host.ReadClock();
                        if (Browser.Frames.RetireFrames(new RetireFramesRequest(Binding, cutoff == null ? null : cutoff.Observed)).Status != FrameRetireStatus.Retired) throw new InvalidOperationException("the unconfigured frame owner remains owed");
                        _framesRetired = true;
                    }
                    catch (Exception failure) { failures.Add(failure); }
                }
            }
            if (Owned != null && !_processesRetired)
            {
                try
                {
                    if (Owned.Retirement.Retire(Cut(), CancellationToken.None) != AcquisitionRetirementStatus.Retired) throw new InvalidOperationException("owned-process activity cleanup remains owed");
                    _processesRetired = true;
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (_rootProcess != null && !_rootExitEstablished)
            {
                try
                {
                    if (_rootHandle != null && !_rootHandle.WaitForExit(0)) throw new InvalidOperationException("the independently held root is still alive");
                    ObserveProcessesResult observed = Host.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(_rootProcess), Cut()), CancellationToken.None);
                    if (observed.Status != ReadingStatus.Found || observed.Standings.Length != 1 || observed.Standings[0].State != ProcessState.Exited) throw new InvalidOperationException("the real host did not establish the exact held root's exit");
                    _rootExitEstablished = true;
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (_rootExitEstablished && _rootHandle != null)
            {
                try
                {
                    _rootHandle.Dispose();
                    _rootHandle = null;
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (Grant != null && !_writerReleased)
            {
                try
                {
                    ReleaseResult released = Writer.Authority.Release(new ReleaseRequest(Grant, new MonotonicCut(TimeProvider.System.GetTimestamp(), writerReleaseBudget)), CancellationToken.None);
                    if (released.Status != AuthorityReleaseStatus.Released || released.Acting != 0) throw new InvalidOperationException("writer cleanup answered " + released.Status + " with " + released.Acting.ToString(CultureInfo.InvariantCulture) + " acting");
                    _writerReleased = true;
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            bool writerFree = _writerReleased || (Grant == null && !_acquireUnanswered);
            try
            {
                lock (_gate)
                {
                    _stopping = true;
                    if (_client != null) _client.Close();
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            try { if (_listener != null) _listener.Stop(); }
            catch (Exception failure) { failures.Add(failure); }
            bool serverJoined = !_serverStarted || _server.Join(Watchdog);
            if (!serverJoined) failures.Add(new InvalidOperationException("HTTP witness activity did not join"));
            if (_serverFailure != null) failures.Add(new InvalidOperationException("HTTP witness failed", _serverFailure));
            bool browserJoined = Browser == null || (_browserRetired && _framesRetired), processesJoined = Owned == null || _processesRetired, rootExited = _rootProcess == null || _rootExitEstablished;
            for (int attempt = 0; browserJoined && processesJoined && rootExited && serverJoined && writerFree && attempt < 40 && Directory.Exists(_root); attempt++)
            {
                try { Directory.Delete(_root, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
            if (Directory.Exists(_root)) failures.Add(new InvalidOperationException("owned session-line roots remain: " + _root));
            return failures.Count == 0 ? null : new AggregateException("session-line cooperation cleanup failed", failures);
        }

        // [Constraint] A cleanup failure never replaces the primary failure: both are kept in one aggregate.
        internal static Exception Combine(Exception primary, Exception cleanup)
        {
            if (primary != null && cleanup != null) return new AggregateException("cooperation assertion and cleanup failed", primary, cleanup);
            return primary ?? cleanup;
        }

        internal static void Conclude(Exception primary, Exception cleanup)
        {
            Exception failure = Combine(primary, cleanup);
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
