// ◆ Owns the real C1/D2 pipe Pair, its partial starts, explicit public progress and independent joined cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    // [Constraint] Every shell is registered before composition/Start. Per-case roots and transcripts stay on both
    //   success and failure. One existing20s cleanup cut covers independent attempts over all registered owners.
    internal sealed class PreAcquireCase
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);
        internal readonly RunnerScope Runner = FitSharpToRuntimeBox.CreateRunnerScope();
        internal readonly StorageRoot Storage;
        internal readonly ProcessRef Self;
        internal readonly string Root;
        internal readonly string ClockDomain = "mega-clock-" + Guid.NewGuid().ToString("N");
        private readonly List<PreAcquirePeer> _owned = new List<PreAcquirePeer>();

        private PreAcquireCase()
        {
            Root = Path.Combine(Path.GetTempPath(), "mega-pa-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Storage = new StorageRoot(Path.Combine(Root, "local-record"));
            long birth, exit, kernel, user;
            Require(GetProcessTimes(GetCurrentProcess(), out birth, out exit, out kernel, out user), "cannot read Pair self identity at " + Root);
            Self = new ProcessRef(GetCurrentProcessId(), new DateTimeOffset(DateTime.FromFileTimeUtc(birth)), null);
        }

        internal PreAcquirePeer Create(string invocation, PreAcquirePeer earlier = null)
        {
            var peer = new PreAcquirePeer(this, invocation, _owned.Count);
            _owned.Add(peer);
            peer.Compose(earlier);
            return peer;
        }

        internal static void With(Action<PreAcquireCase> body)
        {
            var test = new PreAcquireCase();
            Exception primary = null;
            try { body(test); }
            catch (Exception error) { primary = error; }
            var errors = new List<Exception>();
            MonotonicCut cleanup = Stamp(Budget);
            foreach (PreAcquirePeer peer in test._owned)
                if (peer.Handoff != null) peer.Handoff.Available = true;
            foreach (PreAcquirePeer peer in test._owned)
            {
                try { peer.Cleanup(cleanup, errors); }
                catch (Exception error) { errors.Add(new InvalidOperationException("independent peer cleanup at " + test.Root, error)); }
            }
            try
            {
                var lines = new List<string> { "root " + test.Root, "self " + test.Self.Pid + " " + test.Self.StartTime.UtcTicks, "primary " + (primary == null ? "none" : primary.ToString()) };
                foreach (PreAcquirePeer peer in test._owned) lines.AddRange(peer.Describe());
                lines.AddRange(errors.Select(error => "cleanup-error " + error));
                File.WriteAllLines(Path.Combine(test.Root, "pair-transcript.txt"), lines, new UTF8Encoding(false));
            }
            catch (Exception error) { errors.Add(error); }
            if (errors.Count != 0)
            {
                if (primary != null) errors.Insert(0, primary);
                throw new AggregateException("Pair cleanup/evidence incomplete at " + test.Root, errors);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        internal RunRetireRequest RetireRequest() { return new RunRetireRequest(Stamp(Budget)); }
        internal static MonotonicCut Stamp(TimeSpan bound) { return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound); }
        internal static CutEnd End(MonotonicCut cut, CancellationToken token) { return cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), token.IsCancellationRequested); }
        internal static TimeSpan Remaining(MonotonicCut cut) { TimeSpan left = cut.Bound - TimeProvider.System.GetElapsedTime(cut.EntryTimestamp); return left > TimeSpan.Zero ? left : TimeSpan.Zero; }
        internal static bool Same(ExecutionBinding a, ExecutionBinding b)
        { return a != null && b != null && a.Root.Identity == b.Root.Identity && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && a.ActivationId == b.ActivationId; }
        internal static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long birth, out long exit, out long kernel, out long user);
    }

    internal sealed class PreAcquirePeer
    {
        private readonly PreAcquireCase _case;
        private readonly string _invocation;
        private readonly int _index;
        private readonly CancellationTokenSource _startStop = new CancellationTokenSource();
        private Thread _serving;
        private bool _threadStarted, _threadJoined, _fixtureRetired, _controlRetired, _serverRetired;
        private ServeAnswer _serveAnswer;
        private Exception _serveError;
        private LaunchBootstrap _bootstrap;
        internal ProcessRef Self { get { return _case.Self; } }
        internal PreAcquireAuthority Authority;
        internal PreAcquireRecord Record;
        internal PreAcquireCapture Capture;
        internal PreAcquirePolicy Policy;
        internal PreAcquireHandoff Handoff;
        internal PreAcquireJournal Journal;
        internal IRunControl Run;
        internal IScriptExecution Fixture;
        private IScriptServer _server;

        internal PreAcquirePeer(PreAcquireCase test, string invocation, int index) { _case = test; _invocation = invocation; _index = index; }

        internal void Compose(PreAcquirePeer earlier)
        {
            var order = new PreAcquireOrder();
            Authority = new PreAcquireAuthority(order);
            Record = new PreAcquireRecord(_case.Storage, _invocation, Authority);
            Capture = new PreAcquireCapture(Authority);
            Policy = new PreAcquirePolicy();
            Handoff = new PreAcquireHandoff(Record, Authority, order) { Earlier = earlier };
            var browser = new PreAcquireBrowser();
            var observation = new PreAcquireObservation(Self, _case.ClockDomain);
            var processes = new OwnProcessHost(Self);
            Run = LiveExecutionBox.Create(new LiveExecutionOptions("pair-holder-" + _index, TimeProvider.System),
                new ExecutionRecordOffer(Record, null, Record, null, null, Record), Authority, Policy,
                new BrowserSessionsOffer(browser, browser, null), Capture,
                new ExecutionObligationsOffer(Handoff, null, Handoff, null, null), processes, observation);
            Journal = new PreAcquireJournal(Run);
            byte[] random = new byte[16];
            using (var source = RandomNumberGenerator.Create()) source.GetBytes(random);
            string credential = Convert.ToBase64String(random);
            _bootstrap = new LaunchBootstrap("mega-pa-" + Guid.NewGuid().ToString("N"), credential, Mega.SharedPrimitives.Computes_ValueDigests.ValueDigest.Of(ImmutableArray.Create(credential)));
            _server = FitSharpToRuntimeBox.CreateServer(new ServerOptions(_bootstrap.Endpoint, 65536, PreAcquireCase.Budget, TimeProvider.System), Journal, observation);
            Fixture = FitSharpToRuntimeBox.CreateFixture(new FixtureOptions("C:\\not-launched\\host.exe", 65536, TimeProvider.System), processes, processes, _case.Runner);
        }

        internal ScriptActivateAnswer StartAndActivate(string duration)
        {
            _serving = new Thread(() => { try { _serveAnswer = _server.StartServing(new ServeRequest(Self, _bootstrap.AuthenticationDigest), _startStop.Token); } catch (Exception error) { _serveError = error; } });
            _serving.IsBackground = true;
            _serving.Start(); _threadStarted = true;
            StartRuntimeAnswer start = Fixture.StartOwnedRuntime(new StartRuntimeRequest("pair-" + _invocation, PreAcquireCase.Budget, _bootstrap), CancellationToken.None);
            PreAcquireCase.Require(start.Status == StartRuntimeStatus.Started, "fixture failed to start " + start.Status);
            PreAcquireCase.Require(_serving.Join(PreAcquireCase.Budget), "StartServing did not join"); _threadJoined = true;
            if (_serveError != null) ExceptionDispatchInfo.Capture(_serveError).Throw();
            PreAcquireCase.Require(_serveAnswer == ServeAnswer.Serving, "server did not serve");
            return Fixture.Activate(new ScriptActivateRequest(_invocation, new ExternalReferences("pair-run", "pair-test", _invocation), duration, null, PreAcquireCase.Budget, PreAcquireCase.Budget), CancellationToken.None);
        }

        internal void ProgressAndJoin() { MonotonicCut cut = PreAcquireCase.Stamp(PreAcquireCase.Budget); Progress(cut); JoinRetired(cut); }
        internal void JoinRetired() { JoinRetired(PreAcquireCase.Stamp(PreAcquireCase.Budget)); }
        private void Progress(MonotonicCut cut)
        {
            if (Record.Activations.Count == 0 || Authority.Released) return;
            if (Record.Terminal == null) Run.End(new EndRequest(Record.Binding, "pair-cleanup", cut), CancellationToken.None);
            while (PreAcquireCase.End(cut, CancellationToken.None) == CutEnd.None)
            {
                TerminalSnapshot terminal = Record.Terminal;
                PreAcquireCase.Require(terminal != null, "cleanup has no known terminal");
                ReleaseAnswer release = Run.AwaitRelease(new AwaitReleaseRequest(Record.Binding, terminal.Identity, cut), CancellationToken.None);
                if (release.Status == ReleaseStatus.Released) return;
                PreAcquireCase.Require(release.Status == ReleaseStatus.Owed, "unexpected cleanup release " + release.Status);
                Thread.Sleep(10);
            }
            throw new InvalidOperationException("C1 release remains owed");
        }

        private void JoinRetired(MonotonicCut cut)
        {
            _fixtureRetired = Fixture.Retire(new ScriptRetireRequest(PreAcquireCase.Remaining(cut)), CancellationToken.None) == ScriptRetireAnswer.Retired;
            PreAcquireCase.Require(_fixtureRetired, "fixture retirement owed");
            _controlRetired = Run.Retire(new RunRetireRequest(cut), CancellationToken.None).Status == RunRetireStatus.Retired;
            PreAcquireCase.Require(_controlRetired, "C1 retirement owed after release");
            while (PreAcquireCase.End(cut, CancellationToken.None) == CutEnd.None)
            {
                _serverRetired = _server.Retire(new ServeRetireRequest(PreAcquireCase.Remaining(cut)), CancellationToken.None) == ServeRetireAnswer.Retired;
                if (_serverRetired) return;
                Thread.Sleep(10);
            }
            throw new InvalidOperationException("server retirement owed");
        }

        internal void Cleanup(MonotonicCut cut, List<Exception> errors)
        {
            Action<Action> attempt = action => { try { action(); } catch (Exception error) { errors.Add(new InvalidOperationException("peer " + _index + " at " + _case.Root, error)); } };
            attempt(() => _startStop.Cancel());
            if (Fixture != null && !_fixtureRetired) attempt(() => { _fixtureRetired = Fixture.Retire(new ScriptRetireRequest(PreAcquireCase.Remaining(cut)), CancellationToken.None) == ScriptRetireAnswer.Retired; PreAcquireCase.Require(_fixtureRetired, "fixture cleanup owed"); });
            if (_threadStarted && !_threadJoined) attempt(() => { _threadJoined = _serving.Join(PreAcquireCase.Remaining(cut)); PreAcquireCase.Require(_threadJoined, "serving thread cleanup owed"); });
            if (Run != null && Record != null) attempt(() => Progress(cut));
            if (Run != null && !_controlRetired) attempt(() => { _controlRetired = Run.Retire(new RunRetireRequest(cut), CancellationToken.None).Status == RunRetireStatus.Retired; PreAcquireCase.Require(_controlRetired, "C1 cleanup owed"); });
            if (_server != null && !_serverRetired) attempt(() =>
            {
                while (PreAcquireCase.End(cut, CancellationToken.None) == CutEnd.None)
                {
                    _serverRetired = _server.Retire(new ServeRetireRequest(PreAcquireCase.Remaining(cut)), CancellationToken.None) == ServeRetireAnswer.Retired;
                    if (_serverRetired) return;
                    Thread.Sleep(10);
                }
                throw new InvalidOperationException("server cleanup owed");
            });
            if (!_threadStarted || _threadJoined) attempt(() => _startStop.Dispose());
            if (_serveError != null) errors.Add(_serveError);
        }

        internal IEnumerable<string> Describe()
        {
            yield return "peer " + _index + " invocation " + _invocation + " threadStarted " + _threadStarted + " threadJoined " + _threadJoined + " fixtureRetired " + _fixtureRetired + " C1Retired " + _controlRetired + " serverRetired " + _serverRetired;
            if (Authority != null) yield return "authority acquired " + Authority.Acquires.Count + " released " + Authority.Released + " releaseOrder " + Authority.ReleaseOrder;
            if (Record != null) yield return "record binding " + PreAcquireJournal.BindingText(Record.Binding) + " terminal " + (Record.Terminal == null ? "none" : Record.Terminal.Identity);
            if (Handoff != null) yield return "handoff bound " + Handoff.Bound + " bindOrder " + Handoff.BoundOrder + " unavailableOffers " + Handoff.UnavailableOffers + " settlementReads " + Handoff.Reads;
            if (Journal != null) foreach (string line in Journal.Transcript()) yield return line;
        }
    }
}
