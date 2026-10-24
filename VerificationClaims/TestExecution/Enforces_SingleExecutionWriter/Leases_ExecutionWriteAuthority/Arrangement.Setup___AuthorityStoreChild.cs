// ◆ Owed real-effects arrangement: a compiled child entry in the own-unit test authority; no runtime discovery or
//   script implementation.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    public static class AuthorityStoreChildSetup
    {
        private static int Main(string[] args) { throw new global::System.NotImplementedException("owed"); }

        // [Constraint] An actual abrupt exit deliberately bypasses managed release.
        public static void Hold(string root, string execution, string ready, string release) { throw new global::System.NotImplementedException("owed"); }
    }

    internal sealed class AuthorityChildRunSetup : IDisposable
    {
        // [Constraint] xUnit supplies this assembly's generated config in its own AppDomain. Use that bound output, not
        //   a shadow-copy image.
        // [Constraint] Use the original bound test output. WinExe gives this file-only child no console-helper
        //   lifetime.
        internal AuthorityChildRunSetup(string root, string execution) { throw new global::System.NotImplementedException("owed"); }
        internal bool WaitReady() { throw new global::System.NotImplementedException("owed"); }
        // [Constraint] One-child arrangement: the facility's normal completion of exactly one process; anything else is
        //   preserved and fails.
        internal JobLaunchResult Complete(bool crash) { throw new global::System.NotImplementedException("owed"); }
        public void Dispose() { throw new global::System.NotImplementedException("owed"); }
    }
}
