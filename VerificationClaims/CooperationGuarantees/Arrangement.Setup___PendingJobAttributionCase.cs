// ◆ C23 owns one fresh capture/acceptance/retirement/handoff journey and every resource it composes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Real public C/capture/inventory/authority/history/handoff/dispatch/encoder/qualifier/publication.
    //   The line owner supplies only Start, frames are generated here, and Closed kick admits no child. The actual
    //   C deadline supplies the terminal and retires capture. No browser action, shipping process or corpus is reused.
    internal sealed class PendingJobAttributionCase
    {
        // [Constraint] Proposed finite TEST read/encoder profile, shared by this case's actual reconstructions.
        //   These logical allowances and the opaque native assumption are not shipping or physical adequacy.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));
        private readonly SourceReadAdmissionLimits _inventoryReadLimits = new SourceReadAdmissionLimits(4,
            16L * 1024 * 1024, 64L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));
        private readonly EncoderMemoryProfile _encoderMemory = new EncoderMemoryProfile(256L * 1024 * 1024, 32L * 1024 * 1024);
        private const int Width = 320, Height = 240;
        private readonly bool _failAfterDurableWitness = false;
        private readonly object _journalGate = new object();
        private readonly List<string> _journal = new List<string>();
        private readonly List<Participant> _participants = new List<Participant>();
        private readonly List<PayloadAnswer> _pendingPayloads = new List<PayloadAnswer>();
        private long _event, _course, _activeCourse;
        private int _retirementThread, _jobCalls, _candidateCalls, _lostReplies;
        private long _acceptCourse;
        private RetireCaptureRequest _activeRequest;
        private Exception _injected;
        private bool _replyDecisionTaken;
        private Participant _live, _worker;
        private string _identity, _settings, _temporary, _scratch, _videoExclusion, _dispatchExclusion;
        private ImmutableArray<byte> _jpeg;
        private PendingCaptureObservation _captureView;
        private PendingClosedKick _closedKick;
        private PendingScriptStop _stop;
        private bool _released, _diagnosticAttempted, _diagnosticEnded;
        private WriterGrant _diagnosticGrant;
        private string _diagnosticHolder;
        private bool _handoffObservationAttempted;
        private Exception _handoffObservationFailure;
        private CommandReference _submittedCommand;

        internal string Root { get; private set; }
        internal string PublicationRoot { get; private set; }
        internal StorageRoot Storage { get; private set; }
        internal ExecutionBinding Binding { get; private set; }
        internal WriterGrant LiveGrant { get; private set; }
        internal PendingJobFrameSource Frames { get; private set; }
        internal JobRequest AcceptedRequest { get; private set; }
        internal JobAnswer AcceptedAnswer { get; private set; }
        internal EvidenceReadPage DurableWitness { get; private set; }
        internal EvidenceReadPage HandoffBoundary { get; private set; }
        internal JobSummary PendingJob { get; private set; }
        internal HandoffInputObservation[] HandoffInputs { get; private set; }
        internal int PendingProducerCount { get; private set; }
        internal bool PendingProducersRetired { get; private set; }
        internal bool PendingForbiddenGap { get; private set; }
        internal EvidenceReadPage CompletedSummary { get; private set; }
        internal JobSummary CompletedJob { get; private set; }
        internal bool CompletedForbiddenGap { get; private set; }
        internal SealedJob SealedJob { get; private set; }
        internal TriggerFact SealedTrigger { get; private set; }
        internal RetireCaptureRequest LostRetirement { get; private set; }
        internal RetireCaptureAnswer Retired { get; private set; }
        internal RetireProducerRequest FrameFence { get; private set; }
        internal RetireProducerRequest ResourceFence { get; private set; }
        internal long LostAt { get; private set; }
        internal long FrameFencedAt { get; private set; }
        internal long ResourceFencedAt { get; private set; }
        internal long RetiredAt { get; private set; }
        internal TerminalSnapshot Terminal { get; private set; }
        internal SealAnswer PendingSeal { get; private set; }
        internal DispatchSummary Dispatch { get; private set; }
        internal SourceAnswer SealedSource { get; private set; }
        internal PayloadAnswer VerifiedPayload { get; private set; }
        internal TenureAnswer OriginalTenure { get; private set; }
        internal ImmutableArray<byte> GeneratedJpeg { get { return _jpeg; } }
        internal PayloadAnswer[] PendingPayloads { get { return _pendingPayloads.ToArray(); } }
        internal int JobCalls { get { lock (_journalGate) return _jobCalls; } }
        internal int CandidateCalls { get { lock (_journalGate) return _candidateCalls; } }
        internal int LostReplies { get { lock (_journalGate) return _lostReplies; } }
        internal int ClosedKicks { get { return _closedKick == null ? 0 : _closedKick.Calls; } }

        // [Constraint] Setup-before-body failures use the same owner cleanup. Every original failure is retained;
        //   cleanups are independent, and retained diagnostic bytes are never called leaked live work.
        internal void Run(Action<PendingJobAttributionCase> body)
        {
            Exception primary = null;
            try { Prepare(); body(this); }
            catch (Exception failure) { primary = failure; }
            List<Exception> cleanup = Cleanup();
            try { Save("final", "primary=" + (primary == null ? "none" : primary.ToString()) + "\ncleanup-count=" + cleanup.Count); }
            catch (Exception failure) { cleanup.Add(failure); }
            if (primary != null && cleanup.Count != 0) { cleanup.Insert(0, primary); throw new AggregateException("C23 primary and independent cleanup failures; retained " + Root, cleanup); }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup.Count != 0) throw new AggregateException("C23 cleanup remains owed; retained " + Root, cleanup);
        }

        private void Prepare()
        {
            _identity = Guid.NewGuid().ToString("N");
            for (int attempt = 0; attempt != 16; attempt++)
            {
                string candidate = Path.Combine(Path.GetTempPath(), "c23-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                if (Directory.Exists(candidate) || File.Exists(candidate)) continue;
                Directory.CreateDirectory(candidate);
                try
                {
                    using (var marker = new FileStream(Path.Combine(candidate, "owner.txt"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        Root = candidate;
                        byte[] identity = Encoding.UTF8.GetBytes(_identity);
                        marker.Write(identity, 0, identity.Length);
                    }
                    break;
                }
                catch (IOException failure)
                {
                    int native = failure.HResult & 65535;
                    if (Root != null || (native != 80 && native != 183)) throw;
                }
            }
            if (Root == null) throw new IOException("C23 could not allocate an independent owned root");
            Storage = new StorageRoot(Path.Combine(Root, "data"));
            PublicationRoot = Path.Combine(Root, "pub");
            if (PublicationRoot.Length > PublicationRootBudget.MaxLength) throw new InvalidOperationException("C23 publication root exceeds the public writer budget");
            _temporary = Path.Combine(Root, "frames");
            _scratch = Path.Combine(Root, "scratch");
            _videoExclusion = Path.Combine(Root, "video-exclusion");
            _dispatchExclusion = Path.Combine(Root, "dispatch-exclusion");
            _settings = Path.Combine(Root, "settings.txt");
            foreach (string path in new[] { Storage.Identity, PublicationRoot, _temporary }) Directory.CreateDirectory(path);
            _jpeg = ImmutableArray.Create(CreateJpeg());
            File.WriteAllBytes(Path.Combine(Root, "generated.jpg"), _jpeg.ToArray());
            File.WriteAllLines(_settings, Settings(), new UTF8Encoding(false));
            _live = Compose("c23-live-" + _identity, true);
            PolicyResolutionResult policy = _live.Policy.ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, Cut(30)), CancellationToken.None);
            Require(policy != null && policy.Status == PolicyResolutionStatus.Resolved, "C23 settings were not resolved");
            Save("policy", policy.Digest);
        }

        private Participant Compose(string holder, bool live)
        {
            var p = new Participant { Holder = holder };
            _participants.Add(p);
            TimeProvider time = TimeProvider.System;
            p.Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Storage, time));
            p.Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(Storage, time, _historyReadLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64), 8), p.Writer.WriteTail);
            p.Host = HostMachineBox.Create(new HostMachineOptions(time, HostMachineBox.CreateClockContextSource().Acquire()));
            p.Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(time, null));
            p.Qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(_scratch, time));
            p.Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Storage, time, _inventoryReadLimits), p.Record.Read, p.Writer.WriteTail, p.Qualifier.Qualification);
            if (live) p.Inventory = new EvidenceInventoryOffer(p.Inventory.Intake, p.Inventory.Jobs,
                new PendingHandoffObservation(p.Inventory.Finalization, p.Inventory.Read, this), p.Inventory.Read);
            long publicationBytes = checked(5 * _inventoryReadLimits.MaxStateBytesPerRead + 2L * 1024 * 1024
                + 2048 * 16 + 5 * 81920 + 65536 + 16L * PublicationRoot.Length);
            p.Publication = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, time,
                new PublicationReadAdmissionLimits(2, 8L * 1024 * 1024, 16L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024),
                _inventoryReadLimits.MaxStateBytesPerRead, 1, publicationBytes, publicationBytes, 16), p.Inventory.Read, p.Writer.WriteTail);
            p.Video = EvidenceVideosBox.Create(new EvidenceVideosOptions(_scratch, _videoExclusion, time,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024),
                _historyReadLimits, _inventoryReadLimits, _encoderMemory), p.Inventory.Jobs, p.Inventory.Read, p.Record.Read, p.Host, p.Owned.Read);
            var captureOptions = new BrowserFramesAndResourceSamplesOptions(_temporary, time);
            p.Obligations = ExecutionObligationsBox.Create(new ExecutionObligationsOptions(new WorkerLaunchTerms(TimeSpan.FromSeconds(5)), _dispatchExclusion, time,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), new PublicationReadWorkBudget(1024 * 1024), 2, 4),
                p.Record, p.Writer, p.Inventory, p.Video.Processing, p.Publication, BrowserFramesAndResourceSamplesBox.CreateCleanup(captureOptions, p.Writer.WriteTail), p.Owned.Control, p.Owned.Independent, p.Host);
            if (live)
            {
                p.Policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(_settings, time));
                Frames = new PendingJobFrameSource(_jpeg, Width, Height);
                p.Capture = BrowserFramesAndResourceSamplesBox.Create(captureOptions, new PendingInventoryObservation(p.Inventory.Intake, this), new PendingJobReplyLoss(p.Inventory.Jobs, this), Frames, p.Host, p.Owned.Read, p.Record.Invocations, p.Writer.Read, p.Writer.WriteTail);
                _captureView = new PendingCaptureObservation(p.Capture, this);
                p.Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(Path.Combine(Root, "unused-browser.exe"), Path.Combine(Root, "profiles"), Width, Height), time), p.Owned.Control, p.Host, p.Record.Effects);
                _closedKick = new PendingClosedKick();
                _stop = new PendingScriptStop();
                var liveObligations = new ExecutionObligationsOffer(p.Obligations.Handoff, p.Obligations.Recovery, _closedKick, p.Obligations.KickRetirement, p.Obligations.Dispatch);
                p.RunControl = LiveExecutionBox.Create(new LiveExecutionOptions(holder, time,
                    new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16)),
                    p.Record, p.Writer.Authority, p.Policy, p.Browser.Sessions, p.Browser.Effects, _captureView, liveObligations.Handoff, liveObligations.Kick, p.Owned.Control, p.Owned.Read, p.Host);
            }
            return p;
        }

        internal void ReachRetirementReplyLoss()
        {
            OwnedMembers members = _live.Owned.Read.ReadMembers(new OwnedScope("c23-runner", OwnedScopeKind.Execution));
            Require(members != null && members.Self != null, "C23 runner identity is unobserved");
            string invocation = "c23-" + _identity;
            Binding = _live.Record.Activation.BindInvocation(invocation);
            RunActivationAnswer activated = _live.RunControl.Activate(new RunActivationRequest(invocation, new ExternalReferences("c23-run", "reply-loss", _identity), true, TimeSpan.FromSeconds(24), false, 4, members.Self, new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), Cut(30)), _stop, CancellationToken.None);
            Require(activated != null && activated.Status == RunActivationStatus.Activated && SameBinding(Binding, activated.Binding), "C23 live activation failed");
            Require(LiveGrant != null, "C23 did not observe actual capture startup grant");
            PumpUntil(() => Frames.Offered >= 44, TimeSpan.FromSeconds(18));
            Require(!Frames.Stopping && JobCalls == 0, "C23 reached deadline/intake before the open protection");
            _submittedCommand = new CommandReference(Binding.ExecutionId, "c23-open-command", 1);
            BoundaryAnswer opened = _captureView.RecordCommandBoundary(new BoundaryRequest(LiveGrant, _submittedCommand, BoundaryPhase.Start, null, false, TimeSpan.FromSeconds(60), Clock(), Cut(30)), CancellationToken.None);
            Require(opened != null && opened.Status == BoundaryStatus.Protected, "C23 command protection did not open");
            PumpUntil(() => Frames.Stopping, TimeSpan.FromSeconds(30));
            ExecutionSummary history = AwaitTerminal();
            Terminal = history.Terminal;
            Require(Terminal != null && Terminal.Basis != null && Terminal.Basis.Kind == BasisKind.Lifecycle && Terminal.Basis.FactId == "deadline", "C23 terminal is not the actual C deadline");
            EndAndRelease(true);
            Require(LostReplies == 1 && AcceptedRequest != null && DurableWitness != null, "C23 never lost an actual durably witnessed retirement reply");
            Require(Retired != null && Retired.Status == RetireCaptureStatus.Retired, "C23 actual capture retirement was not established");
            RetireRun();
            if (HandoffBoundary == null || _handoffObservationFailure != null)
                throw new InvalidOperationException("C23 exact handoff boundary was not established", _handoffObservationFailure);
            Save("pending", Describe(HandoffBoundary, PendingJob));
            foreach (JobFrame frame in PendingJob.Windows.SelectMany(window => window.Frames))
            {
                PayloadAnswer payload = _live.Inventory.Read.ReadPayload(new PayloadRequest(Binding, frame.Item, 0, frame.Item.Length + 1, Cut(30)), CancellationToken.None);
                _pendingPayloads.Add(payload);
                if (payload != null && payload.Status == PayloadStatus.Bytes) File.WriteAllBytes(Path.Combine(Root, "pending-" + frame.Item.ItemId + ".jpg"), payload.Bytes.ToArray());
            }
            OriginalTenure = _live.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, LiveGrant.Epoch, Cut(30)), CancellationToken.None);
        }

        private void PumpUntil(Func<bool> reached, TimeSpan bound)
        {
            DateTime end = DateTime.UtcNow + bound;
            while (!reached() && DateTime.UtcNow < end)
            {
                Exception failure;
                lock (_journalGate) failure = _injected;
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                if (!Frames.Stopping) Frames.Offer(Clock());
                Thread.Sleep(250);
            }
            Require(reached(), "C23 frame/deadline prerequisite did not occur within its observation bound");
        }

        private ExecutionSummary AwaitTerminal()
        {
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            do
            {
                Exception failure;
                lock (_journalGate) failure = _injected;
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                ExecutionSummary summary = null;
                ReadExecutionResult read = BoundedCooperationReads.History(_live.Record.Read,
                    new ReadExecutionRequest(Binding, null, ExecutionReadSelection.ForSummary(),
                        new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64), null, Cut(5)),
                    page => summary = page.Summary);
                if (read.Status == ReadExecutionStatus.Ready && summary != null && summary.Terminal != null) return summary;
                Thread.Sleep(50);
            } while (DateTime.UtcNow < end);
            throw new InvalidOperationException("C23 C deadline terminal is not durable");
        }

        private void EndAndRelease() { EndAndRelease(false); }

        private void EndAndRelease(bool observeProbe)
        {
            if (_released || _live == null || _live.RunControl == null || Binding == null) return;
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            EndAnswer answer;
            do
            {
                answer = _live.RunControl.End(new EndRequest(Binding, "c23-end", Cut(10)), CancellationToken.None);
                if (observeProbe) ThrowProbe();
                if (answer != null && answer.Status == EndStatus.TerminalReported && answer.Terminal != null) break;
                Thread.Sleep(50);
            } while (DateTime.UtcNow < end);
            Require(answer != null && answer.Status == EndStatus.TerminalReported && answer.Terminal != null, "C23 ending remains owed");
            Terminal = answer.Terminal;
            ReleaseAnswer released;
            do
            {
                released = _live.RunControl.AwaitRelease(new AwaitReleaseRequest(Binding, Terminal.Identity, Cut(10)), CancellationToken.None);
                if (observeProbe) ThrowProbe();
                if (released != null && released.Status == ReleaseStatus.Released) { _released = true; Note("live.released"); return; }
                Thread.Sleep(50);
            } while (DateTime.UtcNow < end);
            throw new InvalidOperationException("C23 release remains owed");
        }

        private void RetireRun()
        {
            if (_live == null || _live.RunControl == null || _live.RunRetired) return;
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            do
            {
                RunRetireAnswer retired = _live.RunControl.Retire(new RunRetireRequest(Cut(5)), CancellationToken.None);
                if (retired != null && retired.Status == RunRetireStatus.Retired) { _live.RunRetired = true; Note("live.retired"); return; }
                Thread.Sleep(50);
            } while (DateTime.UtcNow < end);
            throw new InvalidOperationException("C23 live control still owns ending/deadline work");
        }

        internal RetireCaptureAnswer DuplicateCaptureRetirement()
        {
            Require(_live.RunRetired && LostRetirement != null, "C23 duplicate retirement would overlap a live owner");
            return _captureView.RetireCapture(LostRetirement, CancellationToken.None);
        }

        internal JobSummary ReadAfterRetirementRetry()
        {
            var cut = Cut(30);
            EvidenceReadPage current = ReadSummary(_live.Inventory.Read, Binding, cut);
            Require(current.Summary.Counts.Jobs == 1 && current.Summary.Handoff != null
                && current.Summary.Handoff.Revision == HandoffBoundary.Summary.Handoff.Revision,
                "C23 retirement retry changed accepted membership or the original handoff");
            JobSummary job = ReadJob(_live.Inventory.Read, Binding, AcceptedAnswer.Job, current.Pin, cut).Jobs.Single();
            foreach (HandoffInputObservation original in HandoffInputs)
            {
                ItemSummary item = ReadItem(_live.Inventory.Read, Binding, original.Item.Item, current.Pin, cut);
                Require(!item.RetirementMarked && !item.DeletionEstablished && item.UseSummary != null
                    && item.UseSummary.AllVideoInput == true && item.UseSummary.HasAdmittedStill == false,
                    "C23 identical retirement replay lost an input or added a masking retained use");
            }
            return job;
        }

        internal void ObservePendingSeal()
        {
            _diagnosticHolder = "c23-seal-" + _identity;
            _diagnosticAttempted = true;
            AcquireResult acquired = _live.Writer.Authority.Acquire(new AcquireRequest(Binding, _diagnosticHolder, GrantPurpose.Recovery, Cut(30)), CancellationToken.None);
            if (acquired != null && (acquired.Status == AcquireStatus.Acquired || acquired.Status == AcquireStatus.Existing)) _diagnosticGrant = acquired.Grant;
            Require(_diagnosticGrant != null, "C23 pending-seal diagnostic did not acquire actual Recovery authority");
            Exception primary = null;
            try { PendingSeal = _live.Inventory.Finalization.SealEvidenceSource(new SealRequest(_diagnosticGrant, Cut(30)), CancellationToken.None); Save("pending-seal", PendingSeal == null ? "null" : PendingSeal.Status + " " + string.Join(",", PendingSeal.NotReady)); }
            catch (Exception failure) { primary = failure; }
            Exception cleanup = null;
            try { ReleaseDiagnostic(); } catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null) throw new AggregateException("C23 seal diagnostic and authority cleanup", primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) throw cleanup;
        }

        private void ReleaseDiagnostic()
        {
            if (!_diagnosticAttempted || _diagnosticEnded) return;
            if (_diagnosticGrant == null)
            {
                AcquireResult reconciled = _live.Writer.Authority.Acquire(new AcquireRequest(Binding, _diagnosticHolder, GrantPurpose.Recovery, Cut(30)), CancellationToken.None);
                if (reconciled != null && (reconciled.Status == AcquireStatus.Acquired || reconciled.Status == AcquireStatus.Existing)) _diagnosticGrant = reconciled.Grant;
                Require(_diagnosticGrant != null, "C23 attempted diagnostic acquisition could not be reconciled");
            }
            DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            do
            {
                ReleaseResult released = _live.Writer.Authority.Release(new ReleaseRequest(_diagnosticGrant, Cut(5)), CancellationToken.None);
                if (released != null && released.Status == AuthorityReleaseStatus.Released)
                {
                    TenureAnswer tenure = _live.Writer.Read.ReadTenure(new ReadTenureRequest(Binding, _diagnosticGrant.Epoch, Cut(5)), CancellationToken.None);
                    Require(tenure != null && tenure.Standing == TenureStanding.Ended, "C23 diagnostic release lacks ended-tenure proof");
                    _diagnosticEnded = true;
                    Note("diagnostic.released epoch=" + _diagnosticGrant.Epoch);
                    return;
                }
                Thread.Sleep(50);
            } while (DateTime.UtcNow < end);
            throw new InvalidOperationException("C23 diagnostic authority remains owed");
        }

        internal void CompleteSameJob()
        {
            Require(_released && _diagnosticEnded, "C23 dispatch would overlap an owned grant");
            _worker = Compose("c23-worker-" + _identity, false);
            using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(120)))
                Dispatch = _worker.Obligations.Dispatch.RunDispatch(new RunDispatchRequest(Storage, TimeSpan.FromMilliseconds(1500), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(60), Binding), cancellation.Token);
            var cut = Cut(30);
            CompletedSummary = ReadSummary(_worker.Inventory.Read, Binding, cut);
            Require(CompletedSummary.Summary.Counts.Jobs == 1, "C23 completion did not establish exactly the accepted job");
            CompletedJob = ReadJob(_worker.Inventory.Read, Binding, AcceptedAnswer.Job, CompletedSummary.Pin, cut).Jobs.Single();
            CompletedForbiddenGap = ReadForbiddenGaps(_worker.Inventory.Read, CompletedSummary, cut);
            Save("completed", Describe(CompletedSummary, CompletedJob));
            if (!string.IsNullOrEmpty(CompletedSummary.Summary.SealedManifestDigest))
            {
                SealedSource = BoundedCooperationReads.Open(_worker.Inventory.Read, new OpenSourceRequest(Binding,
                    CompletedSummary.Summary.SealedManifestDigest, new SourceReadWorkBudget(1024 * 1024), null, cut));
                if (SealedSource.Status == SourceStatus.Opened) ReadSealedFacts(_worker.Inventory.Read, SealedSource.Manifest, cut);
            }
            JobSummary job = CompletedJob;
            if (job != null && job.VerifiedOutput != null)
            {
                VerifiedPayload = _worker.Inventory.Read.ReadPayload(new PayloadRequest(Binding, job.VerifiedOutput, 0, job.VerifiedOutput.Length + 1, Cut(30)), CancellationToken.None);
                if (VerifiedPayload != null && VerifiedPayload.Status == PayloadStatus.Bytes) File.WriteAllBytes(Path.Combine(Root, "verified.mp4"), VerifiedPayload.Bytes.ToArray());
            }
        }

        internal void NoteCaptureStart(StartCaptureRequest request) { lock (_journalGate) { LiveGrant = request.Grant; Stamp("capture.start"); } }
        internal long EnterRetirement(RetireCaptureRequest request)
        {
            lock (_journalGate)
            {
                Require(_activeCourse == 0, "C23 observed overlapping capture retirement calls");
                _activeCourse = ++_course;
                _activeRequest = request;
                _retirementThread = Thread.CurrentThread.ManagedThreadId;
                Stamp("retire.enter course=" + _activeCourse + " jobs-before=" + _jobCalls + " terminal=" + (request.Terminal == null ? "none" : request.Terminal.Identity) + " class=" + request.TerminalClass);
                return _activeCourse;
            }
        }
        internal void LeaveRetirement(long course, RetireCaptureAnswer answer, Exception failure)
        {
            lock (_journalGate)
            {
                Require(course == _activeCourse && Thread.CurrentThread.ManagedThreadId == _retirementThread, "C23 retirement journal lost its actual course");
                long at = Stamp("retire.leave course=" + course + " answer=" + (answer == null ? "null" : answer.Status + " transferred=" + answer.WindowsTransferred + " abandoned=" + answer.WindowsAbandoned + " unresolved=" + answer.WindowsUnresolved) + " failure=" + failure);
                if (answer != null && answer.Status == RetireCaptureStatus.Retired) { Retired = answer; RetiredAt = at; }
                _activeCourse = 0;
                _activeRequest = null;
                _retirementThread = 0;
            }
        }
        internal void NoteCandidate() { lock (_journalGate) { _candidateCalls++; Stamp("candidate.call"); } }
        internal void BeforeProducerFence(RetireProducerRequest request) { lock (_journalGate) Stamp("fence.enter source=" + request.Producer.Source + " gaps=" + request.FinalGaps.Length); }
        internal void AfterProducerFence(RetireProducerRequest request, ProducerAnswer answer)
        {
            lock (_journalGate)
            {
                long at = Stamp("fence.leave source=" + request.Producer.Source + " status=" + (answer == null ? "null" : answer.Status.ToString()));
                if (answer == null || (answer.Status != ProducerStatus.Retired && answer.Status != ProducerStatus.Existing)) return;
                if (request.Producer.Source == EvidenceSourceKind.BrowserFrames) { FrameFence = request; FrameFencedAt = at; }
                if (request.Producer.Source == EvidenceSourceKind.ResourceSeries) { ResourceFence = request; ResourceFencedAt = at; }
            }
        }
        internal void BeforeJobAcceptance(JobRequest request)
        {
            lock (_journalGate)
            {
                Require(_activeCourse != 0 && Thread.CurrentThread.ManagedThreadId == _retirementThread, "C23 intake was not inside its actual retirement call");
                _jobCalls++;
                _acceptCourse = _activeCourse;
                Stamp("job.enter course=" + _activeCourse + " job=" + request.JobId);
            }
        }
        internal bool EstablishLostReply(JobRequest request, JobAnswer answer)
        {
            lock (_journalGate) if (_replyDecisionTaken) { Stamp("job.retry-forwarded; no repeated fault or reply loss"); return false; }
            if (answer == null || (answer.Status != AcceptStatus.Accepted && answer.Status != AcceptStatus.Existing) || answer.Job == null) { Note("job.actual-nonaccept " + (answer == null ? "null" : answer.Status.ToString())); return false; }
            EvidenceInventoryOffer fresh = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Storage, TimeProvider.System, _inventoryReadLimits), _live.Record.Read, _live.Writer.WriteTail, _live.Qualifier.Qualification);
            EvidenceReadPage observed = null;
            EvidenceAnswer read = BoundedCooperationReads.Evidence(fresh.Read,
                EvidenceRequest(request.Grant.Binding, EvidenceReadSelection.ForJob(answer.Job), null, request.Cut),
                page => observed = page);
            if (read.Status != EvidenceReadStatus.Ready || observed == null || observed.Jobs.IsDefault || observed.Jobs.Length != 1 || Meaning(request) != Meaning(observed.Jobs[0]) || Reference(answer.Job) != Reference(observed.Jobs[0].Job))
            {
                Note("job.durable-witness-unestablished; actual answer forwarded");
                return false;
            }
            lock (_journalGate)
            {
                Require(_activeCourse == _acceptCourse && Thread.CurrentThread.ManagedThreadId == _retirementThread, "C23 durable witness escaped its actual retirement course");
                _replyDecisionTaken = true;
                AcceptedRequest = request;
                AcceptedAnswer = answer;
                DurableWitness = observed;
                LostRetirement = _activeRequest;
                Stamp("job.actual-durable-witness course=" + _activeCourse + " actual=" + answer.Status + " ref=" + Reference(answer.Job));
            }
            Save("accepted", "pin=" + observed.Pin.Revision + " job=" + Reference(observed.Jobs[0].Job) + " " + Meaning(observed.Jobs[0]));
            lock (_journalGate)
            {
                if (_failAfterDurableWitness) { _injected = new InvalidDataException("C23 post-durable-accept setup probe"); Stamp("setup.probe-after-durable-witness"); throw _injected; }
                _lostReplies++;
                LostAt = Stamp("job.reply-lost course=" + _activeCourse);
            }
            return true;
        }

        private void ThrowProbe() { Exception failure; lock (_journalGate) failure = _injected; if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw(); }

        private List<Exception> Cleanup()
        {
            var failures = new List<Exception>();
            Try(failures, EndAndRelease);
            Try(failures, RetireRun);
            Try(failures, ReleaseDiagnostic);
            if (Frames != null) Try(failures, () => { FrameRetireAnswer retired = Frames.RetireFrames(new RetireFramesRequest(Binding, null)); Require(retired.Status == FrameRetireStatus.Retired, "C23 frame sink is still acting"); });
            foreach (Participant p in _participants.AsEnumerable().Reverse())
            {
                if (p.Video != null) Try(failures, () =>
                {
                    DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                    VideoRetirement retired;
                    do { retired = p.Video.Retirement.Retire(Cut(5), CancellationToken.None); if (retired.Status == VideoRetirementStatus.Retired) { Note("cleanup.video-retired holder=" + p.Holder); return; } Thread.Sleep(50); } while (DateTime.UtcNow < end);
                    throw new InvalidOperationException("C23 native video owner remains owed");
                });
                if (p.Qualifier != null) Try(failures, () => { Require(p.Qualifier.Retirement.Retire(Cut(30), CancellationToken.None) == QualificationRetirement.Retired, "C23 qualifier remains owed"); Note("cleanup.qualifier-retired holder=" + p.Holder); });
                if (p.Browser != null && Binding != null) Try(failures, () =>
                {
                    BrowserRetireAnswer retired = p.Browser.Sessions.RetireBrowser(new RetireBrowserRequest(Binding, new OwnedScope(Binding.ExecutionId, OwnedScopeKind.Execution), Cut(10)), CancellationToken.None);
                    Require(retired != null && retired.Status == BrowserRetireStatus.Retired && retired.PageUsesActing == 0 && retired.OutstandingOperations == 0 && retired.StillOwned.IsEmpty, "C23 browser owner remains owed");
                    Note("cleanup.browser-retired holder=" + p.Holder);
                });
                if (p.Obligations != null) Try(failures, () => { Require(p.Obligations.KickRetirement.Retire(Cut(10), CancellationToken.None).Status == KickRetireStatus.Retired, "C23 kick acquisition tail remains owed"); Note("cleanup.kick-retired holder=" + p.Holder); });
                if (p.Owned != null) Try(failures, () => { Require(p.Owned.Retirement.Retire(Cut(10), CancellationToken.None) == AcquisitionRetirementStatus.Retired, "C23 owned-process acquisition tail remains owed"); Note("cleanup.processes-retired holder=" + p.Holder); });
            }
            Note("cleanup.count=" + failures.Count);
            return failures;
        }

        internal PayloadAnswer ReadAfterCompletion(EvidenceReference item) { return _worker.Inventory.Read.ReadPayload(new PayloadRequest(Binding, item, 0, item.Length + 1, Cut(30)), CancellationToken.None); }
        internal static string HashBytes(ImmutableArray<byte> bytes) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant(); }
        private static void Try(List<Exception> failures, Action action) { try { action(); } catch (Exception failure) { failures.Add(failure); } }
        private void Note(string value) { lock (_journalGate) Stamp(value); }
        private long Stamp(string value) { _journal.Add((++_event).ToString(CultureInfo.InvariantCulture) + " thread=" + Thread.CurrentThread.ManagedThreadId + " " + value); return _event; }
        private void Save(string name, string text)
        {
            if (Root == null) return;
            lock (_journalGate)
            {
                File.WriteAllText(Path.Combine(Root, name + ".txt"), text ?? "null", new UTF8Encoding(false));
                File.WriteAllLines(Path.Combine(Root, "journal.txt"), _journal, new UTF8Encoding(false));
            }
        }
        private ObservationTime Clock() { ClockReading read = _live.Host.ReadClock(); Require(read != null && read.Observed != null, "C23 host clock is unavailable"); return read.Observed; }
        internal static MonotonicCut Cut(int seconds) { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }
        private static ReadEvidenceRequest EvidenceRequest(ExecutionBinding binding, EvidenceReadSelection selection,
            InventoryReadPin pin, MonotonicCut cut)
        {
            return new ReadEvidenceRequest(binding, pin == null ? null : new InventoryReadExpectation(pin, 0),
                selection, 0, new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, cut);
        }
        private static EvidenceReadPage ReadSummary(IEvidenceRead source, ExecutionBinding binding, MonotonicCut cut)
        {
            EvidenceReadPage page = null;
            EvidenceAnswer answer = BoundedCooperationReads.Evidence(source,
                EvidenceRequest(binding, EvidenceReadSelection.ForSummary(), null, cut), current => page = current);
            Require(answer.Status == EvidenceReadStatus.Ready && page != null && page.Summary != null, "C23 complete inventory summary unavailable: " + answer.Status);
            return page;
        }
        private static EvidenceReadPage ReadJob(IEvidenceRead source, ExecutionBinding binding, JobRef job,
            InventoryReadPin pin, MonotonicCut cut)
        {
            EvidenceReadPage page = null;
            EvidenceAnswer answer = BoundedCooperationReads.Evidence(source,
                EvidenceRequest(binding, EvidenceReadSelection.ForJob(job), pin, cut), current => page = current);
            Require(answer.Status == EvidenceReadStatus.Ready && page != null && !page.Jobs.IsDefault && page.Jobs.Length == 1
                && Reference(page.Jobs[0].Job) == Reference(job), "C23 full qualified job unavailable: " + answer.Status);
            return page;
        }
        private static ItemSummary ReadItem(IEvidenceRead source, ExecutionBinding binding, EvidenceReference item,
            InventoryReadPin pin, MonotonicCut cut)
        {
            ItemSummary found = null;
            EvidenceAnswer answer = BoundedCooperationReads.Evidence(source,
                EvidenceRequest(binding, EvidenceReadSelection.ForItem(item), pin, cut), page =>
                {
                    Require(!page.Items.IsDefault && page.Items.Length == 1, "C23 exact item knowledge missing");
                    found = page.Items[0];
                });
            Require(answer.Status == EvidenceReadStatus.Ready && found != null && Reference(found.Item) == Reference(item), "C23 full qualified item unavailable: " + answer.Status);
            return found;
        }
        private bool ReadForbiddenGaps(IEvidenceRead source, EvidenceReadPage summary, MonotonicCut cut)
        {
            Require(summary.Summary.Counts.Gaps.HasValue, "C23 gap count is unknown");
            long count = 0;
            bool forbidden = false;
            EvidenceAnswer answer = BoundedCooperationReads.Evidence(source,
                EvidenceRequest(Binding, EvidenceReadSelection.ForGaps(), summary.Pin, cut), page =>
                {
                    Require(!page.Gaps.IsDefault, "C23 gap ledger is missing");
                    Require(page.FromIndex == count, "C23 gap page changed its source position");
                    foreach (EvidenceGap gap in page.Gaps)
                    {
                        Require(++count <= 64 && gap != null, "C23 closed gap corpus exceeded its observation allowance");
                        forbidden |= gap.Kind == GapKind.CandidateRefused || gap.Kind == GapKind.ExpectedRecordMissing || gap.Kind == GapKind.DeliveryUnconfirmed;
                    }
                });
            Require(answer.Status == EvidenceReadStatus.Ready && count == summary.Summary.Counts.Gaps.Value, "C23 pinned gap observation incomplete");
            return forbidden;
        }

        // [Constraint] This observer runs only after the real handoff committed. Its separate finite read allowance
        //   never replaces the subject request/cut. The first observation either establishes THAT returned revision
        //   or preserves its failure; no later-current retry can manufacture the missing boundary witness.
        internal void ObserveHandoff(IEvidenceRead reader, HandoffRequest request, HandoffAnswer answer)
        {
            if (answer == null || (answer.Status != HandoffStatus.Bound && answer.Status != HandoffStatus.Existing)) return;
            lock (_journalGate) { if (_handoffObservationAttempted) return; _handoffObservationAttempted = true; }
            try
            {
                Require(answer.Handoff != null && AcceptedRequest != null && AcceptedAnswer != null, "C23 handoff returned no closed accepted basis");
                var observationCut = Cut(30);
                EvidenceReadPage summary = ReadSummary(reader, request.Grant.Binding, observationCut);
                Require(summary.Pin.Revision == answer.Handoff.Revision && summary.Summary.Handoff != null
                    && summary.Summary.Handoff.Revision == answer.Handoff.Revision
                    && summary.Summary.Handoff.TerminalIdentity == answer.Handoff.TerminalIdentity
                    && summary.Summary.Handoff.BoundEpoch == answer.Handoff.BoundEpoch,
                    "C23 actual returned handoff revision has no exact offered pin");
                Require(answer.Handoff.FrozenJobCount == 1 && summary.Summary.Counts.Jobs == 1,
                    "C23 handoff did not freeze exactly the independently submitted job");
                JobSummary job = ReadJob(reader, request.Grant.Binding, AcceptedAnswer.Job, summary.Pin, observationCut).Jobs.Single();
                Require(Reference(job.Job) == Reference(AcceptedAnswer.Job) && Meaning(job) == Meaning(AcceptedRequest),
                    "C23 exact handoff membership/windows differ from the submitted acceptance");
                Require(!job.Windows.IsDefault && job.Windows.Length == AcceptedRequest.Windows.Length, "C23 handoff window knowledge changed");
                int frameCount = 0;
                foreach (JobWindow window in job.Windows)
                {
                    Require(window != null && !window.Frames.IsDefault, "C23 submitted frame knowledge missing");
                    frameCount = checked(frameCount + window.Frames.Length);
                    Require(frameCount <= 400, "C23 submitted inputs exceeded the declared capture corpus");
                }
                var inputs = new HandoffInputObservation[frameCount];
                int at = 0;
                foreach (JobFrame frame in job.Windows.SelectMany(window => window.Frames))
                {
                    ItemSummary item = ReadItem(reader, request.Grant.Binding, frame.Item, summary.Pin, observationCut);
                    var uses = new List<ItemUse>();
                    EvidenceAnswer useAnswer = BoundedCooperationReads.Evidence(reader,
                        EvidenceRequest(request.Grant.Binding, EvidenceReadSelection.ForItemUses(frame.Item), summary.Pin, observationCut), page =>
                        {
                            Require(!page.ItemUses.IsDefault, "C23 input use knowledge missing");
                            Require(page.FromIndex == uses.Count, "C23 input use page changed its ordinal");
                            foreach (ItemUse use in page.ItemUses)
                            {
                                Require(uses.Count < AcceptedRequest.Windows.Length, "C23 input acquired a use outside the submitted closed windows");
                                uses.Add(use);
                            }
                        });
                    Require(useAnswer.Status == EvidenceReadStatus.Ready && uses.Count > 0 && item.UseSummary != null
                        && item.UseSummary.Standing == ItemUseSetStanding.Present && item.UseSummary.Count == uses.Count
                        && item.UseSummary.AllVideoInput == true && item.UseSummary.HasAdmittedStill == false,
                        "C23 complete use census cannot exclude another retention reason");
                    foreach (ItemUse use in uses)
                        Require(use != null && use.Role == ItemRole.VideoInput && use.Requirement == EvidenceRequirement.Required
                            && use.TriggerClass == AcceptedRequest.TriggerClass
                            && AcceptedRequest.Windows.Any(window => window.WindowId == use.WindowId)
                            && use.Command != null && use.Command.ExecutionId == _submittedCommand.ExecutionId
                            && use.Command.AdmissionId == _submittedCommand.AdmissionId && use.Command.Sequence == _submittedCommand.Sequence,
                            "C23 an input use differs from the submitted command/window or masks the pending pin");
                    int submittedUses = 0;
                    foreach (JobWindow submitted in AcceptedRequest.Windows)
                        if (submitted.Frames.Any(input => Reference(input.Item) == Reference(frame.Item)))
                        {
                            submittedUses++;
                            Require(uses.Count(use => use.WindowId == submitted.WindowId) == 1,
                                "C23 input lost or duplicated a submitted window's use at handoff");
                        }
                    Require(uses.Count == submittedUses, "C23 complete uses differ from independently submitted window membership");
                    Require(!item.RetirementMarked && !item.DeletionEstablished, "C23 input was retired at the handoff boundary");
                    inputs[at++] = new HandoffInputObservation { Item = item, Uses = uses.ToArray() };
                }
                Require(summary.Summary.Counts.Producers.HasValue, "C23 producer count is unknown");
                int producers = 0;
                bool retired = true;
                EvidenceAnswer producerAnswer = BoundedCooperationReads.Evidence(reader,
                    EvidenceRequest(request.Grant.Binding, EvidenceReadSelection.ForProducers(), summary.Pin, observationCut), page =>
                    {
                        Require(!page.Producers.IsDefault, "C23 producer ledger is missing");
                        Require(page.FromIndex == producers, "C23 producer page changed its source position");
                        foreach (ProducerSummary producer in page.Producers)
                        {
                            Require(++producers <= 2 && producer != null, "C23 closed capture acquired an unexpected producer");
                            retired &= producer.Standing == ProducerStanding.Retired;
                        }
                    });
                Require(producerAnswer.Status == EvidenceReadStatus.Ready && producers == summary.Summary.Counts.Producers.Value,
                    "C23 pinned producer observation incomplete");
                bool forbidden = ReadForbiddenGaps(reader, summary, observationCut);
                HandoffBoundary = summary;
                PendingJob = job;
                HandoffInputs = inputs;
                PendingProducerCount = producers;
                PendingProducersRetired = retired;
                PendingForbiddenGap = forbidden;
                Note("handoff.boundary pin=" + summary.Pin.Revision + " returned=" + answer.Handoff.Revision + " input-count=" + inputs.Length + " subject-cut=" + request.Cut.EntryTimestamp + " observation-cut=" + observationCut.EntryTimestamp);
            }
            catch (Exception failure) { _handoffObservationFailure = failure; Note("handoff.boundary-unestablished " + failure); }
        }

        private void ReadSealedFacts(IEvidenceRead reader, SourceManifest manifest, MonotonicCut cut)
        {
            Require(manifest != null && manifest.Counts.Jobs == 1, "C23 sealed job membership is unknown or changed");
            int jobs = 0;
            SourcePageAnswer jobAnswer = BoundedCooperationReads.Source(reader,
                new ReadSourcePageRequest(manifest.Reference, SealedSourceList.Jobs, 0, new SourceReadPageBudget(1, 1024 * 1024),
                    new SourceReadWorkBudget(1024 * 1024), null, cut), page =>
                    {
                        Require(!page.Jobs.IsDefault, "C23 sealed job ledger missing");
                        Require(page.FromIndex == jobs, "C23 sealed job page changed its ordinal");
                        foreach (SealedJob job in page.Jobs) { Require(++jobs == 1, "C23 sealed an additional job"); SealedJob = job; }
                    });
            Require(jobAnswer.Status == SourcePageStatus.Page && jobs == 1, "C23 complete sealed job read unavailable");
            Require(manifest.Counts.Triggers.HasValue, "C23 sealed trigger count unknown");
            long triggers = 0;
            int matches = 0;
            SourcePageAnswer triggerAnswer = BoundedCooperationReads.Source(reader,
                new ReadSourcePageRequest(manifest.Reference, SealedSourceList.Triggers, 0, new SourceReadPageBudget(1, 1024 * 1024),
                    new SourceReadWorkBudget(1024 * 1024), null, cut), page =>
                    {
                        Require(!page.Triggers.IsDefault, "C23 sealed trigger ledger missing");
                        Require(page.FromIndex == triggers, "C23 sealed trigger page changed its ordinal");
                        foreach (TriggerFact trigger in page.Triggers)
                        {
                            Require(++triggers <= 64 && trigger != null, "C23 closed trigger corpus exceeded its observation allowance");
                            if (trigger.TriggerId == CompletedJob.Job.TriggerId) { matches++; SealedTrigger = trigger; }
                        }
                    });
            Require(triggerAnswer.Status == SourcePageStatus.Page && triggers == manifest.Counts.Triggers.Value && matches == 1,
                "C23 complete sealed trigger relation unavailable or ambiguous");
        }
        internal ItemSummary ReadCompletedInput(EvidenceReference item)
        { return ReadItem(_worker.Inventory.Read, Binding, item, CompletedSummary.Pin, Cut(30)); }
        internal sealed class HandoffInputObservation
        {
            internal ItemSummary Item;
            internal ItemUse[] Uses;
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b) { return a != null && b != null && a.Root.Identity == b.Root.Identity && a.ExecutionId == b.ExecutionId && a.ActivationId == b.ActivationId; }
        internal static string Reference(JobRef job) { return job == null ? "null" : job.ExecutionId + "/" + job.JobId + "/" + job.TriggerId + "/" + job.AcceptedRevision; }
        internal static string Reference(EvidenceReference item) { return item == null ? "null" : item.ExecutionId + "/" + item.ItemId + "/" + item.InventoryRevision + "/" + item.Generation + "/" + item.Length + "/" + item.Sha256; }
        internal static string Meaning(JobRequest job) { return Meaning(job.Producer, job.JobId, job.TriggerId, job.TriggerClass, job.Windows, job.Specification); }
        internal static string Meaning(JobSummary job) { return Meaning(job.Producer, job.Job.JobId, job.Job.TriggerId, job.TriggerClass, job.Windows, job.Specification); }
        private static string Meaning(ProducerRef producer, string jobId, string triggerId, TriggerClass triggerClass, ImmutableArray<JobWindow> windows, VideoSpecification spec)
        {
            var text = new StringBuilder();
            text.Append(producer.ExecutionId).Append('|').Append(producer.ProducerId).Append('|').Append(producer.Source).Append('|').Append(producer.Generation).Append('|').Append(jobId).Append('|').Append(triggerId).Append('|').Append(triggerClass);
            text.Append(" spec=").Append(spec.Width).Append(',').Append(spec.Height).Append(',').Append(spec.FramesPerSecond).Append(',').Append(spec.TargetBitsPerSecond).Append(',').Append(spec.MaxVideoBytes).Append(',').Append(spec.QueueFrames).Append(',').Append(spec.QueueBytes).Append(',').Append(spec.MaxVideoJobs);
            foreach (JobWindow window in windows)
            {
                text.Append(" window=").Append(window.WindowId).Append('|').Append(Time(window.From)).Append('|').Append(Time(window.To)).Append('|').Append(window.Clamped);
                foreach (JobFrame frame in window.Frames)
                {
                    SourceOccurrence occurrence = frame.Occurrence;
                    text.Append(" frame=").Append(Reference(frame.Item)).Append('|').Append(occurrence.OccurrenceId).Append('|').Append(occurrence.Held).Append('|').Append(Time(occurrence.Captured)).Append('|').Append(occurrence.Binding.Length).Append('|').Append(occurrence.Binding.Sha256);
                    text.Append(" session=").Append(occurrence.Session == null ? "none" : occurrence.Session.SessionId + "/" + occurrence.Session.Occurrence);
                }
                foreach (EvidenceGap gap in window.Missing) text.Append(" missing=").Append(gap.GapId).Append('|').Append(gap.Kind).Append('|').Append(gap.Requirement).Append('|').Append(Time(gap.From)).Append('|').Append(Time(gap.To));
            }
            return text.ToString();
        }
        private static string Time(ObservationTime time) { return time == null ? "null" : time.SourceKnown + "/" + time.SourceTick + "/" + time.ReceiptTick + "/" + time.ClockDomain + "/" + time.UtcDisposition + "/" + time.UtcBefore.ToString("o") + "/" + time.UtcAfter.ToString("o") + "/" + time.Shape + "/" + time.Precision.Ticks; }
        private static string Describe(EvidenceReadPage page, JobSummary job)
        {
            EvidenceSummary snapshot = page.Summary;
            var text = new StringBuilder("revision=" + page.Pin.Revision + " stage=" + snapshot.Stage + " manifest=" + snapshot.SealedManifestDigest + " completeness=" + snapshot.Completeness + "\n");
            text.AppendLine("job=" + Reference(job.Job) + " disposition=" + job.Disposition + " pending=" + job.Pending + " output=" + Reference(job.VerifiedOutput) + " " + Meaning(job));
            text.AppendLine("producers=" + snapshot.Counts.Producers + " gaps=" + snapshot.Counts.Gaps + " open-cleanup=" + snapshot.Counts.OpenCleanup);
            if (snapshot.Handoff != null) text.AppendLine("handoff=" + snapshot.Handoff.TerminalIdentity + " epoch=" + snapshot.Handoff.BoundEpoch + " frozen-jobs=" + snapshot.Handoff.FrozenJobCount);
            return text.ToString();
        }
        private static byte[] CreateJpeg()
        {
            using (var image = new Bitmap(Width, Height))
            using (var bytes = new MemoryStream())
            {
                using (Graphics graphics = Graphics.FromImage(image)) { graphics.Clear(Color.CornflowerBlue); graphics.FillRectangle(Brushes.Gold, 20, 20, 100, 80); }
                image.Save(bytes, ImageFormat.Jpeg);
                return bytes.ToArray();
            }
        }
        private string[] Settings()
        {
            return new[] { "MEGA-EVIDENCE-SETTINGS-V1", "schema=" + EvidenceSettingsSchema.Current, "frame-cadence-ms=250", "frame-width=320", "frame-height=240", "jpeg-quality=60", "max-jpeg-bytes=196608", "lead-in-ms=10000", "active-protection-maximum-ms=90000", "max-frames-per-window=400", "max-windows=4", "max-execution-frames=400", "evidence-byte-bound=268435456", "required-reserve-bytes=0", "sample-cadence-ms=1000", "max-owed-records=64", "video-width=320", "video-height=240", "video-fps=4", "video-target-bits-per-second=400000", "max-video-bytes=33554432", "video-queue-frames=8", "video-queue-bytes=4194304", "max-video-jobs=4", "admission-start-below-cpu-percent=99", "admission-pause-at-cpu-percent=100", "admission-exclusion-scope=c23-" + _identity, "admission-worker-idle-bound-ms=1500", "obligation=FailureVideo,Required,ExecutionTimeout", "end" };
        }

        private sealed class Participant
        {
            internal string Holder;
            internal SingleExecutionWriterOffer Writer;
            internal ExecutionRecordOffer Record;
            internal IHostObservation Host;
            internal OwnedProcessesOffer Owned;
            internal EvidenceBytesOffer Qualifier;
            internal EvidenceInventoryOffer Inventory;
            internal SealedReviewBundlesOffer Publication;
            internal EvidenceVideosOffer Video;
            internal ExecutionObligationsOffer Obligations;
            internal IPolicyResolutionRead Policy;
            internal ICaptureControl Capture;
            internal BrowserSessionsOffer Browser;
            internal IRunControl RunControl;
            internal bool RunRetired;
        }
    }
}
