// ◆ Bounded read conversations for these closed Cooperation fixtures; streams offered pages without a snapshot.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Request budgets/cut stay unchanged. ER/EI/source retain their original FromIndex; publication
    //   Timeline pages advance the requested ordinal only after More, as that port requires. Tokens are
    //   captured before inspecting answers/calling observers and all are released independently. A non-Ready answer
    //   is returned as itself, never converted to empty data; callers use observations only after complete success.
    //   The finite call watchdog is fixture containment, not a product row limit or an extension of the original cut.
    internal static class BoundedCooperationReads
    {
        internal static ReadExecutionResult History(IExecutionRead reader, ReadExecutionRequest request,
            Action<ExecutionReadPage> observe)
        {
            var issued = new List<ExecutionReadCursor>();
            ExecutionReadCursor cursor = request.Continuation;
            ExecutionHistoryPin pin = request.Expectation == null ? null : request.Expectation.ExactPin;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    ReadExecutionResult answer = reader.ReadExecution(new ReadExecutionRequest(request.Binding,
                        request.Expectation, request.Selection, request.PageBudget, request.WorkBudget, cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Commands != null && answer.Page.Commands.Continuation != null) issued.Add(answer.Page.Commands.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Lifecycle != null && answer.Page.Lifecycle.Continuation != null) issued.Add(answer.Page.Lifecycle.Continuation);
                    Require(answer != null, "history read returned null");
                    if (answer.Status == ReadExecutionStatus.Scanning)
                    {
                        Require(answer.Page == null && answer.Progress != null && answer.Progress.Continuation != null, "history Scanning lost its cursor or carried facts");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer.Status != ReadExecutionStatus.Ready) return answer;
                    ExecutionReadPage page = answer.Page;
                    Require(page != null && page.Pin != null && SameBinding(page.Pin.Binding, request.Binding)
                        && page.Selection != null && page.Selection.Kind == request.Selection.Kind, "history page lost its binding/selection");
                    if (pin == null) pin = page.Pin;
                    Require(Same(pin, page.Pin), "history traversal changed its exact pin");
                    ExecutionPageEnd end;
                    if (page.Summary != null) { end = ExecutionPageEnd.Complete; cursor = null; }
                    else if (page.Commands != null) { end = page.Commands.End; cursor = page.Commands.Continuation; }
                    else { Require(page.Lifecycle != null, "history selected arm absent"); end = page.Lifecycle.End; cursor = page.Lifecycle.Continuation; }
                    observe(page);
                    if (end == ExecutionPageEnd.Complete) { Require(cursor == null, "complete history page retained a cursor"); return answer; }
                    Require(end == ExecutionPageEnd.More && cursor != null, "more history page lost its cursor");
                }
                throw new InvalidOperationException("bounded history conversation exceeded its fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleaseRead, primary); }
        }

        internal static EvidenceAnswer Evidence(IEvidenceRead reader, ReadEvidenceRequest request,
            Action<EvidenceReadPage> observe)
        {
            var issued = new List<EvidenceReadCursor>();
            EvidenceReadCursor cursor = request.Continuation;
            InventoryReadPin pin = request.Expected == null ? null : request.Expected.ExactPin;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    EvidenceAnswer answer = reader.ReadEvidence(new ReadEvidenceRequest(request.Binding, request.Expected,
                        request.Selection, request.FromIndex, request.PageBudget, request.WorkBudget, cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    Require(answer != null, "inventory read returned null");
                    if (answer.Status == EvidenceReadStatus.Scanning)
                    {
                        Require(answer.Page == null && answer.Progress != null && answer.Progress.Continuation != null, "inventory Scanning lost its cursor or carried facts");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer.Status != EvidenceReadStatus.Ready) return answer;
                    EvidenceReadPage page = answer.Page;
                    Require(page != null && page.Pin != null && SameBinding(page.Pin.Binding, request.Binding)
                        && SameSelection(page.Selection, request.Selection), "inventory page lost its binding/selection");
                    if (pin == null) pin = page.Pin;
                    Require(Same(pin, page.Pin), "inventory traversal changed its exact pin");
                    observe(page);
                    cursor = page.Continuation;
                    if (page.End == SourcePageEnd.Complete) { Require(cursor == null, "complete inventory page retained a cursor"); return answer; }
                    Require(page.End == SourcePageEnd.More && cursor != null, "more inventory page lost its cursor");
                }
                throw new InvalidOperationException("bounded inventory conversation exceeded its fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleaseEvidenceRead, primary); }
        }

        internal static SourceAnswer Open(IEvidenceRead reader, OpenSourceRequest request)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = request.Continuation;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    SourceAnswer answer = reader.OpenSource(new OpenSourceRequest(request.Binding, request.ManifestDigest,
                        request.WorkBudget, cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    Require(answer != null, "source open returned null");
                    if (answer.Status != SourceStatus.Scanning) return answer;
                    Require(answer.Manifest == null && answer.Progress != null && answer.Progress.Continuation != null, "source Scanning lost its cursor or carried a manifest");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("bounded source opening exceeded its fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleaseSourceRead, primary); }
        }

        internal static SourcePageAnswer Source(IEvidenceRead reader, ReadSourcePageRequest request,
            Action<SealedSourcePage> observe)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = request.Continuation;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    var current = new ReadSourcePageRequest(request.Source, request.List, request.FromIndex,
                        request.PageBudget, request.WorkBudget, cursor, request.Cut);
                    SourcePageAnswer answer = reader.ReadSourcePage(current, CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    Require(answer != null, "source page returned null");
                    if (answer.Status == SourcePageStatus.Scanning)
                    {
                        Require(answer.Page == null && answer.Progress != null && answer.Progress.Continuation != null, "source-page Scanning lost its cursor or carried facts");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer.Status != SourcePageStatus.Page) return answer;
                    SealedSourcePage page = answer.Page;
                    Require(page != null && page.Source != null && SameBinding(page.Source.Binding, request.Source.Binding)
                        && page.Source.ManifestDigest == request.Source.ManifestDigest
                        && page.Source.InventoryRevision == request.Source.InventoryRevision
                        && page.Source.ManifestEncoding == request.Source.ManifestEncoding && page.List == request.List,
                        "source page changed its qualified source/list");
                    observe(page);
                    cursor = page.Continuation;
                    if (page.End == SourcePageEnd.Complete) { Require(cursor == null, "complete source page retained a cursor"); return answer; }
                    Require(page.End == SourcePageEnd.More && cursor != null, "more source page lost its cursor");
                }
                throw new InvalidOperationException("bounded source pages exceeded the fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleaseSourceRead, primary); }
        }

        internal static bool Same(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return a != null && b != null && SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest; }
        internal static bool Same(InventoryReadPin a, InventoryReadPin b)
        { return a != null && b != null && SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest; }

        internal static PublicationAnswer Publication(IPublicationRead reader, ReadPublicationRequest request)
        {
            var issued = new List<PublicationReadCursor>();
            PublicationReadCursor cursor = request.Continuation;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    PublicationAnswer answer = reader.ReadPublication(new ReadPublicationRequest(request.Binding,
                        request.WorkBudget, cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    Require(answer != null, "publication header returned null");
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                    Require(answer.Publication == null && answer.Failure == null && answer.Progress != null && answer.Progress.Continuation != null,
                        "publication Scanning lost its cursor or carried usable facts");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("publication header exceeded the fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleasePublicationRead, primary); }
        }

        internal static FoundationAnswer Foundation(IPublicationRead reader, ReadPublicationRequest request)
        {
            var issued = new List<PublicationReadCursor>();
            PublicationReadCursor cursor = request.Continuation;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    FoundationAnswer answer = reader.ReadFoundation(new ReadPublicationRequest(request.Binding,
                        request.WorkBudget, cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    Require(answer != null, "foundation header returned null");
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                    Require(answer.Header == null && answer.Progress != null && answer.Progress.Continuation != null,
                        "foundation Scanning lost its cursor or carried a header");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("foundation header exceeded the fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleasePublicationRead, primary); }
        }

        internal static PublicationPageAnswer PublicationTimeline(IPublicationRead reader, ReadPublicationPageRequest request,
            Action<PublicationPage> observe)
        {
            Require(request.List == PublishedReviewList.Timeline, "this fixture course reads only Timeline rows");
            var issued = new List<PublicationReadCursor>();
            PublicationReadCursor cursor = request.Continuation;
            long from = request.FromIndex;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 512; call++)
                {
                    PublicationPageAnswer answer = reader.ReadPublicationPage(new ReadPublicationPageRequest(request.Binding,
                        request.Publication, PublishedReviewList.Timeline, from, request.PageBudget, request.WorkBudget,
                        cursor, request.Cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    Require(answer != null, "publication Timeline returned null");
                    if (answer.Status == PublicationPageStatus.Scanning)
                    {
                        Require(answer.Page == null && answer.Progress != null && answer.Progress.Continuation != null,
                            "publication Timeline Scanning lost its cursor or carried rows");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer.Status != PublicationPageStatus.Page) return answer;
                    PublicationPage page = answer.Page;
                    Require(page != null && page.List == PublishedReviewList.Timeline && Same(page.Publication, request.Publication)
                        && page.FromIndex == from && !page.Timeline.IsDefault, "publication Timeline changed its source/ordinal or omitted knowledge");
                    observe(page);
                    cursor = page.Continuation;
                    if (page.End == PublicationPageEnd.Complete) { Require(cursor == null, "complete publication Timeline retained a cursor"); return answer; }
                    Require(page.End == PublicationPageEnd.More && cursor != null && page.Timeline.Length > 0, "more publication Timeline supplied no progress");
                    from = checked(from + page.Timeline.Length);
                }
                throw new InvalidOperationException("publication Timeline exceeded the fixture watchdog");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally { Release(issued, reader.ReleasePublicationRead, primary); }
        }
        private static bool Same(PublicationRef a, PublicationRef b)
        {
            return a != null && b != null && a.ExecutionId == b.ExecutionId && a.NamespaceName == b.NamespaceName
                && a.ManifestDigest == b.ManifestDigest && a.FileCount == b.FileCount && a.BundleEncoding == b.BundleEncoding
                && a.FoundationFile != null && b.FoundationFile != null && a.FoundationFile.RelativePath == b.FoundationFile.RelativePath
                && a.FoundationFile.Length == b.FoundationFile.Length && a.FoundationFile.Sha256 == b.FoundationFile.Sha256;
        }
        private static bool SameSelection(EvidenceReadSelection a, EvidenceReadSelection b)
        {
            if (a == null || b == null || a.Kind != b.Kind) return false;
            bool job = a.Job == null || b.Job == null ? a.Job == null && b.Job == null
                : a.Job.ExecutionId == b.Job.ExecutionId && a.Job.JobId == b.Job.JobId
                    && a.Job.TriggerId == b.Job.TriggerId && a.Job.AcceptedRevision == b.Job.AcceptedRevision;
            bool item = a.Item == null || b.Item == null ? a.Item == null && b.Item == null
                : a.Item.ExecutionId == b.Item.ExecutionId && a.Item.ItemId == b.Item.ItemId
                    && a.Item.InventoryRevision == b.Item.InventoryRevision && a.Item.Generation == b.Item.Generation
                    && a.Item.Length == b.Item.Length && a.Item.Sha256 == b.Item.Sha256;
            return job && item;
        }
        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        { return a != null && b != null && a.Root != null && b.Root != null && a.Root.Identity == b.Root.Identity && a.ExecutionId == b.ExecutionId && a.ActivationId == b.ActivationId; }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Release<T>(IEnumerable<T> issued, Action<T> release, Exception primary)
        {
            var failures = new List<Exception>();
            foreach (T token in issued) try { release(token); } catch (Exception failure) { failures.Add(failure); }
            if (failures.Count == 0) return;
            if (primary != null) failures.Insert(0, primary);
            throw new AggregateException("bounded read primary/independent cursor cleanup failures", failures);
        }
    }
}
