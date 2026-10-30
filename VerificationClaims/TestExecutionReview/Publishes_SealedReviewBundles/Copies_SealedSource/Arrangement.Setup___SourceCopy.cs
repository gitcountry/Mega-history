// ◆ One owned root and finite scripted source pages. Expected rows are case data; the real copier stages and reads.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class SourceCopy : IDisposable
    {
        internal static readonly byte[] PayloadA = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        internal static readonly byte[] PayloadE = { 70, 71, 72, 73, 74, 75, 76 };
        internal SourceCopy(bool withSeries = false, int? rootLength = null)
        {
            Root = new PublicationRoot(rootLength);
            try
            {
                A = SealedSourceValues.Item("a", PayloadA); E = SealedSourceValues.Item("e", PayloadE);
                B = SealedSourceValues.Item("b", new byte[] { 1, 1 }); C = SealedSourceValues.Item("c", new byte[] { 2 }); D = SealedSourceValues.Item("d", new byte[] { 3 });
                Bytes[A.ItemId] = PayloadA; Bytes[E.ItemId] = PayloadE;
                Samples = SealedSourceValues.Samples(5);
                var series = withSeries ? new SampleSeriesReference(5, new string('5', 64), 31) : null;
                Index = ImmutableArray.Create(SealedSourceValues.Entry(A, SealedPayload.Present, true), SealedSourceValues.Entry(B, SealedPayload.Present, false),
                    SealedSourceValues.Entry(C, SealedPayload.Retired, true), SealedSourceValues.Entry(D, SealedPayload.Unavailable, true), SealedSourceValues.Entry(E, SealedPayload.Present, true));
                Expected = SealedSourceValues.Foundation(SealedSourceValues.ManifestDigest, series, Index);
                Commands = ImmutableArray.Create(Expected.Timeline[0].Command);
                Lifecycle = ImmutableArray.Create(Expected.Timeline[1].Lifecycle, Expected.Timeline[2].Lifecycle);
                Jobs = Expected.Jobs; Triggers = Expected.Triggers; Gaps = ImmutableArray.Create(Expected.Gaps[0]);
                Manifest = new SourceManifest(new SealedSourceReference(Binding, SealedSourceValues.ManifestDigest, 40, 6),
                    new SealedSourceCounts(1, 2, 5, Jobs.Length, Triggers.Length, Gaps.Length), Expected.Spine.Policy, series, Expected.Spine.Completeness,
                    new SealedExecution(new LegacySealedExecutionHeader(22, Expected.Spine.ExternalReferences, Expected.Spine.Terminal)));
                Projection.OnSpine = source => new ExecutionSpine(source.Reference.Binding.ExecutionId, source.Execution.Legacy.ExternalReferences,
                    source.Execution.Legacy.Terminal, source.Series, source.Policy, source.Completeness);
                Projection.OnContent = terminal => Expected.Content;
                Projection.OnPolicy = policy => "Policy Invalid reason=OldFormat";
                Projection.OnGap = gap => "Gap ProducerLost source=FailureVideo requirement=Required from=fixture to=fixture";
                Projection.OnCompare = (first, second) => Rank(first).CompareTo(Rank(second));
                Projection.OnOrder = keys => ImmutableArray.Create(Enumerable.Range(0, keys.Length).OrderBy(at => Rank(keys[at])).ToArray());
                RealStore = NewStore(Root.Path); Store = new ScriptedPublicationStore(RealStore); Copy = NewCopy(Store);
                Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, Manifest, null, SourceReadIssue.None);
                Evidence.OnReadSourcePage = ServePage; Evidence.OnReadPayload = ServePayload; Evidence.OnReadSeries = ServeSeries;
                Evidence.OnReleaseSourceRead = cursor => { if (cursor != null) _sourceCourses.Remove(cursor.Token); };
            }
            catch (Exception primary)
            {
                try { Root.Dispose(); }
                catch (Exception cleanup)
                { throw new AggregateException("source copy construction and owned root cleanup failed", primary, cleanup); }
                throw;
            }
        }
        internal PublicationRoot Root { get; }
        internal SteppingClock Clock { get; } = new SteppingClock();
        internal ScriptedExecutionWriteTail Tail { get; } = new ScriptedExecutionWriteTail();
        internal ScriptedEvidenceRead Evidence { get; } = new ScriptedEvidenceRead();
        internal ScriptedProjectionRules Projection { get; } = new ScriptedProjectionRules();
        internal PublicationStore RealStore { get; }
        internal ScriptedPublicationStore Store { get; }
        internal VerifiedSourceCopy Copy { get; }
        internal SourceManifest Manifest;
        internal ReviewRows Expected;
        internal ImmutableArray<CommandFact> Commands;
        internal ImmutableArray<LifecycleFact> Lifecycle;
        internal ImmutableArray<IndexEntry> Index;
        internal ImmutableArray<SealedJob> Jobs;
        internal ImmutableArray<TriggerFact> Triggers;
        internal ImmutableArray<EvidenceGap> Gaps;
        internal ImmutableArray<MachineSample> Samples;
        internal ImmutableArray<ItemUse> ItemUses = Uses();
        internal EvidenceReference A { get; }
        internal EvidenceReference B { get; }
        internal EvidenceReference C { get; }
        internal EvidenceReference D { get; }
        internal EvidenceReference E { get; }
        internal readonly Dictionary<string, byte[]> Bytes = new Dictionary<string, byte[]>();
        internal readonly Dictionary<string, Func<PayloadRequest, PayloadAnswer>> PayloadScripts = new Dictionary<string, Func<PayloadRequest, PayloadAnswer>>();
        internal Func<ReadSeriesRequest, SeriesAnswer> SeriesScript;
        internal int PayloadPage = 3;
        internal int SeriesPage = 2;
        private sealed class SourceCourse
        {
            internal SourceCourse(ReadSourcePageRequest query, long next) { Query = query; Next = next; }
            internal readonly ReadSourcePageRequest Query;
            internal long Next;
        }
        private readonly string _sourceOwner = Guid.NewGuid().ToString("N");
        private readonly Dictionary<string, SourceCourse> _sourceCourses = new Dictionary<string, SourceCourse>();
        private int _sourceCourseId;
        internal int SourceCoursesHeld { get { return _sourceCourses.Count; } }
        internal readonly List<ReadSourcePageRequest> ForeignSourceQueries = new List<ReadSourcePageRequest>();
        internal ExecutionBinding Selector = new ExecutionBinding(new StorageRoot("data"), SealedSourceValues.ExecutionId, "activation-1");
        internal ExecutionBinding Binding { get { return Selector; } }
        internal MonotonicCut Cut() { return new MonotonicCut(Clock.Now, TimeSpan.FromMinutes(1)); }
        internal PublishRequest Request() { return new PublishRequest(new WriterGrant(Binding, "holder", 3, "fence", GrantPurpose.Recovery), Manifest.Reference.ManifestDigest, Cut()); }
        internal ReadPublicationRequest ReadRequest(PublicationReadCursor cursor = null, long work = 8 * 1024 * 1024)
        { return new ReadPublicationRequest(Binding, new PublicationReadWorkBudget(work), cursor, Cut()); }
        internal PublicationStore NewStore(string root, long resident = 16 * 1024 * 1024, int active = 1)
        { return new PublicationStore(root, Tail, Clock, Projection, ReadLimits(), active, resident, resident * active); }
        internal static PublicationReadAdmissionLimits ReadLimits()
        { return new PublicationReadAdmissionLimits(4, 16 * 1024 * 1024, 64 * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)); }
        internal VerifiedSourceCopy NewCopy(IPublicationStore store, long sourceBytes = 1024 * 1024, int rows = 2)
        { return new VerifiedSourceCopy(Evidence, Projection, store, new SourceReadPageBudget(2, 81920), new SourceReadWorkBudget(8 * 1024 * 1024), sourceBytes, rows); }
        internal PublicationAnswer Read()
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    PublicationAnswer answer = RealStore.ReadPublication(new ReadPublicationRequest(Binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Qualification failed to finish.");
            }
            finally { RealStore.ReleasePublicationRead(cursor); }
        }
        internal FoundationAnswer Header()
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    FoundationAnswer answer = RealStore.ReadFoundation(new ReadPublicationRequest(Binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Header qualification failed to finish.");
            }
            finally { RealStore.ReleasePublicationRead(cursor); }
        }
        internal PublicationPageAnswer Page(PublicationRef publication, PublishedReviewList list, long from = 0, EvidenceReference parent = null, int items = 8, long bytes = 1024 * 1024)
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    var budget = new PublicationReadPageBudget(items, bytes); var work = new PublicationReadWorkBudget(8 * 1024 * 1024);
                    var request = parent == null ? new ReadPublicationPageRequest(Binding, publication, list, from, budget, work, cursor, cut)
                        : new ReadPublicationPageRequest(Binding, publication, parent, from, budget, work, cursor, cut);
                    PublicationPageAnswer answer = RealStore.ReadPublicationPage(request, CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? answer?.Page?.Continuation ?? cursor;
                    if (answer.Status != PublicationPageStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Page qualification failed to finish.");
            }
            finally { RealStore.ReleasePublicationRead(cursor); }
        }
        private static int Rank(TimelineOrderKey key)
        {
            if (key.Kind == TimelineEntryKind.Command && key.Revision == 17 && key.SourceOrdinal == 0) return 0;
            if (key.Kind == TimelineEntryKind.Lifecycle && key.Revision == 20 && key.SourceOrdinal == 0) return 1;
            if (key.Kind == TimelineEntryKind.Lifecycle && key.Revision == 21 && key.SourceOrdinal == 1) return 2;
            throw new InvalidOperationException("The case did not arrange this ordering key.");
        }
        private SourcePageAnswer ServePage(ReadSourcePageRequest request)
        {
            // [Constraint] like the declared producer, a course binds the original query start. The token advances
            //   the returned page ordinal; changing request.FromIndex with that same token is Refused(Foreign).
            SourceCourse course = null;
            long from = request.FromIndex;
            if (request.Continuation != null)
            {
                if (!_sourceCourses.TryGetValue(request.Continuation.Token, out course))
                    return new SourcePageAnswer(SourcePageStatus.StaleContinuation, null, null, SourceReadIssue.None);
                if (!SameQuery(course.Query, request))
                {
                    ForeignSourceQueries.Add(request);
                    return new SourcePageAnswer(SourcePageStatus.Refused, null, null, SourceReadIssue.Foreign);
                }
                from = course.Next;
            }
            int length;
            switch (request.List)
            {
                case SealedSourceList.Commands: length = Commands.Length; break;
                case SealedSourceList.Lifecycle: length = Lifecycle.Length; break;
                case SealedSourceList.Entries: length = Index.Length; break;
                case SealedSourceList.Jobs: length = Jobs.Length; break;
                case SealedSourceList.Triggers: length = Triggers.Length; break;
                case SealedSourceList.Gaps: length = Gaps.Length; break;
                case SealedSourceList.ItemUses: length = ItemUses.Length; break;
                default: throw new InvalidOperationException("Unexpected source list.");
            }
            int count = (int)Math.Min(request.PageBudget.MaxItems, Math.Max(0, length - from));
            long nextFrom = checked(from + count);
            SourcePageEnd end = nextFrom < length ? SourcePageEnd.More : SourcePageEnd.Complete;
            SourceReadCursor next = null;
            if (end == SourcePageEnd.More)
            {
                if (course == null)
                {
                    next = new SourceReadCursor(_sourceOwner + "-" + (++_sourceCourseId));
                    _sourceCourses.Add(next.Token, new SourceCourse(request, nextFrom));
                }
                else { course.Next = nextFrom; next = request.Continuation; }
            }
            else if (request.Continuation != null) _sourceCourses.Remove(request.Continuation.Token);
            SealedSourcePage page;
            switch (request.List)
            {
                case SealedSourceList.Commands: page = new SealedSourcePage(Manifest.Reference, from, Range(Commands, (int)from, count), end, next); break;
                case SealedSourceList.Lifecycle: page = new SealedSourcePage(Manifest.Reference, from, Range(Lifecycle, (int)from, count), end, next); break;
                case SealedSourceList.Entries:
                    var entries = Index.Select(x => new ManifestEntry(x.Item, x.Producer, x.Occurrence, x.UseSummary, x.Payload, x.ReviewCopy)).ToImmutableArray();
                    page = new SealedSourcePage(Manifest.Reference, from, Range(entries, (int)from, count), end, next); break;
                case SealedSourceList.Jobs: page = new SealedSourcePage(Manifest.Reference, from, Range(Jobs, (int)from, count), end, next); break;
                case SealedSourceList.Triggers: page = new SealedSourcePage(Manifest.Reference, from, Range(Triggers, (int)from, count), end, next); break;
                case SealedSourceList.Gaps: page = new SealedSourcePage(Manifest.Reference, from, Range(Gaps, (int)from, count), end, next); break;
                case SealedSourceList.ItemUses:
                    page = new SealedSourcePage(Manifest.Reference, request.ParentItem, from, Range(ItemUses, (int)from, count), end, next); break;
                default: throw new InvalidOperationException("Unexpected source list.");
            }
            return new SourcePageAnswer(SourcePageStatus.Page, page, null, SourceReadIssue.None);
        }
        private static bool SameQuery(ReadSourcePageRequest a, ReadSourcePageRequest b)
        {
            return a.FromIndex == b.FromIndex && a.List == b.List && SameSource(a.Source, b.Source) &&
                SameItem(a.ParentItem, b.ParentItem) && a.PageBudget.MaxItems == b.PageBudget.MaxItems &&
                a.PageBudget.MaxPayloadBytes == b.PageBudget.MaxPayloadBytes;
        }
        private static bool SameSource(SealedSourceReference a, SealedSourceReference b)
        {
            return a != null && b != null && a.Binding != null && b.Binding != null &&
                a.Binding.Root.Identity == b.Binding.Root.Identity && AsciiId(a.Binding.ExecutionId, b.Binding.ExecutionId) &&
                a.Binding.ActivationId == b.Binding.ActivationId && a.ManifestDigest == b.ManifestDigest &&
                a.InventoryRevision == b.InventoryRevision && a.ManifestEncoding == b.ManifestEncoding;
        }
        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        {
            return a == null || b == null ? a == b : AsciiId(a.ExecutionId, b.ExecutionId) && a.ItemId == b.ItemId &&
                a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation && a.Length == b.Length && a.Sha256 == b.Sha256;
        }
        private static bool AsciiId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int at = 0; at < a.Length; at++)
            {
                char x = a[at], y = b[at];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }
        internal static ImmutableArray<ItemUse> Uses()
        { return ImmutableArray.Create(new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, new CommandReference(SealedSourceValues.ExecutionId, "admission-1", 4), "window-1", TriggerClass.ContinuationThreshold), new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Optional, null, null, null), null); }
        private static ImmutableArray<T> Range<T>(ImmutableArray<T> values, int from, int count)
        { var page = new T[count]; for (int at = 0; at < count; at++) page[at] = values[from + at]; return ImmutableArray.Create(page); }
        private PayloadAnswer ServePayload(PayloadRequest request)
        {
            Func<PayloadRequest, PayloadAnswer> script;
            if (PayloadScripts.TryGetValue(request.Item.ItemId, out script)) return script(request);
            byte[] bytes = Bytes[request.Item.ItemId]; int count = (int)Math.Min(Math.Min(request.MaxBytes, PayloadPage), bytes.Length - request.Offset);
            return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(bytes, (int)request.Offset, count), request.Item.Length, request.Item.Sha256, RetainedDataUnavailableReason.None);
        }
        private SeriesAnswer ServeSeries(ReadSeriesRequest request)
        {
            if (SeriesScript != null) return SeriesScript(request);
            if (!ReferenceEquals(request.Expected, Manifest.Series)) throw new InvalidOperationException("The sealed expected series reference was lost.");
            int count = (int)Math.Min(Math.Min(request.MaxItems, SeriesPage), Samples.Length - request.FromIndex);
            return new SeriesAnswer(SeriesReadStatus.Read, Range(Samples, (int)request.FromIndex, count), Samples.Length, request.FromIndex + count == Samples.Length, RetainedDataUnavailableReason.None);
        }
        public void Dispose() { Root.Dispose(); }
    }
}
