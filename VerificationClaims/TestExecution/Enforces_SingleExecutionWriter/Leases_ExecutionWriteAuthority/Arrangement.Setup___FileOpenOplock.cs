// ◆ Owed own-unit real Windows fixture. Holds a file-open break until Close; no Mega behavior or outcome is scripted
//   here.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal sealed class FileOpenOplockSetup : IDisposable
    {
        internal static FileOpenOplockSetup Open(string path) { throw new global::System.NotImplementedException("owed"); }
        internal void Close() { throw new global::System.NotImplementedException("owed"); }
        public void Dispose() { throw new global::System.NotImplementedException("owed"); }
    }
}
