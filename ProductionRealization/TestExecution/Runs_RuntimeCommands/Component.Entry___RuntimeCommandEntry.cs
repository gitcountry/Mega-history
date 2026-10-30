// ◆ The shipping process entry: selects one runtime mode and supplies its one clock to private startup helpers.
using System;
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
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Main: one console executable, with this assembly's existing identity. Select TimeProvider.System
    //   once and call Run with that instance; no deployment field supplies a clock or producing context.
    // [Constraint] Grammar: recognized --mega-* mode tokens precede the live positional route; unknown tokens,
    //   missing/extra arguments, duplicate singleton flags, empty required fields and NUL refuse visibly with exit 2
    //   before root construction. Bootstrap producers never choose a reserved --mega-* endpoint token.
    //   Live: exactly LaunchBootstrap.ArgumentCount values at its named positions, unchanged; runner PID positive
    //   Int32 and runner UTC ticks representable DateTime ticks, both invariant unsigned decimal. Digest is exactly
    //   64 lowercase hex characters from ValueDigest.Of([Credential]); this entry never receives the credential.
    //   Worker: exactly WorkerLaunchTerms' vector, including its unchanged root and refusal rule.
    //   Recovery: --mega-recover EXECUTION ACTIVATION. Review: --mega-review VIEW followed by that view's fields.
    //   Final wait: --mega-final-wait --report-file ABS (--empty | --execution EXECUTION ACTIVATION repeated), with
    //   optional --timeout-seconds N and --poll-ms N under OperatorEntry's contract.
    // [Constraint] Deployment: read the RuntimeDeployment setting names once from the process environment, never a
    //   file, registry, PATH, current directory or a CLI override. Only fields required by the selected mode are
    //   mandatory. DataRoot and PublicationRoot are common; RuntimeExecutable, WorkerLaunchBudget and retirement
    //   terms are required where the root can kick. Live additionally requires browser image/positive viewport,
    //   frame limit and exchange budget. Worker requires reconciliation/waiter budgets. Review requires its finite
    //   read budget; final wait requires output/retirement budgets and no read budget, since its request carries only
    //   its own overall --timeout-seconds and poll. Review evidence extraction additionally needs the output and
    //   retirement budgets, which its other views leave optional. All requested budgets are
    //   positive finite ASCII decimal milliseconds, overflow checked; no sentinel or absent-value default.
    //   The channel frame value is positive and at most 65536 bytes, agreed with the separate FitSharp producer.
    //   EvidenceSettings is a location only: missing/unreadable settings remain the policy owner's resolution result,
    //   never Entry-provided terms or a fabricated profile. No operation/deadline/evidence policy default moves here.
    //   Resource capacities use the same explicit environment boundary: ER/EI/SRB inputs are common, encoder and
    //   dispatch inputs are required only for Live/SharedWorker/Recovery, RR only for Review/FinalWait, and review
    //   output buffers only for Review. Counts/bytes are positive ASCII decimal Int32/Int64 respectively; lifetimes
    //   use the existing finite-millisecond grammar. Absent, malformed or overflowing required inputs refuse before
    //   any selected-root launch. Source-matched objects are shared within that root; owner-specific admission and
    //   receiving/physical adequacy remain separate from parsing these configured values.
    // [Constraint] Root coherence: use one configured canonical DataRoot identity for writer/history/evidence and
    //   every binding; compare the worker's received root ordinally before construction, never normalize it to match.
    //   PublicationRoot is a separate physical location; portable read modes preserve the original logical source
    //   identity without requiring its directory to exist. RuntimeExecutable is the same installed shipping image
    //   for private live and independent worker launches. The child inherits the provisioned unchanged environment.
    //   Derive frames, video scratch, profiles and video/dispatch exclusions as distinct fixed DataRoot children;
    //   live and worker use the same frame root and exclusions. No root is discovered, repaired or silently created.
    // [Constraint] Run: mode helpers are private parts of this same Entry component. Before constructing a producing
    //   root, acquire its context once from the own-composition clock-context source and pass that context and this
    //   clock to HostMachineOptions; read roots have no producing-context consumer. Composition stays inert.
    //   Arrange each root's process-exit owner, and operator-output retirement before any CreateNew. Normal/error
    //   exits preserve the primary answer but do not let the process exit while a constructed owner remains Owed.
    //   Read roots have no native box retirement; their actual operator-output I/O has its own physical-tail course.
    // [Constraint] Throws: pre-admission deployment/root construction failures visibly refuse with 2. Each helper
    //   catches its primary operation's failure and then runs its arranged physical exit; retirement is never caught
    //   as a completed exit. Console reporting is best effort and cannot interrupt an owned retirement.
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] Private filesystem-admission budget; admitted storage can overrun under A32. This is neither
        //   a missing deployment-value default nor a PRODUCT operation timeout.
        internal const int StartupPathBudgetMilliseconds = 10000;
        private const int Refused = 2;
        private const string RecoverMode = "--mega-recover";
        private const string ReviewMode = "--mega-review";
        private const string FinalWaitMode = "--mega-final-wait";
        private const string ReservedPrefix = "--mega-";
        private enum Need { Ignored, Optional, Required }

        private static int Main(string[] arguments) { return Run(arguments, TimeProvider.System); }

        internal static int Run(string[] arguments, TimeProvider time)
        {
            RuntimeMode mode;
            string refusal = Mode(arguments, out mode);
            if (refusal != null) return Refuse(refusal);
            if (mode == RuntimeMode.FinalWait)
            {
                refusal = OperatorEntry.Refusal(arguments);
                if (refusal != null) return Refuse(refusal);
            }
            RuntimeDeployment deployment;
            try { deployment = ReadDeployment(mode, RuntimeHostComposition.CreateStartupPaths(time), time); }
            catch (Exception) { return Refuse("deployment construction or validation threw before root admission"); }
            if (deployment == null) return Refused;
            switch (mode)
            {
                case RuntimeMode.Live: return LiveRuntimeEntry.Run(arguments, deployment, time);
                case RuntimeMode.SharedWorker: return SharedWorkerEntry.Run(arguments, deployment, time);
                case RuntimeMode.Recovery: return RecoveryEntry.Run(arguments, deployment, time);
                case RuntimeMode.Review: return OfflineReviewEntry.Run(arguments, deployment, time);
                default: return FinalWait(arguments, deployment, time);
            }
        }

        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths, TimeProvider time)
        {
            bool live = mode == RuntimeMode.Live, worker = mode == RuntimeMode.SharedWorker, recovery = mode == RuntimeMode.Recovery;
            bool review = mode == RuntimeMode.Review, wait = mode == RuntimeMode.FinalWait, kicks = live || recovery;
            string refusal = null;
            string dataRoot = Text(RuntimeDeployment.DataRootSetting, Need.Required, ref refusal);
            string publicationRoot = Text(RuntimeDeployment.PublicationRootSetting, Need.Required, ref refusal);
            string runtimeExecutable = Text(RuntimeDeployment.RuntimeExecutableSetting, kicks ? Need.Required : Need.Ignored, ref refusal);
            string browserExecutable = Text(RuntimeDeployment.BrowserExecutableSetting, live ? Need.Required : Need.Ignored, ref refusal);
            int viewportWidth = Count(RuntimeDeployment.ViewportWidthSetting, live, int.MaxValue, ref refusal);
            int viewportHeight = Count(RuntimeDeployment.ViewportHeightSetting, live, int.MaxValue, ref refusal);
            string evidenceSettings = Text(RuntimeDeployment.EvidenceSettingsSetting, live ? Need.Required : Need.Ignored, ref refusal);
            int maxFrameBytes = Count(RuntimeDeployment.MaxFrameBytesSetting, live, 65536, ref refusal);
            TimeSpan exchange = Budget(RuntimeDeployment.ExchangeBudgetSetting, live ? Need.Required : Need.Ignored, ref refusal);
            TimeSpan launch = Budget(RuntimeDeployment.WorkerLaunchBudgetSetting, kicks ? Need.Required : Need.Ignored, ref refusal);
            TimeSpan reconciliation = Budget(RuntimeDeployment.ReconciliationBudgetSetting, worker ? Need.Required : Need.Ignored, ref refusal);
            TimeSpan waiter = Budget(RuntimeDeployment.WorkerWaiterBudgetSetting, worker ? Need.Required : Need.Ignored, ref refusal);
            TimeSpan retirement = Budget(RuntimeDeployment.RetirementBudgetSetting, kicks || worker || wait ? Need.Required : review ? Need.Optional : Need.Ignored, ref refusal);
            TimeSpan read = Budget(RuntimeDeployment.ReadBudgetSetting, review ? Need.Required : Need.Ignored, ref refusal);
            TimeSpan output = Budget(RuntimeDeployment.OutputBudgetSetting, wait ? Need.Required : review ? Need.Optional : Need.Ignored, ref refusal);
            RuntimeResourceProfile resources = ReadResources(mode, ref refusal);
            if (refusal == null) refusal = ResourceProfileRefusal(resources);
            if (refusal != null)
            {
                Refuse(refusal);
                return null;
            }
            var requested = new RuntimeDeployment(dataRoot, publicationRoot, runtimeExecutable, browserExecutable, viewportWidth,
                viewportHeight, evidenceSettings, maxFrameBytes, exchange, launch, reconciliation, waiter, retirement, read, output, resources);
            var cut = Stamp(time, Milliseconds(StartupPathBudgetMilliseconds));
            StartupPathAnswer answer = paths.Validate(mode, requested, cut, CancellationToken.None);
            if (answer == null || answer.Status != StartupPathStatus.Valid || answer.Accepted == null)
            {
                Refuse("startup path " + (answer == null ? "check gave no answer" : answer.Status + " for " + answer.Setting));
                return null;
            }
            return answer.Accepted;
        }

        private static string Mode(string[] arguments, out RuntimeMode mode)
        {
            mode = RuntimeMode.Live;
            if (arguments == null || arguments.Length == 0) return "no arguments";
            for (int i = 0; i < arguments.Length; i++)
                if (arguments[i] == null || arguments[i].IndexOf('\0') >= 0) return "argument " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " is missing or holds NUL";
            string first = arguments[0];
            if (first == WorkerLaunchTerms.SharedWorkerMode) mode = RuntimeMode.SharedWorker;
            else if (first == RecoverMode) mode = RuntimeMode.Recovery;
            else if (first == ReviewMode) mode = RuntimeMode.Review;
            else if (first == FinalWaitMode) mode = RuntimeMode.FinalWait;
            else if (first.StartsWith(ReservedPrefix, StringComparison.Ordinal)) return "unknown mode " + first;
            return null;
        }

        private static int FinalWait(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
        {
            IOperatorOutputFile output;
            IProcessExit exit;
            Mega.TestExecutionReview.Serves_ReviewReads.IFinalWait wait;
            try
            {
                var options = RuntimeHostComposition.CreateReadOptions(Records(deployment, new StorageRoot(deployment.DataRoot), time), deployment.Resources, time);
                output = RuntimeHostComposition.CreateOperatorOutput(options);
                wait = RuntimeHostComposition.CreateFinalWait(options);
                exit = RuntimeHostComposition.CreateOutputExit(output, time, deployment.RetirementBudget, Report);
            }
            catch (Exception) { return Refuse("final-wait construction threw before output admission"); }
            int code = Refused;
            try { code = OperatorEntry.RunFinalWait(wait, output, arguments, deployment, time); }
            catch (Exception) { Report("final-wait operation or output threw; exit 2 after output retirement"); }
            finally { exit.AwaitRetired(); }
            return code;
        }

        private static RecordOptions Records(RuntimeDeployment deployment, StorageRoot root, TimeProvider time)
        {
            return RuntimeHostComposition.CreateRecordOptions(deployment, root,
                DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoScratchChild), time);
        }

        private static ObligationsEntryOptions Obligations(RuntimeDeployment deployment, StorageRoot root, Guid context, TimeProvider time)
        {
            RecordOptions records = Records(deployment, root, time);
            return new ObligationsEntryOptions(new OwnedProcessesOptions(time, deployment.RuntimeExecutable),
                new HostMachineOptions(time, context), records, RuntimeHostComposition.CreateVideoOptions(deployment, records,
                    DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoExclusionChild), time),
                RuntimeHostComposition.CreateSettlementOptions(deployment,
                    DataRootLayout.Child(deployment.DataRoot, DataRootLayout.DispatchExclusionChild), time), Frames(deployment, time));
        }

        private static LiveHostOptions Live(RuntimeDeployment deployment, string endpoint, Guid context, TimeProvider time)
        {
            var launch = new BrowserLaunchTerms(deployment.BrowserExecutable,
                DataRootLayout.Child(deployment.DataRoot, DataRootLayout.BrowserProfilesChild), deployment.ViewportWidth, deployment.ViewportHeight);
            RecordOptions records = Records(deployment, new StorageRoot(deployment.DataRoot), time);
            return new LiveHostOptions(new OwnedProcessesOptions(time, deployment.RuntimeExecutable),
                new HostMachineOptions(time, context), new EvidenceSettingsOptions(deployment.EvidenceSettings, time),
                records, new BrowserSessionsOptions(launch, time), Frames(deployment, time),
                RuntimeHostComposition.CreateVideoOptions(deployment, records,
                    DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoExclusionChild), time),
                RuntimeHostComposition.CreateSettlementOptions(deployment,
                    DataRootLayout.Child(deployment.DataRoot, DataRootLayout.DispatchExclusionChild), time),
                new LiveExecutionOptions(endpoint, time, deployment.Resources.ExecutionPages, deployment.Resources.ExecutionWork),
                new ServerOptions(endpoint, deployment.MaxFrameBytes, deployment.ExchangeBudget, time));
        }

        private static BrowserFramesAndResourceSamplesOptions Frames(RuntimeDeployment deployment, TimeProvider time)
        {
            return new BrowserFramesAndResourceSamplesOptions(DataRootLayout.Child(deployment.DataRoot, DataRootLayout.FramesChild), time);
        }

        // [Constraint] Read every selected resource dimension once, using the same strict existing decimal/budget
        //   grammar as deployment. No missing-value fallback; ignored groups never read their environment strings.
        //   The values are not a receiving/shipping qualification. Existing owner constructors validate their laws;
        //   Composition checks the ER-to-EI relationship that neither owner can establish in isolation.
        private static RuntimeResourceProfile ReadResources(RuntimeMode mode, ref string refusal)
        {
            bool producing = mode == RuntimeMode.Live || mode == RuntimeMode.SharedWorker || mode == RuntimeMode.Recovery;
            bool review = mode == RuntimeMode.Review || mode == RuntimeMode.FinalWait;
            var execution = new ExecutionReadAdmissionLimits(
                Count(RuntimeDeployment.ExecutionMaxScansSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.ExecutionRetainedBytesPerScanSetting, true, ref refusal),
                Bytes(RuntimeDeployment.ExecutionRetainedBytesTotalSetting, true, ref refusal),
                Bytes(RuntimeDeployment.ExecutionEncodedRevisionBytesSetting, true, ref refusal),
                Bytes(RuntimeDeployment.ExecutionDecodedRevisionBytesSetting, true, ref refusal),
                Budget(RuntimeDeployment.ExecutionScanLifetimeSetting, Need.Required, ref refusal));
            var executionPages = new ExecutionReadPageBudget(
                Count(RuntimeDeployment.ExecutionPageItemsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.ExecutionPageBytesSetting, true, ref refusal));
            var executionWork = new ExecutionReadWorkBudget(
                Bytes(RuntimeDeployment.ExecutionWorkBytesSetting, true, ref refusal),
                Count(RuntimeDeployment.ExecutionWorkRevisionsSetting, true, int.MaxValue, ref refusal));
            var inventory = new SourceReadAdmissionLimits(
                Count(RuntimeDeployment.InventoryMaxReadsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.InventoryStateBytesPerReadSetting, true, ref refusal),
                Bytes(RuntimeDeployment.InventoryStateBytesTotalSetting, true, ref refusal),
                Bytes(RuntimeDeployment.InventoryDecodedRowBytesSetting, true, ref refusal),
                Budget(RuntimeDeployment.InventoryReadLifetimeSetting, Need.Required, ref refusal));
            var inventoryPages = new SourceReadPageBudget(
                Count(RuntimeDeployment.InventoryPageItemsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.InventoryPageBytesSetting, true, ref refusal));
            var inventoryWork = new SourceReadWorkBudget(Bytes(RuntimeDeployment.InventoryWorkBytesSetting, true, ref refusal));
            var publication = new PublicationReadAdmissionLimits(
                Count(RuntimeDeployment.PublicationMaxReadsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.PublicationStateBytesPerReadSetting, true, ref refusal),
                Bytes(RuntimeDeployment.PublicationStateBytesTotalSetting, true, ref refusal),
                Bytes(RuntimeDeployment.PublicationDecodedRowBytesSetting, true, ref refusal),
                Budget(RuntimeDeployment.PublicationReadLifetimeSetting, Need.Required, ref refusal));
            var publicationWork = producing ? new PublicationReadWorkBudget(
                Bytes(RuntimeDeployment.PublicationWorkBytesSetting, true, ref refusal)) : null;
            var encoder = producing ? new EncoderMemoryProfile(
                Bytes(RuntimeDeployment.EncoderChargedBytesTotalSetting, true, ref refusal),
                Bytes(RuntimeDeployment.EncoderNativeReserveBytesSetting, true, ref refusal)) : null;
            return new RuntimeResourceProfile(execution, executionPages, executionWork, inventory, inventoryPages,
                inventoryWork, publication, publicationWork, encoder,
                execution.MaxRetainedBytesPerScan, inventory.MaxStateBytesPerRead, publication.MaxStateBytesPerRead,
                Count(RuntimeDeployment.CommandCapacitySetting, true, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.MaxUnsettledBindingsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.MaxUnsettledBytesSetting, true, ref refusal),
                Bytes(RuntimeDeployment.ReadScratchBytesSetting, true, ref refusal),
                Bytes(RuntimeDeployment.WriterScratchBytesSetting, true, ref refusal),
                Count(RuntimeDeployment.CatalogWindowItemsSetting, true, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.MaxActivePublicationsSetting, true, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.MaxPublicationResidentBytesSetting, true, ref refusal),
                Bytes(RuntimeDeployment.MaxTotalPublicationResidentBytesSetting, true, ref refusal),
                Count(RuntimeDeployment.MaxTimelineRunRowsSetting, true, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.DispatchWindowItemsSetting, producing, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.ActiveBindingCapacitySetting, producing, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.ReviewMaxPageItemsSetting, review, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.ReviewMaxPagePayloadBytesSetting, review, ref refusal),
                Bytes(RuntimeDeployment.ReviewSourceQuantumBytesSetting, review, ref refusal),
                Count(RuntimeDeployment.ReviewSourceQuantumRevisionsSetting, review, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.ReviewMaxConcurrentPerUnitSetting, review, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.ReviewReadinessBytesSetting, review, ref refusal),
                Bytes(RuntimeDeployment.ReviewLocateBytesSetting, review, ref refusal),
                Bytes(RuntimeDeployment.ReviewSliceBytesSetting, review, ref refusal),
                Bytes(RuntimeDeployment.ReviewFinalWaitBytesSetting, review, ref refusal),
                Count(RuntimeDeployment.OutputSegmentCharactersSetting, mode == RuntimeMode.Review, int.MaxValue, ref refusal),
                Count(RuntimeDeployment.OutputCopyBufferBytesSetting, mode == RuntimeMode.Review, int.MaxValue, ref refusal),
                Bytes(RuntimeDeployment.OutputTransientBytesSetting, mode == RuntimeMode.Review, ref refusal));
        }

        // [Constraint] Explicit positive Int64 byte counts, not encoded-to-decoded conversions or capacity defaults.
        //   Int64 is the representation ceiling only; the owning checked arithmetic/admission remains binding.
        private static long Bytes(string setting, bool required, ref string refusal)
        {
            if (!required) return 0;
            string text = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(text))
            {
                if (refusal == null) refusal = setting + " is missing";
                return 0;
            }
            long value;
            if (!Decimal(text, out value) || value <= 0)
            {
                if (refusal == null) refusal = setting + " is not a positive Int64 decimal byte count";
                return 0;
            }
            return value;
        }

        // [Constraint] Entry inspects actual closed values before root construction. No owner validation is
        //   duplicated; this is only the ER-to-EI incoming graph relation, which neither owner can establish alone.
        private static string ResourceProfileRefusal(RuntimeResourceProfile resources)
        {
            return resources.Execution.MaxRetainedBytesPerScan > resources.Inventory.MaxDecodedRowBytes
                ? RuntimeDeployment.InventoryDecodedRowBytesSetting + " must cover " + RuntimeDeployment.ExecutionRetainedBytesPerScanSetting
                : null;
        }

        private static string Text(string setting, Need need, ref string refusal)
        {
            if (need == Need.Ignored) return null;
            string value = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(value) && need == Need.Required && refusal == null) refusal = setting + " is missing";
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static int Count(string setting, bool required, long maximum, ref string refusal)
        {
            if (!required) return 0;
            string text = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(text))
            {
                if (refusal == null) refusal = setting + " is missing";
                return 0;
            }
            long value;
            if (!Decimal(text, out value) || value <= 0 || value > maximum)
            {
                if (refusal == null) refusal = setting + " is not a positive decimal count of at most " + maximum.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return 0;
            }
            return (int)value;
        }

        private static TimeSpan Budget(string setting, Need need, ref string refusal)
        {
            if (need == Need.Ignored) return TimeSpan.Zero;
            string text = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(text))
            {
                if (need == Need.Required && refusal == null) refusal = setting + " is missing";
                return TimeSpan.Zero;
            }
            long value;
            if (!Decimal(text, out value) || value <= 0 || value > long.MaxValue / TimeSpan.TicksPerMillisecond)
            {
                if (refusal == null) refusal = setting + " is not a positive finite decimal count of milliseconds";
                return TimeSpan.Zero;
            }
            return Milliseconds(value);
        }

        // [Constraint] ASCII digits only, no sign, space or grouping; a value beyond Int64 is refused, never wrapped.
        private static bool Decimal(string text, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return false;
                int digit = c - '0';
                if (value > (long.MaxValue - digit) / 10) return false;
                value = value * 10 + digit;
            }
            return true;
        }

        // [Constraint] The one place this component stamps a cut: an operation's own start on the clock Main selected,
        //   from that operation's configured or private budget.
        internal static MonotonicCut Stamp(TimeProvider time, TimeSpan bound)
        {
            return new MonotonicCut(time.GetTimestamp(), bound);
        }

        private static TimeSpan Milliseconds(long value)
        {
            return new TimeSpan(value * TimeSpan.TicksPerMillisecond);
        }

        private static void Report(string text)
        {
            try { Console.WriteLine("mega: " + text); }
            catch (Exception) { }
        }

        private static int Refuse(string reason)
        {
            Report("refused: " + reason);
            return Refused;
        }
    }
}
