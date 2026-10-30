// ◆ Owns two real A1/ER compositions, one admitted pre-native history continuation, and independent cleanup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] No B1/process participant is needed. A1 owns real exclusion/tails and ER owns real history.
    //   Observation/settings values are disclosed fixture Data; no browser, native-clock or kernel-stall claim.
    internal sealed class WriterHandoffParticipants
    {
        // [Constraint] Closed TEST corpus: no commands, one accepted normal-end and one refused stale probe.
        //   Every fresh ER composition uses this same explicit finite profile, never a shipping default.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));
        private readonly bool _failAfterReady = false;
        private readonly object _journalGate = new object();
        private readonly List<string> _journal = new List<string>();
        private Lease _a, _b;
        private ExecutionRecordOffer _recordA, _recordB;
        private Thread _writeThread;
        private Exception _writeFailure;
        private bool _writeStarted, _writeJoined;
        private string _domain;
        private StorageRoot _storage;
        internal string Root { get; private set; }
        internal ExecutionBinding Binding { get; private set; }
        internal HeldHistoryWriteTail Barrier { get; private set; }
        internal LifecycleRequest OriginalRequest { get; private set; }
        internal ActivateResult Activation { get; private set; }
        internal HandoffHistoryObservation HeldRead { get; private set; }
        internal HandoffHistoryObservation AfterOldWrite { get; private set; }
        internal HandoffHistoryObservation BeforeClosure { get; private set; }
        internal HandoffHistoryObservation AfterClosure { get; private set; }
        internal HandoffHistoryObservation AfterStaleProbe { get; private set; }
        internal LifecycleAnswer OldWrite { get; private set; }
        internal LifecycleAnswer StaleProbe { get; private set; }
        internal CloseRecordingAnswer NewClosure { get; private set; }
        internal ReleaseResult ReleaseWhileHeld { get; private set; }
        internal AcquireResult ReplacementWhileHeld { get; private set; }
        internal AcquireResult HealthyReplacement { get; private set; }
        internal ReleaseResult OldRelease { get; private set; }
        internal TenureAnswer OldTenure { get; private set; }
        internal TenureAnswer ReplacementTenureBeforeGate { get; private set; }
        internal TenureAnswer FinalReplacementTenure { get; private set; }
        internal ReadAuthorityResult HealthyAuthority { get; private set; }
        internal BeginTailStatus ClosedAdmission { get; private set; }
        internal bool AdmissionProbeHadTail { get; private set; }
        internal bool HeldWriteIncomplete { get; private set; }
        internal bool OriginalCutLiveDuringProbe { get; private set; }
        internal bool CutLiveWhenGateOpened { get; private set; }
        internal bool GateOpenedWithoutLiveReplacement { get; private set; }
        internal long OldEpoch { get { return _a.Grant.Epoch; } }

        internal void Run(Action<WriterHandoffParticipants> body)
        {
            Exception primary = null;
            try { Prepare(); body(this); }
            catch (Exception failure) { primary = failure; }
            List<Exception> cleanup = Cleanup();
            try { Save("final", "primary=" + (primary == null ? "none" : primary.ToString()) + "\ncleanup-count=" + cleanup.Count); }
            catch (Exception failure) { cleanup.Add(failure); }
            if (primary != null && cleanup.Count != 0) { cleanup.Insert(0, primary); throw new AggregateException("WriterHandoff primary and independent cleanup; retained " + Root, cleanup); }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup.Count != 0) throw new AggregateException("WriterHandoff cleanup remains owed; retained " + Root, cleanup);
        }

        private void Prepare()
        {
            string identity = Guid.NewGuid().ToString("N");
            _domain = "writer-fixture-" + identity;
            for (int attempt = 0; attempt != 16; attempt++)
            {
                string candidate = Path.Combine(Path.GetTempPath(), "wh-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                if (Directory.Exists(candidate) || File.Exists(candidate)) continue;
                Directory.CreateDirectory(candidate);
                try
                {
                    using (var marker = new FileStream(Path.Combine(candidate, "owner.txt"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        Root = candidate;
                        byte[] bytes = Encoding.UTF8.GetBytes(identity);
                        marker.Write(bytes, 0, bytes.Length);
                    }
                    break;
                }
                catch (IOException failure) { int native = failure.HResult & 65535; if (Root != null || (native != 80 && native != 183)) throw; }
            }
            Require(Root != null, "WriterHandoff could not acquire a case-owned root");
            _storage = new StorageRoot(Path.Combine(Root, "data"));
            Directory.CreateDirectory(_storage.Identity);
            _a = new Lease { Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(_storage, TimeProvider.System)), Holder = "writer-a-" + identity, Purpose = GrantPurpose.Live };
            Barrier = new HeldHistoryWriteTail(_a.Writer.WriteTail);
            _recordA = ComposeRecord(Barrier);
            string invocation = "writer-handoff-" + identity;
            Binding = _recordA.Activation.BindInvocation(invocation);
            AcquireResult first = Acquire(_a, 10);
            Require(first.Status == AcquireStatus.Acquired && _a.Grant != null, "WriterHandoff original live acquisition failed");
            Activation = _recordA.Activation.Activate(new ActivateRequest(_a.Grant, invocation, new ExternalReferences("writer-run", "held-history", identity), new LifecycleSettings(TimeSpan.FromMinutes(1), false, 4, false), new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None), new DeadlineCoordinates(10, _domain, TimeSpan.FromMinutes(1)), At(10), Cut(10)), CancellationToken.None);
            Require(Activation != null && Activation.Status == ActivateStatus.Accepted, "WriterHandoff real activation was not accepted");
            HandoffHistoryObservation warm = Read(_a.Writer);
            Require(warm.Summary.Activation != null && warm.Summary.Activation.LiveEpoch == _a.Grant.Epoch && warm.Summary.Terminal == null && warm.Summary.RecordingClosure == null, "WriterHandoff activation warmup did not establish the intended state");
            Save("activation", Describe(warm));
            _b = new Lease { Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(_storage, TimeProvider.System)), Holder = "writer-b-" + identity, Purpose = GrantPurpose.Recovery };
            _recordB = ComposeRecord(_b.Writer.WriteTail);
        }

        internal void ObserveHeldWriteAndDrain()
        {
            OriginalRequest = new LifecycleRequest(_a.Grant, Fact("writer-normal-end", LifecycleFactKind.NormalEnd, TerminalDeliveryStanding.None, 20), Cut(30));
            Barrier.Arm(_a.Grant);
            _writeThread = new Thread(() =>
            {
                try { OldWrite = _recordA.History.RecordLifecycle(OriginalRequest, CancellationToken.None); Note("old.write.return status=" + (OldWrite == null ? "null" : OldWrite.Status.ToString())); }
                catch (Exception failure) { _writeFailure = failure; Note("old.write.failure=" + failure); }
            }) { IsBackground = true, Name = "writer-handoff-case" };
            _writeStarted = true;
            _writeThread.Start();
            Require(Barrier.AwaitReady(TimeSpan.FromSeconds(10)), "WriterHandoff real admitted commit tail was not reached");
            Note("barrier.ready status=" + Barrier.ActualStatus + " tail=" + Barrier.ActualTailWasNonNull + " prematurely-disposed=" + Barrier.PrematurelyDisposed);
            HeldRead = Read(_a.Writer);
            HeldWriteIncomplete = !_writeThread.Join(0);
            Require(HeldWriteIncomplete && CutLive(), "WriterHandoff old call is not held inside its original cut");
            if (_failAfterReady) throw new InvalidDataException("WriterHandoff post-admitted-tail setup probe");

            ReleaseWhileHeld = _a.Writer.Authority.Release(new ReleaseRequest(_a.Grant, Cut(3)), CancellationToken.None);
            Note("old.release-while-held=" + ReleaseWhileHeld.Status + " acting=" + ReleaseWhileHeld.Acting);
            IWriteTail diagnostic = null;
            try { ClosedAdmission = _a.Writer.WriteTail.BeginTail(new BeginTailRequest(_a.Grant), out diagnostic); AdmissionProbeHadTail = diagnostic != null; Note("old.new-admission=" + ClosedAdmission); }
            finally { if (diagnostic != null) diagnostic.Dispose(); }
            ReplacementWhileHeld = Acquire(_b, 3);
            HeldWriteIncomplete = HeldWriteIncomplete && !_writeThread.Join(0);
            OriginalCutLiveDuringProbe = CutLive();
            Note("replacement.probe=" + ReplacementWhileHeld.Status + " known-grant=" + (_b.Grant != null) + " old-incomplete=" + HeldWriteIncomplete + " original-cut-live=" + OriginalCutLiveDuringProbe);
            // [Constraint] A broken custodian may let B acquire. Establish its end BEFORE opening old continuation;
            //   no B history write is ever issued while that old call is held or acting.
            Release(_b);
            if (_b.Grant != null) ReplacementTenureBeforeGate = _b.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, _b.Grant.Epoch, Cut(3)), CancellationToken.None);
            GateOpenedWithoutLiveReplacement = _b.Released && (_b.Grant == null || (ReplacementTenureBeforeGate != null && ReplacementTenureBeforeGate.Standing == TenureStanding.Ended));
            Require(GateOpenedWithoutLiveReplacement, "WriterHandoff replacement tenure is not established ended before opening old gate");
            Note("replacement.ended-before-gate");
            CutLiveWhenGateOpened = CutLive();
            Require(CutLiveWhenGateOpened, "WriterHandoff original cut elapsed before continuation");
            OpenAndJoin();
            if (_writeFailure != null) ExceptionDispatchInfo.Capture(_writeFailure).Throw();
            Require(OldWrite != null && OldWrite.Status == LifecycleStatus.Accepted, "WriterHandoff SAME old call did not commit successfully");
            AfterOldWrite = Read(_a.Writer);
            OldRelease = Release(_a);
            OldTenure = _a.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, _a.Grant.Epoch, Cut(3)), CancellationToken.None);
            Save("old-write", Describe(AfterOldWrite));
        }

        internal void WriteWithNewEpochAndProbeOldGrant()
        {
            HealthyReplacement = Acquire(_b, 10);
            Require(_b.Grant != null, "WriterHandoff replacement acquisition did not return a real grant");
            HealthyAuthority = _b.Writer.Read.ReadAuthority(new ReadAuthorityRequest(Binding, _b.Grant, Cut(5)), CancellationToken.None);
            BeforeClosure = Read(_b.Writer);
            Require(BeforeClosure.Summary.RecordingClosure == null, "WriterHandoff closure already existed before healthy replacement write");
            NewClosure = _recordB.Recovery.CloseCommandRecording(new CloseRecordingRequest(_b.Grant, At(30), Cut(10)), CancellationToken.None);
            AfterClosure = Read(_b.Writer);
            Save("replacement-write", Describe(AfterClosure));
            StaleProbe = _recordA.History.RecordLifecycle(new LifecycleRequest(_a.Grant, Fact("writer-stale-delivery", LifecycleFactKind.TerminalDelivery, TerminalDeliveryStanding.Delivered, 40), Cut(5)), CancellationToken.None);
            AfterStaleProbe = Read(_b.Writer);
            Release(_b);
            FinalReplacementTenure = _b.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, _b.Grant.Epoch, Cut(3)), CancellationToken.None);
        }

        private AcquireResult Acquire(Lease lease, int seconds)
        {
            lease.Attempted = true;
            lease.Released = false;
            lease.Grant = null;
            lease.Last = null;
            AcquireResult result = lease.Writer.Authority.Acquire(new AcquireRequest(Binding, lease.Holder, lease.Purpose, Cut(seconds)), CancellationToken.None);
            lease.Last = result == null ? (AcquireStatus?)null : result.Status;
            if (result != null && (result.Status == AcquireStatus.Acquired || result.Status == AcquireStatus.Existing)) lease.Grant = result.Grant;
            Note("acquire holder=" + lease.Holder + " status=" + (result == null ? "null" : result.Status.ToString()) + " epoch=" + (lease.Grant == null ? "unknown" : lease.Grant.Epoch.ToString()));
            return result;
        }

        private ReleaseResult Release(Lease lease)
        {
            if (!lease.Attempted || lease.Released) return null;
            if (lease.Grant == null)
            {
                if (lease.Last == AcquireStatus.Busy) { lease.Released = true; Note("no-grant holder=" + lease.Holder + " actualBusy"); return null; }
                // [Constraint] An elapsed-first acquisition may have installed a grant but returned null. Reconcile
                //   this exact attempted holder/context before release; no empty-grant-list assumption.
                AcquireResult recovered = lease.Writer.Authority.Acquire(new AcquireRequest(Binding, lease.Holder, lease.Purpose, Cut(10)), CancellationToken.None);
                if (recovered != null && (recovered.Status == AcquireStatus.Acquired || recovered.Status == AcquireStatus.Existing)) lease.Grant = recovered.Grant;
                else if (recovered != null && recovered.Status == AcquireStatus.Busy) { lease.Released = true; Note("no-grant-reconciled holder=" + lease.Holder); return null; }
                Require(lease.Grant != null, "WriterHandoff attempted acquisition remains unestablished for " + lease.Holder);
            }
            ReleaseResult result = lease.Writer.Authority.Release(new ReleaseRequest(lease.Grant, Cut(10)), CancellationToken.None);
            Require(result != null && result.Status == AuthorityReleaseStatus.Released && result.Acting == 0, "WriterHandoff grant release remains owed for " + lease.Holder);
            TenureAnswer tenure = lease.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, lease.Grant.Epoch, Cut(5)), CancellationToken.None);
            Require(tenure != null && tenure.Standing == TenureStanding.Ended, "WriterHandoff release lacks ended tenure for " + lease.Holder);
            lease.Released = true;
            Note("release holder=" + lease.Holder + " epoch=" + lease.Grant.Epoch + " ended");
            return result;
        }

        private void OpenAndJoin()
        {
            if (Barrier != null) { Note("old.gate-open original-cut-live=" + CutLive()); Barrier.Open(); }
            if (_writeStarted && !_writeJoined)
            {
                _writeJoined = _writeThread.Join(TimeSpan.FromSeconds(30));
                Require(_writeJoined, "WriterHandoff old write thread is not joined");
                Note("old.write-joined");
            }
        }

        private List<Exception> Cleanup()
        {
            var failures = new List<Exception>();
            // [Constraint] Try to end even a control-acquired B before opening the old continuation. An adverse B
            //   release still cannot leave the old thread permanently gated; preserve both uncertainties.
            if (_b != null) Attempt(failures, () => Release(_b));
            Attempt(failures, OpenAndJoin);
            if (_a != null) Attempt(failures, () => Release(_a));
            if (_b != null) Attempt(failures, () => Release(_b));
            if (Barrier != null && (!_writeStarted || _writeJoined)) Attempt(failures, () => { Barrier.Dispose(); Note("gates.disposed-after-join"); });
            Note("cleanup.count=" + failures.Count);
            return failures;
        }
        private static void Attempt(List<Exception> failures, Action action) { try { action(); } catch (Exception failure) { failures.Add(failure); } }
        private ExecutionRecordOffer ComposeRecord(IExecutionWriteTail tail)
        {
            return ExecutionRecordBox.Create(new ExecutionRecordOptions(_storage, TimeProvider.System, _historyReadLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), 8), tail);
        }
        private HandoffHistoryObservation Read(SingleExecutionWriterOffer writer)
        {
            ExecutionRecordOffer fresh = ComposeRecord(writer.WriteTail);
            var observed = new HandoffHistoryObservation();
            var cut = Cut(5);
            ReadExecutionResult summary = BoundedCooperationReads.History(fresh.Read,
                new ReadExecutionRequest(Binding, null, ExecutionReadSelection.ForSummary(),
                    new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), null, cut),
                page => { observed.Pin = page.Pin; observed.Summary = page.Summary; });
            Require(summary.Status == ReadExecutionStatus.Ready && observed.Summary != null, "WriterHandoff fresh durable summary unavailable");
            long facts = 0;
            ReadExecutionResult lifecycle = BoundedCooperationReads.History(fresh.Read,
                new ReadExecutionRequest(Binding, new ExecutionReadExpectation(observed.Pin, 0, null),
                    ExecutionReadSelection.ForLifecycle(null), new ExecutionReadPageBudget(1, 65536),
                    new ExecutionReadWorkBudget(65536, 16), null, cut), page =>
                    {
                        Require(page.Lifecycle != null && !page.Lifecycle.Items.IsDefault, "WriterHandoff lifecycle knowledge missing");
                        foreach (LifecycleFact fact in page.Lifecycle.Items)
                        {
                            Require(++facts <= 2, "WriterHandoff closed corpus acquired unexpected lifecycle facts");
                            if (fact.Identity == "writer-normal-end") { observed.NormalEndCount++; observed.NormalEnd = fact; }
                            if (fact.Identity == "writer-stale-delivery") observed.StaleDeliveryCount++;
                        }
                    });
            Require(lifecycle.Status == ReadExecutionStatus.Ready && facts == observed.Summary.LifecycleCount, "WriterHandoff pinned lifecycle conversation incomplete");
            return observed;
        }
        private bool CutLive() { return OriginalRequest == null || !OriginalRequest.Cut.Lapsed(TimeProvider.System.GetElapsedTime(OriginalRequest.Cut.EntryTimestamp)); }
        private ObservationTime At(long tick) { return new ObservationTime(_domain, true, tick, tick, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1)); }
        private static ObservationTime Unknown() { return new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1)); }
        private LifecycleFact Fact(string identity, LifecycleFactKind kind, TerminalDeliveryStanding delivery, long tick)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, delivery, null, null, null, At(tick), Unknown(), At(20), OwnClosureScope.Execution, null, null, null, 0);
        }
        private static MonotonicCut Cut(int seconds) { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private void Note(string text) { lock (_journalGate) _journal.Add((_journal.Count + 1) + " thread=" + Thread.CurrentThread.ManagedThreadId + " " + text); }
        private void Save(string name, string text)
        {
            if (Root == null) return;
            lock (_journalGate)
            {
                File.WriteAllText(Path.Combine(Root, name + ".txt"), text ?? "null", new UTF8Encoding(false));
                File.WriteAllLines(Path.Combine(Root, "journal.txt"), _journal, new UTF8Encoding(false));
            }
        }
        private static string Describe(HandoffHistoryObservation observed)
        {
            ExecutionSummary snapshot = observed.Summary;
            var text = new StringBuilder("revision=" + observed.Pin.Revision + " live-epoch=" + snapshot.Activation.LiveEpoch + " binding=" + snapshot.Activation.Binding.ExecutionId + "/" + snapshot.Activation.Binding.ActivationId + " activation-digest=" + snapshot.Activation.MeaningDigest + "\n");
            if (snapshot.Terminal != null) text.AppendLine("terminal=" + snapshot.Terminal.Identity + " outcome=" + snapshot.Terminal.Outcome + " revision=" + snapshot.Terminal.Revision + " basis=" + snapshot.Terminal.Basis.Kind + "/" + snapshot.Terminal.Basis.FactId);
            if (snapshot.RecordingClosure != null) text.AppendLine("closure-revision=" + snapshot.RecordingClosure.Revision);
            text.AppendLine("lifecycle-count=" + snapshot.LifecycleCount + " normal-end-count=" + observed.NormalEndCount + " stale-delivery-count=" + observed.StaleDeliveryCount);
            if (observed.NormalEnd != null) text.AppendLine("normal-end=" + observed.NormalEnd.Identity + " kind=" + observed.NormalEnd.Kind + " delivery=" + observed.NormalEnd.Delivery + " revision=" + observed.NormalEnd.Revision);
            return text.ToString();
        }
        internal sealed class HandoffHistoryObservation
        {
            internal ExecutionHistoryPin Pin;
            internal ExecutionSummary Summary;
            internal LifecycleFact NormalEnd;
            internal int NormalEndCount, StaleDeliveryCount;
        }
        private sealed class Lease
        {
            internal SingleExecutionWriterOffer Writer;
            internal string Holder;
            internal GrantPurpose Purpose;
            internal bool Attempted, Released;
            internal WriterGrant Grant;
            internal AcquireStatus? Last;
        }
    }
}
