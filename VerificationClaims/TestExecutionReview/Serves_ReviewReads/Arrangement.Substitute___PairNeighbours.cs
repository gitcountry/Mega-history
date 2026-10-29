// ◆ Consumer-local neighbours for the RR<->EI Pair: the history read, the catalog, an absent publication, an
//   admitting write tail and a switchable qualification; each counts what the Pair asserts about it.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] not Maintains_ExecutionRecord: one activation with its frozen policy, and the terminal and recording
    //   closure the case sets; read by both the inventory and the review reads.
    internal sealed class PairHistory : IExecutionRead
    {
        internal const long TransferBytes = 65536;
        private readonly ExecutionBinding _binding;
        private readonly FrozenPolicyResolution _policy;

        internal PairHistory(ExecutionBinding binding, FrozenPolicyResolution policy) { _binding = binding; _policy = policy; }

        internal TerminalSnapshot Terminal { get; set; }
        internal CommandRecordingClosure Closure { get; set; }
        internal long Revision { get; set; } = 1;

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            var activation = new ActivationSnapshot(_binding, "invocation-pair", new ExternalReferences("run-p", "test-p", null), new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), _policy, null,
                InventoryPairSetup.Time(1), 1, "meaning-pair", 3);
            var pin = new ExecutionHistoryPin(_binding, Revision, Revision * 100,
                Revision.ToString("x64", System.Globalization.CultureInfo.InvariantCulture));
            if (request.Selection.Kind == ExecutionReadKind.Summary)
                return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                    new ExecutionSummary(activation, Terminal, Closure, 0, 0, 0, null, false)));
            if (request.Selection.Kind == ExecutionReadKind.CommandsPage)
                return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                    new CommandReadPage(ImmutableArray<CommandFact>.Empty, ExecutionPageEnd.Complete, null)));
            if (request.Selection.Kind == ExecutionReadKind.LifecyclePage)
                return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                    new LifecycleReadPage(ImmutableArray<LifecycleFact>.Empty, ExecutionPageEnd.Complete, null)));
            throw new InvalidOperationException("pair history selection not scripted");
        }
        public void ReleaseRead(ExecutionReadCursor cursor) { }
    }

    // [Constraint] not the record's catalog: one complete clean page listing the one binding.
    internal sealed class PairCatalog : IInvocationRead
    {
        internal const long TransferBytes = 65536;
        private readonly ExecutionBinding _binding;

        internal PairCatalog(ExecutionBinding binding) { _binding = binding; }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            return new EnumerateResult(EnumerateStatus.Page, ImmutableArray.Create(new CatalogItem(_binding, null)), true, null, ImmutableArray<string>.Empty);
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the final wait never reads an activation"); }
    }

    // [Constraint] the real publication reads are owed in another lane: nothing was published, so ReadPublication
    //   answers Absent and every other publication read throws.
    internal sealed class AbsentPublication : IPublicationRead
    {
        internal const long TransferBytes = 65536;
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        { return new PublicationAnswer(PublicationReadStatus.Absent, null, null, null, PublicationReadIssue.None); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("nothing was published"); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("nothing was published"); }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("nothing was published"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("nothing was published"); }
    }

    // [Constraint] not the real authority: admits exactly the one grant and counts every tail begun, so a write
    //   attempted on the observer path is visible.
    internal sealed class AdmittingWriteTail : IExecutionWriteTail
    {
        private readonly WriterGrant _grant;
        private int _begun;

        internal AdmittingWriteTail(WriterGrant grant) { _grant = grant; }

        internal int Begun { get { return Volatile.Read(ref _begun); } }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            Interlocked.Increment(ref _begun);
            tail = null;
            if (!ReferenceEquals(request.Grant, _grant)) return BeginTailStatus.Stale;
            tail = new Tail();
            return BeginTailStatus.Admitted;
        }

        private sealed class Tail : IWriteTail
        {
            public void Dispose() { }
        }
    }

    // [Constraint] not Qualifies_EvidenceBytes: while Allow is set it echoes the request as qualified (the setup's
    //   frames); otherwise it fails every call (Unavailable). Every call is counted either way.
    internal sealed class SwitchedQualification : IRepresentationQualification
    {
        private int _calls;

        internal bool Allow { get; set; }
        internal int Calls { get { return Volatile.Read(ref _calls); } }

        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            if (!Allow) return new QualificationResult(QualificationStatus.Unavailable, null, QualificationRefusal.None);
            return new QualificationResult(QualificationStatus.Qualified, new QualifiedRepresentation(request.Kind, request.Binding.Length, request.Binding.Sha256, 960, 600, request.RuleId), QualificationRefusal.None);
        }
    }
}
