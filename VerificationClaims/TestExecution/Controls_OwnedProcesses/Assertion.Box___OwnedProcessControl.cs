// ◆ Box cases for IOwnedProcessControl and IIndependentLaunch through the public factory, on real Windows processes
//   of the waitfor tool: owned launch and retirement, adoption and intervention, refusals, and the unowned launch.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    public sealed class OwnedProcessControlBoxTest : IDisposable
    {
        private const int KillExitCode = 137;
        private readonly ControlsOwnedProcessesSetup _box = new ControlsOwnedProcessesSetup();

        [Fact]
        public void Launch_ThenRetire_EndsTheExactProcessThroughTheBox()
        {
            LaunchResult launched = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.Disabled), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Process watched = _box.Watch(launched.Process.Pid, launched.Process.StartTime);
            Assert.False(watched.HasExited);

            RetireOwnedResult retired = _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.Empty(retired.StillOwned);
            Assert.True(ControlsOwnedProcessesSetup.Ends(watched));
            Assert.Equal(KillExitCode, watched.ExitCode);
            Assert.Empty(_box.Offer.Read.ReadMembers(_box.Scope).Members);
        }

        // [Constraint] A process started outside the box is adopted by pid and exact start time, killed through the
        //   handle Register retained, and released by retirement after its observed exit.
        [Fact]
        public void Register_ThenIntervene_KillsTheAdoptedProcess_AndRetireReleasesIt()
        {
            Process foreign = _box.StartForeign();
            var start = new DateTimeOffset(foreign.StartTime.ToUniversalTime(), TimeSpan.Zero);

            RegisterResult registered = _box.Offer.Control.Register(new RegisterRequest(_box.Scope, foreign.Id, start, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);
            InterveneResult killed = _box.Offer.Control.Intervene(new InterveneRequest(registered.Process, InterventionKind.Kill, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Registered, registered.Status);
            Assert.Equal(InterventionStatus.Observed, killed.Status);
            Assert.True(ControlsOwnedProcessesSetup.Ends(foreign));
            Assert.Equal(KillExitCode, foreign.ExitCode);
            Assert.Equal(RetireOwnedStatus.Retired, _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None).Status);
        }

        // [Constraint] The owed Stop and OwnedPipes are refused Unsupported before any process starts or is touched;
        //   the same member then retires normally, and Disabled stdio is the exactly permitted launch.
        [Fact]
        public void Stop_AndOwnedPipes_AreRefusedUnsupported_BeforeAnyNativeCall()
        {
            LaunchResult pipes = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.OwnedPipes), CancellationToken.None);
            LaunchResult launched = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.Disabled), CancellationToken.None);
            Process watched = _box.Watch(launched.Process.Pid, launched.Process.StartTime);

            InterveneResult stop = _box.Offer.Control.Intervene(new InterveneRequest(launched.Process, InterventionKind.Stop, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);

            Assert.Equal(LaunchStatus.Refused, pipes.Status);
            Assert.Equal(OwnedRefusal.Unsupported, pipes.Refusal);
            Assert.Null(pipes.Process);
            Assert.Equal(InterventionStatus.Refused, stop.Status);
            Assert.Equal(OwnedRefusal.Unsupported, stop.Refusal);
            Assert.False(watched.HasExited);
            Assert.Equal(1, _box.Offer.Read.ReadMembers(_box.Scope).Members.Length);
            Assert.Equal(RetireOwnedStatus.Retired, _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None).Status);
            Assert.True(ControlsOwnedProcessesSetup.Ends(watched));
        }

        // [Constraint] The independent launch starts the configured image, holds no pin and admits it to no scope;
        //   the box never ends it, so this case ends it itself through its own test handle.
        [Fact]
        public void LaunchIndependent_StartsTheConfiguredImageUnowned_AndNoScopeHoldsIt()
        {
            IndependentLaunchResult launched = _box.Offer.Independent.LaunchIndependent(new IndependentLaunchRequest(ControlsOwnedProcessesSetup.WaitingArguments(), ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);

            Assert.Equal(IndependentLaunchDisposition.Launched, launched.Disposition);
            Assert.Equal(IndependentCreation.Created, launched.Creation);
            Assert.Null(launched.Process.Scope);
            Process watched = _box.Watch(launched.Process.Pid, launched.Process.StartTime);
            Assert.False(watched.HasExited);
            Assert.Empty(_box.Offer.Read.ReadMembers(_box.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None).Status);
            Assert.False(watched.HasExited);
            watched.Kill();
            Assert.True(ControlsOwnedProcessesSetup.Ends(watched));
        }

        // [Constraint] The root's acquisition retirement through the box offer: after a healthy launch it joins the
        //   box's acquisition activity without touching the launched member, which stays with its scope; from then on
        //   launches are refused AcquisitionClosed with nothing submitted. A box never used retires the same way.
        [Fact]
        public void Retirement_JoinsTheAcquisitionActivity_LeavesTheMemberToItsScope_AndClosesLaunches()
        {
            LaunchResult launched = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.Disabled), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Process watched = _box.Watch(launched.Process.Pid, launched.Process.StartTime);

            AcquisitionRetirementStatus retired = _box.Offer.Retirement.Retire(ControlsOwnedProcessesSetup.Cut(), CancellationToken.None);
            LaunchResult closed = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.Disabled), CancellationToken.None);

            Assert.Equal(AcquisitionRetirementStatus.Retired, retired);
            Assert.False(watched.HasExited);
            Assert.Equal(launched.Process.Pid, _box.Offer.Read.ReadMembers(_box.Scope).Members.Single().Pid);
            Assert.Equal(LaunchStatus.Refused, closed.Status);
            Assert.Equal(OwnedRefusal.AcquisitionClosed, closed.Refusal);
            Assert.Null(closed.Process);
            Assert.Equal(RetireOwnedStatus.Retired, _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None).Status);
            Assert.True(ControlsOwnedProcessesSetup.Ends(watched));
            Assert.Equal(KillExitCode, watched.ExitCode);
            using (var unused = new ControlsOwnedProcessesSetup())
            {
                Assert.Equal(AcquisitionRetirementStatus.Retired, unused.Offer.Retirement.Retire(ControlsOwnedProcessesSetup.Cut(), CancellationToken.None));
            }
        }

        public void Dispose()
        {
            _box.Dispose();
        }
    }
}
