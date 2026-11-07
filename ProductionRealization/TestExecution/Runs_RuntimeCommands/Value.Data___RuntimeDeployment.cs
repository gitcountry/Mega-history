//◆ Explicit mode-specific deployment inputs; producing clocks and credentials are not configuration.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal enum RuntimeMode { Live, SharedWorker, Recovery, Review, FinalWait }
    internal enum ReviewView { Locate, Overview, Rows, Series, Evidence, Failures }
    internal enum OutputFormat { Text, Json }

    internal sealed class RuntimeDeployment
    {
        internal const string DataRootSetting = "MEGA_DATA_ROOT";
        internal const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        //◆ Standard TEMP parents operator-report stages and Live browser profiles; owners delete only their children.
        //◆ Encoder scratch stays on DataRoot's volume for verified no-replace publication, never in TEMP.
        //◆ PublicationRoot remains optional and read-only for read modes.
        internal const string OperatorStageRootSetting = "TEMP";
        //◆ All processes of one canonical DataRoot share this worker-exclusion child; encoder scope is separate.
        //◇ The dot prefix excludes it from execution discovery; per-process TEMP would not coordinate writers.
        internal const string WorkerExclusionFolderName = ".worker-exclusion";
        //◆ PRODUCT665's machine-wide default uses CommonApplicationData, separate from worker locks.
        //◆ Equal configured scopes meet the same lock path across DataRoots, never a per-user TEMP namespace.
        internal const string EncoderExclusionFolderName = "Mega\\encoder-exclusion";
        //◆ Not a deployment input: a worker runs this same program, so the image is this program's own file
        //◆ in its own deployment directory. An operator value could only name a different build.
        internal const string RuntimeImageName = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        //◆ Not a setting: the one active editable policy file is derived from the admitted stage this package
        //◆ was deployed into, as "<stage>.evidence.settings" beside that immutable stage. The stage comes from
        //◆ the deployment layout the startup port admits, never from an image leaf or a per-run root, and this
        //◆ Entry neither creates the file nor falls back when it is absent.
        internal const string EvidenceSettingsSuffix = ".evidence.settings";
        //◆ PRODUCT idle shutdown: omitted IDLE_MS selects 60s inactivity, never a pending-job expiry.
        internal const int InitialWorkerIdleSeconds = 60;

        //◆ The supported desktop profile: the finite internal values this program selects together with its
        //◆ deployment, replacing the 24 retired operator settings. Each is the value the current supported
        //◆ setup already ran with, so none is a new capacity claim; the bounds and refusal semantics they feed
        //◆ are unchanged, only the operator environment read is gone. They are current source-derived finite
        //◆ values, NOT measured guarantees about any particular host.
        //◇ Queued workers retain their place until Run acquisition, so no queue expiry appears here; the
        //◇ retired MEGA_WORKER_WAITER_TIMEOUT_MS is ignored, never aliased or repurposed (COMMAND-LINE.md).
        internal const int ProfileViewportWidth = 960;
        internal const int ProfileViewportHeight = 600;
        internal static readonly TimeSpan ProfileExchangeBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileWorkerLaunchBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileReconciliationBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileRetirementBudget = TimeSpan.FromMilliseconds(10000);
        internal static readonly TimeSpan ProfileReadBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileOutputBudget = TimeSpan.FromMilliseconds(30000);
        //◆ The largest row the Record admits, derived from the largest legal diagnostic and frame facts.
        internal const long ProfileMaximumRowBytes = 1048576;
        internal const int ProfileDispatchWindowItems = 64;
        internal const int ProfileReviewMaximumConcurrentReads = 4;
        internal const int ProfileReviewMaximumFoldEntries = 65536;
        //◆ The read page bounds are CEILINGS on what --max-items/--max-bytes may ask for: ReviewRetrieval takes
        //◆ the smaller of the request and these. So they are set to the largest page the supported courses
        //◆ actually read, not the smallest arrangement that happened to work, because a lower ceiling would cap
        //◆ every operator read and no public flag could raise it again. An operator still asks for less through
        //◆ those flags; nothing here forces a large page to be read.
        internal const int ProfileReviewPageItems = 8192;
        internal const long ProfileReviewPageBytes = 33554432;
        internal const int ProfileReviewSourcePageFacts = 2048;
        //◆ At least ProfileMaximumRowBytes, and for one reason: a review source page that cannot hold one
        //◆ stored row stops with Capacity and is never retried wider (ReviewRetrieval's configured-page no-fit),
        //◆ so any row the Record legally admits must fit one source page. The previously supplied 65,536 was
        //◆ below the 1 MiB row bound and below a legal diagnostics fact's own retained-byte allowance, which
        //◆ made a legitimately written large row unreadable; this keeps the max-row obligation provable.
        internal const long ProfileReviewSourcePageBytes = ProfileMaximumRowBytes;
        //◆ Output working buffer and total output ceiling, likewise the largest the supported courses use: the
        //◆ ceiling bounds how much an operator read may emit, so a lower one would refuse a report that is
        //◆ currently produced.
        internal const int ProfileOutputBufferBytes = 65536;
        internal const long ProfileMaximumOutputBytes = 33554432;

        //◆ Only the deployment's own located values are constructed: the three admitted external inputs and
        //◆ the locations derived from the supported layout. Every finite capacity and budget below is this
        //◆ program's own selected profile, so it is answered here rather than received.
        public RuntimeDeployment(
            StorageRoot dataRoot,
            //◆ The same admitted canonical text DataRoot carries, as plain text. It is carried rather than read
            //◆ back out because Wiring.Composition may not read StorageRoot.Identity (MEGA012) and an owner
            //◆ that confines reads to a root needs it as a path; it is never a second or different root.
            string dataRootPath,
            string publicationRoot,
            string operatorStageRoot,
            string workerExclusionDirectory,
            string encoderExclusionDirectory,
            string runtimeExecutable,
            string browserExecutable,
            string evidenceSettings)
        {
            DataRoot = dataRoot;
            DataRootPath = dataRootPath;
            PublicationRoot = publicationRoot;
            OperatorStageRoot = operatorStageRoot;
            WorkerExclusionDirectory = workerExclusionDirectory;
            EncoderExclusionDirectory = encoderExclusionDirectory;
            RuntimeExecutable = runtimeExecutable;
            BrowserExecutable = browserExecutable;
            EvidenceSettings = evidenceSettings;
            //◆ The internal profile is CARRIED like every other value this type holds, not answered by a
            //◆ computed getter: a Wiring.Composition may read the data a deployment carries but may not invoke
            //◆ behaviour on it (MEGA012), and these are read straight from composition.
            ViewportWidth = ProfileViewportWidth;
            ViewportHeight = ProfileViewportHeight;
            MaximumFrameBytes = ChannelFraming.MaximumFrameBytes;
            ExchangeBudget = ProfileExchangeBudget;
            WorkerLaunchBudget = ProfileWorkerLaunchBudget;
            ReconciliationBudget = ProfileReconciliationBudget;
            RetirementBudget = ProfileRetirementBudget;
            ReadBudget = ProfileReadBudget;
            OutputBudget = ProfileOutputBudget;
            Resources = new RuntimeResourceProfile(ProfileMaximumRowBytes,
                new ReviewReadLimits(ProfileReviewMaximumConcurrentReads, ProfileReviewMaximumFoldEntries,
                    ProfileReviewPageItems, ProfileReviewPageBytes, ProfileReviewSourcePageFacts,
                    ProfileReviewSourcePageBytes),
                ProfileDispatchWindowItems, ProfileOutputBufferBytes, ProfileMaximumOutputBytes);
        }
        public StorageRoot DataRoot { get; }
        public string DataRootPath { get; }
        public string PublicationRoot { get; }
        public string OperatorStageRoot { get; }
        public string WorkerExclusionDirectory { get; }
        public string EncoderExclusionDirectory { get; }
        public string RuntimeExecutable { get; }
        public string BrowserExecutable { get; }
        public string EvidenceSettings { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
        //◆ The channel's own supported wire bound, published by the box both entries construct from, so the
        //◆ runner side and the host side cannot be configured apart.
        public int MaximumFrameBytes { get; }
        public TimeSpan ExchangeBudget { get; }
        public TimeSpan WorkerLaunchBudget { get; }
        public TimeSpan ReconciliationBudget { get; }
        public TimeSpan RetirementBudget { get; }
        public TimeSpan ReadBudget { get; }
        public TimeSpan OutputBudget { get; }
        public RuntimeResourceProfile Resources { get; }
    }
}
