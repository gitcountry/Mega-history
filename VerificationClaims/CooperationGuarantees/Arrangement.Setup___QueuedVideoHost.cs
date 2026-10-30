// ◆ One host's worth of real public boxes over the shared data root, composed the way the shipping live host and the
//   shared worker root compose them, with a browserless frame source and a recording kick; owns its checked retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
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
    // [Constraint] Real boxes, through their public factories and offers: the owned-process, host, settings, writer,
    //   record, byte-qualifier, inventory, publication, capture, video, obligations (handoff, recovery, dispatch) and
    //   live-execution boxes, each constructed once for this host as a shipping process root would. Disclosed
    //   stand-ins: the browser box is constructed but never launches (its image names no browser, and no authored line
    //   runs), its frame stream is ScriptedFrameSource, and the obligations offer the live control receives carries a
    //   RecordingWorkKick in place of the shipping kick, so no worker process is launched; the shipping worker is
    //   replaced by an in-process call of the real RunDispatch on another QueuedVideoHost. A case may wrap the
    //   video-job port (HoldingVideoJobs) or the evidence read (HoldingPayloadRead) the video box receives, and may
    //   record what the live control tells capture at retirement (RecordingCaptureControl) and what capture asks the
    //   inventory to accept (RecordingCaptureJobs), both forwarding unchanged;
    //   every other owner receives the real inventory and capture.
    //   Construction acquires nothing; Cleanup returns every failure for the assertion to combine with its primary
    //   failure.
    internal sealed class QueuedVideoHost
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly QueuedVideoParticipants _participants;
        private readonly string _holder;
        // [Constraint] Explicit finite TEST proposal; same producer-limit objects reach ER/EI and the encoder.
        //   Opaque native reserve is an assumption to qualify, not a measured heap or shipping allowance.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));
        private readonly SourceReadAdmissionLimits _inventoryReadLimits = new SourceReadAdmissionLimits(4,
            16L * 1024 * 1024, 64L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));
        private readonly EncoderMemoryProfile _encoderMemory = new EncoderMemoryProfile(256L * 1024 * 1024, 32L * 1024 * 1024);
        private readonly PublicationReadAdmissionLimits _publicationReadLimits = new PublicationReadAdmissionLimits(2,
            8L * 1024 * 1024, 16L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));
        internal PublicationReadWorkBudget PublicationWork { get; } = new PublicationReadWorkBudget(1024 * 1024);
        private bool _runRetired, _browserRetired, _processesRetired, _videoRetired, _qualifierRetired, _kickRetired, _framesRetired;

        internal QueuedVideoHost(QueuedVideoParticipants participants, string holder)
        {
            _participants = participants;
            _holder = holder;
        }

        internal IHostObservation Host { get; private set; }
        internal OwnedProcessesOffer Owned { get; private set; }
        internal SingleExecutionWriterOffer Writer { get; private set; }
        internal ExecutionRecordOffer Record { get; private set; }
        internal EvidenceBytesOffer Qualifier { get; private set; }
        internal EvidenceInventoryOffer Inventory { get; private set; }
        internal SealedReviewBundlesOffer Publication { get; private set; }
        internal BrowserSessionsOffer Browser { get; private set; }
        internal ScriptedFrameSource Frames { get; private set; }
        internal ICaptureControl Capture { get; private set; }
        // [Constraint] both null unless this host was composed to record capture retirement and its job acceptance.
        internal RecordingCaptureControl CaptureRecord { get; private set; }
        internal RecordingCaptureJobs CaptureJobsRecord { get; private set; }
        internal EvidenceVideosOffer Video { get; private set; }
        internal ExecutionObligationsOffer Obligations { get; private set; }
        internal RecordingWorkKick Kick { get; private set; }
        internal RecordingScriptStop Stop { get; private set; }
        internal IRunControl Run { get; private set; }

        internal void Compose(Func<IVideoJobs, IVideoJobs> encoderJobsView, Func<IEvidenceRead, IEvidenceRead> encoderReadView, bool recordCapture)
        {
            TimeProvider time = TimeProvider.System;
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(time, null));
            Host = HostMachineBox.Create(new HostMachineOptions(time, HostMachineBox.CreateClockContextSource().Acquire()));
            IPolicyResolutionRead policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(_participants.Settings, time));
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(_participants.Storage, time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(_participants.Storage, time, _historyReadLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64), 8), Writer.WriteTail);
            Qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(_participants.VideoScratch, time));
            Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(_participants.Storage, time, _inventoryReadLimits), Record.Read, Writer.WriteTail, Qualifier.Qualification);
            long publicationBytes = checked(5 * _inventoryReadLimits.MaxStateBytesPerRead + 2L * 1024 * 1024
                + 2048 * 16 + 5 * 81920 + 65536 + 16L * _participants.PublicationRoot.Length);
            Publication = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(_participants.PublicationRoot, time,
                _publicationReadLimits, new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024),
                _inventoryReadLimits.MaxStateBytesPerRead, 1, publicationBytes, publicationBytes, 16), Inventory.Read, Writer.WriteTail);
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(Path.Combine(_participants.Root, "no-browser.exe"), _participants.BrowserProfiles, 800, 600), time), Owned.Control, Host, Record.Effects);
            Frames = new ScriptedFrameSource(Host, QueuedVideoImages.Jpeg, QueuedVideoImages.Width, QueuedVideoImages.Height, TimeSpan.FromMilliseconds(250));
            var captureOptions = new BrowserFramesAndResourceSamplesOptions(_participants.Frames, time);
            CaptureJobsRecord = recordCapture ? new RecordingCaptureJobs(Inventory.Jobs) : null;
            ICaptureControl capture = BrowserFramesAndResourceSamplesBox.Create(captureOptions, Inventory.Intake, (IVideoJobs)CaptureJobsRecord ?? Inventory.Jobs, Frames, Host, Owned.Read, Record.Invocations, Writer.Read, Writer.WriteTail);
            CaptureRecord = recordCapture ? new RecordingCaptureControl(capture) : null;
            Capture = CaptureRecord ?? capture;
            Video = EvidenceVideosBox.Create(new EvidenceVideosOptions(_participants.VideoScratch, _participants.VideoExclusion, time,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 64),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024),
                _historyReadLimits, _inventoryReadLimits, _encoderMemory), encoderJobsView == null ? Inventory.Jobs : encoderJobsView(Inventory.Jobs),
                encoderReadView == null ? Inventory.Read : encoderReadView(Inventory.Read), Record.Read, Host, Owned.Read);
            ExecutionObligationsOffer shipping = ExecutionObligationsBox.Create(new ExecutionObligationsOptions(new WorkerLaunchTerms(TimeSpan.FromSeconds(5)), _participants.DispatchExclusion, time,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16),
                new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), PublicationWork, 2, 4),
                Record, Writer, Inventory, Video.Processing, Publication, BrowserFramesAndResourceSamplesBox.CreateCleanup(captureOptions, Writer.WriteTail), Owned.Control, Owned.Independent, Host);
            Kick = new RecordingWorkKick();
            Obligations = new ExecutionObligationsOffer(shipping.Handoff, shipping.Recovery, Kick, shipping.KickRetirement, shipping.Dispatch);
            Stop = new RecordingScriptStop();
            Run = LiveExecutionBox.Create(new LiveExecutionOptions(_holder, time,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16)),
                Record, Writer.Authority, policy, Browser.Sessions, Browser.Effects, Capture, Obligations.Handoff, Obligations.Kick, Owned.Control, Owned.Read, Host);
        }

        internal string Holder { get { return _holder; } }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        // [Constraint] This test process, identified by the real owned-process reader, is the runner whose liveness the
        //   live control observes (it stays alive for the whole case).
        internal ProcessRef Runner()
        {
            OwnedMembers members = Owned.Read.ReadMembers(new OwnedScope("queued-video-runner", OwnedScopeKind.Execution));
            if (members == null || members.Self == null) throw new InvalidOperationException("the real owned-process reader did not identify this process");
            return members.Self;
        }

        internal RunActivationRequest Activation(string invocation, RunnerPredecessor predecessor, TimeSpan duration)
        {
            return new RunActivationRequest(invocation, new ExternalReferences("run-" + invocation, "test-" + invocation, "attempt-1"), true, duration, false, 4, Runner(), predecessor, Cut(TimeSpan.FromSeconds(30)));
        }

        // [Constraint] Retires what this host's boxes own, each once established: the live control (until it owns
        //   nothing), the browser box, the owned-process activity, the video encoder's native tail, the byte
        //   qualifier's and the kick's. A failure is returned, never swallowed, and a repeated call re-attempts only
        //   what is not yet established.
        internal Exception Cleanup()
        {
            var failures = new List<Exception>();
            if (Run != null && Binding != null && !Released && !_runRetired) Attempt(failures, EndAndRelease);
            if (Run != null && !_runRetired) Attempt(failures, () =>
            {
                DateTime end = DateTime.UtcNow + Watchdog;
                RunRetireAnswer retired;
                do { retired = Run.Retire(new RunRetireRequest(Cut(TimeSpan.FromSeconds(5))), CancellationToken.None); }
                while (retired.Status != RunRetireStatus.Retired && DateTime.UtcNow < end);
                if (retired.Status != RunRetireStatus.Retired) throw new InvalidOperationException("the live control still owns work: " + retired.Status);
                _runRetired = true;
            });
            if (Frames != null && !_framesRetired) Attempt(failures, () =>
            {
                ClockReading cutoff = Host.ReadClock();
                DateTime end = DateTime.UtcNow + Watchdog;
                FrameRetireAnswer retired;
                do
                {
                    retired = Frames.RetireFrames(new RetireFramesRequest(Binding, cutoff == null ? null : cutoff.Observed));
                    if (retired.Status != FrameRetireStatus.Retired) Thread.Sleep(50);
                } while (retired.Status != FrameRetireStatus.Retired && DateTime.UtcNow < end);
                if (retired.Status != FrameRetireStatus.Retired) throw new InvalidOperationException("the frame source did not join: " + retired.Status);
                _framesRetired = true;
            });
            if (Browser != null && !_browserRetired) Attempt(failures, () =>
            {
                if (Binding != null)
                {
                    BrowserRetireAnswer retired = Browser.Sessions.RetireBrowser(new RetireBrowserRequest(Binding, new OwnedScope(Binding.ExecutionId, OwnedScopeKind.Execution), Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
                    if (retired.Status != BrowserRetireStatus.Retired || retired.PageUsesActing != 0 || retired.OutstandingOperations != 0 || !retired.StillOwned.IsEmpty) throw new InvalidOperationException("browser cleanup remains owed: " + retired.Status);
                }
                _browserRetired = true;
            });
            if (Obligations != null && !_kickRetired) Attempt(failures, () =>
            {
                KickRetireAnswer retired = Obligations.KickRetirement.Retire(Cut(TimeSpan.FromSeconds(5)), CancellationToken.None);
                if (retired.Status != KickRetireStatus.Retired) throw new InvalidOperationException("kick retirement remains owed");
                _kickRetired = true;
            });
            if (Owned != null && !_processesRetired) Attempt(failures, () =>
            {
                if (Owned.Retirement.Retire(Cut(TimeSpan.FromSeconds(5)), CancellationToken.None) != AcquisitionRetirementStatus.Retired) throw new InvalidOperationException("owned-process activity cleanup remains owed");
                _processesRetired = true;
            });
            if (Video != null && !_videoRetired) Attempt(failures, () =>
            {
                DateTime end = DateTime.UtcNow + Watchdog;
                VideoRetirement retired;
                do { retired = Video.Retirement.Retire(Cut(TimeSpan.FromSeconds(5)), CancellationToken.None); }
                while (retired.Status != VideoRetirementStatus.Retired && DateTime.UtcNow < end);
                if (retired.Status != VideoRetirementStatus.Retired) throw new InvalidOperationException("video encoder tail remains owed: " + retired.Status);
                _videoRetired = true;
            });
            if (Qualifier != null && !_qualifierRetired) Attempt(failures, () =>
            {
                if (Qualifier.Retirement.Retire(Cut(TimeSpan.FromSeconds(30)), CancellationToken.None) != QualificationRetirement.Retired) throw new InvalidOperationException("qualification retirement remains owed");
                _qualifierRetired = true;
            });
            return failures.Count == 0 ? null : new AggregateException("queued-video host cleanup failed", failures);
        }

        // [Constraint] the binding of the one execution this host activated (set by the case when Activate answered).
        internal ExecutionBinding Binding { get; set; }

        // [Constraint] set by the case when its execution's release was answered Released.
        internal bool Released { get; set; }

        // [Constraint] A case that failed before releasing its execution leaves the live control owning it. Cleanup
        //   then ends that execution through the same public course a runner would (End until it reports its terminal,
        //   then AwaitRelease) within bounds, so the arrangement's collaborators are released even after a primary
        //   failure; anything that does not release stays reported by the retirement that follows.
        private void EndAndRelease()
        {
            DateTime end = DateTime.UtcNow + Watchdog;
            EndAnswer ended;
            do
            {
                ended = Run.End(new EndRequest(Binding, "cleanup-end", Cut(TimeSpan.FromSeconds(10))), CancellationToken.None);
                if (ended.Status == EndStatus.TerminalReported) break;
                Thread.Sleep(250);
            } while (DateTime.UtcNow < end);
            if (ended.Status != EndStatus.TerminalReported) throw new InvalidOperationException("the unreleased execution could not be ended during cleanup: " + ended.Status);
            ReleaseAnswer released = Run.AwaitRelease(new AwaitReleaseRequest(Binding, ended.Terminal.Identity, Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            if (released.Status != ReleaseStatus.Released) throw new InvalidOperationException("the unreleased execution was not released during cleanup: " + released.Status);
            Released = true;
        }

        private static void Attempt(List<Exception> failures, Action step)
        {
            try { step(); }
            catch (Exception failure) { failures.Add(failure); }
        }
    }
}
