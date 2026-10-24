// ◆ Owed real-effects arrangement: one compiled windowless owned child inside the existing Controls_TestProcesses
//   kill-on-close Job, with its own stdio files only. The child publishes its own pid, then waits for the test's
//   release file and exits with code 23.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Nothing here pins, observes or kills it for the store under test; the start time is read
    //   independently through System.Diagnostics.
    internal sealed class OwnedChildSetup : IDisposable
    {
        internal const int ExitCode = 23;
        // [Constraint] Use the original bound test output. WinExe gives this file-only child no console-helper
        //   lifetime.
        internal OwnedChildSetup() { throw new global::System.NotImplementedException("owed"); }
        internal int Pid { get; }
        internal DateTimeOffset IndependentStartTime { get; }
        internal string Root { get { throw new global::System.NotImplementedException("owed"); } }
        private static int Main(string[] args) { throw new global::System.NotImplementedException("owed"); }
        // [Constraint] Lets the child end on its own (never a kill from this arrangement), joins it and requires the
        //   facility's normal completion of exactly one process: even a short-lived extra process in this one-child Job
        //   fails.
        internal JobLaunchResult Finish() { throw new global::System.NotImplementedException("owed"); }
        public void Dispose() { throw new global::System.NotImplementedException("owed"); }
    }
}
