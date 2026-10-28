// ◆ Composes this box through its public factory over a test-owned storage root, a controlled clock and the scripted
//   write authority; owns the root's cleanup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] controlled box evidence, not the M1 join: the real decision units and stores, with the scripted
    //   authority standing in for Enforces_SingleExecutionWriter. Compose may be called again for a fresh box instance
    //   over the same root (reconstruction).
    internal sealed class MaintainsExecutionRecordSetup : IDisposable
    {
        internal MaintainsExecutionRecordSetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-d1-box-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal UndeliveredTimerClock Clock { get; } = new UndeliveredTimerClock();
        internal ScriptedWriteAuthority Authority { get; } = new ScriptedWriteAuthority();

        internal ExecutionRecordOffer Compose() { return ExecutionRecordBox.Create(new ExecutionRecordOptions(Root, Clock), Authority); }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] makes a grant of this binding current for the scripted authority and returns it.
        internal WriterGrant Grant(ExecutionBinding binding, long epoch, GrantPurpose purpose)
        {
            var grant = new WriterGrant(binding, purpose == GrantPurpose.Live ? "live-holder" : "recovery-holder", epoch, "fence-" + epoch, purpose);
            Authority.Current = grant;
            return grant;
        }

        // [Constraint] fixture damage: inverts the last byte of every history log under the owned root, a position that
        //   does not depend on the root path's length. It knows only this box's on-disk file names (log, head), never
        //   its private field layout.
        internal int DamageHistoryLogs()
        {
            int damaged = 0;
            foreach (string log in Logs())
            {
                byte[] bytes = File.ReadAllBytes(log);
                bytes[bytes.Length - 1] ^= 0xFF;
                File.WriteAllBytes(log, bytes);
                damaged++;
            }
            return damaged;
        }

        // [Constraint] fixture damage: removes the last `bytes` bytes of every history log, leaving it shorter than its
        //   published head says.
        internal int TruncateHistoryLogs(int bytes)
        {
            int truncated = 0;
            foreach (string log in Logs())
            {
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Write, FileShare.Read | FileShare.Delete)) stream.SetLength(stream.Length - bytes);
                truncated++;
            }
            return truncated;
        }

        // [Constraint] every log and head file under the owned root with its bytes, for an unchanged-bytes oracle.
        internal SortedDictionary<string, byte[]> HistoryFiles()
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (string path in Logs().Concat(Directory.GetFiles(RootPath, "head", SearchOption.AllDirectories))) files[path] = File.ReadAllBytes(path);
            return files;
        }

        private string[] Logs() { return Directory.GetFiles(RootPath, "log", SearchOption.AllDirectories); }

        public void Dispose()
        {
            if (!Directory.Exists(RootPath)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Directory.Delete(RootPath, true); return; }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                System.Threading.Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned box root cleanup incomplete: " + RootPath, last);
        }
    }
}
