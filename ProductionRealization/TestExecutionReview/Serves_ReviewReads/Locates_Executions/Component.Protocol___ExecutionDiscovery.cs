//◆ Scope: Match validated activations to explicit execution and external occurrence selection.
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
        //◆ Scope:        Match observed folder names, or the one folder an exact execution ID names, using their own
        //◆               validated headers under separately bounded source and output pages.
        //◆ Invariant:    Unreadable folders are disclosed and skipped.
        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        {
            //◆ Precondition: AfterFolder is an observed folder name kept for ordinal ordering, never an execution ID
            //◆               or path authority, so admission requires only a nonempty key.
            if (request == null || request.Root == null || request.Selector == null
                || request.MaximumItems <= 0 || request.MaximumBytes <= 0 || !PositiveLimits()
                || (request.After != null && string.IsNullOrEmpty(request.After.AfterFolder)))
                return NoAnswer(LocateStatus.Refused, null);

            string afterFolder = request.After == null ? null : request.After.AfterFolder;
            bool cleanSoFar = request.After == null || request.After.CleanSoFar;
            if (!string.IsNullOrEmpty(request.Selector.ExecutionId))
                return LocateExact(request, afterFolder, cleanSoFar, cancellation);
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
                //◆ Invariant:    A native page that did not read stays at the last committed key. Its own
                //◆               AfterFolder is a tentative enumeration position never passed through
                //◆               DiscoverActivation, so adopting it here would advance past an unexamined header.
                if (page.Status == RecordReadStatus.Expired) { stop = LocateStatus.Expired; break; }
                if (page.Status == RecordReadStatus.Cancelled) { stop = LocateStatus.Cancelled; break; }
                if (page.Status != RecordReadStatus.Read) { stop = LocateStatus.Unavailable; break; }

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
                    if (discovered.Status == RecordReadStatus.NoActivation) continue;
                    if (discovered.Status != RecordReadStatus.Read || discovered.Activation == null)
                    {
                        unreadable.Add(name);
                        cleanSoFar = false;
                        continue;
                    }
                    if (Matches(request.Selector, discovered.Activation))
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
            LocateContinuation after = reachedEnd ? null : Continuation(afterFolder, cleanSoFar);
            return new LocateAnswer(stop, ImmutableArray.Create(matched.ToArray()), reachedEnd, after,
                ImmutableArray.Create(unreadable.ToArray()));
        }

        private bool PositiveLimits()
        {
            return this.limits.SourcePageFacts > 0 && this.limits.SourcePageBytes > 0;
        }

        //◆ BoundInference:
        //◆   From:       A refused answer.
        //◆   Warrants:   Both item and unreadable sets are unknown. The answer establishes no clean traversal.
        private static LocateAnswer NoAnswer(LocateStatus status, LocateContinuation after)
        {
            return new LocateAnswer(status, default(ImmutableArray<LocatedExecution>), false, after,
                default(ImmutableArray<string>));
        }

        //◆ Scope:
        //◆   Covers:     An exact execution ID, which takes precedence over any external reference. The traversal is
        //◆               that one folder, read through Record discovery under the request's cut, so no other folder
        //◆               is read or disclosed.
        //◆   Excludes:   Directory enumeration.
        //◆ Invariant:    The folder is examined only when Record gives the ID a folder key, After is not excluding
        //◆               it and the key fits the request's first byte ask. Otherwise it is not read: an ID with no
        //◆               key stops Partial listing the requested text; an excluded target completes the traversal
        //◆               with no item; an unfitting key stops Partial with no item and the request's continuation.
        //◆ BoundInference:
        //◆   From:       Record giving the ID no folder key.
        //◆   Warrants:   The ID is not a valid execution ID. The listed text is the request's, not an observed folder.
        //◆ BoundInference:
        //◆   From:       Record discovery answering Absent.
        //◆   Warrants:   No execution record is under that key. It is not found, not unreadable.
        //◆   LeavesOpen: Whether the folder exists with no Commands stream.
        //◆ BoundInference:
        //◆   From:       A header that established no activation.
        //◆   Warrants:   The folder matches with no activation under the physical root, bound by its key.
        private LocateAnswer LocateExact(LocateRequest request, string afterFolder, bool cleanSoFar,
            CancellationToken cancellation)
        {
            string requested = request.Selector.ExecutionId;
            string key = this.record.ExecutionFolderKey(requested);
            if (key == null)
                return new LocateAnswer(LocateStatus.Partial, ImmutableArray<LocatedExecution>.Empty, true, null,
                    ImmutableArray.Create(requested));
            List<LocatedExecution> matched = new List<LocatedExecution>();
            List<string> unreadable = new List<string>();
            //◆ Invariant:    After excludes the target when it orders at or beyond the key, or when Record gives an
            //◆               ASCII After the same key: a folder walk keeps the spelling the directory displays, so a
            //◆               cursor at the same folder in another ASCII case has already passed it. A non-ASCII After
            //◆               keeps only its ordinal meaning, and order against any other name is unchanged.
            //◆ BoundInference:
            //◆   From:       A walk's After past a target displayed in another spelling, ordering before its key.
            //◆   Warrants:   The target is read again and its match repeated, never skipped.
            bool passed = afterFolder != null
                && (string.Compare(key, afterFolder, StringComparison.Ordinal) <= 0
                    || ExecutionIdentity.IsAsciiExecutionId(afterFolder)
                        && string.Equals(this.record.ExecutionFolderKey(afterFolder), key, StringComparison.Ordinal));
            if (!passed)
            {
                //◆ Invariant:    A key is ASCII, so its UTF-8 size is its length.
                long askBytes = Math.Min(request.MaximumBytes, this.limits.SourcePageBytes);
                if (key.Length > askBytes)
                    return new LocateAnswer(LocateStatus.Partial, ImmutableArray<LocatedExecution>.Empty, false,
                        Continuation(afterFolder, cleanSoFar), ImmutableArray<string>.Empty);
                ActivationRead discovered = this.record.DiscoverActivation(request.Root, requested, request.Cut,
                    cancellation);
                if (discovered != null && discovered.Status == RecordReadStatus.Expired)
                    return new LocateAnswer(LocateStatus.Expired, ImmutableArray<LocatedExecution>.Empty, false,
                        Continuation(afterFolder, cleanSoFar), ImmutableArray<string>.Empty);
                if (discovered != null && discovered.Status == RecordReadStatus.Cancelled)
                    return new LocateAnswer(LocateStatus.Cancelled, ImmutableArray<LocatedExecution>.Empty, false,
                        Continuation(afterFolder, cleanSoFar), ImmutableArray<string>.Empty);
                if (discovered != null && discovered.Status == RecordReadStatus.NoActivation)
                {
                    ExecutionBinding binding = new ExecutionBinding(request.Root, key, null);
                    matched.Add(new LocatedExecution(binding, null, ReadinessOf(binding, request.Cut, cancellation)));
                }
                else if (discovered != null && discovered.Status == RecordReadStatus.Read && discovered.Activation != null)
                {
                    ExecutionBinding binding = discovered.Activation.Binding;
                    matched.Add(new LocatedExecution(binding, discovered.Activation,
                        ReadinessOf(binding, request.Cut, cancellation)));
                }
                else if (discovered == null || discovered.Status != RecordReadStatus.Absent)
                {
                    unreadable.Add(key);
                    cleanSoFar = false;
                }
            }
            return new LocateAnswer(cleanSoFar ? LocateStatus.Page : LocateStatus.Partial,
                ImmutableArray.Create(matched.ToArray()), true, null, ImmutableArray.Create(unreadable.ToArray()));
        }

        //◆ Invariant:    No committed name means no continuation. An empty AfterFolder can never form a valid wire
        //◆               token, so the honest restart is the original request repeated, not a broken cursor.
        private static LocateContinuation Continuation(string afterFolder, bool cleanSoFar)
        {
            return string.IsNullOrEmpty(afterFolder) ? null : new LocateContinuation(afterFolder, cleanSoFar);
        }

        //◆ Invariant:    Each named external reference must match exactly, and a selector with no dimension matches
        //◆               nothing.
        private static bool Matches(ExecutionSelector selector, ActivationSnapshot activation)
        {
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

        //◆ BoundInference:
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
