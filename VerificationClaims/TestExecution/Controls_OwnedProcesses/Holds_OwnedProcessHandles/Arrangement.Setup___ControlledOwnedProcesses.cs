// ◆ One controlled composition per case: the actual OwnedProcesses and its registry over ScriptedProcessHost and the
//   neutral UndeliveredTimerClock, with request builders. Nothing here answers for the unit.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Every cut is 10 s from a fresh reading; Lapse moves the clock 11 s, so every cut stamped before it
    //   has lapsed and every cut stamped after it is live. No timer is ever delivered.
    internal sealed class ControlledOwnedProcesses
    {
        internal const string Image = "C:\\Images\\worker.exe";
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

        internal ControlledOwnedProcesses()
        {
            Host = new ScriptedProcessHost();
            Clock = new UndeliveredTimerClock();
            Processes = new OwnedProcesses(Host, Clock);
            Scope = new OwnedScope("exec-1", OwnedScopeKind.Execution);
        }

        internal ScriptedProcessHost Host { get; }
        internal UndeliveredTimerClock Clock { get; }
        internal OwnedProcesses Processes { get; }
        internal OwnedScope Scope { get; }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), Bound);
        }

        internal void Lapse()
        {
            Clock.Advance(Bound + TimeSpan.FromSeconds(1));
        }

        internal LaunchRequest Launch(MonotonicCut cut)
        {
            return new LaunchRequest(Scope, Image, ImmutableArray<string>.Empty, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, cut);
        }

        internal RegisterRequest Register(int pid, DateTimeOffset start, MonotonicCut cut)
        {
            return new RegisterRequest(Scope, pid, start, cut);
        }

        internal LaunchResult LaunchNow()
        {
            return Processes.Launch(Launch(Cut()), CancellationToken.None);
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

        // [Constraint] ProcessRef has reference equality; an exact identity is the same pid, start time and scope.
        internal static bool Same(ProcessRef left, ProcessRef right)
        {
            return left != null && right != null && left.Pid == right.Pid && left.StartTime.UtcTicks == right.StartTime.UtcTicks && left.Scope != null && right.Scope != null && left.Scope.Kind == right.Scope.Kind && left.Scope.ScopeId == right.Scope.ScopeId;
        }
    }
}
