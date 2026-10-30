// ◆ Boundary cases for a cut or cancellation during Register's exit observation, passive release, scope
//   isolation and duplicate pins over the actual Protocol and State; only the native port and time are controlled.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Passive release: an observed exact exit releases once; NoPin proves no exit; a live, unknown,
    //   contended or expired pin stays owned; Retire and ReleaseExited never share a native claim (see
    //   OwnedProcessOwnershipUnitTest); duplicate held pins are handled; passive operation neither kills nor closes
    //   scope admission nor accumulates tombstones.
    public sealed class OwnedProcessBoundaryChallengesUnitTest
    {
        [Fact]
        public void Register_RefusesLateSuccess_WhenExitObservationConsumesTheRemainingCut()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveExit = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.StillRunning();
            };

            RegisterResult late = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void Register_RefusesSuccess_WhenCancellationArrivesDuringExitObservation()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                o.Host.OnObserveExit = (process, cut, token) =>
                {
                    withdrawal.Cancel();
                    return ScriptedProcessHost.StillRunning();
                };

                RegisterResult cancelled = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), withdrawal.Token);

                Assert.Equal(RegisterStatus.Cancelled, cancelled.Status);
                Assert.Equal(1, o.Host.Count("Release", 77));
                Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            }
        }

        // [Constraint] The exactly permitted twin is in the same case: after Execution "x" is retired, SharedWorker "x"
        //   keeps its member and still admits a new launch.
        [Fact]
        public void Retire_DoesNotTouchAnotherScopeKind_WithTheSameTextId()
        {
            var host = new ScriptedProcessHost();
            var clock = new UndeliveredTimerClock();
            var processes = new ComposedOwnedProcesses(host, clock).Processes;
            var execution = new OwnedScope("x", OwnedScopeKind.Execution);
            var worker = new OwnedScope("x", OwnedScopeKind.SharedWorker);
            Func<MonotonicCut> cut = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            processes.Register(new RegisterRequest(execution, 77, ScriptedProcessHost.StartOf, cut()), CancellationToken.None);
            processes.Register(new RegisterRequest(worker, 81, ScriptedProcessHost.StartOf, cut()), CancellationToken.None);

            RetireOwnedResult retired = processes.Retire(new RetireOwnedRequest(execution, cut()), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.Equal(1, host.Count("RequestKill", 77));
            Assert.Equal(0, host.Count("RequestKill", 81));
            Assert.Equal(0, host.Count("Terminate"));
            Assert.Equal(81, processes.ReadMembers(worker).Members.Single().Pid);
            LaunchResult admitted = processes.Launch(new LaunchRequest(worker, ControlledOwnedProcesses.Image, ImmutableArray<string>.Empty, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.None, cut()), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, admitted.Status);
            LaunchResult closed = processes.Launch(new LaunchRequest(execution, ControlledOwnedProcesses.Image, ImmutableArray<string>.Empty, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.None, cut()), CancellationToken.None);
            Assert.Equal(OwnedRefusal.RetiredScope, closed.Refusal);
        }

        [Fact]
        public void ReleaseExited_ReleasesAnObservedExactExitOnce_AndNoPinEstablishesNoExit()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Exited();
            var neverOwned = new ProcessRef(launched.Process.Pid, launched.Process.StartTime.AddTicks(1), o.Scope);

            ExitPinRelease released = o.Processes.ReleaseExited(launched.Process, o.Cut(), CancellationToken.None);
            ExitPinRelease again = o.Processes.ReleaseExited(launched.Process, o.Cut(), CancellationToken.None);
            ExitPinRelease foreign = o.Processes.ReleaseExited(neverOwned, o.Cut(), CancellationToken.None);

            Assert.Equal(ExitPinRelease.Released, released);
            Assert.Equal(ExitPinRelease.NoPin, again);
            Assert.Equal(ExitPinRelease.NoPin, foreign);
            Assert.Equal(1, o.Host.Count("ObserveExit"));
            Assert.Equal(launched.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        // [Constraint] Live and failed observations keep the pin; a lapse found before the observation answers without
        //   one; a lapse inside the observation of a live process answers Expired and keeps it; nothing is released.
        [Fact]
        public void ReleaseExited_KeepsLiveUnknownOrExpiredPinsOwned_AndNeverKills()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            Func<MonotonicCut, ExitPinRelease> release = cut => o.Processes.ReleaseExited(launched.Process, cut, CancellationToken.None);

            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.StillRunning();
            Assert.Equal(ExitPinRelease.Owed, release(o.Cut()));
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Failed);
            Assert.Equal(ExitPinRelease.Owed, release(o.Cut()));
            MonotonicCut lapsed = o.Cut();
            o.Lapse();
            Assert.Equal(ExitPinRelease.Expired, release(lapsed));
            Assert.Equal(2, o.Host.Count("ObserveExit"));
            o.Host.OnObserveExit = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.StillRunning();
            };
            Assert.Equal(ExitPinRelease.Expired, release(o.Cut()));

            Assert.Empty(o.Host.Released);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
        }

        // [Constraint] The same exact process held twice: one passive release observes and releases both, with no kill
        //   and no admission closure. A lapse inside the first observation leaves the second unobserved and both owned.
        [Fact]
        public void ReleaseExited_HandlesDuplicateHeldPins_NeitherKillsNorClosesAdmission()
        {
            var o = new ControlledOwnedProcesses();
            o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult duplicate = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            Assert.Equal(2, o.Processes.ReadMembers(o.Scope).Members.Length);
            int registrationObservations = o.Host.Count("ObserveExit");

            o.Host.OnObserveExit = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.StillRunning();
            };
            Assert.Equal(ExitPinRelease.Expired, o.Processes.ReleaseExited(duplicate.Process, o.Cut(), CancellationToken.None));
            Assert.Equal(registrationObservations + 1, o.Host.Count("ObserveExit"));
            Assert.Empty(o.Host.Released);

            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Exited();
            Assert.Equal(ExitPinRelease.Released, o.Processes.ReleaseExited(duplicate.Process, o.Cut(), CancellationToken.None));
            Assert.Equal(2, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(LaunchStatus.Launched, o.LaunchNow().Status);
        }

        // [Constraint] The same exact process held in two scopes: a reference carrying scope A claims only A's pin, so
        //   Intervene kills through A's capability alone and ReleaseExited releases A's alone, while B keeps its
        //   member. A reference with the right pid and start time but a scope that holds nothing is Foreign and NoPin.
        [Fact]
        public void ReferenceClaims_StayInsideTheReferenceScope_ForTheSameProcessHeldInTwoScopes()
        {
            var host = new ScriptedProcessHost();
            var clock = new UndeliveredTimerClock();
            var processes = new ComposedOwnedProcesses(host, clock).Processes;
            var scopeA = new OwnedScope("a", OwnedScopeKind.Execution);
            var scopeB = new OwnedScope("b", OwnedScopeKind.Execution);
            Func<MonotonicCut> cut = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            var pins = new System.Collections.Generic.List<PinnedProcess>();
            host.OnPin = (pid, pinCut, token) =>
            {
                PinnedProcess pin = ScriptedProcessHost.Process(pid);
                pins.Add(pin);
                return ScriptedProcessHost.Pinned(pin);
            };
            RegisterResult inA = processes.Register(new RegisterRequest(scopeA, 77, ScriptedProcessHost.StartOf, cut()), CancellationToken.None);
            processes.Register(new RegisterRequest(scopeB, 77, ScriptedProcessHost.StartOf, cut()), CancellationToken.None);
            PinnedProcess killed = null;
            host.OnTerminate = (process, terminateCut, token) =>
            {
                killed = process;
                return ScriptedProcessHost.Exited();
            };
            host.OnObserveExit = (process, observeCut, token) => ScriptedProcessHost.Exited();
            var elsewhere = new ProcessRef(77, ScriptedProcessHost.StartOf, new OwnedScope("c", OwnedScopeKind.Execution));

            InterveneResult intervened = processes.Intervene(new InterveneRequest(inA.Process, InterventionKind.Kill, cut()), CancellationToken.None);
            ExitPinRelease released = processes.ReleaseExited(inA.Process, cut(), CancellationToken.None);
            InterveneResult foreign = processes.Intervene(new InterveneRequest(elsewhere, InterventionKind.Kill, cut()), CancellationToken.None);
            ExitPinRelease noPin = processes.ReleaseExited(elsewhere, cut(), CancellationToken.None);

            Assert.Equal(InterventionStatus.Observed, intervened.Status);
            Assert.Same(pins[0], killed);
            Assert.Equal(1, host.Count("Terminate"));
            Assert.Equal(ExitPinRelease.Released, released);
            Assert.Same(pins[0], host.Released.Single());
            Assert.Empty(processes.ReadMembers(scopeA).Members);
            Assert.Equal(77, processes.ReadMembers(scopeB).Members.Single().Pid);
            Assert.Equal(InterventionStatus.Refused, foreign.Status);
            Assert.Equal(OwnedRefusal.Foreign, foreign.Refusal);
            Assert.Equal(ExitPinRelease.NoPin, noPin);
        }

        // [Constraint] Intervene checks the caller's cut before each Kill of duplicate pins: a lapse inside the first
        //   Kill leaves the second unkilled, and the answer is Expired with both pins kept.
        [Fact]
        public void Intervene_DuplicatePins_LapseDuringTheFirstKill_SkipsTheSecond_AndKeepsBoth()
        {
            var o = new ControlledOwnedProcesses();
            o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult duplicate = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            o.Host.OnTerminate = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Exited();
            };

            InterveneResult expired = o.Processes.Intervene(new InterveneRequest(duplicate.Process, InterventionKind.Kill, o.Cut()), CancellationToken.None);

            Assert.Equal(InterventionStatus.Expired, expired.Status);
            Assert.Equal(1, o.Host.Count("Terminate", 77));
            Assert.Empty(o.Host.Released);
            Assert.Equal(2, o.Processes.ReadMembers(o.Scope).Members.Length);
        }
    }
}
