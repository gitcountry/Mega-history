// ◆ Own-unit substitute of the unit's Required port IProcessHost: records every call with its cut and token and
//   answers as each test scripts it. It never touches a handle (its PinnedProcess handles are inert), so it proves
//   ownership order, not OS behavior.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Unscripted answers: Create gives a new identified process, Pin gives the pid with StartOf,
    //   Terminate gives Exited, ObserveExit gives StillRunning, ObserveSelf gives SelfPid with SelfStart. A script runs
    //   inside the port call, after the call is recorded, so it can move a test clock, cancel a test token or call the
    //   unit under test again, exactly while that native call is in flight.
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
            }

            internal string Name { get; }
            internal int Pid { get; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Token { get; }
        }

        internal const int SelfPid = 9000;
        internal static readonly DateTimeOffset StartOf = new DateTimeOffset(2026, 10, 23, 7, 0, 0, TimeSpan.Zero);
        internal static readonly DateTimeOffset SelfStart = new DateTimeOffset(2026, 10, 23, 6, 0, 0, TimeSpan.Zero);
        private readonly List<Call> _calls = new List<Call>();
        private readonly List<PinnedProcess> _released = new List<PinnedProcess>();
        private int _nextPid = 1000;

        internal ScriptedProcessHost() { }

        internal Func<NativeLaunchSpec, MonotonicCut, CancellationToken, NativeLaunchOutcome> OnCreate { get; set; }
        internal Func<int, MonotonicCut, CancellationToken, PinnedProcess> OnPin { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnTerminate { get; set; }
        internal Func<PinnedProcess, MonotonicCut, CancellationToken, NativeExitOutcome> OnObserveExit { get; set; }
        internal Action<PinnedProcess> OnRelease { get; set; }
        internal Func<NativeSelf> OnObserveSelf { get; set; }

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

        internal IReadOnlyList<Call> Calls { get { return _calls; } }
        internal IReadOnlyList<PinnedProcess> Released { get { return _released; } }

        internal int Count(string name, int pid = 0)
        {
            int count = 0;
            foreach (Call call in _calls)
            {
                if (call.Name == name && (pid == 0 || call.Pid == pid)) count++;
            }
            return count;
        }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add(new Call("Create", 0, cut, cancellation));
            return OnCreate != null ? OnCreate(spec, cut, cancellation) : Created(NewProcess());
        }

        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add(new Call("Pin", pid, cut, cancellation));
            return OnPin != null ? OnPin(pid, cut, cancellation) : Process(pid);
        }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add(new Call("Terminate", process.Pid, cut, cancellation));
            return OnTerminate != null ? OnTerminate(process, cut, cancellation) : Exited();
        }

        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            _calls.Add(new Call("ObserveExit", process.Pid, cut, cancellation));
            return OnObserveExit != null ? OnObserveExit(process, cut, cancellation) : StillRunning();
        }

        public void Release(PinnedProcess process)
        {
            _calls.Add(new Call("Release", process.Pid, default(MonotonicCut), CancellationToken.None));
            _released.Add(process);
            if (OnRelease != null) OnRelease(process);
        }

        public NativeSelf ObserveSelf()
        {
            _calls.Add(new Call("ObserveSelf", 0, default(MonotonicCut), CancellationToken.None));
            return OnObserveSelf != null ? OnObserveSelf() : new NativeSelf(NativeSelfStatus.Observed, SelfPid, SelfStart, 0);
        }

        private int NextPid()
        {
            _nextPid += 4;
            return _nextPid;
        }

        private static SafeWaitHandle Inert()
        {
            return new SafeWaitHandle(IntPtr.Zero, false);
        }
    }
}
