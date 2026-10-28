// ◆ One case's source copy over a real publication store in its own scratch root, with a scripted sealed source:
//   five entries (two copied payloads, one not copied by design, one sealed Retired, one sealed Unavailable).
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class SourceCopy : IDisposable
    {
        internal static readonly byte[] PayloadA = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        internal static readonly byte[] PayloadE = { 70, 71, 72, 73, 74, 75, 76 };

        internal SourceCopy(bool withSeries)
        {
            Root = new PublicationRoot();
            Store = new ScriptedPublicationStore(new PublicationStore(Root.Path, Tail, Clock));
            Copy = new VerifiedSourceCopy(Evidence, Projection, Store);
            A = SealedSourceValues.Item("a", PayloadA);
            B = SealedSourceValues.Item("b", new byte[] { 1, 1 });
            C = SealedSourceValues.Item("c", new byte[] { 2 });
            D = SealedSourceValues.Item("d", new byte[] { 3 });
            E = SealedSourceValues.Item("e", PayloadE);
            Bytes[A.ItemId] = PayloadA;
            Bytes[E.ItemId] = PayloadE;
            Samples = SealedSourceValues.Samples(5);
            SampleSeriesReference series = withSeries ? new SampleSeriesReference(5, new string('5', 64), 31) : null;
            var entries = ImmutableArray.Create(
                Manifested(A, SealedPayload.Present, true), Manifested(B, SealedPayload.Present, false), Manifested(C, SealedPayload.Retired, true),
                Manifested(D, SealedPayload.Unavailable, true), Manifested(E, SealedPayload.Present, true));
            Manifest = new SourceManifest(SealedSourceValues.ExecutionId, SealedSourceValues.ManifestDigest, 40, entries, ImmutableArray<SealedJob>.Empty,
                ImmutableArray<TriggerFact>.Empty, null, series, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);
            Evidence.OnOpenSource = request => new SourceAnswer(SourceStatus.Opened, Manifest);
            Evidence.OnReadPayload = ServePayload;
            Evidence.OnReadSeries = ServeSeries;
            Projection.OnDerive = Derive;
        }

        internal PublicationRoot Root { get; }
        internal SteppingClock Clock { get; } = new SteppingClock();
        internal ScriptedExecutionWriteTail Tail { get; } = new ScriptedExecutionWriteTail();
        internal ScriptedEvidenceRead Evidence { get; } = new ScriptedEvidenceRead();
        internal ScriptedProjectionRules Projection { get; } = new ScriptedProjectionRules();
        internal ScriptedPublicationStore Store { get; }
        internal VerifiedSourceCopy Copy { get; }
        internal SourceManifest Manifest { get; }
        internal ImmutableArray<MachineSample> Samples { get; }
        internal EvidenceReference A { get; }
        internal EvidenceReference B { get; }
        internal EvidenceReference C { get; }
        internal EvidenceReference D { get; }
        internal EvidenceReference E { get; }

        // [Constraint] what the scripted source answers per item id; a case replaces an item's answer here.
        internal readonly Dictionary<string, byte[]> Bytes = new Dictionary<string, byte[]>();
        internal readonly Dictionary<string, Func<PayloadRequest, PayloadAnswer>> PayloadScripts = new Dictionary<string, Func<PayloadRequest, PayloadAnswer>>();
        internal Func<ReadSeriesRequest, SeriesAnswer> SeriesScript;
        internal int PayloadPage = 3;
        internal int SeriesPage = 2;

        internal ExecutionBinding Binding
        {
            get { return new ExecutionBinding(new StorageRoot("data"), SealedSourceValues.ExecutionId, "activation-1"); }
        }

        internal PublishRequest Request()
        {
            return new PublishRequest(new WriterGrant(Binding, "holder", 3, "fence", GrantPurpose.Recovery), SealedSourceValues.ManifestDigest, Cut());
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.Now, TimeSpan.FromMinutes(1));
        }

        internal ReadPublicationRequest ReadRequest()
        {
            return new ReadPublicationRequest(Binding, Cut());
        }

        // [Constraint] the foundation the scripted projection derives from a manifest: the rich fixture over that
        //   manifest's digest, series and entries.
        internal static ReviewFoundation Derive(SourceManifest manifest)
        {
            var index = new IndexEntry[manifest.Entries.Length];
            for (int i = 0; i < index.Length; i++) index[i] = SealedSourceValues.Entry(manifest.Entries[i].Item, manifest.Entries[i].Payload, manifest.Entries[i].ReviewCopy);
            return SealedSourceValues.Foundation(manifest.ManifestDigest, manifest.Series, ImmutableArray.Create(index));
        }

        private static ManifestEntry Manifested(EvidenceReference item, SealedPayload payload, bool reviewCopy)
        {
            IndexEntry entry = SealedSourceValues.Entry(item, payload, reviewCopy);
            return new ManifestEntry(item, entry.Producer, entry.Occurrence, entry.Uses, payload, reviewCopy);
        }

        private PayloadAnswer ServePayload(PayloadRequest request)
        {
            Func<PayloadRequest, PayloadAnswer> answer;
            if (PayloadScripts.TryGetValue(request.Item.ItemId, out answer)) return answer(request);
            byte[] bytes = Bytes[request.Item.ItemId];
            long count = Math.Min(Math.Min(request.MaxBytes, PayloadPage), bytes.Length - request.Offset);
            var page = new byte[count];
            Array.Copy(bytes, request.Offset, page, 0, count);
            return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(page), request.Item.Length, request.Item.Sha256, RetainedDataUnavailableReason.None);
        }

        private SeriesAnswer ServeSeries(ReadSeriesRequest request)
        {
            if (SeriesScript != null) return SeriesScript(request);
            if (!ReferenceEquals(request.Expected, Manifest.Series)) throw new InvalidOperationException("The series was not read with the sealed reference as Expected.");
            int count = (int)Math.Min(Math.Min(request.MaxItems, SeriesPage), Samples.Length - request.FromIndex);
            var page = new MachineSample[count];
            for (int i = 0; i < count; i++) page[i] = Samples[(int)request.FromIndex + i];
            return new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(page), Samples.Length, request.FromIndex + count == Samples.Length, RetainedDataUnavailableReason.None);
        }

        public void Dispose()
        {
            Root.Dispose();
        }
    }
}
