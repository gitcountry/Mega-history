// ◆ Composes the actual ExecutionRecord box over the actual SingleExecutionWriter box on one owned storage root and one
//   logical clock (PublicationLapseClock); each Compose is a fresh instance with no in-memory carryover. Releases its
//   grants and removes the root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] both principals are real: SingleExecutionWriterBox.Create and ExecutionRecordBox.Create, the record
    //   receiving the writer's own IExecutionWriteTail. Nothing here answers for either box. The clock is logical
    //   (time moves only when a case moves it). A case that stalls a native call bounds each wait on it with a
    //   real-time watchdog; every other call is synchronous and a hang there is bounded by the acceptance launcher.
    internal sealed class ExecutionRecordPairSetup : IDisposable
    {
        private readonly List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>> _grants = new List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>>();

        internal ExecutionRecordPairSetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-d1-m1-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal PublicationLapseClock Clock { get; } = new PublicationLapseClock();

        internal SingleExecutionWriterOffer ComposeWriter() { return SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Root, Clock)); }

        internal ExecutionRecordOffer ComposeRecord(SingleExecutionWriterOffer writer) { return ExecutionRecordBox.Create(new ExecutionRecordOptions(Root, Clock), writer.WriteTail); }

        // [Constraint] a record over a decorated tail that forwards to the real writer (controlled delivery only).
        internal ExecutionRecordOffer ComposeRecord(IExecutionWriteTail tail) { return ExecutionRecordBox.Create(new ExecutionRecordOptions(Root, Clock), tail); }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] a history file of one execution by its on-disk name (head, head.tmp, log); no field layout.
        internal string HistoryFile(ExecutionBinding binding, string name) { return Path.Combine(RootPath, binding.ExecutionId, "history", name); }

        // [Constraint] acquires through the real authority and records the grant for release at disposal; the case
        //   asserts the status it expects.
        internal AcquireResult Acquire(SingleExecutionWriterOffer writer, ExecutionBinding binding, string holder, GrantPurpose purpose)
        {
            AcquireResult result = writer.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            if (result.Grant != null) _grants.Add(new KeyValuePair<SingleExecutionWriterOffer, WriterGrant>(writer, result.Grant));
            return result;
        }

        internal ReleaseResult Release(SingleExecutionWriterOffer writer, WriterGrant grant)
        {
            return writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None);
        }

        // [Constraint] a recorded grant must answer Released (again) or StaleAuthority (superseded) at disposal; Owed
        //   or Retained, or a root that cannot be removed, fails the case.
        public void Dispose()
        {
            var problems = new List<string>();
            foreach (KeyValuePair<SingleExecutionWriterOffer, WriterGrant> grant in _grants)
            {
                AuthorityReleaseStatus status = Release(grant.Key, grant.Value).Status;
                if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority) problems.Add(grant.Value.Binding.ExecutionId + " epoch " + grant.Value.Epoch + " answered " + status);
            }
            for (int attempt = 0; attempt < 40 && Directory.Exists(RootPath); attempt++)
            {
                try { Directory.Delete(RootPath, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
            if (Directory.Exists(RootPath)) problems.Add("owned root not removed: " + RootPath);
            if (problems.Count > 0) throw new InvalidOperationException("pair cleanup refused: " + string.Join("; ", problems));
        }
    }
}
