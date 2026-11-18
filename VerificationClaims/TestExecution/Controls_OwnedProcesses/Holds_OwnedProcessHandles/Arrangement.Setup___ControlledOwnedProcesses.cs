//◆ Scope: Composes the actual ownership Protocol/State over a fresh scripted host and manual clock.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Every cut is 10 s from a fresh reading; Lapse moves the clock 11 s, so every cut stamped before it
    //◆               has lapsed and every cut stamped after it is live. No timer is delivered unless the case calls
    //◆               Deliver. Native calls run on the slot's activity, so a case reads what the slot settles after a
    //◆               lapse or withdrawal only after Quiesce joined it. Processes bounds each call that can park by the
    //◆               test's watchdog.
    internal sealed class ControlledOwnedProcesses : IDisposable
    {
        internal const string Image = "C:\\Images\\worker.exe";
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

        internal ControlledOwnedProcesses() : this(null) { }

        internal ControlledOwnedProcesses(string independentImage)
        {
            Host = new ScriptedProcessHost();
            Clock = new ControlledClock();
            Composed = new ComposedOwnedProcesses(Host, Clock, independentImage);
            Scope = new OwnedScope("exec-1", OwnedScopeKind.Execution);
            Composed.RememberScope(Scope);
        }

        internal ScriptedProcessHost Host { get; }
        internal ControlledClock Clock { get; }
        internal ComposedOwnedProcesses Composed { get; }
        internal BoundedOwnedProcesses Processes { get { return Composed.Processes; } }
        internal OwnedProcesses Unbounded { get { return Composed.Unbounded; } }
        internal AcquisitionSlot Slot { get { return Composed.Slot; } }
        internal OwnedScope Scope { get; }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), Bound);
        }

        internal void Lapse()
        {
            Clock.Advance(Bound + TimeSpan.FromSeconds(1));
        }

        internal AcquisitionRetirementStatus Quiesce()
        {
            return Composed.Quiesce();
        }

        public void Dispose()
        {
            Host.OnCreate = null;
            Host.OnPin = null;
            Host.OnTerminate = null;
            Host.OnObserveExit = null;
            Host.OnRequestKill = null;
            Host.OnAwaitExit = null;
            Host.OnRelease = null;
            Host.OnObserveSelf = null;
            Host.OnCreateContained = null;
            Host.OnObserveMembers = null;
            Host.OnTerminateContainment = null;
            Host.OnRequestContainmentStop = null;
            Host.OnReleaseContainment = null;
            Host.OnSettleUnissued = null;
            Composed.Dispose();
        }

        internal LaunchRequest Launch(MonotonicCut cut)
        {
            return Launch(cut, ProcessContainment.None);
        }

        internal LaunchRequest Launch(MonotonicCut cut, ProcessContainment containment)
        {
            return new LaunchRequest(Scope, Image, ImmutableArray<string>.Empty, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, containment, cut);
        }

        internal LaunchResult LaunchContainedNow()
        {
            return Processes.Launch(Launch(Cut(), ProcessContainment.OwnedJob), CancellationToken.None);
        }

        internal ContainedMembersResult Observe()
        {
            return Processes.ObserveContainedMembers(Scope, Cut(), CancellationToken.None);
        }

        internal RegisterRequest Register(int pid, DateTimeOffset start, MonotonicCut cut)
        {
            return new RegisterRequest(Scope, pid, start, cut);
        }

        internal LaunchResult LaunchNow()
        {
            return Processes.Launch(Launch(Cut()), CancellationToken.None);
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Launches again while the slot answers AcquisitionBusy (an earlier settlement still acting), up
        //◆               to a watchdog of this test; each refused attempt submitted nothing.
        internal LaunchResult LaunchWhenIdle()
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            LaunchResult result = LaunchNow();
            while (result.Status == LaunchStatus.Refused && result.Refusal == OwnedRefusal.AcquisitionBusy && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(5);
                result = LaunchNow();
            }
            return result;
        }

        internal RetireOwnedResult Retire(OwnedScope scope)
        {
            return Processes.Retire(new RetireOwnedRequest(scope, Cut()), CancellationToken.None);
        }

        internal RetireOwnedResult Retire()
        {
            return Retire(Scope);
        }

        internal static ProcessRef Reference(PinnedProcess process, OwnedScope scope)
        {
            return new ProcessRef(process.Pid, process.StartTime.Value, scope);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare PID, start time and scope explicitly.
        //◇   Because:    ProcessRef has reference equality; an exact identity is the same pid, start time and scope.
        internal static bool Same(ProcessRef left, ProcessRef right)
        {
            return left != null && right != null && left.Pid == right.Pid && left.StartTime.UtcTicks == right.StartTime.UtcTicks && left.Scope != null && right.Scope != null && left.Scope.Kind == right.Scope.Kind && left.Scope.ScopeId == right.Scope.ScopeId;
        }
    }
}
