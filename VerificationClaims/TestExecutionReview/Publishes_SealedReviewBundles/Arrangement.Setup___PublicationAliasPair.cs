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
    //   Every grant is released independently in finally; a primary failure and cleanup failures remain visible.
    //   Failed cases retain the entire owned data/publication root. Success removes it after authority release.
    internal sealed class PublicationAliasPairSetup
    {
        private readonly List<WriterGrant> _grants = new List<WriterGrant>();
        private readonly TimeProvider _time;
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
                foreach (WriterGrant grant in setup._grants.ToArray())
                {
                    try { setup.Release(grant); }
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
            AcquireResult result = Writer.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            LastAcquisition = result;
            if (result.Status != AcquireStatus.Acquired || result.Grant == null)
                throw new InvalidOperationException("Actual authority acquire answered " + result.Status);
            _grants.Add(result.Grant);
            return result.Grant;
        }

        internal void Release(WriterGrant grant)
        {
            AuthorityReleaseStatus status = Writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None).Status;
            if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority)
                throw new InvalidOperationException("Actual authority release answered " + status);
            _grants.Remove(grant);
        }

        internal EvidenceInventoryOffer Inventory(ExecutionBinding original, long liveEpoch)
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, _time),
                new FrozenEmptyHistory(original, liveEpoch), Writer.WriteTail, new NoPayloadQualification());
        }

        internal SealedReviewBundlesOffer Publication(IEvidenceRead evidence)
        {
            return SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, _time), evidence, Writer.WriteTail);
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

        private sealed class NoPayloadQualification : IRepresentationQualification
        {
            public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("The empty-source Pair must not qualify a payload");
            }
        }

        // [Constraint] Supplies only this named closed empty history. It is not the execution-record implementation
        //   and proves no ER/qualification join; the actual inventory owns and persists its seal unchanged.
        private sealed class FrozenEmptyHistory : IExecutionRead
        {
            private readonly ExecutionSnapshot _snapshot;
            internal FrozenEmptyHistory(ExecutionBinding binding, long liveEpoch)
            {
                var observed = new ObservationTime("alias-history-clock", false, 0, 1, Disposition.Unavailable,
                    default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
                var activation = new ActivationSnapshot(binding, "invocation-alias", new ExternalReferences("run", "script", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                    new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    null, observed, 1, "meaning-alias", liveEpoch);
                var terminal = new TerminalSnapshot("normal-end", TerminalOutcome.Succeeded, 0, 2, observed, null);
                _snapshot = new ExecutionSnapshot(activation, 3, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty,
                    terminal, new CommandRecordingClosure(3, observed));
            }
            public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
            {
                return new ReadExecutionResult(ReadExecutionStatus.Found, _snapshot, ReadUnavailableReason.None, RefusalExplanation.None);
            }
        }
    }
}
