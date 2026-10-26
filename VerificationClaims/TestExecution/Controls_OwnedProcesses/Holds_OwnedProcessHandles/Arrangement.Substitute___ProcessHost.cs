// ◆ Own-unit substitute of the unit's Required port IProcessHost: records every call with its cut, token and calling
//   thread and answers as each test scripts it. It never touches a handle (its PinnedProcess handles are inert), so it
//   proves ownership order, not OS behavior.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Unscripted answers: Create gives a new identified process, Pin gives the pid with StartOf,
    //   Terminate gives Exited, ObserveExit gives StillRunning, RequestKill gives StillRunning (submitted), AwaitExit
    //   answers as the case scripted OnTerminate (the observed outcome of its kill) or else Exited, ObserveSelf gives
    //   SelfPid with SelfStart. A script runs
    //   inside the port call, after the call is recorded, so it can move a test clock, cancel a test token or call the
    //   unit under test again, exactly while that native call is in flight. Calls arrive from the slot's activity and
    //   from callers, so the records are kept under one lock and read as snapshots.
    // [Constraint] The contained calls (CreateContained, ObserveMembers, TerminateContainment, ReleaseContainment) are
    //   recorded like the others but have no unscripted answer: no Protocol of this unit reaches them yet, so an
    //   unscripted one throws, naming the call.
    internal sealed class ScriptedProcessHost : IProcessHost
    {
        internal sealed class Call
        {
            internal Call(string name, int pid, MonotonicCut cut, CancellationToken token)
            {
                Name = name;
                Pid = pid;
                Cut = cut;
                Token = token;
                Thread = Environment.CurrentManagedThreadId;
            }

            internal string Name { get; }
            internal int Pid { get; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Token { get; }
            internal int Thread { get; }
        }

        internal const int SelfPid = 9000;
        internal static readonly DateTimeOffset StartOf = new DateTimeOffset(2026, 10, 23, 7, 0, 0, TimeSpan.Zero);
        internal static readonly DateTimeOffset SelfStart = new DateTimeOffset(2026, 10, 23, 6, 0, 0, TimeSpan.Zero);
        private readonly object _gate = new object();
        private readonly List<Call> _calls = new List<Call>();
        private readonly List<PinnedProcess> _released = new List<PinnedProcess>();
        private int _nextPid = 1000;

        internal ScriptedProcessHost() { }

        internal Func<NativeLaunchSpec, MonotonicCut, CancellationToken, NativeLaunchOutcome> OnCreate { get; set; }
        internal Func<int, MonotonicCut, CancellationToken, PinnedProcess> OnPin { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnTerminate { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnObserveExit { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnRequestKill { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnAwaitExit { get; set; }
        internal Action<PinnedProcess> OnRelease { get; set; }
        internal Func<NativeSelf> OnObserveSelf { get; set; }
        internal Func<NativeLaunchSpec, MonotonicCut, CancellationToken, NativeContainedLaunch> OnCreateContained { get; set; }
        internal Func<ContainmentJob, ImmutableArray<PinnedProcess>, MonotonicCut, CancellationToken, NativeMembership> OnObserveMembers { get; set; }
        internal Func<ContainmentJob, MonotonicCut, CancellationToken, NativeContainmentEnd> OnTerminateContainment { get; set; }
        internal Action<ContainmentJob> OnReleaseContainment { get; set; }
        internal Func<UnissuedCourse, MonotonicCut, CancellationToken, UnissuedSettlement> OnSettleUnissued { get; set; }

        internal PinnedProcess NewProcess()
        {
            int pid = NextPid();
            return new PinnedProcess(pid, StartOf.AddSeconds(pid), Inert());
        }

        // [Constraint] the native course of a created process whose start identity could not be read: pid and (inert)
        //   handle, no start time.
        internal PinnedProcess NewUnidentified()
        {
            return new PinnedProcess(NextPid(), null, Inert());
        }

        internal static PinnedProcess Process(int pid)
        {
            return new PinnedProcess(pid, StartOf, Inert());
        }

        internal static NativeExitOutcome Exited()
        {
            return Outcome(NativeExitStatus.Exited);
        }

        internal static NativeExitOutcome StillRunning()
        {
            return Outcome(NativeExitStatus.StillRunning);
        }

        internal static NativeExitOutcome Outcome(NativeExitStatus status)
        {
            return new NativeExitOutcome(status, 0, StartOf);
        }

        internal static NativeLaunchOutcome Created(PinnedProcess process)
        {
            return new NativeLaunchOutcome(NativeLaunchStatus.Created, process, 0);
        }

        internal IReadOnlyList<Call> Calls { get { lock (_gate) return _calls.ToArray(); } }
        internal IReadOnlyList<PinnedProcess> Released { get { lock (_gate) return _released.ToArray(); } }

        internal int Count(string name, int pid = 0)
        {
            int count = 0;
            foreach (Call call in Calls)
            {
                if (call.Name == name && (pid == 0 || call.Pid == pid)) count++;
            }
            return count;
        }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("Create", 0, cut, cancellation));
            var script = OnCreate;
            return script != null ? script(spec, cut, cancellation) : Created(NewProcess());
        }

        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("Pin", pid, cut, cancellation));
            var script = OnPin;
            return script != null ? script(pid, cut, cancellation) : Process(pid);
        }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("Terminate", process.Pid, cut, cancellation));
            var script = OnTerminate;
            return script != null ? script(process, cut, cancellation) : Exited();
        }

        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("ObserveExit", process.Pid, cut, cancellation));
            var script = OnObserveExit;
            return script != null ? script(process, cut, cancellation) : StillRunning();
        }

        public NativeExitOutcome RequestKill(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("RequestKill", process.Pid, cut, cancellation));
            var script = OnRequestKill;
            return script != null ? script(process, cut, cancellation) : StillRunning();
        }

        public NativeExitOutcome AwaitExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("AwaitExit", process.Pid, cut, cancellation));
            var script = OnAwaitExit ?? OnTerminate;
            return script != null ? script(process, cut, cancellation) : Exited();
        }

        public void Release(PinnedProcess process)
        {
            lock (_gate)
            {
                _calls.Add(new Call("Release", process.Pid, default(MonotonicCut), CancellationToken.None));
                _released.Add(process);
            }
            var script = OnRelease;
            if (script != null) script(process);
        }

        public NativeSelf ObserveSelf()
        {
            Record(new Call("ObserveSelf", 0, default(MonotonicCut), CancellationToken.None));
            var script = OnObserveSelf;
            return script != null ? script() : new NativeSelf(NativeSelfStatus.Observed, SelfPid, SelfStart, 0);
        }

        public NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("CreateContained", 0, cut, cancellation));
            var script = OnCreateContained;
            if (script == null) throw Unscripted("CreateContained");
            return script(spec, cut, cancellation);
        }

        public NativeMembership ObserveMembers(ContainmentJob containment, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("ObserveMembers", 0, cut, cancellation));
            var script = OnObserveMembers;
            if (script == null) throw Unscripted("ObserveMembers");
            return script(containment, held, cut, cancellation);
        }

        public NativeContainmentEnd TerminateContainment(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("TerminateContainment", 0, cut, cancellation));
            var script = OnTerminateContainment;
            if (script == null) throw Unscripted("TerminateContainment");
            return script(containment, cut, cancellation);
        }

        public void ReleaseContainment(ContainmentJob containment)
        {
            Record(new Call("ReleaseContainment", 0, default(MonotonicCut), CancellationToken.None));
            var script = OnReleaseContainment;
            if (script == null) throw Unscripted("ReleaseContainment");
            script(containment);
        }

        // [Constraint] Recorded as "SettleUnissued:<course>". Unscripted it answers Settled with nothing kept: this
        //   substitute keeps no process from a faulted Create unless a case scripts it.
        public UnissuedSettlement SettleUnissued(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation)
        {
            Record(new Call("SettleUnissued:" + course, 0, cut, cancellation));
            var script = OnSettleUnissued;
            return script != null ? script(course, cut, cancellation) : new UnissuedSettlement(UnissuedStatus.Settled, 0);
        }

        private static InvalidOperationException Unscripted(string call)
        {
            return new InvalidOperationException("unscripted contained call " + call + ": no case of this unit scripts it");
        }

        private void Record(Call call)
        {
            lock (_gate) _calls.Add(call);
        }

        private int NextPid()
        {
            lock (_gate)
            {
                _nextPid += 4;
                return _nextPid;
            }
        }

        private static SafeWaitHandle Inert()
        {
            return new SafeWaitHandle(IntPtr.Zero, false);
        }
    }
}
