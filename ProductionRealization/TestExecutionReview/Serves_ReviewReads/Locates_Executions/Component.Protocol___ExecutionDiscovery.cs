//◆ Scope:        Match validated activations to explicit execution and external occurrence selection.
//◆ Best-known arts: read-only composition; bounded keyset pagination.
//◇ Minimal sufficiency: ordinary folders plus Record header reads replace the former catalogue.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class ExecutionDiscovery : ILocateExecutions, IReviewRetirement
    {
        private readonly StorageRoot readRoot;
        private readonly IExecutionFolders folders;
        private readonly IRecordRead record;
        private readonly IReviewRead review;
        private readonly ReviewReadLimits limits;

        public ExecutionDiscovery(StorageRoot readRoot, IExecutionFolders folders, IRecordRead record, IReviewRead review,
            ReviewReadLimits limits)
        {
            this.readRoot = readRoot;
            this.folders = folders;
            this.record = record;
            this.review = review;
            this.limits = limits;
            if (this.readRoot == null) throw new ArgumentNullException("readRoot");
            if (this.folders == null) throw new ArgumentNullException("folders");
            if (this.record == null) throw new ArgumentNullException("record");
            if (this.review == null) throw new ArgumentNullException("review");
            if (this.limits == null) throw new ArgumentNullException("limits");
        }
        //◆ Scope:        Match observed folder names using their own validated headers under separately bounded source
        //◆               and output pages.
        //◆ Invariant:    Unreadable folders are disclosed and skipped.
        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Root == null || request.Selector == null
                || request.MaximumItems <= 0 || request.MaximumBytes <= 0 || !PositiveLimits()
                || (request.After != null && !LawfulFolderKey(request.After.AfterFolder)))
                return NoAnswer(LocateStatus.Refused, null);

            string afterFolder = request.After == null ? null : request.After.AfterFolder;
            bool cleanSoFar = request.After == null || request.After.CleanSoFar;
            List<LocatedExecution> matched = new List<LocatedExecution>();
            List<string> unreadable = new List<string>();
            long remainingBytes = request.MaximumBytes;
            LocateStatus stop = LocateStatus.Page;
            bool reachedEnd = false;
            bool full = false;

            while (!full)
            {
                long askBytes = remainingBytes < this.limits.SourcePageBytes ? remainingBytes : this.limits.SourcePageBytes;
                if (askBytes <= 0) { stop = LocateStatus.Partial; break; }
                FolderPage page = this.folders.Read(request.Root, afterFolder, this.limits.SourcePageFacts, askBytes,
                    request.Cut, cancellation);
                if (page == null) { stop = LocateStatus.Unavailable; break; }
                remainingBytes = remainingBytes - askBytes;
                if (!page.Unreadable.IsDefaultOrEmpty)
                {
                    for (int u = 0; u < page.Unreadable.Length; u++) unreadable.Add(page.Unreadable[u]);
                    cleanSoFar = false;
                }
                if (page.Status == RecordReadStatus.Expired) { stop = LocateStatus.Expired; afterFolder = page.AfterFolder; break; }
                if (page.Status == RecordReadStatus.Cancelled) { stop = LocateStatus.Cancelled; afterFolder = page.AfterFolder; break; }
                if (page.Status != RecordReadStatus.Read) { stop = LocateStatus.Unavailable; afterFolder = page.AfterFolder; break; }

                //◆ Invariant:    Traversal is complete only when the native page is complete and every returned name
                //◆               was examined.
                bool consumedWhole = true;
                for (int i = 0; i < page.Names.Length; i++)
                {
                    string name = page.Names[i];
                    ActivationRead discovered = this.record.DiscoverActivation(request.Root, name, request.Cut, cancellation);
                    //◆ Invariant:    A header read interrupted by the cut leaves the cursor at the previous examined
                    //◆               name so a fresh retry can still reach this folder.
                    if (discovered != null && discovered.Status == RecordReadStatus.Expired)
                    { stop = LocateStatus.Expired; full = true; consumedWhole = false; break; }
                    if (discovered != null && discovered.Status == RecordReadStatus.Cancelled)
                    { stop = LocateStatus.Cancelled; full = true; consumedWhole = false; break; }
                    afterFolder = name;
                    if (discovered == null) { unreadable.Add(name); cleanSoFar = false; continue; }
                    if (discovered.Status == RecordReadStatus.NoActivation)
                    {
                        if (MatchesExactId(request.Selector, name))
                        {
                            ExecutionBinding binding = new ExecutionBinding(request.Root, name, null);
                            matched.Add(new LocatedExecution(binding, null, ReadinessOf(binding, request.Cut, cancellation)));
                            if (matched.Count >= request.MaximumItems) full = true;
                        }
                        if (full && i < page.Names.Length - 1) consumedWhole = false;
                        if (full) break;
                        continue;
                    }
                    if (discovered.Status != RecordReadStatus.Read || discovered.Activation == null)
                    {
                        unreadable.Add(name);
                        cleanSoFar = false;
                        continue;
                    }
                    if (Matches(request.Selector, name, discovered.Activation))
                    {
                        ExecutionBinding binding = discovered.Activation.Binding;
                        matched.Add(new LocatedExecution(binding, discovered.Activation, ReadinessOf(binding, request.Cut, cancellation)));
                        if (matched.Count >= request.MaximumItems) full = true;
                    }
                    if (full && i < page.Names.Length - 1) consumedWhole = false;
                    if (full) break;
                }
                if (full) { if (consumedWhole && page.Complete) reachedEnd = true; break; }
                if (page.Complete) { reachedEnd = true; break; }
            }

            if (stop == LocateStatus.Page && !cleanSoFar) stop = LocateStatus.Partial;
            LocateContinuation after = reachedEnd ? null : new LocateContinuation(afterFolder, cleanSoFar);
            return new LocateAnswer(stop, ImmutableArray.Create(matched.ToArray()), reachedEnd, after,
                ImmutableArray.Create(unreadable.ToArray()));
        }

        private bool PositiveLimits()
        {
            return this.limits.SourcePageFacts > 0 && this.limits.SourcePageBytes > 0;
        }

        //◆ Precondition: This guard requires a nonempty ASCII key containing only letters, digits, hyphen or
        //◆               underscore.
        private static bool LawfulFolderKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char unit = name[i];
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_';
                if (!ordinary) return false;
            }
            return true;
        }

        //◆ Meaning:
        //◆   From:       A refused answer.
        //◆   Warrants:   Its item and unreadable sets are unknown.
        //◆   Excludes:   A clean traversal that found nothing.
        private static LocateAnswer NoAnswer(LocateStatus status, LocateContinuation after)
        {
            return new LocateAnswer(status, default(ImmutableArray<LocatedExecution>), false, after,
                default(ImmutableArray<string>));
        }

        //◆ Meaning:
        //◆   From:       A header that established no activation.
        //◆   Warrants:   Only exact execution ID can match. Record's ASCII case aliasing still applies.
        private static bool MatchesExactId(ExecutionSelector selector, string folderName)
        {
            return !string.IsNullOrEmpty(selector.ExecutionId)
                && string.Equals(folderName, selector.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        //◆ Invariant:    An exact execution ID takes precedence. Otherwise each named external reference must match
        //◆               exactly, and a selector with no dimension matches nothing.
        private static bool Matches(ExecutionSelector selector, string folderName, ActivationSnapshot activation)
        {
            if (!string.IsNullOrEmpty(selector.ExecutionId))
                return string.Equals(folderName, selector.ExecutionId, StringComparison.OrdinalIgnoreCase);
            ExternalReferences want = selector.ExternalReferences;
            if (want == null) return false;
            ExternalReferences have = activation.ExternalReferences;
            if (have == null) return false;
            bool anyNamed = false;
            if (!string.IsNullOrEmpty(want.Run))
            {
                anyNamed = true;
                if (!string.Equals(want.Run, have.Run, StringComparison.Ordinal)) return false;
            }
            if (!string.IsNullOrEmpty(want.Test))
            {
                anyNamed = true;
                if (!string.Equals(want.Test, have.Test, StringComparison.Ordinal)) return false;
            }
            if (!string.IsNullOrEmpty(want.Attempt))
            {
                anyNamed = true;
                if (!string.Equals(want.Attempt, have.Attempt, StringComparison.Ordinal)) return false;
            }
            return anyNamed;
        }

        //◆ Meaning:
        //◆   From:       The matched execution's readiness.
        //◆   Warrants:   It comes from the offered review read. Null leaves readiness unestablished.
        private Readiness ReadinessOf(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ReviewAnswer answer = this.review.OpenReview(new OpenReviewRequest(binding, cut), cancellation);
            return answer == null ? null : answer.Readiness;
        }
        //◆ Scope:        Delegate enumeration retirement to its owner.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return this.folders.Retire(cut, cancellation);
        }
    }
}
