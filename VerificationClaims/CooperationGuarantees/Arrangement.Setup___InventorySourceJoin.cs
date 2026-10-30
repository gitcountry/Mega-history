// ◆ One owned root for the real ER→EI source join; owns every authority grant, qualifier and cursor's cleanup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] No product neighbour is substituted: public authority, ER, EI and qualification are real.
    //   No browser/capture/encoder/worker/publication is started. One System clock drives all compositions/cuts;
    //   platform JPEG qualification and actual storage remain native effects, not logical-time simulation.
    internal sealed class InventorySourceJoin
    {
        private readonly List<Acquisition> _acquisitions = new List<Acquisition>();
        private readonly List<EvidenceBytesOffer> _qualifiers = new List<EvidenceBytesOffer>();
        private readonly TimeProvider _time = TimeProvider.System;
        private readonly string _temp = Path.GetFullPath(Path.GetTempPath());
        private readonly string _path;

        private InventorySourceJoin()
        {
            _path = Path.GetFullPath(Path.Combine(_temp, "mega-er-ei-" + Guid.NewGuid().ToString("N")));
            Require(_path.Length <= 256, "short owned TEMP required by this closed TEST composition");
            Root = new StorageRoot(_path);
        }

        internal StorageRoot Root { get; }
        internal TimeProvider Time { get { return _time; } }
        // [Constraint] Proposed finite TEST profile; Root/nonbuilder approval and coherent producer proof precede run.
        //   R=D=1MiB is a source-charge envelope, not encoded bytes or a shipping/heap adequacy claim.
        internal SourceReadAdmissionLimits EvidenceLimits { get; } = new SourceReadAdmissionLimits(4,
            16L * 1024 * 1024, 64L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));
        internal ExecutionReadAdmissionLimits HistoryLimits { get; } = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));

        internal static void With(Action<InventorySourceJoin> body)
        {
            var setup = new InventorySourceJoin();
            Exception primary = null;
            try { Directory.CreateDirectory(setup._path); body(setup); }
            catch (Exception error) { primary = error; }
            Exception cleanup = setup.Cleanup();
            if (primary != null && cleanup != null) throw new AggregateException("real source join and cleanup failed", primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) throw cleanup;
        }

        internal MonotonicCut Cut() { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        internal SingleExecutionWriterOffer Writer()
        { return SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Root, _time)); }
        internal ExecutionRecordOffer Record(SingleExecutionWriterOffer writer)
        {
            return ExecutionRecordBox.Create(new ExecutionRecordOptions(Root, _time, HistoryLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), 8), writer.WriteTail);
        }
        internal EvidenceInventoryOffer Inventory(ExecutionRecordOffer record, SingleExecutionWriterOffer writer)
        {
            var qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(_path, _time));
            _qualifiers.Add(qualifier);
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, _time, EvidenceLimits),
                record.Read, writer.WriteTail, qualifier.Qualification);
        }

        internal WriterGrant Acquire(SingleExecutionWriterOffer writer, ExecutionBinding binding)
        {
            var pending = new Acquisition { Writer = writer, Binding = binding, Holder = "source-join-holder" };
            // [Constraint] Custody precedes a reply that can be lost or throw.
            _acquisitions.Add(pending);
            AcquireResult acquired = writer.Authority.Acquire(new AcquireRequest(binding, pending.Holder,
                GrantPurpose.Live, Cut()), CancellationToken.None);
            if (acquired != null) pending.Grant = acquired.Grant;
            if (acquired != null && acquired.Grant == null && (acquired.Status == AcquireStatus.Busy || acquired.Status == AcquireStatus.Refused))
                pending.DefinitivelyUnowned = true;
            Require(acquired != null && acquired.Status == AcquireStatus.Acquired && acquired.Grant != null,
                "real authority did not acquire the source join");
            return acquired.Grant;
        }
        internal ReleaseResult Release(SingleExecutionWriterOffer writer, WriterGrant grant)
        { return writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None); }

        internal FrozenPolicyResolution Policy()
        {
            string file = Path.Combine(_path, "source-terms.txt");
            File.WriteAllText(file, InventorySourceJoinValues.SettingsText(), new UTF8Encoding(false, true));
            var settings = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(file, _time));
            PolicyResolutionResult resolution = settings.ResolvePolicy(new PolicyResolutionRequest(
                EvidenceSettingsSchema.Current, Cut()), CancellationToken.None);
            Require(resolution != null && resolution.Status == PolicyResolutionStatus.Resolved,
                "real settings resolver did not establish the TEST policy");
            return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, resolution.Digest, resolution.Terms, resolution.InvalidReason);
        }

        internal ReadExecutionResult Summary(IExecutionRead reader, ExecutionBinding binding)
        {
            var issued = new List<ExecutionReadCursor>();
            ExecutionReadCursor cursor = null;
            MonotonicCut cut = Cut();
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    ReadExecutionResult answer = reader.ReadExecution(new ReadExecutionRequest(binding,
                        new ExecutionReadExpectation(null, 0, null), ExecutionReadSelection.ForSummary(),
                        new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer == null || answer.Status != ReadExecutionStatus.Scanning) return answer;
                    Require(answer.Progress != null && answer.Progress.Continuation != null, "ER scanning supplied no cursor");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("finite source join exceeded ER scan watchdog");
            }
            catch (Exception error) { primary = error; throw; }
            finally { ReleaseAll(issued, reader.ReleaseRead, primary); }
        }

        internal EvidenceAnswer Selected(IEvidenceRead reader, ExecutionBinding binding, EvidenceReadSelection selection,
            InventoryReadExpectation expected = null)
        {
            var issued = new List<EvidenceReadCursor>();
            EvidenceReadCursor cursor = null;
            MonotonicCut cut = Cut();
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    EvidenceAnswer answer = reader.ReadEvidence(new ReadEvidenceRequest(binding, expected, selection, 0,
                        new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(65536), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer == null || answer.Status != EvidenceReadStatus.Scanning) return answer;
                    Require(answer.Progress != null && answer.Progress.Continuation != null, "EI scanning supplied no cursor");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("finite source join exceeded inventory scan watchdog");
            }
            catch (Exception error) { primary = error; throw; }
            finally { ReleaseAll(issued, reader.ReleaseEvidenceRead, primary); }
        }

        internal SourceAnswer Open(IEvidenceRead reader, ExecutionBinding binding, string digest)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = null;
            MonotonicCut cut = Cut();
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    SourceAnswer answer = reader.OpenSource(new OpenSourceRequest(binding, digest,
                        new SourceReadWorkBudget(65536), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer == null || answer.Status != SourceStatus.Scanning) return answer;
                    Require(answer.Progress != null && answer.Progress.Continuation != null, "source scanning supplied no cursor");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("finite source join exceeded source-open watchdog");
            }
            catch (Exception error) { primary = error; throw; }
            finally { ReleaseAll(issued, reader.ReleaseSourceRead, primary); }
        }

        // [Constraint] Assert each actual bounded page before proceeding; never reconstruct an aggregate source.
        //   Original query FromIndex remains 0 while its cursor advances. Callback failure still releases all tokens.
        internal void SourcePages(IEvidenceRead reader, SourceManifest manifest, SealedSourceList list,
            Action<SealedSourcePage> observe, EvidenceReference parent = null)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = null;
            MonotonicCut cut = Cut();
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    var page = new SourceReadPageBudget(1, 65536);
                    var work = new SourceReadWorkBudget(65536);
                    ReadSourcePageRequest request = list == SealedSourceList.ItemUses
                        ? new ReadSourcePageRequest(manifest.Reference, parent, 0, page, work, cursor, cut)
                        : new ReadSourcePageRequest(manifest.Reference, list, 0, page, work, cursor, cut);
                    SourcePageAnswer answer = reader.ReadSourcePage(request, CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Status == SourcePageStatus.Scanning)
                    {
                        Require(answer.Progress != null && answer.Progress.Continuation != null, "source-page scanning supplied no cursor");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    Require(answer != null && answer.Status == SourcePageStatus.Page && answer.Page != null,
                        "qualified source page unavailable: " + (answer == null ? "null" : answer.Status + "/" + answer.Issue));
                    observe(answer.Page);
                    cursor = answer.Page.Continuation;
                    if (answer.Page.End == SourcePageEnd.Complete)
                    { Require(cursor == null, "complete source page retained a cursor"); return; }
                    Require(answer.Page.End == SourcePageEnd.More && cursor != null, "more source page lost its cursor");
                }
                throw new InvalidOperationException("finite source join exceeded source-page watchdog");
            }
            catch (Exception error) { primary = error; throw; }
            finally { ReleaseAll(issued, reader.ReleaseSourceRead, primary); }
        }

        private static void ReleaseAll<T>(IEnumerable<T> issued, Action<T> release, Exception primary)
        {
            var errors = new List<Exception>();
            foreach (T token in issued) try { release(token); } catch (Exception error) { errors.Add(error); }
            if (errors.Count == 0) return;
            if (primary != null) errors.Insert(0, primary);
            throw new AggregateException("source join cursor cleanup failed", errors);
        }

        private Exception Cleanup()
        {
            var errors = new List<Exception>();
            foreach (Acquisition acquisition in _acquisitions)
            {
                try
                {
                    if (acquisition.DefinitivelyUnowned) continue;
                    if (acquisition.Grant == null)
                    {
                        AcquireResult reconciled = acquisition.Writer.Authority.Acquire(new AcquireRequest(acquisition.Binding,
                            acquisition.Holder, GrantPurpose.Live, Cut()), CancellationToken.None);
                        Require(reconciled != null && (reconciled.Status == AcquireStatus.Acquired || reconciled.Status == AcquireStatus.Existing)
                            && reconciled.Grant != null, "same-holder acquisition cleanup remained unknown");
                        acquisition.Grant = reconciled.Grant;
                    }
                    ReleaseResult released = Release(acquisition.Writer, acquisition.Grant);
                    Require(released != null && (released.Status == AuthorityReleaseStatus.Released || released.Status == AuthorityReleaseStatus.StaleAuthority)
                        && released.Acting == 0, "authority cleanup remained owed");
                }
                catch (Exception error) { errors.Add(error); }
            }
            foreach (EvidenceBytesOffer qualifier in _qualifiers)
                try { Require(qualifier.Retirement.Retire(Cut(), CancellationToken.None) == QualificationRetirement.Retired, "qualifier cleanup remained owed"); }
                catch (Exception error) { errors.Add(error); }
            try
            {
                Require(_path.StartsWith(_temp.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileName(_path).StartsWith("mega-er-ei-", StringComparison.Ordinal), "cleanup root escaped its owned TEMP");
                if (errors.Count == 0)
                {
                    if (Directory.Exists(_path)) Directory.Delete(_path, true);
                    Require(!Directory.Exists(_path), "source join root was not removed");
                }
            }
            catch (Exception error) { errors.Add(error); }
            return errors.Count == 0 ? null : new AggregateException("real source join cleanup incomplete at " + _path, errors);
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
        private sealed class Acquisition
        {
            internal SingleExecutionWriterOffer Writer;
            internal ExecutionBinding Binding;
            internal string Holder;
            internal WriterGrant Grant;
            internal bool DefinitivelyUnowned;
        }
    }
}
