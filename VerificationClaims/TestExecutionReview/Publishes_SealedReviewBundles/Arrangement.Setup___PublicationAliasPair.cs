//◆ Real publication, inventory and writer authority on one case-owned root; empty frozen history is a neighbour.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    //◆ Fresh actual inventory, publication and writer-authority public compositions; no foreign unit fixture or
    //◆  serialization knowledge.
    //◆  The frozen history is explicitly a neighbour stand-in; no payload is submitted, so qualification must not run.
    //◆  Every acquisition identity is tracked before the call: elapsed-first may hide an installed grant. Finally
    //◆  reconciles an unknown result through the same-holder protocol on a fresh cleanup cut, then independently
    //◆  releases the actual returned grant. A primary failure and cleanup failures remain visible; cleanup never
    //◆  turns the original failed acquisition into successful progress.
    //◆  Failed cases retain the entire owned data/publication root. Success removes it after authority release.
    internal sealed class PublicationAliasPairSetup
    {
        private readonly List<Acquisition> _acquisitions = new List<Acquisition>();
        private readonly List<AcquireResult> _reconciliations = new List<AcquireResult>();
        private readonly TimeProvider _time;
        //◆ finite fixture admission, not a shipping profile.
        private readonly SourceReadAdmissionLimits _readLimits = new SourceReadAdmissionLimits(4,
            8 * 1024 * 1024, 32 * 1024 * 1024, 1024 * 1024, TimeSpan.FromSeconds(120));
        private bool _ownsRoot;

        private PublicationAliasPairSetup(TimeProvider time)
        {
            _time = time ?? TimeProvider.System;
            CaseRoot = Path.Combine(Path.GetTempPath(), "pa-" + Guid.NewGuid().ToString("N").Substring(0, 16));
            Root = new StorageRoot(Path.Combine(CaseRoot, "data"));
            PublicationRoot = Path.Combine(CaseRoot, "pub");
        }

        internal string CaseRoot { get; }
        internal StorageRoot Root { get; }
        internal string PublicationRoot { get; }
        internal SingleExecutionWriterOffer Writer { get; private set; }
        internal AcquireResult LastAcquisition { get; private set; }
        internal IReadOnlyList<AcquireResult> Reconciliations { get { return _reconciliations; } }
        internal ExecutionBinding Binding(string execution = "exec-alias", string activation = "activation-1") { return new ExecutionBinding(Root, execution, activation); }
        internal MonotonicCut Cut() { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        internal static void Run(Action<PublicationAliasPairSetup> body, TimeProvider time = null)
        {
            var setup = new PublicationAliasPairSetup(time);
            Exception failure = null;
            try
            {
                if (Directory.Exists(setup.CaseRoot)) throw new IOException("The case root already exists: " + setup.CaseRoot);
                Directory.CreateDirectory(setup.CaseRoot);
                setup._ownsRoot = true;
                Directory.CreateDirectory(setup.Root.Identity);
                Directory.CreateDirectory(setup.PublicationRoot);
                setup.Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(setup.Root, setup._time));
                body(setup);
            }
            catch (Exception caught) { failure = caught; }
            finally
            {
                foreach (Acquisition acquisition in setup._acquisitions.ToArray())
                {
                    try { setup.CleanAcquisition(acquisition); }
                    catch (Exception cleanup) { failure = Combine(failure, cleanup); }
                }
                if (failure == null && setup._ownsRoot)
                {
                    try { Directory.Delete(setup.CaseRoot, true); }
                    catch (Exception cleanup) { failure = cleanup; }
                }
                if (failure != null && setup._ownsRoot)
                    failure = new AggregateException("Publication alias case retained at " + setup.CaseRoot, failure);
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static Exception Combine(Exception primary, Exception cleanup)
        {
            return primary == null ? cleanup : new AggregateException("Primary and independent authority cleanup failures", primary, cleanup);
        }

        internal WriterGrant Acquire(ExecutionBinding binding, string holder, GrantPurpose purpose)
        {
            var acquisition = new Acquisition(binding, holder, purpose);
            _acquisitions.Add(acquisition);
            AcquireResult result = Writer.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            LastAcquisition = result;
            acquisition.Grant = result == null ? null : result.Grant;
            //◆ These definitive refusals install no tenure. Expired/Cancelled/Unavailable or a thrown
            //◆  call remain tracked: a missing grant is not proof that no exclusion was acquired.
            if (result != null && result.Grant == null && (result.Status == AcquireStatus.Refused || result.Status == AcquireStatus.Busy))
                _acquisitions.Remove(acquisition);
            if (result == null) throw new InvalidOperationException("Actual authority acquire answered null");
            if (result.Status != AcquireStatus.Acquired || result.Grant == null)
                throw new InvalidOperationException("Actual authority acquire answered " + result.Status);
            return result.Grant;
        }

        private void CleanAcquisition(Acquisition acquisition)
        {
            if (!_acquisitions.Contains(acquisition)) return;
            if (acquisition.Grant == null)
            {
                //◆ One bounded idempotent reconciliation for this exact attempted identity. A fresh
                //◆  cleanup cut owns closing the resource; it neither extends nor retries the original effect.
                AcquireResult retrieved = Writer.Authority.Acquire(new AcquireRequest(acquisition.Binding, acquisition.Holder, acquisition.Purpose, Cut()), CancellationToken.None);
                _reconciliations.Add(retrieved);
                if (retrieved == null || (retrieved.Status != AcquireStatus.Existing && retrieved.Status != AcquireStatus.Acquired) || retrieved.Grant == null)
                    throw new InvalidOperationException("Actual authority acquisition cleanup owed for " + acquisition.Binding.ExecutionId + "/" + acquisition.Holder + ": " + (retrieved == null ? "null" : retrieved.Status.ToString()));
                acquisition.Grant = retrieved.Grant;
            }
            Release(acquisition.Grant);
        }

        internal void Release(WriterGrant grant)
        {
            AuthorityReleaseStatus status = Writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None).Status;
            if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority)
                throw new InvalidOperationException("Actual authority release answered " + status);
            _acquisitions.RemoveAll(acquisition => ReferenceEquals(acquisition.Grant, grant));
        }

        private sealed class Acquisition
        {
            internal Acquisition(ExecutionBinding binding, string holder, GrantPurpose purpose) { Binding = binding; Holder = holder; Purpose = purpose; }
            internal readonly ExecutionBinding Binding;
            internal readonly string Holder;
            internal readonly GrantPurpose Purpose;
            internal WriterGrant Grant;
        }

        internal EvidenceInventoryOffer Inventory(ExecutionBinding original, long liveEpoch)
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, _time, _readLimits),
                new FrozenEmptyHistory(original, liveEpoch), Writer.WriteTail, new NoPayloadQualification());
        }

        internal SealedReviewBundlesOffer Publication(IEvidenceRead evidence)
        {
            long publicationBytes = checked(5 * _readLimits.MaxStateBytesPerRead + 2L * 1024 * 1024
                + 2048 * 16 + 5 * 81920 + 65536 + 16L * PublicationRoot.Length);
            return SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, _time,
                new PublicationReadAdmissionLimits(2, 8L * 1024 * 1024, 16L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024),
                _readLimits.MaxStateBytesPerRead, 1, publicationBytes, publicationBytes, 16), evidence, Writer.WriteTail);
        }

        //◆ One bounded conversation per read under its one original cut: Scanning continues, every other answer
        //◆  returns as itself, and the issued cursor is released.
        internal SourceAnswer OpenSource(IEvidenceRead read, ExecutionBinding binding, string manifestDigest)
        {
            SourceReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    SourceAnswer answer = read.OpenSource(new OpenSourceRequest(binding, manifestDigest,
                        new SourceReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != SourceStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Source opening failed to finish.");
            }
            finally { read.ReleaseSourceRead(cursor); }
        }

        internal PublicationAnswer ReadPublication(IPublicationRead read, ExecutionBinding binding)
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    PublicationAnswer answer = read.ReadPublication(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != PublicationReadStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Publication qualification failed to finish.");
            }
            finally { read.ReleasePublicationRead(cursor); }
        }

        internal FoundationAnswer ReadFoundation(IPublicationRead read, ExecutionBinding binding)
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    FoundationAnswer answer = read.ReadFoundation(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != PublicationReadStatus.Scanning) return answer;
                }
                throw new InvalidOperationException("Foundation qualification failed to finish.");
            }
            finally { read.ReleasePublicationRead(cursor); }
        }

        //◆ Whole actual source-root files, with no knowledge of inventory framing or private filenames.
        //◆  Positively zero-length files have known empty bytes without opening the held exclusion file. No read
        //◆  failure becomes empty; every nonempty file must actually be read. This case has no concurrent writer.
        internal SortedDictionary<string, byte[]> SourceFiles()
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(Root.Identity, "*", SearchOption.AllDirectories))
                files.Add(file.Substring(Root.Identity.Length + 1), new FileInfo(file).Length == 0 ? new byte[0] : File.ReadAllBytes(file));
            return files;
        }

        private sealed class NoPayloadQualification : IRepresentationQualification
        {
            public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("The empty-source Pair must not qualify a payload");
            }
        }

        //◆ Supplies only this named closed empty history. It is not the execution-record implementation
        //◆  and proves no ER/qualification join; the actual inventory owns and persists its seal unchanged.
        private sealed class FrozenEmptyHistory : IExecutionRead
        {
            private readonly ExecutionHistoryPin _pin;
            private readonly ExecutionSummary _summary;
            internal FrozenEmptyHistory(ExecutionBinding binding, long liveEpoch)
            {
                var observed = new ObservationTime("alias-history-clock", false, 0, 1, Disposition.Unavailable,
                    default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
                var activation = new ActivationSnapshot(binding, "invocation-alias", new ExternalReferences("run", "script", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                    new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    null, observed, 1, "meaning-alias", liveEpoch);
                var terminal = new TerminalSnapshot("normal-end", TerminalOutcome.Succeeded, 0, 2, observed, null);
                _pin = new ExecutionHistoryPin(binding, 3, 384, new string('a', 64));
                _summary = new ExecutionSummary(activation, terminal, new CommandRecordingClosure(3, observed), 0, 0, 0, null, false);
            }
            public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
            {
                if (request.Selection.Kind == ExecutionReadKind.Summary)
                    return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection, _summary));
                if (request.Selection.Kind == ExecutionReadKind.CommandsPage)
                    return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection,
                        new CommandReadPage(ImmutableArray<CommandFact>.Empty, ExecutionPageEnd.Complete, null)));
                if (request.Selection.Kind == ExecutionReadKind.LifecyclePage)
                    return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection,
                        new LifecycleReadPage(ImmutableArray<LifecycleFact>.Empty, ExecutionPageEnd.Complete, null)));
                throw new InvalidOperationException("empty history selection not scripted");
            }

            //◆ this substitute admits no cursor or retained read state.
            public void ReleaseRead(ExecutionReadCursor cursor) { }
        }
    }
}
