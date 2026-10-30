// ◆ Reads one named live or sealed ledger through the public offer, retaining its original pin, order and cut.
//   The case owns the returned selected rows; every issued traversal cursor is released before return or failure.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    internal static class EvidenceSelections
    {
        internal static EvidenceAnswer Once(IEvidenceRead read, ExecutionBinding binding,
            EvidenceReadSelection selection, MonotonicCut cut)
        {
            EvidenceAnswer answer = read.ReadEvidence(new ReadEvidenceRequest(binding, null, selection, 0,
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(65536), null, cut), CancellationToken.None);
            EvidenceReadCursor page = answer == null || answer.Page == null ? null : answer.Page.Continuation;
            EvidenceReadCursor progress = answer == null || answer.Progress == null ? null : answer.Progress.Continuation;
            var errors = new List<Exception>();
            try { read.ReleaseEvidenceRead(page); } catch (Exception error) { errors.Add(error); }
            try { read.ReleaseEvidenceRead(progress); } catch (Exception error) { errors.Add(error); }
            if (errors.Count != 0) throw new AggregateException("single read cursor release failed", errors);
            return answer;
        }

        internal static EvidenceReadPage Point(IEvidenceRead read, ExecutionBinding binding, MonotonicCut cut)
        {
            EvidenceAnswer answer = MaintainsEvidenceInventorySetup.ReadSelection(read, binding,
                EvidenceReadSelection.ForSummary(), 1, cut);
            if (answer == null || answer.Status != EvidenceReadStatus.Ready || answer.Page == null
                || answer.Page.Pin == null || !ScriptedExecutionRead.SameBinding(answer.Page.Pin.Binding, binding)
                || answer.Page.Selection == null || answer.Page.Selection.Kind != EvidenceReadKind.Summary
                || answer.Page.Summary == null || answer.Page.End != SourcePageEnd.Complete || answer.Page.Continuation != null)
                throw new InvalidOperationException("summary not established: " + (answer == null ? "no answer" : answer.Status.ToString()));
            return answer.Page;
        }

        internal static SourceAnswer OpenOnce(IEvidenceRead read, ExecutionBinding binding, string digest,
            MonotonicCut cut, CancellationToken cancellation)
        {
            SourceAnswer answer = read.OpenSource(new OpenSourceRequest(binding, digest,
                new SourceReadWorkBudget(65536), null, cut), cancellation);
            SourceReadCursor cursor = answer == null || answer.Progress == null ? null : answer.Progress.Continuation;
            read.ReleaseSourceRead(cursor);
            return answer;
        }

        internal static ImmutableArray<ItemSummary> Items(IEvidenceRead read, ExecutionBinding binding,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForItems(), p => p.Items, cut, pin); }
        internal static ImmutableArray<ProducerSummary> Producers(IEvidenceRead read, ExecutionBinding binding,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForProducers(), p => p.Producers, cut, pin); }
        internal static ImmutableArray<JobSummary> Jobs(IEvidenceRead read, ExecutionBinding binding,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForJobs(), p => p.Jobs, cut, pin); }
        internal static ImmutableArray<EvidenceGap> Gaps(IEvidenceRead read, ExecutionBinding binding,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForGaps(), p => p.Gaps, cut, pin); }
        internal static ImmutableArray<CleanupDuty> Cleanup(IEvidenceRead read, ExecutionBinding binding,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForOpenCleanup(), p => p.Cleanup, cut, pin); }
        internal static ImmutableArray<ItemUse> Uses(IEvidenceRead read, ExecutionBinding binding, EvidenceReference item,
            MonotonicCut cut, InventoryReadPin pin = null)
        { return Rows(read, binding, EvidenceReadSelection.ForItemUses(item), p => p.ItemUses, cut, pin); }

        private static ImmutableArray<T> Rows<T>(IEvidenceRead read, ExecutionBinding binding,
            EvidenceReadSelection selection, Func<EvidenceReadPage, ImmutableArray<T>> select,
            MonotonicCut cut, InventoryReadPin expectedPin)
        {
            var issued = new List<EvidenceReadCursor>();
            var rows = ImmutableArray.CreateBuilder<T>();
            EvidenceReadCursor cursor = null;
            InventoryReadPin pin = expectedPin;
            var expected = expectedPin == null ? null : new InventoryReadExpectation(expectedPin, 0);
            var pageBudget = new SourceReadPageBudget(1, 1024 * 1024);
            var work = new SourceReadWorkBudget(65536);
            long next = 0, previousFrom = -1, pass = -1, offset = -1;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    EvidenceAnswer answer = read.ReadEvidence(new ReadEvidenceRequest(binding, expected, selection,
                        0, pageBudget, work, cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Status == EvidenceReadStatus.Scanning)
                    {
                        EvidenceReadProgress progress = answer.Progress;
                        if (progress == null || progress.Continuation == null || progress.CompletedPasses < 0
                            || progress.NextInputOffset < 0 || progress.CompletedPasses < pass
                            || progress.CompletedPasses == pass && progress.NextInputOffset <= offset)
                            throw new InvalidOperationException("selected read made no admitted progress");
                        pass = progress.CompletedPasses; offset = progress.NextInputOffset;
                        cursor = progress.Continuation; continue;
                    }
                    if (answer == null || answer.Status != EvidenceReadStatus.Ready || answer.Page == null)
                        throw new InvalidOperationException("selected ledger not established: " + (answer == null ? "no answer" : answer.Status + "/" + answer.Issue));
                    EvidenceReadPage page = answer.Page;
                    bool wrongPosition = selection.Kind == EvidenceReadKind.OpenCleanupPage
                        ? page.FromIndex < 0 || previousFrom < 0 && page.FromIndex != 0 || previousFrom >= 0 && page.FromIndex <= previousFrom
                        : page.FromIndex != next;
                    if (page.Selection == null || page.Selection.Kind != selection.Kind || page.Pin == null
                        || !ScriptedExecutionRead.SameBinding(page.Pin.Binding, binding)
                        || pin != null && !SamePin(pin, page.Pin)
                        || selection.Kind == EvidenceReadKind.ItemUsesPage && !SameItem(selection.Item, page.Selection.Item)
                        || wrongPosition)
                        throw new InvalidOperationException("selected ledger identity or ordinal changed");
                    pin = page.Pin; previousFrom = page.FromIndex;
                    ImmutableArray<T> selected = select(page);
                    if (selected.IsDefault)
                    {
                        if (rows.Count != 0 || page.End != SourcePageEnd.Complete || page.Continuation != null)
                            throw new InvalidOperationException("missing selected ledger carried rows or continuation");
                        return default(ImmutableArray<T>);
                    }
                    rows.AddRange(selected); next = checked(page.FromIndex + selected.Length);
                    if (page.End == SourcePageEnd.Complete)
                    {
                        if (page.Continuation != null) throw new InvalidOperationException("completed ledger retained a continuation");
                        return rows.ToImmutable();
                    }
                    if (page.End != SourcePageEnd.More || page.Continuation == null)
                        throw new InvalidOperationException("selected ledger did not continue");
                    cursor = page.Continuation;
                }
                throw new InvalidOperationException("finite selected ledger did not finish within256 calls");
            }
            catch (Exception error) { primary = error; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (EvidenceReadCursor token in issued)
                    try { read.ReleaseEvidenceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("ledger cursor release failed", errors); }
            }
        }

        internal static ImmutableArray<T> SourceRows<T>(IEvidenceRead read, SourceManifest source, SealedSourceList list,
            Func<SealedSourcePage, ImmutableArray<T>> select, MonotonicCut cut, EvidenceReference parent = null)
        {
            var issued = new List<SourceReadCursor>();
            var rows = ImmutableArray.CreateBuilder<T>();
            SourceReadCursor cursor = null;
            var pageBudget = new SourceReadPageBudget(1, 1024 * 1024);
            var work = new SourceReadWorkBudget(65536);
            long next = 0, pass = -1, offset = -1;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    ReadSourcePageRequest request = list == SealedSourceList.ItemUses
                        ? new ReadSourcePageRequest(source.Reference, parent, 0, pageBudget, work, cursor, cut)
                        : new ReadSourcePageRequest(source.Reference, list, 0, pageBudget, work, cursor, cut);
                    SourcePageAnswer answer = read.ReadSourcePage(request, CancellationToken.None);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Status == SourcePageStatus.Scanning)
                    {
                        SourceReadProgress progress = answer.Progress;
                        if (progress == null || progress.Continuation == null || progress.CompletedPasses < 0
                            || progress.NextInputOffset < 0 || progress.CompletedPasses < pass
                            || progress.CompletedPasses == pass && progress.NextInputOffset <= offset)
                            throw new InvalidOperationException("sealed ledger made no admitted progress");
                        pass = progress.CompletedPasses; offset = progress.NextInputOffset;
                        cursor = progress.Continuation; continue;
                    }
                    if (answer != null && answer.Status == SourcePageStatus.Missing && rows.Count == 0
                        && answer.Page == null && answer.Progress == null && answer.Issue == SourceReadIssue.None)
                        return default(ImmutableArray<T>);
                    if (answer == null || answer.Status != SourcePageStatus.Page || answer.Page == null)
                        throw new InvalidOperationException("sealed ledger not established: " + (answer == null ? "no answer" : answer.Status + "/" + answer.Issue));
                    SealedSourcePage page = answer.Page;
                    if (page.List != list || page.FromIndex != next || !SameSource(source.Reference, page.Source)
                        || list == SealedSourceList.ItemUses && !SameItem(parent, page.ParentItem))
                        throw new InvalidOperationException("sealed ledger identity or ordinal changed");
                    ImmutableArray<T> selected = select(page);
                    if (selected.IsDefault)
                        throw new InvalidOperationException("present sealed ledger omitted its selected arm");
                    rows.AddRange(selected); next = checked(next + selected.Length);
                    if (page.End == SourcePageEnd.Complete)
                    {
                        if (page.Continuation != null) throw new InvalidOperationException("completed sealed ledger retained a continuation");
                        return rows.ToImmutable();
                    }
                    if (page.End != SourcePageEnd.More || page.Continuation == null)
                        throw new InvalidOperationException("sealed ledger did not continue");
                    cursor = page.Continuation;
                }
                throw new InvalidOperationException("finite sealed ledger did not finish within256 calls");
            }
            catch (Exception error) { primary = error; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (SourceReadCursor token in issued)
                    try { read.ReleaseSourceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("sealed ledger cursor release failed", errors); }
            }
        }

        private static bool SamePin(InventoryReadPin a, InventoryReadPin b)
        { return ScriptedExecutionRead.SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision
            && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest; }
        private static bool SameSource(SealedSourceReference a, SealedSourceReference b)
        { return a != null && b != null && ScriptedExecutionRead.SameBinding(a.Binding, b.Binding)
            && a.InventoryRevision == b.InventoryRevision && a.ManifestDigest == b.ManifestDigest && a.ManifestEncoding == b.ManifestEncoding; }
        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        { return a != null && b != null && a.ExecutionId == b.ExecutionId && a.ItemId == b.ItemId
            && a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation && a.Length == b.Length && a.Sha256 == b.Sha256; }
    }
}
