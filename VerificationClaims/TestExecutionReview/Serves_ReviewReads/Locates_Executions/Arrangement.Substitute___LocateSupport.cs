//◆ Scope: Control folder, record and review answers and count the Locate protocol's asks.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    //◆ Scope:
    //◆   Covers:     Serve counted, predetermined folder pages.
    //◆   Excludes:   Actual native enumeration.
    internal sealed class CountedExecutionFolders :
        Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.IExecutionFolders
    {
        private readonly Queue<Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.FolderPage> pages;
        internal int Reads;
        internal int LargestItemsAsked;
        internal long LargestBytesAsked;

        internal CountedExecutionFolders(
            params Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.FolderPage[] pages)
        {
            this.pages = new Queue<Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.FolderPage>(pages);
        }

        public Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.FolderPage Read(StorageRoot root,
            string afterFolder, int maximumItems, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Reads = Reads + 1;
            if (maximumItems > LargestItemsAsked) LargestItemsAsked = maximumItems;
            if (maximumBytes > LargestBytesAsked) LargestBytesAsked = maximumBytes;
            return pages.Count > 0 ? pages.Dequeue()
                : new Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions.FolderPage(
                    RecordReadStatus.Read, ImmutableArray<string>.Empty, afterFolder, true, ImmutableArray<string>.Empty);
        }

        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }
    }

    //◆ Scope:        Supply a predetermined activation answer for each folder key and record each asked ID exactly as
    //◆               passed.
    //◆ Invariant:    Folder keys are scripted only for the selector and continuation spellings these cases pass;
    //◆               any other input fails the case. An asked ID is answered only by its own canned answer, so a
    //◆               case that asks in another spelling scripts that spelling. The script is not evidence of
    //◆               Record's key, proved at Record.
    internal sealed class CannedActivationRecord : IRecordRead
    {
        private static readonly Dictionary<string, string> ScriptedKeys = new Dictionary<string, string>
        {
            { "exec-a", "exec-a" }, { "EXEC-A", "exec-a" },
            { "exec-b", "exec-b" }, { "EXEC-B", "exec-b" }, { "Exec-b", "exec-b" }, { "eXeC-b", "exec-b" },
            { "EXEC-C", "exec-c" }, { "EXEC-NEVER", "exec-never" }, { "exec-z", "exec-z" },
            { "exec_1", "exec_1" }, { "EXEC_1", "exec_1" },
            { "Bad Id", null },
        };
        private readonly Dictionary<string, ActivationRead> byName = new Dictionary<string, ActivationRead>();
        private readonly List<string> asked = new List<string>();
        internal int DiscoverCalls;

        internal void Set(string executionId, ActivationRead answer) { byName[executionId] = answer; }

        public string ExecutionFolderKey(string executionId)
        {
            string key;
            if (executionId == null || !ScriptedKeys.TryGetValue(executionId, out key))
                throw new InvalidOperationException("no folder key is scripted for " + (executionId ?? "null"));
            return key;
        }
        internal string[] Asked() { return asked.ToArray(); }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            DiscoverCalls = DiscoverCalls + 1;
            asked.Add(executionId);
            ActivationRead found;
            if (byName.TryGetValue(executionId, out found)) return found;
            return new ActivationRead(RecordReadStatus.Absent, RecordFault.Missing, null, null);
        }
        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads a bound activation by binding"); }
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads sources directly"); }
        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("Locate never validates live writer release"); }
        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Locate never opens a Commands reader"); }
        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null; throw new NotSupportedException("Locate never opens an Evidence reader"); }
    }

    //◆ Scope:        Return canned readiness for the exact execution ID. Unexpected rows and failures reads fail the
    //◆               case.
    internal sealed class CannedReadiness : IReviewRead
    {
        private readonly Dictionary<string, Readiness> byExecutionId = new Dictionary<string, Readiness>();
        internal int OpenReviewCalls;

        internal void Set(string executionId, Readiness readiness) { byExecutionId[executionId] = readiness; }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            OpenReviewCalls = OpenReviewCalls + 1;
            Readiness found;
            byExecutionId.TryGetValue(request.Binding.ExecutionId, out found);
            return new ReviewAnswer(ReviewStatus.Found, ReviewFault.None, null, found, null, null, false);
        }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads rows"); }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads failure items"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads a series"); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Locate never reads evidence bytes"); }
    }
}
