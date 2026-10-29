// ◆ Composes this box through its public factory over a test-owned storage root, a controlled clock and the scripted
//   write authority; owns the root's cleanup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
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
        private readonly List<KeyValuePair<IExecutionRead, ExecutionReadCursor>> _reads = new List<KeyValuePair<IExecutionRead, ExecutionReadCursor>>();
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

        internal ExecutionRecordOffer Compose() { return ExecutionRecordBox.Create(Options(Root, Clock), Authority); }

        // [Constraint] explicit desktop experimental fixture values, not shipping defaults or measured heap bounds.
        //   A wider retained allowance is a separate experiment; encoded/decoded admission stays unchanged.
        internal static ExecutionRecordOptions Options(StorageRoot root, TimeProvider time, long retainedPerScan = 32L * 1024 * 1024,
            long writerScratchBytes = 128L * 1024 * 1024)
        {
            return new ExecutionRecordOptions(root, time, new ExecutionReadAdmissionLimits(2, retainedPerScan,
                2 * retainedPerScan, 4L * 1024 * 1024 + 16 * 96, 64L * 1024 * 1024, TimeSpan.FromMinutes(2)),
                128, 4, 16L * 1024 * 1024, 80L * 1024 * 1024, writerScratchBytes,
                new ExecutionReadPageBudget(128, 4L * 1024 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), 16);
        }

        // [Constraint] finish only scan quanta under one original cut. Return the actual status and one selected
        //   page without merging payloads; callers assert completion for their known small fixture pages.
        internal ReadExecutionResult Read(IExecutionRead reader, ExecutionBinding binding, ExecutionReadSelection selection,
            long minimum = 0, string terminal = "", ExecutionHistoryPin pin = null, MonotonicCut? cut = null)
        {
            MonotonicCut original = cut ?? Cut();
            ExecutionReadCursor cursor = null;
            for (int step = 0; step < 256; step++)
            {
                ReadExecutionResult answer = reader.ReadExecution(new ReadExecutionRequest(binding,
                    new ExecutionReadExpectation(pin, minimum, terminal), selection,
                    new ExecutionReadPageBudget(128, 4L * 1024 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), cursor, original), CancellationToken.None);
                cursor = answer.Progress == null ? null : answer.Progress.Continuation;
                if (cursor != null) _reads.Add(new KeyValuePair<IExecutionRead, ExecutionReadCursor>(reader, cursor));
                if (answer.Page != null && answer.Page.Commands != null && answer.Page.Commands.Continuation != null)
                    _reads.Add(new KeyValuePair<IExecutionRead, ExecutionReadCursor>(reader, answer.Page.Commands.Continuation));
                if (answer.Page != null && answer.Page.Lifecycle != null && answer.Page.Lifecycle.Continuation != null)
                    _reads.Add(new KeyValuePair<IExecutionRead, ExecutionReadCursor>(reader, answer.Page.Lifecycle.Continuation));
                if (answer.Status != ReadExecutionStatus.Scanning) return answer;
            }
            throw new InvalidOperationException("fixture read exceeded its bounded scan watchdog");
        }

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

        internal long HistoryLogBytes()
        {
            long bytes = 0;
            foreach (string log in Logs()) bytes = checked(bytes + new FileInfo(log).Length);
            return bytes;
        }

        private string[] Logs() { return Directory.GetFiles(RootPath, "log", SearchOption.AllDirectories); }

        public void Dispose()
        {
            foreach (KeyValuePair<IExecutionRead, ExecutionReadCursor> read in _reads) read.Key.ReleaseRead(read.Value);
            _reads.Clear();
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
