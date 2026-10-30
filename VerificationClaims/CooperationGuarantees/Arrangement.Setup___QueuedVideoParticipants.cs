// ◆ The owned data root, deployed evidence settings and hosts of one queued-video cooperation; owns the root's checked
//   removal after every host's retirement is established.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Construction acquires nothing. Prepare creates only what a deployment provides, the data root and
    //   the publication root and deployed .frames root (required by shipping StartupPaths), and writes settings,
    //   whose resolution must be Resolved before any host is composed (an unresolved policy is a setup failure, never a
    //   degraded run). Every other child of the data root (video scratch, the exclusion directories, browser
    //   profiles) is left for its owner to create, as on a fresh production root. The exclusion's hashed scope file
    //   lives in this case's own VideoExclusion directory, isolating the constant textual scope. CPU thresholds use
    //   the allowed maximum100 to reduce incidental contention; real host admission remains authoritative, including
    //   deferral or pause at an observed100 percent. The root lives under this process's TEMP with short names,
    //   never under
    //   the isolated test output: a staged publication bundle's absolute path is the publication root plus about 180
    //   characters, and a path past the platform limit is answered Unavailable with no reason. The root is removed only
    //   after every host reported its retirement established.
    internal sealed class QueuedVideoParticipants
    {
        internal const int JobWindowFrames = 80;
        private readonly string _root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "qv" + Convert.ToBase64String(Guid.NewGuid().ToByteArray()).TrimEnd('=').Replace('/', '_').Replace('+', '-')));
        private readonly List<QueuedVideoHost> _hosts = new List<QueuedVideoHost>();
        private readonly bool _timeoutFootage;
        private readonly VideoSpecification _video;

        internal QueuedVideoParticipants() : this(false)
        {
        }

        // [Constraint] timeoutFootage adds the required failure video for an execution timeout to the settings, so a
        //   command still running at the deadline is windowed; without it the only footage owed is for a blocking
        //   failure.
        internal QueuedVideoParticipants(bool timeoutFootage) : this(timeoutFootage, null)
        {
        }

        // [Constraint] An instance-only immutable profile, selected before Prepare/activation. Null preserves all
        //   eight historical defaults; no shared settings or another execution's frozen terms are changed.
        internal QueuedVideoParticipants(bool timeoutFootage, VideoSpecification video)
        {
            _timeoutFootage = timeoutFootage;
            _video = video ?? new VideoSpecification(QueuedVideoImages.Width, QueuedVideoImages.Height,
                4, 400000, 33554432, 8, 4194304, 4);
        }

        internal string Root { get { return _root; } }
        internal string DataRoot { get { return Path.Combine(_root, "d"); } }
        internal StorageRoot Storage { get { return new StorageRoot(DataRoot); } }
        internal string Frames { get { return Path.Combine(DataRoot, ".frames"); } }
        internal string VideoScratch { get { return Path.Combine(DataRoot, ".video-scratch"); } }
        internal string VideoExclusion { get { return Path.Combine(DataRoot, ".video-exclusion"); } }
        internal string DispatchExclusion { get { return Path.Combine(DataRoot, ".dispatch-exclusion"); } }
        internal string BrowserProfiles { get { return Path.Combine(DataRoot, ".browser-profiles"); } }
        internal string PublicationRoot { get { return Path.Combine(_root, "p"); } }
        internal string Settings { get { return Path.Combine(_root, "evidence.settings"); } }

        internal void Prepare()
        {
            foreach (string directory in new[] { DataRoot, Frames, PublicationRoot }) Directory.CreateDirectory(directory);
            if (Directory.Exists(VideoScratch)) throw new InvalidOperationException("video scratch must be absent before the first encode");
            File.WriteAllBytes(Settings, SettingsBytes());
            PolicyResolutionResult policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(Settings, TimeProvider.System)).ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            if (policy.Status != PolicyResolutionStatus.Resolved) throw new InvalidOperationException("the deployed evidence settings did not resolve: " + policy.Status);
        }

        // [Constraint] A new host composition over the shared data root, as another process of the product would build
        //   it. The case composes it and owns its use.
        internal QueuedVideoHost NewHost(string holder)
        {
            return NewHost(holder, null);
        }

        internal QueuedVideoHost NewHost(string holder, Func<IVideoJobs, IVideoJobs> encoderJobsView, Func<IEvidenceRead, IEvidenceRead> encoderReadView = null, bool recordCapture = false)
        {
            var host = new QueuedVideoHost(this, holder);
            _hosts.Add(host);
            host.Compose(encoderJobsView, encoderReadView, recordCapture);
            return host;
        }

        // [Constraint] Attempts every host's actual End/release/native retirement before considering files. A primary
        //   or cleanup failure retains its root as evidence; intentional retention is separate from resource cleanup.
        //   With no failure, only fully retired hosts permit removal. The root's full GUID keeps parallel cases apart.
        internal Exception Cleanup(bool retainEvidence = false)
        {
            var failures = new List<Exception>();
            bool retired = true;
            foreach (QueuedVideoHost host in _hosts)
            {
                Exception failure = host.Cleanup();
                if (failure != null)
                {
                    retired = false;
                    failures.Add(failure);
                }
            }
            for (int attempt = 0; retired && !retainEvidence && attempt < 40 && Directory.Exists(_root); attempt++)
            {
                try { Directory.Delete(_root, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
            if (Directory.Exists(_root) && !(retired && retainEvidence)) failures.Add(new InvalidOperationException("owned queued-video root remains: " + _root));
            return failures.Count == 0 ? null : new AggregateException("queued-video cooperation cleanup failed", failures);
        }

        // [Constraint] A cleanup failure never replaces the primary failure: both are kept in one aggregate.
        internal static Exception Combine(Exception primary, Exception cleanup)
        {
            if (primary != null && cleanup != null) return new AggregateException("cooperation assertion and cleanup failed", primary, cleanup);
            return primary ?? cleanup;
        }

        // [Constraint] Frames of 160x120 at 4 per second feed windows of up to 80 frames (the 10 s lead-in and a few
        //   seconds of command); the DEFAULT video is 160x120 at 4 frames per second. An explicit profile replaces
        //   only its eight video terms. The footage owed is a required failure
        //   video for a blocking failure, so a failed command is the one whose window becomes an accepted job; with
        //   timeoutFootage a required failure video for an execution timeout is owed as well, so a command still
        //   running at the deadline is windowed too. Admission thresholds are100 percent (observed100 may defer/pause);
        //   the worker
        //   lingers 1.5 s once idle.
        internal byte[] SettingsBytes()
        {
            var lines = new List<string>
            {
                "MEGA-EVIDENCE-SETTINGS-V1",
                "schema=" + EvidenceSettingsSchema.Current,
                "frame-cadence-ms=250",
                "frame-width=" + QueuedVideoImages.Width,
                "frame-height=" + QueuedVideoImages.Height,
                "jpeg-quality=60",
                "max-jpeg-bytes=196608",
                "lead-in-ms=10000",
                "active-protection-maximum-ms=90000",
                "max-frames-per-window=" + JobWindowFrames,
                "max-windows=4",
                "max-execution-frames=400",
                "evidence-byte-bound=268435456",
                "required-reserve-bytes=0",
                "sample-cadence-ms=1000",
                "max-owed-records=64",
                "video-width=" + _video.Width,
                "video-height=" + _video.Height,
                "video-fps=" + _video.FramesPerSecond,
                "video-target-bits-per-second=" + _video.TargetBitsPerSecond,
                "max-video-bytes=" + _video.MaxVideoBytes,
                "video-queue-frames=" + _video.QueueFrames,
                "video-queue-bytes=" + _video.QueueBytes,
                "max-video-jobs=" + _video.MaxVideoJobs,
                "admission-start-below-cpu-percent=100",
                "admission-pause-at-cpu-percent=100",
                "admission-exclusion-scope=queued-video-cooperation",
                "admission-worker-idle-bound-ms=1500",
                "obligation=FailureVideo,Required,BlockingFailure",
            };
            if (_timeoutFootage) lines.Add("obligation=FailureVideo,Required,ExecutionTimeout");
            lines.Add("end");
            return Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");
        }
    }
}
