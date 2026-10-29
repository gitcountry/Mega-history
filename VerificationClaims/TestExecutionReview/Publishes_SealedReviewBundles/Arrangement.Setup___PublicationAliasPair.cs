// ◆ Real publication, inventory and writer authority on one case-owned root; empty frozen history is a neighbour.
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
    // [Constraint] Fresh actual E1/B7/A1 public compositions; no foreign unit fixture or serialization knowledge.
    //   The frozen history is explicitly a neighbour stand-in; no payload is submitted, so qualification must not run.
    //   Every acquisition identity is tracked before the call: elapsed-first may hide an installed grant. Finally
    //   reconciles an unknown result through the same-holder protocol on a fresh cleanup cut, then independently
    //   releases the actual returned grant. A primary failure and cleanup failures remain visible; cleanup never
    //   turns the original failed acquisition into successful progress.
    //   Failed cases retain the entire owned data/publication root. Success removes it after authority release.
    internal sealed class PublicationAliasPairSetup
    {
        private readonly List<Acquisition> _acquisitions = new List<Acquisition>();
        private readonly List<AcquireResult> _reconciliations = new List<AcquireResult>();
        private readonly TimeProvider _time;
        // [Constraint] One finite case profile is shared with actual EI construction. The SRB receiving ceiling
        //   uses that same per-read state allowance; encoded page sizes do not establish a decoded graph bound.
        private readonly SourceReadAdmissionLimits _sourceReadLimits = new SourceReadAdmissionLimits(
            4, 8L * 1024 * 1024, 32L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));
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
            // [Constraint] These definitive refusals install no tenure. Expired/Cancelled/Unavailable or a thrown
            //   call remain tracked: a missing grant is not proof that no exclusion was acquired.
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
                // [Constraint] One bounded idempotent reconciliation for this exact attempted identity. A fresh
                //   cleanup cut owns closing the resource; it neither extends nor retries the original effect.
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
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, _time, _sourceReadLimits),
                new FrozenEmptyHistory(original, liveEpoch, _time), Writer.WriteTail, new NoPayloadQualification());
        }

        internal SealedReviewBundlesOffer Publication(IEvidenceRead evidence)
        {
            return SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, _time,
                new PublicationReadAdmissionLimits(4, 16 * 1024 * 1024, 64 * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)),
                new SourceReadPageBudget(4, 81920), new SourceReadWorkBudget(8 * 1024 * 1024),
                _sourceReadLimits.MaxStateBytesPerRead, 1, 64L * 1024 * 1024, 64L * 1024 * 1024, 4), evidence, Writer.WriteTail);
        }

        // [Constraint] Whole actual source-root files, with no knowledge of inventory framing or private filenames.
        //   Positively zero-length files have known empty bytes without opening the held exclusion file. No read
        //   failure becomes empty; every nonempty file must actually be read. This case has no concurrent writer.
        internal SortedDictionary<string, byte[]> SourceFiles()
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(Root.Identity, "*", SearchOption.AllDirectories))
                files.Add(file.Substring(Root.Identity.Length + 1), new FileInfo(file).Length == 0 ? new byte[0] : File.ReadAllBytes(file));
            return files;
        }

        internal SourceAnswer OpenSource(IEvidenceRead evidence, ExecutionBinding binding, string digest)
        {
            SourceReadCursor cursor = null; SourceReadProgress prior = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    SourceAnswer answer = evidence.OpenSource(new OpenSourceRequest(binding, digest,
                        new SourceReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != SourceStatus.Scanning) return answer;
                    if (answer.Manifest != null || answer.Progress == null || answer.Progress.Continuation == null
                        || answer.Progress.CompletedPasses < 0 || answer.Progress.NextInputOffset < 0
                        || prior == null && answer.Progress.CompletedPasses == 0 && answer.Progress.NextInputOffset == 0
                        || prior != null && (answer.Progress.CompletedPasses < prior.CompletedPasses
                            || answer.Progress.CompletedPasses == prior.CompletedPasses && answer.Progress.NextInputOffset <= prior.NextInputOffset))
                        throw new InvalidOperationException("The actual source did not make progress-only monotone scans.");
                    prior = answer.Progress;
                }
                throw new InvalidOperationException("The Pair watchdog exhausted its source-call bound.");
            }
            finally { evidence.ReleaseSourceRead(cursor); }
        }

        internal PublicationAnswer ReadPublication(IPublicationRead read, ExecutionBinding binding)
        {
            PublicationReadCursor cursor = null; PublicationReadProgress prior = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    PublicationAnswer answer = read.ReadPublication(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != PublicationReadStatus.Scanning) return answer;
                    if (answer.Publication != null || answer.Failure != null || !Advances(answer.Progress, prior))
                        throw new InvalidOperationException("The actual publication did not make progress-only monotone scans.");
                    prior = answer.Progress;
                }
                throw new InvalidOperationException("The Pair watchdog exhausted its publication-call bound.");
            }
            finally { read.ReleasePublicationRead(cursor); }
        }

        internal FoundationAnswer ReadFoundation(IPublicationRead read, ExecutionBinding binding)
        {
            PublicationReadCursor cursor = null; PublicationReadProgress prior = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    FoundationAnswer answer = read.ReadFoundation(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer == null || answer.Status != PublicationReadStatus.Scanning) return answer;
                    if (answer.Header != null || !Advances(answer.Progress, prior))
                        throw new InvalidOperationException("The actual header did not make progress-only monotone scans.");
                    prior = answer.Progress;
                }
                throw new InvalidOperationException("The Pair watchdog exhausted its header-call bound.");
            }
            finally { read.ReleasePublicationRead(cursor); }
        }
        private static bool Advances(PublicationReadProgress next, PublicationReadProgress prior)
        { return next != null && next.Continuation != null && next.CompletedPasses >= 0 && next.NextInputOffset >= 0
            && (prior == null ? next.CompletedPasses > 0 || next.NextInputOffset > 0
                : next.CompletedPasses > prior.CompletedPasses || next.CompletedPasses == prior.CompletedPasses && next.NextInputOffset > prior.NextInputOffset); }
    }
}
