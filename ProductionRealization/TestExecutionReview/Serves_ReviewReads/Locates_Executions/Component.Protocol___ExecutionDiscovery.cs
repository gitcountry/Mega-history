//◆ Match validated activations to explicit execution and external occurrence selection.
//◆ Best-known arts: read-only composition; bounded keyset pagination.
//◇ Minimal sufficiency: ordinary folders plus Record header reads replace the former catalogue.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
            //◆ The owed discovery needs every one of these, so a missing port is refused at construction rather
            //◆ than discovered by one operation.
            if (this.readRoot == null) throw new ArgumentNullException("readRoot");
            if (this.folders == null) throw new ArgumentNullException("folders");
            if (this.record == null) throw new ArgumentNullException("record");
            if (this.review == null) throw new ArgumentNullException("review");
            if (this.limits == null) throw new ArgumentNullException("limits");
        }
        //◆ One bounded forward scan of ordinary execution folders, matching each candidate's own validated
        //◆ header against the caller's exact selection. The native source page is this unit's own configured
        //◆ bound, distinct from the caller's output page, so one call never rebuilds the whole listing to
        //◆ deliver one page of matches.
        //◇ An unreadable folder is disclosed and skipped, never silently absent; a valid no-activation header
        //◇ matches only an exact execution id and never poisons the clean-traversal flag.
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

                //◆ Reaching the real end requires both the native layer's own Complete and this page's own
                //◆ names fully consumed: stopping mid-page for any reason -- the item cap included -- always
                //◆ leaves unconsumed ground, whatever the native layer reports about what lies beyond it.
                bool consumedWhole = true;
                for (int i = 0; i < page.Names.Length; i++)
                {
                    string name = page.Names[i];
                    ActivationRead discovered = this.record.DiscoverActivation(request.Root, name, request.Cut, cancellation);
                    //◆ A cut-ended read of this one name is never "examined": afterFolder must retain its prior
                    //◆  value so a fresh retry can still reach name, never commit a cursor past a folder whose
                    //◆  own activation read the cut itself interrupted.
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

        //◆ A continuation's own folder key must be the exact nonempty ASCII shape every execution folder name
        //◆ already is; a malformed or empty cursor is refused outright rather than silently read as a fresh
        //◆ traversal or coerced into a clean-so-far reading its own caller never established.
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

        //◆ Nothing established is nothing offered: unknown item and unreadable sets, never established empty
        //◆ ones, so a refusal can never be read as a clean traversal that simply found nothing.
        private static LocateAnswer NoAnswer(LocateStatus status, LocateContinuation after)
        {
            return new LocateAnswer(status, default(ImmutableArray<LocatedExecution>), false, after,
                default(ImmutableArray<string>));
        }

        //◆ Exact execution identity, the one dimension a never-activated header can still answer: Record's own
        //◆ ASCII letter-case aliasing applies, so comparison is ordinal case-insensitive.
        private static bool MatchesExactId(ExecutionSelector selector, string folderName)
        {
            return !string.IsNullOrEmpty(selector.ExecutionId)
                && string.Equals(folderName, selector.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        //◆ Exact execution id takes precedence when supplied; otherwise every named dimension of the external
        //◆ reference conjunction must equal the activation's own recorded value exactly, and a selector naming
        //◆ no dimension at all matches nothing -- test-name equality is never inferred as a wildcard.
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

        //◆ Readiness is this unit's own classification of a matched execution, reached through the same public
        //◆ review contract every other caller uses; null means that read itself established nothing.
        private Readiness ReadinessOf(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ReviewAnswer answer = this.review.OpenReview(new OpenReviewRequest(binding, cut), cancellation);
            return answer == null ? null : answer.Readiness;
        }
        //◆ This owner's own custody is the folder enumeration it owns, so retirement is that owner's answer and
        //◆ nothing is reported Retired on its behalf.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return this.folders.Retire(cut, cancellation);
        }
    }
}
