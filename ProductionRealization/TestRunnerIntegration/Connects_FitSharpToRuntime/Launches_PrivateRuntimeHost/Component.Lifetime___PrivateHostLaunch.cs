// ◆ Owns one fixture's private-host launch and its continuing exact-pin cleanup; never supervises the host's work.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    // [Constraint] Lifetime: reserve pending Start and an autonomous cleanup continuation before launching. Setup that
    //   loses to Retire never publishes late; if cleanup cannot be established, launch nothing. Before Started
    //   publication, failed setup cleans only its own exact child and joins the existing late-acquisition cleanup,
    //   never a shared scope kill. Every non-Launched result of a launch call that may have reached creation keeps that
    //   own-scope cleanup duty, even with a null Process (a created process whose identity could not be read); a scope
    //   with no resource retires on its first attempt. After Started publication retain the actual ProcessRef and
    //   passively drive ReleaseExited until Released/NoPin, even for the last/abandoned fixture. NoPin closes only this
    //   pin duty, never asserts the host exited. Caller withdrawal, channel closure, activation failure and Retire
    //   never turn a published healthy host into a kill target. Each paced cleanup attempt gets its own bounded cut
    //   from the supplied TimeProvider; never reuse the spent Start cut, busy-spin or extend a caller's bound. Keep one
    //   owned continuation per launch, no shared watcher registry. Actual completion disposes its wake resources
    //   without requiring a future call. Retire observes this real join and closes admission but does not destroy the
    //   only continuation while the pin remains owed. No gate spans native/control or callback/disposal calls. No
    //   finalizer, assumed Dispose hook or next-fixture opportunism owns the last cleanup. A live/unknown host retains
    //   its pin; this never gates durable release or the next test. The host's own lifecycle decides its exit.
    //   Runner-process exit ends these local resources without asserting the host's outcome.
    // [Constraint] Protocol: Self comes from read.ReadMembers(this launch scope).Self; unavailable => Failed, no child
    //   launched. Bootstrap is the Entry's immutable input, not platform randomness drawn here. Launch arguments are
    //   exactly LaunchBootstrap's argument vector (its ArgumentCount positions: endpoint, invariant runner PID/start
    //   ticks and Bootstrap.AuthenticationDigest computed by its Entry), filled by those named positions. The unique
    //   per-launch endpoint supplies the launch scope key, never a reused external script label. Started returns
    //   ChannelBinding of that same Bootstrap and the actual launched Host. This is input/dataflow design, not a claim
    //   of executed transport/security proof.
    internal sealed class PrivateHostLaunch : IRuntimeLaunch
    {
        // [Constraint] private cleanup pace and per-attempt bound, not product/VM admission settings. One wake and one
        //   attempt at a time; a later attempt gets a fresh cut, never a busy spin or an extension of the caller's
        //   original bound.
        private static readonly TimeSpan ExitReleasePace = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ExitReleaseAttemptBound = TimeSpan.FromSeconds(2);
        internal PrivateHostLaunch(IOwnedProcessControl processes, IOwnedProcessRead read, string hostImage, TimeProvider time) { throw new NotImplementedException(); }
        public RuntimeLaunchAnswer Start(string scriptIdentity, LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
