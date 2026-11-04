//◆ Controlled folder/record/review ports that count the native folder work one Locate call actually asks for.
//◆ Best-known arts: counting test double; forward-only reader protocol.
//◇ Minimal sufficiency: these are managed source-bound ports; actual native enumeration is proved at its own scope.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    //◆ One canned sequence of folder pages, served in order and counted by call. Enumeration asks beyond the
    //◆  configured native page bound reveal themselves here, exactly as the real port's own bound would.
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

    //◆ One canned activation answer per folder name, so a single case can mix a matching header, an unreadable
    //◆  one and a valid never-activated one in the same bounded traversal.
    internal sealed class CannedActivationRecord : IRecordRead
    {
        private readonly Dictionary<string, ActivationRead> byName = new Dictionary<string, ActivationRead>();
        internal int DiscoverCalls;

        internal void Set(string executionId, ActivationRead answer) { byName[executionId] = answer; }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            DiscoverCalls = DiscoverCalls + 1;
            ActivationRead found;
            return byName.TryGetValue(executionId, out found) ? found
                : new ActivationRead(RecordReadStatus.Absent, RecordFault.Missing, null, null);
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

    //◆ Readiness for a matched execution, from a canned verdict keyed by the exact ExecutionId: a rows read or a
    //◆  failure page reached here would be Locate reading beyond its own actual claim.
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
