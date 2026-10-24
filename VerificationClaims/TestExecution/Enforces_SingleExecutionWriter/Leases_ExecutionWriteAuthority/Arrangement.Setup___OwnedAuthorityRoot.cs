// ◆ Owed: owns a unique authority-store directory beneath the isolated test output root and verifies its cleanup
//   boundary.
using System;
using System.IO;
namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal sealed class AuthorityRootSetup : IDisposable
    {
        // [Constraint] The isolated root is <root>\out-x\bin\ (shared bin) or <root>\out-x\bin\<project>\ (one folder
        //   per project, SDK route 97).
        internal AuthorityRootSetup() { throw new global::System.NotImplementedException("owed"); }
        internal string Path { get; }
        public void Dispose() { throw new global::System.NotImplementedException("owed"); }
    }
}
