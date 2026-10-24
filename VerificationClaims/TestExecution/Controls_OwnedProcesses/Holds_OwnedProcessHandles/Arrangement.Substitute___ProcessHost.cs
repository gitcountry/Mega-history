// ◆ Owed own-unit substitute of the unit's Required port IProcessHost: records every call with its cut and token and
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
    internal sealed class ScriptedProcessHost : IProcessHost
    {
        internal sealed class Call
        {
            internal Call(string name, int pid, MonotonicCut cut, CancellationToken token) { throw new global::System.NotImplementedException("owed"); }
            internal string Name { get; }
            internal int Pid { get; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Token { get; }
        }

        internal static readonly DateTimeOffset StartOf = new DateTimeOffset(2026, 10, 23, 7, 0, 0, TimeSpan.Zero);

        internal ScriptedProcessHost() { throw new global::System.NotImplementedException("owed"); }

        internal PinnedProcess NewProcess() { throw new global::System.NotImplementedException("owed"); }
        // [Constraint] the native course of a created process whose start identity could not be read: pid and (inert)
        //   handle, no start time.
        internal PinnedProcess NewUnidentified() { throw new global::System.NotImplementedException("owed"); }
        internal static PinnedProcess Process(int pid) { throw new global::System.NotImplementedException("owed"); }
        internal static NativeExitOutcome Exited() { throw new global::System.NotImplementedException("owed"); }
        internal static NativeExitOutcome StillRunning() { throw new global::System.NotImplementedException("owed"); }

        internal IReadOnlyList<Call> Calls { get { throw new global::System.NotImplementedException("owed"); } }
        internal int Count(string name, int pid = 0) { throw new global::System.NotImplementedException("owed"); }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }

        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }

        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation) { throw new global::System.NotImplementedException("owed"); }

        public void Release(PinnedProcess process) { throw new global::System.NotImplementedException("owed"); }

        public NativeSelf ObserveSelf() { throw new global::System.NotImplementedException("owed"); }
    }
}
