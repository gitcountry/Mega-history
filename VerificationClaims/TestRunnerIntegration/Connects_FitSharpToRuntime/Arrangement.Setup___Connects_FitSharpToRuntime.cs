//◆ Pairs the public fixture/server in-process over a fresh pipe with this process as both identities.
//◆ Best-known arts: public composition; per-case endpoint/credential isolation.
//◇ Minimal sufficiency: the live host entry is not composed; real launch is substituted.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ One case owns every pairing it creates before Start can allocate native work. All pairings are
    //◆  retired after the assertion body, even when it throws; cleanup errors are combined with its primary failure.
    internal sealed class ChannelPairings
    {
        private readonly List<ChannelPairing> _owned = new List<ChannelPairing>();

        internal ChannelPairing Create(RunnerScope runner)
        {
            return Create(runner, null);
        }

        //◆ The same pairing with an explicit run controller behind its server: a case needing the real
        //◆  IRunControl supplies it, and every case that supplies none keeps the default scripted one.
        internal ChannelPairing Create(RunnerScope runner, IRunControl run, IHostObservation observation = null)
        {
            var pairing = new ChannelPairing(runner, run, observation);
            _owned.Add(pairing);
            return pairing;
        }

        internal static void With(Action<ChannelPairings> body)
        {
            var pairings = new ChannelPairings();
            Exception primary = null;
            try { body(pairings); }
            catch (Exception error) { primary = error; }
            var errors = new List<Exception>();
            for (int index = pairings._owned.Count - 1; index >= 0; --index)
            {
                try { pairings._owned[index].Cleanup(errors); }
                catch (Exception error) { errors.Add(error); }
            }
            if (errors.Count != 0)
            {
                if (primary != null) errors.Insert(0, primary);
                throw new AggregateException("Channel pairing cleanup did not complete", errors);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }
    }

    //◆ CreateServer serves in-process; real PrivateHostLaunch uses a process substitute reporting this host as the
    //◆ child.
    //◆ Both peer checks use this exact PID/start time; each Pair owns a fresh endpoint and 128-bit credential.
    //◆ This is public box integration, not the live host entry or an actual launched private host.
    internal sealed class ChannelPairing
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);
        internal const int MaxFrameBytes = 65536;
        internal readonly ProcessRef Self;
        internal readonly LaunchBootstrap Bootstrap;
        //◆ Run is the default scripted controller; Served is the one the server was actually given, which is Run
        //◆  unless the case supplied its own.
        internal readonly ScriptedRunControl Run = new ScriptedRunControl();
        internal readonly IRunControl Served;
        internal readonly OwnProcessHost Processes;
        internal readonly IScriptServer Server;
        internal readonly IScriptExecution Fixture;
        private Thread _serving;
        private ServeAnswer _served;
        private Exception _serveFailure;
        private readonly CancellationTokenSource _startCancellation = new CancellationTokenSource();
        private readonly ManualResetEventSlim _ready = new ManualResetEventSlim(false);
        private bool _servingStarted;
        internal bool CleanupComplete { get; private set; }

        internal ChannelPairing(RunnerScope runner) : this(runner, null) { }

        internal ChannelPairing(RunnerScope runner, IRunControl run, IHostObservation observation = null)
        {
            Self = SelfIdentity();
            Served = run ?? Run;
            Processes = new OwnProcessHost(Self);
            string credential = Credential();
            Bootstrap = new LaunchBootstrap("mega-d2-" + Guid.NewGuid().ToString("N"), credential, ValueDigest.Of(ImmutableArray.Create(credential)));
            Server = FitSharpToRuntimeBox.CreateServer(new ServerOptions(Bootstrap.Endpoint, MaxFrameBytes, Budget, TimeProvider.System), Served, observation ?? new ScriptedObservation());
            Fixture = FitSharpToRuntimeBox.CreateFixture(new FixtureOptions("C:\\not-launched\\host.exe", MaxFrameBytes, TimeProvider.System), Processes, Processes, runner);
        }

        //◆ Serving starts on its own thread (Accept waits for the fixture's Connect); Start then connects
        //◆  the fixture and waits for serving to answer.
        internal StartRuntimeAnswer Start()
        {
            _serving = new Thread(() =>
            {
                try
                {
                    _ready.Set();
                    _served = Server.StartServing(new ServeRequest(Self, Bootstrap.AuthenticationDigest), _startCancellation.Token);
                }
                catch (Exception error) { _serveFailure = error; }
            });
            _serving.IsBackground = true;
            _serving.Start();
            _servingStarted = true;
            Assert.True(_ready.Wait(Budget));
            StartRuntimeAnswer started = Fixture.StartOwnedRuntime(new StartRuntimeRequest("script-d2", Budget, Bootstrap), CancellationToken.None);
            Assert.True(_serving.Join(Budget));
            if (_serveFailure != null) ExceptionDispatchInfo.Capture(_serveFailure).Throw();
            Assert.Equal(ServeAnswer.Serving, _served);
            return started;
        }

        //◆ Cleanup disconnects the fixture before asking the healthy-peer-preserving server to retire.
        //◆  A pending Start is cancelled and its exact thread joined; a timeout/error is recorded, never called clean.
        //◆  Each pairing has one cleanup budget, shared by all these steps, separate from the product operation cut.
        internal void Cleanup(List<Exception> errors)
        {
            var bound = System.Diagnostics.Stopwatch.StartNew();
            int before = errors.Count;
            bool servingJoined = !_servingStarted;
            bool fixtureRetired = false;
            bool serverRetired = false;
            try { _startCancellation.Cancel(); }
            catch (Exception error) { errors.Add(error); }
            try
            {
                TimeSpan remaining = Remaining(bound);
                using (var watchdog = new CancellationTokenSource(remaining))
                    fixtureRetired = Fixture.Retire(new ScriptRetireRequest(remaining), watchdog.Token) == ScriptRetireAnswer.Retired;
                if (!fixtureRetired) errors.Add(new InvalidOperationException("Fixture channel retirement remains owed"));
            }
            catch (Exception error) { errors.Add(error); }
            try
            {
                if (_servingStarted) servingJoined = _serving.Join(Remaining(bound));
                if (!servingJoined) errors.Add(new InvalidOperationException("StartServing thread did not end"));
                if (_serveFailure != null) errors.Add(_serveFailure);
            }
            catch (Exception error) { errors.Add(error); }
            try
            {
                serverRetired = RetireServer(Remaining(bound)) == ServeRetireAnswer.Retired;
                if (!serverRetired) errors.Add(new InvalidOperationException("Server connection retirement remains owed"));
            }
            catch (Exception error) { errors.Add(error); }
            if (servingJoined)
            {
                _ready.Dispose();
                _startCancellation.Dispose();
            }
            if (serverRetired) Run.BoundaryReported.Dispose();
            CleanupComplete = fixtureRetired && serverRetired && servingJoined && errors.Count == before;
        }

        private static TimeSpan Remaining(System.Diagnostics.Stopwatch bound)
        {
            TimeSpan remaining = Budget - bound.Elapsed;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        //◆ Each Retire ask gets a new cut/watchdog from the case's remaining budget; stop on Retired or case expiry.
        //◇ Peer-end reporting precedes admission closure, so an intervening Owed requires a fresh bounded operation.
        internal ServeRetireAnswer RetireServer()
        {
            return RetireServer(Budget);
        }

        private ServeRetireAnswer RetireServer(TimeSpan budget)
        {
            var bound = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                ServeRetireAnswer answer;
                TimeSpan remaining = budget - bound.Elapsed;
                if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
                using (var watchdog = new CancellationTokenSource(remaining))
                {
                    answer = Server.Retire(new ServeRetireRequest(remaining), watchdog.Token);
                }
                if (answer == ServeRetireAnswer.Retired || bound.Elapsed >= budget) return answer;
                Thread.Sleep(10);
            }
        }

        private static string Credential()
        {
            byte[] random = new byte[16];
            using (var source = RandomNumberGenerator.Create()) source.GetBytes(random);
            return Convert.ToBase64String(random);
        }

        //◆ this process's PID and creation time as UTC ticks, read through GetProcessTimes as the
        //◆  transport reads a peer.
        internal static ProcessRef SelfIdentity()
        {
            long created, exited, kernel, user;
            Assert.True(GetProcessTimes(GetCurrentProcess(), out created, out exited, out kernel, out user));
            return new ProcessRef(GetCurrentProcessId(), new DateTimeOffset(DateTime.FromFileTimeUtc(created).Ticks, TimeSpan.Zero), null);
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    }
}
