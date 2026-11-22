//◆ Scope: Carries the selected mode's explicit locations and finite profile.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal enum RuntimeMode { Live, SharedWorker, Recovery, Review, FinalWait }
    internal enum ReviewView { Locate, Overview, Rows, Series, Evidence, Failures, Catalogue }
    internal enum OutputFormat { Text, Json }

    internal sealed class RuntimeDeployment
    {
        internal const string DataRootSetting = "MEGA_DATA_ROOT";
        internal const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        //◆ Precondition:
        //◆   Requires:   In a producing mode the canonical DataRoot and PublicationRoot, counted without a trailing
        //◆               separator, are at most these lengths. Read modes are not bound by them.
        //◆   By:         Startup admission, which refuses a longer root before any producer work.
        //◇ CiteReliedOnFact:
        //◇   Source:     WorkFiles path composition under the ordinary 259-character Windows file path limit.
        //◇   Fact:       Local video scratch and output add 141 characters to DataRoot. Staged video publication adds
        //◇               215 to PublicationRoot.
        internal const int MaximumProducingDataRootLength = 118;
        internal const int MaximumProducingPublicationRootLength = 44;
        //◆ Invariant:    TEMP parents report stages and live browser profiles. Owners delete only their own children.
        //◆               Encoder scratch stays on DataRoot's volume for no-replace publication. Read modes leave
        //◆               PublicationRoot optional and read-only.
        internal const string OperatorStageRootSetting = "TEMP";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a dot-prefixed exclusion child of canonical DataRoot.
        //◇   Because:    All workers for that root meet the same path, and discovery omits it.
        internal const string WorkerExclusionFolderName = ".worker-exclusion";
        //◆ Invariant:    CommonApplicationData carries the machine-wide encoder lock default. Equal configured scopes
        //◆               meet the same lock across DataRoots.
        internal const string EncoderExclusionFolderName = "Mega\\encoder-exclusion";
        //◆ Invariant:    The worker uses this program's own image in its admitted deployment directory.
        internal const string RuntimeImageName = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        //◆ Invariant:    Derive the active editable evidence policy as the stage's sibling <stage>.evidence.settings.
        //◆               The stage comes from admitted deployment layout. An absent file is neither created nor
        //◆               replaced by a fallback.
        internal const string EvidenceSettingsSuffix = ".evidence.settings";
        internal const string ResponseProfilesSuffix = ".response-profiles";
        //◆ BoundInference:
        //◆   From:       An omitted IDLE_MS.
        //◆   Warrants:   The 60-second inactivity default applies. Pending work does not expire by that clock.
        internal const int InitialWorkerIdleSeconds = 60;

        //◆ BoundInference:
        //◆   From:       The selected finite desktop profile.
        //◆   Warrants:   The program supplies its own operation bounds and capacities. They carry no operator override
        //◆               or queued-worker deadline.
        //◆   LeavesOpen: Measured performance on a specific host.
        internal const int ProfileViewportWidth = 960;
        internal const int ProfileViewportHeight = 600;
        internal static readonly TimeSpan ProfileExchangeBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileWorkerLaunchBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileReconciliationBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileRetirementBudget = TimeSpan.FromMilliseconds(10000);
        internal static readonly TimeSpan ProfileReadBudget = TimeSpan.FromMilliseconds(30000);
        internal static readonly TimeSpan ProfileOutputBudget = TimeSpan.FromMilliseconds(30000);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Derive the record row ceiling from the largest legal diagnostic and frame facts.
        //◇   Because:    A supported fact must fit an admitted row.
        internal const long ProfileMaximumRowBytes = 1048576;
        internal const int ProfileDispatchWindowItems = 64;
        internal const int ProfileReviewMaximumConcurrentReads = 4;
        internal const int ProfileReviewMaximumFoldEntries = 65536;
        //◆ BoundInference:
        //◆   From:       The read page ceilings.
        //◆   Warrants:   ReviewRetrieval admits the smaller of the request and the profile. The ceiling sets no minimum
        //◆               page size.
        internal const int ProfileReviewPageItems = 8192;
        internal const long ProfileReviewPageBytes = 33554432;
        internal const int ProfileReviewSourcePageFacts = 2048;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the largest buffer and total output ceiling that the supported courses require.
        //◇   Because:    A smaller ceiling would refuse output those courses produce.
        internal const int ProfileOutputBufferBytes = 65536;
        internal const long ProfileMaximumOutputBytes = 33554432;

        public RuntimeDeployment(
            StorageRoot dataRoot,
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Carry the canonical DataRoot text separately.
            //◇   Because:    Wiring.Composition needs the same path and MEGA012 does not admit reading
            //◇               StorageRoot.Identity there.
            string dataRootPath,
            string publicationRoot,
            string operatorStageRoot,
            string workerExclusionDirectory,
            string encoderExclusionDirectory,
            string runtimeExecutable,
            string browserExecutable,
            string evidenceSettings, string responseProfilesDirectory = null)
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
            ResponseProfilesDirectory = responseProfilesDirectory;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Carry the finite profile as data.
            //◇   Because:    MEGA012 lets composition read that data directly without invoking a computed member.
            ViewportWidth = ProfileViewportWidth;
            ViewportHeight = ProfileViewportHeight;
            MaximumFrameBytes = ChannelFraming.MaximumFrameBytes;
            ExchangeBudget = ProfileExchangeBudget;
            WorkerLaunchBudget = ProfileWorkerLaunchBudget;
            ReconciliationBudget = ProfileReconciliationBudget;
            RetirementBudget = ProfileRetirementBudget;
            ReadBudget = ProfileReadBudget;
            OutputBudget = ProfileOutputBudget;
            //◆ Invariant:    The Review source page uses the actual Record row ceiling, so one legal row fits without
            //◆               a wider retry.
            Resources = new RuntimeResourceProfile(ProfileMaximumRowBytes,
                new ReviewReadLimits(ProfileReviewMaximumConcurrentReads, ProfileReviewMaximumFoldEntries,
                    ProfileReviewPageItems, ProfileReviewPageBytes, ProfileReviewSourcePageFacts,
                    ProfileMaximumRowBytes),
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
        public string ResponseProfilesDirectory { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
        //◆ Invariant:    Use the channel box's shared supported wire bound on runner and host. Neither side can be
        //◆               configured apart.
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
