// ◆ Small declared source and tail scripts for the real SRB Box; no EI/ER/native-authority join is claimed.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    internal sealed class BoxSource : IEvidenceRead
    {
        // [Constraint] this finite fixture's returned graphs, not a numerical bound on the real inventory producer.
        internal const long ReturnedDecodedCeiling = 1024 * 1024;
        private readonly TimeProvider _time;
        internal BoxSource(TimeProvider time)
        {
            _time = time;
            Binding = new ExecutionBinding(new StorageRoot("box-declared-source"), "exec-box", "activation");
            Item = new EvidenceReference(Binding.ExecutionId, "item-雪\uD800", 2, "generation", 1,
                "684888c0ebb17f374298b65ee2807526c066094c701bcc7ebbe1c1095f494fc1");
            var policy = new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);
            Manifest = new SourceManifest(new SealedSourceReference(Binding, "original-seal", 20, 6),
                new SealedSourceCounts(1, 1, 1, 0, 0, 0), policy, null, Completeness.Complete,
                new SealedExecution(new LegacySealedExecutionHeader(9, new ExternalReferences("run-雪\uD800", null, ""),
                    new TerminalSnapshot("terminal", TerminalOutcome.Failed, 1, 9, null, new TerminalBasis(BasisKind.Lifecycle, "end")))));
            var meaning = new ProtectedCommandMeaning("authored-雪\uD800", 3, CommandIntent.VerifyProperty, "verify", "#target", null, null,
                "input", WaitIntent.NotAWait, "", ImmutableArray.Create("雪\uD800", null, ""), null, TimeSpan.FromSeconds(1), "settings", null);
            Command = new CommandFact(new CommandAdmission(new CommandReference(Binding.ExecutionId, "command", 1), meaning,
                EffectiveClassification.Blocking, null, 5), CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Stop, 0, 8);
            Lifecycle = new LifecycleFact("end", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                new ParticipantIdentity(7002, new DateTimeOffset(2026, 10, 29, 1, 2, 3, TimeSpan.FromMinutes(330)), "BrowserMember"),
                null, null, null, null, OwnClosureScope.None, null, null, null, 2);
        }
        internal ExecutionBinding Binding { get; }
        internal SourceManifest Manifest { get; }
        internal EvidenceReference Item { get; }
        internal CommandFact Command { get; }
        internal LifecycleFact Lifecycle { get; }
        internal bool MissingCommands;
        internal bool FailIfRead;
        internal int Calls;
        internal int PayloadCalls;
        internal int UnqualifiedOpens;

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        {
            Count();
            if (request == null || request.WorkBudget == null || request.WorkBudget.MaxInputBytes < 1)
                return new SourceAnswer(SourceStatus.Refused, null, null, SourceReadIssue.Invalid);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return new SourceAnswer(end == CutEnd.Expired ? SourceStatus.Expired : SourceStatus.Cancelled, null, null, SourceReadIssue.None);
            if (request.Continuation != null) return new SourceAnswer(SourceStatus.StaleContinuation, null, null, SourceReadIssue.None);
            if (request.ManifestDigest != Manifest.Reference.ManifestDigest || !Same(request.Binding, Binding))
                return new SourceAnswer(SourceStatus.Refused, null, null, SourceReadIssue.Foreign);
            if (MissingCommands)
            {
                UnqualifiedOpens++;
                return new SourceAnswer(SourceStatus.Unavailable, null, null, SourceReadIssue.ExpectedDataMissing);
            }
            return new SourceAnswer(SourceStatus.Opened, Manifest, null, SourceReadIssue.None);
        }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation)
        {
            Count();
            if (request == null || request.WorkBudget == null || request.WorkBudget.MaxInputBytes < 1 || request.FromIndex < 0)
                return new SourcePageAnswer(SourcePageStatus.Refused, null, null, SourceReadIssue.Invalid);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return new SourcePageAnswer(end == CutEnd.Expired ? SourcePageStatus.Expired : SourcePageStatus.Cancelled, null, null, SourceReadIssue.None);
            if (request.Continuation != null) return new SourcePageAnswer(SourcePageStatus.StaleContinuation, null, null, SourceReadIssue.None);
            if (request.Source == null || !Same(request.Source.Binding, Binding) || request.Source.ManifestDigest != Manifest.Reference.ManifestDigest
                || request.Source.InventoryRevision != Manifest.Reference.InventoryRevision || request.Source.ManifestEncoding != Manifest.Reference.ManifestEncoding
                || request.PageBudget == null || request.PageBudget.MaxItems < 1 || request.PageBudget.MaxPayloadBytes < 1)
                return new SourcePageAnswer(SourcePageStatus.Refused, null, null, SourceReadIssue.Invalid);
            if (MissingCommands) throw new InvalidOperationException("The unqualified Box source must not be paged.");
            long from = request.FromIndex; bool first = from == 0;
            SealedSourcePage page;
            switch (request.List)
            {
                case SealedSourceList.Commands:
                    page = new SealedSourcePage(Manifest.Reference, from, first ? ImmutableArray.Create(Command) : ImmutableArray<CommandFact>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.Lifecycle:
                    page = new SealedSourcePage(Manifest.Reference, from, first ? ImmutableArray.Create(Lifecycle) : ImmutableArray<LifecycleFact>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.Entries:
                    page = new SealedSourcePage(Manifest.Reference, from, first ? ImmutableArray.Create(new ManifestEntry(Item, null, null, null, SealedPayload.Present, true)) : ImmutableArray<ManifestEntry>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.Jobs: page = new SealedSourcePage(Manifest.Reference, from, ImmutableArray<SealedJob>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.Triggers: page = new SealedSourcePage(Manifest.Reference, from, ImmutableArray<TriggerFact>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.Gaps: page = new SealedSourcePage(Manifest.Reference, from, ImmutableArray<EvidenceGap>.Empty, SourcePageEnd.Complete, null); break;
                case SealedSourceList.ItemUses:
                    if (!SameItem(request.ParentItem, Item))
                        return new SourcePageAnswer(SourcePageStatus.Refused, null, null, SourceReadIssue.Foreign);
                    page = new SealedSourcePage(Manifest.Reference, Item, from, ImmutableArray<ItemUse>.Empty, SourcePageEnd.Complete, null); break;
                default: throw new InvalidOperationException("The Box source did not arrange this list.");
            }
            return new SourcePageAnswer(SourcePageStatus.Page, page, null, SourceReadIssue.None);
        }
        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        { Count(); throw new InvalidOperationException("This Box must not reread live inventory."); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { Count(); throw new InvalidOperationException("The declared source has no series."); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            Count(); PayloadCalls++;
            if (request == null || request.Offset < 0 || request.Offset > Item.Length || request.MaxBytes < 1)
                return new PayloadAnswer(PayloadStatus.Refused, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return new PayloadAnswer(end == CutEnd.Expired ? PayloadStatus.Expired : PayloadStatus.Cancelled,
                default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
            if (!Same(request.Binding, Binding) || !SameItem(request.Item, Item))
                return new PayloadAnswer(PayloadStatus.Refused, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
            return new PayloadAnswer(PayloadStatus.Bytes, request.Offset == 0 ? ImmutableArray.Create((byte)42) : ImmutableArray<byte>.Empty,
                Item.Length, Item.Sha256, RetainedDataUnavailableReason.None);
        }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { }
        public void ReleaseSourceRead(SourceReadCursor cursor) { }
        private void Count()
        { Calls++; if (FailIfRead) throw new InvalidOperationException("The source is gone; portable reads may not reach it."); }
        private static bool SameItem(EvidenceReference first, EvidenceReference second)
        { return first != null && second != null && first.ItemId == second.ItemId && first.InventoryRevision == second.InventoryRevision
            && first.Generation == second.Generation && first.Length == second.Length && first.Sha256 == second.Sha256
            && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase); }
        private static bool Same(ExecutionBinding first, ExecutionBinding second)
        { return first != null && second != null && first.Root != null && second.Root != null
            && string.Equals(first.Root.Identity, second.Root.Identity, StringComparison.Ordinal)
            && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(first.ActivationId, second.ActivationId, StringComparison.Ordinal); }
    }

    internal sealed class BoxPublicationTail : IExecutionWriteTail, IDisposable
    {
        private readonly ExecutionBinding _binding;
        private readonly List<Tail> _tails = new List<Tail>();
        internal BoxPublicationTail(ExecutionBinding binding) { _binding = binding; }
        internal int Begun;
        internal int Open;
        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            Begun++; tail = null; WriterGrant grant = request == null ? null : request.Grant;
            if (grant == null || grant.Binding == null || grant.Binding.Root == null
                || !string.Equals(grant.Binding.Root.Identity, _binding.Root.Identity, StringComparison.Ordinal)
                || !string.Equals(grant.Binding.ExecutionId, _binding.ExecutionId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(grant.Binding.ActivationId, _binding.ActivationId, StringComparison.Ordinal)
                || grant.Holder != "box-holder" || grant.Epoch != 1 || grant.Fence != "box-fence" || grant.Purpose != GrantPurpose.Recovery)
                return BeginTailStatus.Stale;
            var admitted = new Tail(this); _tails.Add(admitted); Open++; tail = admitted; return BeginTailStatus.Admitted;
        }
        public void Dispose()
        { foreach (Tail tail in _tails.ToArray()) tail.Dispose(); }
        private sealed class Tail : IWriteTail
        {
            private readonly BoxPublicationTail _owner;
            private bool _disposed;
            internal Tail(BoxPublicationTail owner) { _owner = owner; }
            public void Dispose() { if (_disposed) return; _disposed = true; _owner.Open--; _owner._tails.Remove(this); }
        }
    }
}
