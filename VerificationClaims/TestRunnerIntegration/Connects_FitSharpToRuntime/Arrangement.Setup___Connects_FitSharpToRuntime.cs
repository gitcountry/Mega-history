// ◆ Box arrangement for Connects_FitSharpToRuntime: one in-process pairing of the box's fixture side and its declared
//   server composition over a fresh real named pipe, with this test process as both the runner and the host identity.
using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    // [Constraint] The live host's own entry is not composed here: its server side is the box's declared server
    //   composition (FitSharpToRuntimeBox.CreateServer) serving in this process, and the fixture's launch is the box's
    //   real PrivateHostLaunch over an owned-process substitute that publishes this process as the "launched" host.
    //   So the peer identity both pipe ends check is this process's exact PID and creation time, read the way the
    //   transport reads a peer. Every pairing uses a fresh endpoint and a fresh 128-bit credential.
    internal sealed class ChannelPairing
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);
        internal const int MaxFrameBytes = 65536;
        internal readonly ProcessRef Self;
        internal readonly LaunchBootstrap Bootstrap;
        internal readonly ScriptedRunControl Run = new ScriptedRunControl();
        internal readonly OwnProcessHost Processes;
        internal readonly IScriptServer Server;
        internal readonly IScriptExecution Fixture;
        private Thread _serving;
        private ServeAnswer _served;

        internal ChannelPairing(RunnerScope runner)
        {
            Self = SelfIdentity();
            Processes = new OwnProcessHost(Self);
            string credential = Credential();
            Bootstrap = new LaunchBootstrap("mega-d2-" + Guid.NewGuid().ToString("N"), credential, ValueDigest.Of(ImmutableArray.Create(credential)));
            Server = FitSharpToRuntimeBox.CreateServer(new ServerOptions(Bootstrap.Endpoint, MaxFrameBytes, Budget, TimeProvider.System), Run, new ScriptedObservation());
            Fixture = FitSharpToRuntimeBox.CreateFixture(new FixtureOptions("C:\\not-launched\\host.exe", MaxFrameBytes, TimeProvider.System), Processes, Processes, runner);
        }

        // [Constraint] Serving starts on its own thread (Accept waits for the fixture's Connect); Start then connects the
        //   fixture and waits for serving to answer.
        internal StartRuntimeAnswer Start()
        {
            using (var ready = new ManualResetEventSlim(false))
            {
                _serving = new Thread(() =>
                {
                    ready.Set();
                    _served = Server.StartServing(new ServeRequest(Self, Bootstrap.AuthenticationDigest), CancellationToken.None);
                });
                _serving.IsBackground = true;
                _serving.Start();
                Assert.True(ready.Wait(Budget));
            }
            StartRuntimeAnswer started = Fixture.StartOwnedRuntime(new StartRuntimeRequest("script-d2", Budget, Bootstrap), CancellationToken.None);
            Assert.True(_serving.Join(Budget));
            Assert.Equal(ServeAnswer.Serving, _served);
            return started;
        }

        // [Constraint] the server's retirement after the fixture closed its channel. The server reports the peer's end
        //   before it closes its admission, so a Retire between the two answers Owed; as the server's Retire clause
        //   says, Owed is asked again with a new budget. Each ask is a new operation whose request budget and watchdog
        //   are the case budget's remainder, and asking stops at the first Retired or when the case budget has passed,
        //   returning the last answer.
        internal ServeRetireAnswer RetireServer()
        {
            var bound = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                ServeRetireAnswer answer;
                TimeSpan remaining = Budget - bound.Elapsed;
                if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
                using (var watchdog = new CancellationTokenSource(remaining))
                {
                    answer = Server.Retire(new ServeRetireRequest(remaining), watchdog.Token);
                }
                if (answer == ServeRetireAnswer.Retired || bound.Elapsed >= Budget) return answer;
                Thread.Sleep(10);
            }
        }

        private static string Credential()
        {
            byte[] random = new byte[16];
            using (var source = RandomNumberGenerator.Create()) source.GetBytes(random);
            return Convert.ToBase64String(random);
        }

        // [Constraint] this process's PID and creation time as UTC ticks, read through GetProcessTimes as the
        //   transport reads a peer.
        private static ProcessRef SelfIdentity()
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
